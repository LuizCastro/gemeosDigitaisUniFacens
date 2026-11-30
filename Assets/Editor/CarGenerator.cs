using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Coloca carros low-poly nas vagas de estacionamento da maquete.
/// As vagas são detectadas pelas divisórias amarelas (material "FitaAmarelaVaga" do Ground):
/// duas divisórias paralelas e vizinhas formam uma vaga.
/// Menu: Gemeo Digital > Maquete > Gerar carros
/// </summary>
public static class CarGenerator
{
    const string MeshPath = "Assets/Models/Maquete/Carros_Mesh.asset";
    const string MatFolder = "Assets/Models/Maquete/Materials";

    public static int Seed = 7;
    public static float Occupancy = 0.65f;

    // Tamanho do carro em unidades do modelo. Escala derivada das vagas em diagonal:
    // cada dente do canteiro (~3,5 m reais) mede 0,045 -> 1 m ≈ 0,0129. Carro ≈ 4,4 m x 1,9 m.
    public static float CarLength = 0.056f;
    public static float CarWidth = 0.024f;

    // Divisória de vaga (unidades do modelo)
    const float DividerMinLen = 0.08f, DividerMaxLen = 0.13f, DividerMaxWidth = 0.02f;
    const float StallMinGap = 0.05f, StallMaxGap = 0.09f;

    static readonly (string name, string hex, float weight)[] BodyColors =
    {
        ("Carro_Branco", "EDEDED", 0.30f),
        ("Carro_Prata", "B5B9BD", 0.25f),
        ("Carro_Preto", "26282B", 0.20f),
        ("Carro_Cinza", "6E7378", 0.13f),
        ("Carro_Vermelho", "A3242A", 0.07f),
        ("Carro_Azul", "2B4F86", 0.05f),
    };

    struct Divider { public Vector3 center; public Vector2 dir; public float length; }

    [MenuItem("Gemeo Digital/Maquete/Gerar carros")]
    public static void Generate()
    {
        var modelGo = GameObject.Find("Modelo_Campus");
        if (!modelGo) { Debug.LogError("[CarGenerator] Modelo_Campus não encontrado."); return; }
        var model = modelGo.transform;
        var old = model.Find("Carros");
        if (old) Object.DestroyImmediate(old.gameObject);

        var ground = model.Find("Ground");
        var rows = new List<Divider>();
        var dividers = FindDividers(ground, rows);
        var stalls = FindStalls(dividers);

        var rng = new System.Random(Seed);
        var cars = new List<(Vector3 pos, Vector2 dir, float gap, int color)>();
        foreach (var s in stalls)
        {
            if (rng.NextDouble() > Occupancy) continue;
            var dir = rng.NextDouble() < 0.5 ? s.dir : -s.dir; // de frente ou de ré
            TryAdd(cars, (s.pos, dir, s.gap, PickColor(rng)));
        }

        // Vagas em diagonal junto aos canteiros em dente de serra (um carro por dente).
        // Cada carro é validado por raycast (só sobre o asfalto do estacionamento) e por colisão com os demais.
        var angled = AngledStalls(model, rows);
        foreach (var s in angled)
        {
            if (rng.NextDouble() > Occupancy) continue;
            TryAdd(cars, (s.pos, s.dir, s.gap, PickColor(rng)));
        }

        // Vagas sob as coberturas do estacionamento (2 por cobertura, lado a lado)
        var canopies = CanopyGenerator.FindCanopies(ground, out _, out _);
        foreach (var c in canopies)
        {
            foreach (var sx in new[] { -1f, 1f })
            {
                if (rng.NextDouble() > Occupancy + 0.15f) continue;
                var p = new Vector3(c.center.x + sx * c.size * 0.24f, c.baseY, c.center.z);
                var dir = rng.NextDouble() < 0.5 ? Vector2.up : Vector2.down;
                TryAdd(cars, (p, dir, c.size * 0.5f, PickColor(rng)));
            }
        }

        Build(model, cars, rng);
        EditorSceneManager.MarkSceneDirty(modelGo.scene);
        Debug.Log($"[CarGenerator] {dividers.Count} divisórias, {stalls.Count} vagas, {cars.Count} carros.");
    }

