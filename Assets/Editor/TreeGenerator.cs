using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Gera árvores low-poly sobre as áreas de grama da maquete (o FBX original não tem as copas grandes do campus).
/// Menu: Gemeo Digital > Maquete > Gerar árvores
/// Resultado: objeto "Arvores" (filho de Modelo_Campus) com uma única malha salva em Assets/Models/Maquete/Arvores_Mesh.asset.
/// </summary>
public static class TreeGenerator
{
    // Materiais do FBX considerados "grama" (onde árvores podem nascer)
    static readonly HashSet<string> GrassMaterials = new HashSet<string> { "GramadoCentral", "Grama_Bordas" };

    const string MeshPath = "Assets/Models/Maquete/Arvores_Mesh.asset";
    const string MatFolder = "Assets/Models/Maquete/Materials";

    // Parâmetros em unidades do modelo (o campus tem ~5,3 x 4,5 unidades)
    public static int Seed = 2026;
    public static float Spacing = 0.07f;
    public static float Jitter = 0.025f;
    public static float Clearance = 0.025f;
    public static float NoiseScale = 2.2f;
    public static float NoiseThreshold = 0.42f;
    public static Vector2 CrownRadius = new Vector2(0.024f, 0.042f);
    public static Vector2 TrunkHeight = new Vector2(0.03f, 0.06f);
    public static float TallTreeShare = 0.25f; // fração de árvores altas e estreitas (0 a 1)

    [MenuItem("Gemeo Digital/Maquete/Gerar árvores")]
    public static void Generate()
    {
        var modelGo = GameObject.Find("Modelo_Campus");
        if (!modelGo) { Debug.LogError("[TreeGenerator] Modelo_Campus não encontrado na cena."); return; }
        var model = modelGo.transform;

        var old = model.Find("Arvores");
        if (old) Object.DestroyImmediate(old.gameObject);

        // Colliders temporários para descobrir o que existe em cada ponto do terreno
        var tempColliders = new List<MeshCollider>();
        var submeshOfTri = new Dictionary<MeshCollider, int[]>();
        foreach (var r in model.GetComponentsInChildren<MeshRenderer>())
        {
            var mf = r.GetComponent<MeshFilter>();
            if (!mf || !mf.sharedMesh) continue;
            var mc = r.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
            tempColliders.Add(mc);
            var mesh = mf.sharedMesh;
            var map = new int[mesh.triangles.Length / 3];
            int t = 0;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                int count = (int)mesh.GetIndexCount(s) / 3;
                for (int i = 0; i < count && t < map.Length; i++) map[t++] = s;
            }
            submeshOfTri[mc] = map;
        }
        Physics.SyncTransforms();

        try
        {
            var groundMf = model.Find("Ground").GetComponent<MeshFilter>();
            var gb = groundMf.sharedMesh.bounds; // Ground está na origem de Modelo_Campus
            var rng = new System.Random(Seed);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            var trees = new List<(Vector3 pos, float crown, float trunk, int shade)>();
            float top = gb.max.y + 1f;

            for (float x = gb.min.x; x <= gb.max.x; x += Spacing)
            for (float z = gb.min.z; z <= gb.max.z; z += Spacing)
            {
                float px = x + R(-Jitter, Jitter), pz = z + R(-Jitter, Jitter);
                float noise = Mathf.PerlinNoise(px * NoiseScale + 13.7f, pz * NoiseScale + 7.1f);
                if (noise < NoiseThreshold) continue;

                if (!IsGrass(model, px, pz, top, tempColliders, submeshOfTri, out Vector3 groundLocal)) continue;
                bool clear = true;
                for (int k = 0; k < 4 && clear; k++)
                {
                    float a = k * Mathf.PI * 0.5f;
                    clear = IsGrass(model, px + Mathf.Cos(a) * Clearance, pz + Mathf.Sin(a) * Clearance, top, tempColliders, submeshOfTri, out _);
                }
                if (!clear) continue;

                trees.Add((groundLocal, R(CrownRadius.x, CrownRadius.y), R(TrunkHeight.x, TrunkHeight.y), rng.Next(3)));
            }

            BuildTreesObject(model, trees, rng);
            Debug.Log($"[TreeGenerator] {trees.Count} árvores geradas.");
        }
        finally
        {
            foreach (var c in tempColliders) if (c) Object.DestroyImmediate(c);
        }

