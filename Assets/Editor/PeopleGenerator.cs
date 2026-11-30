using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Coloca pessoas low-poly na maquete: pedestres nas calçadas/caminhos e uma partida no campo de futebol.
/// Menu: Gemeo Digital > Maquete > Gerar pessoas
/// </summary>
public static class PeopleGenerator
{
    const string MeshPath = "Assets/Models/Maquete/Pessoas_Mesh.asset";
    const string MatFolder = "Assets/Models/Maquete/Materials";

    // Escala da maquete: 1 metro real ≈ 0,0129 unidades do modelo (mesma escala dos carros)
    const float M = 0.0129f;

    static readonly string[] PantsHex = { "3B5A85", "1F2124", "B9A07A", "5F6368" }; // jeans, preto, cáqui, cinza
    static readonly string[] HairHex = { "1A1410", "3B2A1E", "6B4A2B", "C9A465" };  // preto, castanho escuro, castanho, loiro

    internal static readonly HashSet<string> Walkable = new HashSet<string> { "Calssada_Interno", "Calssada_Externa", "Chao_Saida2" };

    public static int Seed = 11;
    public static int Pedestrians = 140;
    public static int RealPeopleCount = 1000; // pedestres que usam as pessoas escaneadas (Renderpeople); 1000 = todos
    public static bool IncludeStaticFootball = false; // jogadores parados (substituídos pela partida animada do FootballGenerator)

    static readonly string[] ShirtHex = { "D94B3D", "2E6FB7", "F2F2F2", "2B2B2B", "E8B33A", "3C8D5A", "8E44AD", "E67E22", "95A5A6" };
    static readonly string[] SkinHex = { "F1C27D", "C68642", "8D5524", "E0AC69" };
    const int TeamA = 0, TeamB = 1, Keeper = 4; // índices em ShirtHex (vermelho, azul, amarelo)

    struct Person { public Vector3 pos; public float yaw; public int shirt; public int skin; public float scale; public bool arms; }