    // Adiciona o carro só se o retângulo dele (com folga) não encostar em nenhum outro.
    static bool TryAdd(List<(Vector3 pos, Vector2 dir, float gap, int color)> cars, (Vector3 pos, Vector2 dir, float gap, int color) car)
    {
        foreach (var c in cars)
            if (Overlap(c.pos, c.dir, car.pos, car.dir)) return false;
        cars.Add(car);
        return true;
    }

    // Teste de separação de eixos (SAT) entre dois retângulos orientados no plano XZ.
    static bool Overlap(Vector3 pa, Vector2 da, Vector3 pb, Vector2 db)
    {
        float hl = CarLength * 0.5f * 1.05f, hw = CarWidth * 0.5f * 1.15f;
        var ca = new Vector2(pa.x, pa.z); var cb = new Vector2(pb.x, pb.z);
        da = da.normalized; db = db.normalized;
        var axes = new[] { da, new Vector2(-da.y, da.x), db, new Vector2(-db.y, db.x) };
        foreach (var ax in axes)
        {
            float ra = hl * Mathf.Abs(Vector2.Dot(da, ax)) + hw * Mathf.Abs(Vector2.Dot(new Vector2(-da.y, da.x), ax));
            float rb = hl * Mathf.Abs(Vector2.Dot(db, ax)) + hw * Mathf.Abs(Vector2.Dot(new Vector2(-db.y, db.x), ax));
            if (Mathf.Abs(Vector2.Dot(cb - ca, ax)) > ra + rb) return false;
        }
        return true;
    }

    static int PickColor(System.Random rng)
    {
        double r = rng.NextDouble(), acc = 0;
        for (int i = 0; i < BodyColors.Length; i++) { acc += BodyColors[i].weight; if (r <= acc) return i; }
        return 0;
    }

    // Fileiras desenhadas como uma peça única em "pente" (vagas emendadas): divide o comprimento em vagas iguais.
    // Divider.length = comprimento da fileira; Divider.center.w não existe, então a profundidade vai em 'depths'.
    static readonly List<float> RowDepths = new List<float>();

    public static float AngledPeriod = 0.045f;   // espaçamento entre dentes (uma vaga por dente)
    public static float AngledTilt = 45f;        // inclinação do carro em relação à perpendicular do canteiro (foto aérea: ~45°)
    public static float AngledMaxStripWidth = 0.08f; // só canteiros em dente de serra (a corrente de losangos é mais larga)
    static readonly HashSet<string> ParkingSurface = new HashSet<string> { "Calssada_Estacionamento" };

    static List<(Vector3 pos, Vector2 dir, float gap)> AngledStalls(Transform model, List<Divider> rows)
    {
        var result = new List<(Vector3, Vector2, float)>();
        if (rows.Count == 0) return result;

        // colliders temporários para checar a superfície sob cada carro
        var temp = new List<MeshCollider>();
        var triMap = new Dictionary<MeshCollider, int[]>();
        foreach (var r in model.GetComponentsInChildren<MeshRenderer>())
        {
            if (r.name == "Arvores" || r.name == "Carros" || r.name == "Pessoas") continue;
            var mf = r.GetComponent<MeshFilter>();
            if (!mf || !mf.sharedMesh) continue;
            var mc = r.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
            temp.Add(mc);
            var mesh = mf.sharedMesh;
            var map = new int[mesh.triangles.Length / 3];
            int t = 0;
            for (int s = 0; s < mesh.subMeshCount; s++)
                for (int i = 0; i < (int)mesh.GetIndexCount(s) / 3 && t < map.Length; i++) map[t++] = s;
            triMap[mc] = map;
        }
        Physics.SyncTransforms();

        try
        {
            float gap = AngledPeriod;
            float carLen = CarLength;
            for (int r = 0; r < rows.Count; r++)
            {
                var row = rows[r];
                float stripWidth = RowDepths[r];
                if (stripWidth > AngledMaxStripWidth) continue; // corrente de losangos: não é vaga
                var perp = new Vector2(-row.dir.y, row.dir.x);
                int n = Mathf.FloorToInt(row.length / gap);
                foreach (float side in new[] { -1f, 1f })
                {
                    // direção do carro: saindo do canteiro, levemente inclinada
                    float tilt = AngledTilt * Mathf.Deg2Rad;
                    var outDir = perp * side;
                    var carDir = (outDir * Mathf.Cos(tilt) + row.dir * Mathf.Sin(tilt)).normalized;
                    float edge = stripWidth * 0.5f + 0.003f;
                    for (int k = -n / 2; k <= n / 2; k++)
                    {
                        float t = k * gap + gap * 0.5f;
                        var basePos = row.center + new Vector3(row.dir.x * t, 0, row.dir.y * t);
                        var p = basePos + new Vector3(outDir.x, 0, outDir.y) * edge
                                        + new Vector3(carDir.x, 0, carDir.y) * (carLen * 0.5f);
                        var front = p + new Vector3(carDir.x, 0, carDir.y) * (carLen * 0.5f);
                        var back = p - new Vector3(carDir.x, 0, carDir.y) * (carLen * 0.5f);
                        if (!OnParking(model, p, temp, triMap, out float y)) continue;
                        if (!OnParking(model, front, temp, triMap, out _)) continue;
                        if (!OnParking(model, back, temp, triMap, out _)) continue;
                        result.Add((new Vector3(p.x, y, p.z), carDir, gap));
                    }
                }
            }
        }
        finally { foreach (var c in temp) if (c) Object.DestroyImmediate(c); }
        return result;
    }

