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

    // Escala da maquete: 1 metro real ≈ 0,019 unidades do modelo (estimado pelo tamanho das vagas)
    const float M = 0.019f;

    static readonly HashSet<string> Walkable = new HashSet<string> { "Calssada_Interno", "Calssada_Externa", "Chao_Saida2" };

    public static int Seed = 11;
    public static int Pedestrians = 140;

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

        // ---------- Futebol ----------
        Vector3 ball = Vector3.zero;
        var campo = model.Find("Campo_de_Futebol");
        if (campo)
        {
            var fb = campo.GetComponent<MeshFilter>().sharedMesh.bounds; // espaço local do campo
            float hx = fb.extents.x * 0.85f, hz = fb.extents.z * 0.8f, top = fb.max.y;
            Vector3 L(float fx, float fz) => model.InverseTransformPoint(campo.TransformPoint(new Vector3(fx * hx, top, fz * hz)));
            Vector3 dirToward(Vector3 a, Vector3 b) { var d = b - a; d.y = 0; return d; }

            var ballLocal = L(R(-0.3f, 0.3f), R(-0.4f, 0.4f));
            ball = ballLocal;
            // 6 jogadores de linha por time + goleiro
            for (int team = 0; team < 2; team++)
            {
                float side = team == 0 ? -1f : 1f;
                var keeper = L(side * 0.97f, R(-0.15f, 0.15f));
                people.Add(new Person { pos = keeper, yaw = Yaw(dirToward(keeper, ballLocal)), shirt = Keeper, skin = rng.Next(SkinHex.Length), scale = 1.05f, arms = true });
                for (int i = 0; i < 6; i++)
                {
                    var p = L(side * R(0.1f, 0.75f) * (i < 3 ? 1f : 0.5f) + R(-0.15f, 0.15f), R(-0.9f, 0.9f));
                    people.Add(new Person { pos = p, yaw = Yaw(dirToward(p, ballLocal)) + R(-25, 25), shirt = team == 0 ? TeamA : TeamB, skin = rng.Next(SkinHex.Length), scale = R(0.95f, 1.05f) });
                }
            }
        }

        Build(model, people, ball, campo != null);
        EditorSceneManager.MarkSceneDirty(modelGo.scene);
        Debug.Log($"[PeopleGenerator] {people.Count} pessoas geradas.");
    }

    static float Yaw(Vector3 d) => d.sqrMagnitude < 1e-10f ? 0f : Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;

    static bool Hit(Transform model, float x, float z, float top, List<MeshCollider> cols, Dictionary<MeshCollider, int[]> map, out Vector3 local, out string matName)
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

        foreach (var p in people)
        {
            float s = M * p.scale;
            var rot = Quaternion.Euler(0, p.yaw, 0);
            var fwd = rot * Vector3.forward; var right = rot * Vector3.right;
            var b = p.pos;
            // pernas (calça), tronco (camisa), braços (camisa), cabeça (pele)
            Box(verts, normals, pantsTris, b + Vector3.up * (0.43f * s), right, fwd, 0.32f * s, 0.86f * s, 0.2f * s);
            Box(verts, normals, shirtTris[p.shirt], b + Vector3.up * (1.17f * s), right, fwd, 0.42f * s, 0.62f * s, 0.24f * s);
            float armOut = p.arms ? 0.35f : 0.27f;
            Box(verts, normals, shirtTris[p.shirt], b + Vector3.up * (1.15f * s) + right * (armOut * s), right, fwd, 0.11f * s, 0.6f * s, 0.12f * s);
            Box(verts, normals, shirtTris[p.shirt], b + Vector3.up * (1.15f * s) - right * (armOut * s), right, fwd, 0.11f * s, 0.6f * s, 0.12f * s);
            Box(verts, normals, skinTris[p.skin], b + Vector3.up * (1.62f * s), right, fwd, 0.22f * s, 0.26f * s, 0.24f * s);
        }
        if (hasBall)
            Box(verts, normals, ballTris, ball + Vector3.up * (0.11f * M), Vector3.right, Vector3.forward, 0.3f * M, 0.3f * M, 0.3f * M);

        var mesh = new Mesh { name = "Pessoas", indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        int subs = ShirtHex.Length + SkinHex.Length + 2;
        mesh.subMeshCount = subs;
        int k = 0;
        foreach (var t in shirtTris) mesh.SetTriangles(t, k++);
        foreach (var t in skinTris) mesh.SetTriangles(t, k++);
        mesh.SetTriangles(pantsTris, k++);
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
        mats.Add(Mat("Pessoa_Calca", "2F3A4F"));
        mats.Add(Mat("Bola", "FAFAFA"));
        mr.sharedMaterials = mats.ToArray();
        AssetDatabase.SaveAssets();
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