    [MenuItem("Gemeo Digital/Maquete/Gerar pessoas")]
    public static void Generate()
    {
        var modelGo = GameObject.Find("Modelo_Campus");
        if (!modelGo) { Debug.LogError("[PeopleGenerator] Modelo_Campus não encontrado."); return; }
        var model = modelGo.transform;
        var old = model.Find("Pessoas");
        if (old) Object.DestroyImmediate(old.gameObject);

        var rng = new System.Random(Seed);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var people = new List<Person>();

        // ---------- Pedestres ----------
        var temp = new List<MeshCollider>();
        var triMap = new Dictionary<MeshCollider, int[]>();
        foreach (var r in model.GetComponentsInChildren<MeshRenderer>())
        {
            if (r.name == "Arvores" || r.name == "Carros") continue;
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
            var gb = model.Find("Ground").GetComponent<MeshFilter>().sharedMesh.bounds;
            int attempts = 0;
            while (people.Count < Pedestrians && attempts++ < Pedestrians * 200)
            {
                float x = R(gb.min.x, gb.max.x), z = R(gb.min.z, gb.max.z);
                if (!Hit(model, x, z, gb.max.y + 1f, temp, triMap, out var p, out string mat)) continue;
                if (!Walkable.Contains(mat)) continue;
                // às vezes em pares/grupos
                int group = rng.NextDouble() < 0.3 ? rng.Next(2, 4) : 1;
                float yaw = R(0, 360);
                for (int g = 0; g < group; g++)
                {
                    var off = new Vector3(R(-1.2f, 1.2f) * M, 0, R(-1.2f, 1.2f) * M);
                    people.Add(new Person { pos = p + (g == 0 ? Vector3.zero : off), yaw = yaw + R(-40, 40), shirt = rng.Next(ShirtHex.Length), skin = rng.Next(SkinHex.Length), scale = R(0.92f, 1.08f) });
                }
            }
        }
        finally { foreach (var c in temp) if (c) Object.DestroyImmediate(c); }

        // Parte dos pedestres vira pessoa escaneada (Renderpeople), se as malhas já foram preparadas
        var realPeople = new List<Person>();
        var rpMeshes = new List<Mesh>(); var rpMats = new List<Material>();
        foreach (var n in RenderpeopleBaker.Models)
        {
            var me = AssetDatabase.LoadAssetAtPath<Mesh>(RenderpeopleBaker.OutDir + "/" + n + "_pose.asset");
            var ma = AssetDatabase.LoadAssetAtPath<Material>(RenderpeopleBaker.OutDir + "/" + n + "_mat.mat");
            if (me && ma) { rpMeshes.Add(me); rpMats.Add(ma); }
        }
        if (rpMeshes.Count > 0)
        {
            int take = Mathf.Min(RealPeopleCount, people.Count);
            for (int i = 0; i < take; i++)
            {
                int idx = rng.Next(people.Count);
                realPeople.Add(people[idx]);
                people.RemoveAt(idx);
            }
        }

        // ---------- Futebol ----------
        Vector3 ball = Vector3.zero;
        var campo = model.Find("Campo_de_Futebol");
        if (campo && IncludeStaticFootball)
        {
            // Espaço local do campo. O gramado fica em y = 0 (o topo da caixa inclui as traves).
            // A linha de fundo fica em |x| = 0,170 (boca do gol); laterais em |z| = 0,118.
            float hx = 0.165f, hz = 0.112f, top = 0f;
            Vector3 L(float fx, float fz) => model.InverseTransformPoint(campo.TransformPoint(new Vector3(fx * hx, top, fz * hz)));
            Vector3 dirToward(Vector3 a, Vector3 b) { var d = b - a; d.y = 0; return d; }

            var ballLocal = L(R(-0.3f, 0.3f), R(-0.4f, 0.4f));
            ball = ballLocal;
            // 6 jogadores de linha por time + goleiro
            for (int team = 0; team < 2; team++)
            {
                float side = team == 0 ? -1f : 1f;
                var keeper = L(side * 0.93f, R(-0.15f, 0.15f));
                people.Add(new Person { pos = keeper, yaw = Yaw(dirToward(keeper, ballLocal)), shirt = Keeper, skin = rng.Next(SkinHex.Length), scale = 1.05f, arms = true });
                for (int i = 0; i < 6; i++)
                {
                    var p = L(side * R(0.1f, 0.75f) * (i < 3 ? 1f : 0.5f) + R(-0.15f, 0.15f), R(-0.9f, 0.9f));
                    people.Add(new Person { pos = p, yaw = Yaw(dirToward(p, ballLocal)) + R(-25, 25), shirt = team == 0 ? TeamA : TeamB, skin = rng.Next(SkinHex.Length), scale = R(0.95f, 1.05f) });
                }
            }
        }

        Build(model, people, ball, campo != null && IncludeStaticFootball);

        // Pessoas escaneadas: um objeto por pessoa (Mesh LOD escolhe o detalhe pela distância)
        var parent = model.Find("Pessoas");
        for (int i = 0; i < realPeople.Count; i++)
        {
            var p = realPeople[i];
            int k = i % rpMeshes.Count;
            var g = new GameObject("Pessoa_Real_" + i);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = p.pos;
            g.transform.localRotation = Quaternion.Euler(0, p.yaw, 0);
            g.transform.localScale = Vector3.one * M * p.scale;
            g.AddComponent<MeshFilter>().sharedMesh = rpMeshes[k];
            var mr = g.AddComponent<MeshRenderer>();
            mr.sharedMaterial = rpMats[k];
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }
        EditorSceneManager.MarkSceneDirty(modelGo.scene);
        Debug.Log($"[PeopleGenerator] {people.Count} pessoas geradas.");
    }

    static float Yaw(Vector3 d) => d.sqrMagnitude < 1e-10f ? 0f : Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;

    internal static bool Hit(Transform model, float x, float z, float top, List<MeshCollider> cols, Dictionary<MeshCollider, int[]> map, out Vector3 local, out string matName)
    {
        local = default; matName = null;
        var origin = model.TransformPoint(new Vector3(x, top, z));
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
        if (sub >= mats.Length || !mats[sub]) return false;
        if (Vector3.Dot(bh.normal, model.up) < 0.85f) return false;
        matName = mats[sub].name;
        local = model.InverseTransformPoint(bh.point);
        return true;
    }