    static bool OnParking(Transform model, Vector3 localPos, List<MeshCollider> cols, Dictionary<MeshCollider, int[]> map, out float y)
    {
        y = 0;
        var origin = model.TransformPoint(new Vector3(localPos.x, localPos.y + 1f, localPos.z));
        float best = float.MaxValue; RaycastHit bh = default; MeshCollider bc = null;
        foreach (var h in Physics.RaycastAll(origin, -model.up, 1000f))
        {
            var mc = h.collider as MeshCollider;
            if (!mc || !map.ContainsKey(mc)) continue;
            if (h.distance < best) { best = h.distance; bh = h; bc = mc; }
        }
        if (!bc) return false;
        var tris = map[bc];
        if (bh.triangleIndex < 0 || bh.triangleIndex >= tris.Length) return false;
        var mats = bc.GetComponent<MeshRenderer>().sharedMaterials;
        int sub = tris[bh.triangleIndex];
        if (sub >= mats.Length || !mats[sub] || !ParkingSurface.Contains(mats[sub].name)) return false;
        y = model.InverseTransformPoint(bh.point).y;
        return true;
    }

    static List<Divider> FindDividers(Transform ground, List<Divider> rows)
    {
        RowDepths.Clear();
        var mesh = ground.GetComponent<MeshFilter>().sharedMesh;
        var mats = ground.GetComponent<MeshRenderer>().sharedMaterials;
        int sub = System.Array.FindIndex(mats, m => m && m.name == "FitaAmarelaVaga");
        var result = new List<Divider>();
        if (sub < 0) return result;

        var v = mesh.vertices;
        var idx = mesh.GetIndices(sub);
        // agrupa triângulos conectados (soldando vértices por posição)
        var keyToId = new Dictionary<Vector3Int, int>();
        var parent = new List<int>();
        var pos = new List<Vector3>();
        int Id(Vector3 p)
        {
            var k = new Vector3Int(Mathf.RoundToInt(p.x * 20000), Mathf.RoundToInt(p.y * 20000), Mathf.RoundToInt(p.z * 20000));
            if (!keyToId.TryGetValue(k, out int id)) { id = parent.Count; keyToId[k] = id; parent.Add(id); pos.Add(p); }
            return id;
        }
        int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
        for (int i = 0; i < idx.Length; i += 3)
        {
            int a = Id(v[idx[i]]), b = Id(v[idx[i + 1]]), c = Id(v[idx[i + 2]]);
            parent[Find(b)] = Find(a); parent[Find(c)] = Find(a);
        }
        var groups = new Dictionary<int, List<Vector3>>();
        for (int i = 0; i < pos.Count; i++)
        {
            int r = Find(i);
            if (!groups.TryGetValue(r, out var g)) groups[r] = g = new List<Vector3>();
            g.Add(pos[i]);
        }

        foreach (var g in groups.Values)
        {
            Vector3 c = Vector3.zero; foreach (var p in g) c += p; c /= g.Count;
            float sxx = 0, szz = 0, sxz = 0;
            foreach (var p in g) { float dx = p.x - c.x, dz = p.z - c.z; sxx += dx * dx; szz += dz * dz; sxz += dx * dz; }
            float ang = 0.5f * Mathf.Atan2(2 * sxz, sxx - szz);
            var d = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
            float mn = 1e9f, mx = -1e9f, mn2 = 1e9f, mx2 = -1e9f, maxY = -1e9f;
            foreach (var p in g)
            {
                float t = (p.x - c.x) * d.x + (p.z - c.z) * d.y;
                float t2 = -(p.x - c.x) * d.y + (p.z - c.z) * d.x;
                mn = Mathf.Min(mn, t); mx = Mathf.Max(mx, t); mn2 = Mathf.Min(mn2, t2); mx2 = Mathf.Max(mx2, t2);
                maxY = Mathf.Max(maxY, p.y);
            }
            float len = mx - mn, wid = mx2 - mn2;
            var center = new Vector3(c.x + d.x * (mn + mx) * 0.5f - d.y * (mn2 + mx2) * 0.5f, maxY,
                                     c.z + d.y * (mn + mx) * 0.5f + d.x * (mn2 + mx2) * 0.5f);
            if (len >= 0.3f && wid >= 0.04f && wid <= 0.14f && g.Count >= 60)
            {
                rows.Add(new Divider { center = center, dir = d, length = len });
                RowDepths.Add(wid);
                continue;
            }
            if (len < DividerMinLen || len > DividerMaxLen || wid > DividerMaxWidth) continue;
            result.Add(new Divider { center = center, dir = d, length = len });
        }
        return result;
    }