        EditorSceneManager.MarkSceneDirty(modelGo.scene);
    }

    static bool IsGrass(Transform model, float x, float z, float top, List<MeshCollider> cols,
        Dictionary<MeshCollider, int[]> map, out Vector3 groundLocal)
    {
        groundLocal = default;
        Vector3 origin = model.TransformPoint(new Vector3(x, top, z));
        Vector3 dir = -model.up;
        var hits = Physics.RaycastAll(origin, dir, 1000f);
        float best = float.MaxValue; RaycastHit bestHit = default; MeshCollider bestCol = null;
        foreach (var h in hits)
        {
            var mc = h.collider as MeshCollider;
            if (!mc || !map.ContainsKey(mc)) continue; // ignora colliders da maquete/pin
            if (h.distance < best) { best = h.distance; bestHit = h; bestCol = mc; }
        }
        if (!bestCol) return false;
        var tris = map[bestCol];
        if (bestHit.triangleIndex < 0 || bestHit.triangleIndex >= tris.Length) return false;
        var mats = bestCol.GetComponent<MeshRenderer>().sharedMaterials;
        int sub = tris[bestHit.triangleIndex];
        if (sub >= mats.Length || !mats[sub]) return false;
        string name = mats[sub].name;
        if (!GrassMaterials.Contains(name)) return false;
        if (Vector3.Dot(bestHit.normal, model.up) < 0.8f) return false; // só chão plano
        groundLocal = model.InverseTransformPoint(bestHit.point);
        return true;
    }

    static void BuildTreesObject(Transform model, List<(Vector3 pos, float crown, float trunk, int shade)> trees, System.Random rng)
    {
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var trunkTris = new List<int>();
        var crownTris = new[] { new List<int>(), new List<int>(), new List<int>() };

        var ico = Icosphere();
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        // Adiciona um volume de copa (icosfera irregular, normais suaves = aspecto mais natural)
        void Blob(Vector3 center, Vector3 radii, List<int> list)
        {
            int baseIdx = verts.Count;
            for (int i = 0; i < ico.verts.Length; i++)
            {
                float k = 1f + ((float)rng.NextDouble() - 0.5f) * 0.28f;
                var v = ico.verts[i];
                verts.Add(center + Vector3.Scale(v * k, radii));
                normals.Add(Vector3.Scale(v, new Vector3(1f / radii.x, 1f / radii.y, 1f / radii.z)).normalized);
            }
            for (int i = 0; i < ico.tris.Length; i++) list.Add(baseIdx + ico.tris[i]);
        }

        foreach (var t in trees)
        {
            var list = crownTris[t.shade];
            double kind = rng.NextDouble();
            if (kind < TallTreeShare)
            {
                // Árvore alta e estreita (pinheiro/cipreste, como no parque central)
                float h = t.crown * R(3.2f, 4.4f), w = t.crown * R(0.42f, 0.55f);
                AddPrism(verts, normals, trunkTris, t.pos, t.crown * 0.1f, t.trunk * 0.8f, 6);
                Blob(t.pos + Vector3.up * (t.trunk * 0.6f + h * 0.5f), new Vector3(w, h * 0.5f, w), list);
            }
            else
            {
                // Árvore de copa larga: 1 a 3 volumes irregulares
                AddPrism(verts, normals, trunkTris, t.pos, t.crown * 0.16f, t.trunk + t.crown * 0.4f, 6);
                Vector3 c = t.pos + Vector3.up * (t.trunk + t.crown * 0.75f);
                Blob(c, new Vector3(t.crown, t.crown * 0.8f, t.crown), list);
                int extra = rng.Next(0, 3);
                for (int e = 0; e < extra; e++)
                {
                    float a = R(0, Mathf.PI * 2f);
                    var off = new Vector3(Mathf.Cos(a), R(-0.1f, 0.35f), Mathf.Sin(a)) * t.crown * R(0.45f, 0.7f);
                    float r = t.crown * R(0.55f, 0.75f);
                    Blob(c + off, new Vector3(r, r * 0.85f, r), list);
                }
            }
        }

        var mesh = new Mesh { name = "Arvores", indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.subMeshCount = 4;
        mesh.SetTriangles(trunkTris, 0);
        for (int i = 0; i < 3; i++) mesh.SetTriangles(crownTris[i], i + 1);
        mesh.RecalculateBounds();

        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (existing) { existing.Clear(); EditorUtility.CopySerialized(mesh, existing); mesh = existing; }
        else AssetDatabase.CreateAsset(mesh, MeshPath);

        var go = new GameObject("Arvores");
        go.transform.SetParent(model, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = new[]
        {
            Mat("Arvore_Tronco", "6B4E37"),
            Mat("Arvore_Copa_1", "3E6B2C"),
            Mat("Arvore_Copa_2", "4C7A33"),
            Mat("Arvore_Copa_3", "35602A"),
        };
        mr.shadowCastingMode = ShadowCastingMode.On;
        AssetDatabase.SaveAssets();
    }

    static Material Mat(string name, string hex)
    {
        string path = MatFolder + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m; // material já existe: preserva ajustes (ex.: textura de folhagem)
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        ColorUtility.TryParseHtmlString("#" + hex, out var c);
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", 0.1f);
        m.enableInstancing = true;
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static void AddPrism(List<Vector3> verts, List<Vector3> normals, List<int> tris, Vector3 basePos, float radius, float height, int sides)
    {
        for (int i = 0; i < sides; i++)
        {
            float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
            Vector3 p0 = basePos + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * radius;
            Vector3 p1 = basePos + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * radius;
            Vector3 p2 = p1 + Vector3.up * height, p3 = p0 + Vector3.up * height;
            Vector3 n = new Vector3(Mathf.Cos((a0 + a1) * 0.5f), 0, Mathf.Sin((a0 + a1) * 0.5f));
            int b = verts.Count;
            verts.Add(p0); verts.Add(p1); verts.Add(p2); verts.Add(p3);
            for (int k = 0; k < 4; k++) normals.Add(n);
            tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
            tris.Add(b); tris.Add(b + 3); tris.Add(b + 2);
        }
    }

    // Icosfera com 1 subdivisão (80 triângulos), raio 1
    static (Vector3[] verts, int[] tris) Icosphere()
    {
        float t = (1f + Mathf.Sqrt(5f)) / 2f;
        var v = new List<Vector3>
        {
            new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
            new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
            new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
        };
        for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
        int[] f =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
            1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
            4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        };
        var cache = new Dictionary<long, int>();
        int Mid(int a, int b)
        {
            long key = a < b ? ((long)a << 32) + b : ((long)b << 32) + a;
            if (cache.TryGetValue(key, out int idx)) return idx;
            v.Add(((v[a] + v[b]) * 0.5f).normalized);
            cache[key] = v.Count - 1;
            return v.Count - 1;
        }
        var outTris = new List<int>();
        for (int i = 0; i < f.Length; i += 3)
        {
            int a = f[i], b = f[i + 1], c = f[i + 2];
            int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
            outTris.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
        }
        return (v.ToArray(), outTris.ToArray());
    }
}