    static void Build(Transform model, List<Person> people, Vector3 ball, bool hasBall)
    {
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var shirtTris = new List<int>[ShirtHex.Length];
        for (int i = 0; i < shirtTris.Length; i++) shirtTris[i] = new List<int>();
        var skinTris = new List<int>[SkinHex.Length];
        for (int i = 0; i < skinTris.Length; i++) skinTris[i] = new List<int>();
        var pantsTris = new List<int>();
        var ballTris = new List<int>();

        var pantsBy = new List<int>[PantsHex.Length];
        for (int i = 0; i < pantsBy.Length; i++) pantsBy[i] = new List<int>();
        var hairBy = new List<int>[HairHex.Length];
        for (int i = 0; i < hairBy.Length; i++) hairBy[i] = new List<int>();
        var shoeTris = new List<int>();
        var ico = Icosphere();
        var rng = new System.Random(Seed + 99);

        foreach (var p in people)
        {
            float s = M * p.scale;
            var rot = Quaternion.Euler(0, p.yaw, 0);
            var fwd = rot * Vector3.forward; var right = rot * Vector3.right;
            var b = p.pos;
            var shirt = shirtTris[p.shirt];
            var skin = skinTris[p.skin];
            var pants = p.arms || p.shirt == TeamA || p.shirt == TeamB ? pantsBy[1] : pantsBy[rng.Next(PantsHex.Length)];
            var hair = hairBy[rng.Next(HairHex.Length)];
            bool walking = rng.NextDouble() < 0.7;
            float stride = walking ? 0.22f : 0f;       // passada (m)
            float sideL = 0.1f;                         // afastamento das pernas

            Vector3 P(float x, float y, float z) => b + (right * x + Vector3.up * y + fwd * z) * s;
            // Partes arredondadas (elipsoides) em vez de caixas: silhueta mais humana
            void B(List<int> list, Vector3 c, float w, float h, float d) =>
                Ellipsoid(verts, normals, list, ico, c, new Vector3(w, h, d) * (0.56f * s), right, fwd);

            bool player = p.arms || p.shirt == TeamA || p.shirt == TeamB;
            var lowerLeg = player ? skin : pants;   // jogador de calção: canela à mostra
            var foreArm = player ? skin : shirt;    // jogador de manga curta

            // pés e pernas (coxa + canela; uma à frente, outra atrás quando andando)
            foreach (var side in new[] { -1f, 1f })
            {
                float z = side * stride * 0.5f;
                B(shoeTris, P(side * sideL, 0.05f, z + 0.05f), 0.11f, 0.09f, 0.26f);
                B(lowerLeg, P(side * sideL, 0.3f, z * 0.8f), 0.12f, 0.5f, 0.13f);
                B(pants, P(side * sideL, 0.7f, z * 0.4f), 0.16f, 0.48f, 0.17f);
            }
            // quadril, tronco e ombros
            B(pants, P(0, 0.93f, 0), 0.36f, 0.24f, 0.22f);
            B(shirt, P(0, 1.24f, 0), 0.38f, 0.5f, 0.22f);
            B(shirt, P(0, 1.44f, 0), 0.46f, 0.18f, 0.24f);
            // braços (balançam ao contrário das pernas) e mãos
            float armOut = p.arms ? 0.3f : 0.25f;
            foreach (var side in new[] { -1f, 1f })
            {
                float swing = -side * stride * 0.35f;
                B(shirt, P(side * armOut, 1.33f, swing * 0.3f), 0.1f, 0.32f, 0.1f);
                B(foreArm, P(side * (armOut + 0.01f), 1.05f, swing * 0.7f), 0.085f, 0.3f, 0.085f);
                B(skin, P(side * (armOut + 0.015f), 0.86f, swing), 0.07f, 0.1f, 0.06f);
            }
            // pescoço, cabeça e cabelo
            B(skin, P(0, 1.57f, 0), 0.1f, 0.1f, 0.1f);
            Ellipsoid(verts, normals, skin, ico, P(0, 1.72f, 0.005f), new Vector3(0.105f, 0.125f, 0.115f) * s, right, fwd);
            Ellipsoid(verts, normals, hair, ico, P(0, 1.75f, -0.025f), new Vector3(0.11f, 0.11f, 0.115f) * s, right, fwd);
        }
        if (hasBall)
            Ellipsoid(verts, normals, ballTris, ico, ball + Vector3.up * (0.11f * M), Vector3.one * (0.11f * M), Vector3.right, Vector3.forward);

        var mesh = new Mesh { name = "Pessoas", indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        int subs = ShirtHex.Length + SkinHex.Length + PantsHex.Length + HairHex.Length + 2;
        mesh.subMeshCount = subs;
        int k = 0;
        foreach (var t in shirtTris) mesh.SetTriangles(t, k++);
        foreach (var t in skinTris) mesh.SetTriangles(t, k++);
        foreach (var t in pantsBy) mesh.SetTriangles(t, k++);
        foreach (var t in hairBy) mesh.SetTriangles(t, k++);
        mesh.SetTriangles(shoeTris, k++);
        mesh.SetTriangles(ballTris, k++);
        mesh.RecalculateBounds();

        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (existing) { existing.Clear(); EditorUtility.CopySerialized(mesh, existing); mesh = existing; }
        else AssetDatabase.CreateAsset(mesh, MeshPath);

        var go = new GameObject("Pessoas");
        go.transform.SetParent(model, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        var mats = new List<Material>();
        for (int i = 0; i < ShirtHex.Length; i++) mats.Add(Mat("Pessoa_Camisa_" + i, ShirtHex[i]));
        for (int i = 0; i < SkinHex.Length; i++) mats.Add(Mat("Pessoa_Pele_" + i, SkinHex[i]));
        for (int i = 0; i < PantsHex.Length; i++) mats.Add(Mat("Pessoa_Calca_" + i, PantsHex[i]));
        for (int i = 0; i < HairHex.Length; i++) mats.Add(Mat("Pessoa_Cabelo_" + i, HairHex[i]));
        mats.Add(Mat("Pessoa_Sapato", "2A2623"));
        mats.Add(Mat("Bola", "FAFAFA"));
        mr.sharedMaterials = mats.ToArray();
        AssetDatabase.SaveAssets();
    }

    // Elipsoide (icosfera) orientado pela pessoa, normais suaves
    static void Ellipsoid(List<Vector3> verts, List<Vector3> normals, List<int> tris, (Vector3[] v, int[] t) ico,
        Vector3 center, Vector3 radii, Vector3 right, Vector3 fwd)
    {
        int b = verts.Count;
        foreach (var p in ico.v)
        {
            var local = new Vector3(p.x * radii.x, p.y * radii.y, p.z * radii.z);
            verts.Add(center + right * local.x + Vector3.up * local.y + fwd * local.z);
            var n = new Vector3(p.x / radii.x, p.y / radii.y, p.z / radii.z).normalized;
            normals.Add((right * n.x + Vector3.up * n.y + fwd * n.z).normalized);
        }
        foreach (var i in ico.t) tris.Add(b + i);
    }

    // Icosfera com 1 subdivisão (80 triângulos), raio 1
    static (Vector3[] v, int[] t) Icosphere()
    {
        float g = (1f + Mathf.Sqrt(5f)) / 2f;
        var v = new List<Vector3>
        {
            new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0),
            new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g),
            new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1),
        };
        for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
        int[] f =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        };
        var cache = new Dictionary<long, int>();
        int Mid(int a, int c)
        {
            long key = a < c ? ((long)a << 32) + c : ((long)c << 32) + a;
            if (cache.TryGetValue(key, out int idx)) return idx;
            v.Add(((v[a] + v[c]) * 0.5f).normalized);
            cache[key] = v.Count - 1;
            return v.Count - 1;
        }
        var t = new List<int>();
        for (int i = 0; i < f.Length; i += 3)
        {
            int a = f[i], b = f[i + 1], c = f[i + 2];
            int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
            t.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
        }
        return (v.ToArray(), t.ToArray());
    }

    static Material Mat(string name, string hex)
    {
        string path = MatFolder + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        ColorUtility.TryParseHtmlString("#" + hex, out var c);
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", 0.15f);
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    static void Box(List<Vector3> verts, List<Vector3> normals, List<int> tris, Vector3 center, Vector3 right, Vector3 fwd, float w, float h, float l)
    {
        Vector3 up = Vector3.up;
        Vector3 hx = right * (w * 0.5f), hy = up * (h * 0.5f), hz = fwd * (l * 0.5f);
        void Face(Vector3 n, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            for (int k = 0; k < 4; k++) normals.Add(n);
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) < 0) { tris.Add(i); tris.Add(i + 2); tris.Add(i + 1); tris.Add(i); tris.Add(i + 3); tris.Add(i + 2); }
            else { tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); tris.Add(i); tris.Add(i + 2); tris.Add(i + 3); }
        }
        var c0 = center;
        Face(up, c0 + hy - hx - hz, c0 + hy + hx - hz, c0 + hy + hx + hz, c0 + hy - hx + hz);
        Face(-up, c0 - hy - hx - hz, c0 - hy - hx + hz, c0 - hy + hx + hz, c0 - hy + hx - hz);
        Face(right, c0 + hx - hy - hz, c0 + hx - hy + hz, c0 + hx + hy + hz, c0 + hx + hy - hz);
        Face(-right, c0 - hx - hy - hz, c0 - hx + hy - hz, c0 - hx + hy + hz, c0 - hx - hy + hz);
        Face(fwd, c0 + hz - hx - hy, c0 + hz - hx + hy, c0 + hz + hx + hy, c0 + hz + hx - hy);
        Face(-fwd, c0 - hz - hx - hy, c0 - hz + hx - hy, c0 - hz + hx + hy, c0 - hz - hx + hy);
    }
}