    static List<(Vector3 pos, Vector2 dir, float gap)> FindStalls(List<Divider> divs)
    {
        var stalls = new List<(Vector3, Vector2, float)>();
        for (int i = 0; i < divs.Count; i++)
        {
            // vizinho mais próximo, paralelo, deslocado só na lateral
            int best = -1; float bestGap = float.MaxValue;
            for (int j = 0; j < divs.Count; j++)
            {
                if (i == j) continue;
                if (Mathf.Abs(Vector2.Dot(divs[i].dir, divs[j].dir)) < 0.97f) continue;
                Vector3 delta = divs[j].center - divs[i].center;
                var d2 = new Vector2(delta.x, delta.z);
                float along = Vector2.Dot(d2, divs[i].dir);
                float side = -d2.x * divs[i].dir.y + d2.y * divs[i].dir.x;
                if (Mathf.Abs(along) > 0.03f || side <= 0) continue; // só o vizinho de um lado (evita duplicar)
                if (side < StallMinGap || side > StallMaxGap) continue;
                if (side < bestGap) { bestGap = side; best = j; }
            }
            if (best < 0) continue;
            var center = (divs[i].center + divs[best].center) * 0.5f;
            stalls.Add((center, divs[i].dir, bestGap));
        }
        return stalls;
    }

    static void Build(Transform model, List<(Vector3 pos, Vector2 dir, float gap, int color)> cars, System.Random rng)
    {
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var bodyTris = new List<int>[BodyColors.Length];
        for (int i = 0; i < bodyTris.Length; i++) bodyTris[i] = new List<int>();
        var glassTris = new List<int>();
        var tireTris = new List<int>();

        foreach (var c in cars)
        {
            float w = CarWidth;                 // largura do carro
            float l = CarLength;                // comprimento
            float u = CarWidth / 1.9f;          // 1 metro na escala do carro
            float gap = u * 7f;                 // base para os detalhes abaixo (mantém as proporções)
            float hBody = u * 0.8f;             // altura da carroceria
            float hCab = u * 0.6f;              // altura da cabine
            float clearance = u * 0.2f;
            var fwd = new Vector3(c.dir.x, 0, c.dir.y);
            var right = Vector3.Cross(Vector3.up, fwd);
            var basePos = c.pos + Vector3.up * 0.0005f;

            // rodas (4 blocos escuros)
            float wr = u * 0.33f;
            foreach (var sx in new[] { -1f, 1f })
            foreach (var sz in new[] { -1f, 1f })
            {
                var wc = basePos + right * (sx * (w * 0.5f - wr * 0.45f)) + fwd * (sz * l * 0.32f) + Vector3.up * wr;
                AddBox(verts, normals, tireTris, wc, right, fwd, wr * 0.9f, wr * 2f, wr * 2f);
            }
            // carroceria
            var bc = basePos + Vector3.up * (clearance + hBody * 0.5f);
            AddBox(verts, normals, bodyTris[c.color], bc, right, fwd, w, hBody, l);
            // cabine (vidro) um pouco recuada
            var cc = basePos + Vector3.up * (clearance + hBody + hCab * 0.5f) - fwd * (l * 0.05f);
            AddBox(verts, normals, glassTris, cc, right, fwd, w * 0.86f, hCab, l * 0.52f);
            // teto na cor do carro
            var rc = basePos + Vector3.up * (clearance + hBody + hCab + gap * 0.01f) - fwd * (l * 0.05f);
            AddBox(verts, normals, bodyTris[c.color], rc, right, fwd, w * 0.88f, gap * 0.02f, l * 0.5f);
        }

        var mesh = new Mesh { name = "Carros", indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.subMeshCount = BodyColors.Length + 2;
        for (int i = 0; i < BodyColors.Length; i++) mesh.SetTriangles(bodyTris[i], i);
        mesh.SetTriangles(glassTris, BodyColors.Length);
        mesh.SetTriangles(tireTris, BodyColors.Length + 1);
        mesh.RecalculateBounds();

        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (existing) { existing.Clear(); EditorUtility.CopySerialized(mesh, existing); mesh = existing; }
        else AssetDatabase.CreateAsset(mesh, MeshPath);

        var go = new GameObject("Carros");
        go.transform.SetParent(model, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        var mats = new Material[BodyColors.Length + 2];
        for (int i = 0; i < BodyColors.Length; i++) mats[i] = Mat(BodyColors[i].name, BodyColors[i].hex, 0.6f);
        mats[BodyColors.Length] = Mat("Carro_Vidro", "1C2630", 0.9f);
        mats[BodyColors.Length + 1] = Mat("Carro_Pneu", "141414", 0.1f);
        mr.sharedMaterials = mats;
        AssetDatabase.SaveAssets();
    }

    static Material Mat(string name, string hex, float smooth)
    {
        string path = MatFolder + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        ColorUtility.TryParseHtmlString("#" + hex, out var c);
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smooth);
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    // Caixa orientada (6 faces, normais planas). size = (largura, altura, comprimento)
    static void AddBox(List<Vector3> verts, List<Vector3> normals, List<int> tris, Vector3 center,
        Vector3 right, Vector3 fwd, float w, float h, float l)
    {
        Vector3 up = Vector3.up;
        Vector3 hx = right * (w * 0.5f), hy = up * (h * 0.5f), hz = fwd * (l * 0.5f);
        void Face(Vector3 n, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            for (int k = 0; k < 4; k++) normals.Add(n);
            // garante a ordem correta (face voltada para n)
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) < 0) { tris.Add(i); tris.Add(i + 2); tris.Add(i + 1); tris.Add(i); tris.Add(i + 3); tris.Add(i + 2); }
            else { tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); tris.Add(i); tris.Add(i + 2); tris.Add(i + 3); }
        }
        Vector3 c0 = center;
        Face(up, c0 + hy - hx - hz, c0 + hy + hx - hz, c0 + hy + hx + hz, c0 + hy - hx + hz);
        Face(-up, c0 - hy - hx - hz, c0 - hy - hx + hz, c0 - hy + hx + hz, c0 - hy + hx - hz);
        Face(right, c0 + hx - hy - hz, c0 + hx - hy + hz, c0 + hx + hy + hz, c0 + hx + hy - hz);
        Face(-right, c0 - hx - hy - hz, c0 - hx + hy - hz, c0 - hx + hy + hz, c0 - hx - hy + hz);
        Face(fwd, c0 + hz - hx - hy, c0 + hz - hx + hy, c0 + hz + hx + hy, c0 + hz + hx - hy);
        Face(-fwd, c0 - hz - hx - hy, c0 - hz + hx - hy, c0 - hz + hx + hy, c0 - hz - hx + hy);
    }
}
