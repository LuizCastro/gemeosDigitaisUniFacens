using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Substitui as coberturas do estacionamento (blocos maciços do FBX, material "Entrada_mat" no Ground)
/// por coberturas abertas: 4 postes + lona em pirâmide, com altura livre para carros.
/// Menu: Gemeo Digital > Maquete > Gerar coberturas do estacionamento
/// </summary>
public static class CanopyGenerator
{
    const string MeshPath = "Assets/Models/Maquete/Coberturas_Mesh.asset";
    const string ExtrasMeshPath = "Assets/Models/Maquete/Entrada_Extras_Mesh.asset";
    const string MatFolder = "Assets/Models/Maquete/Materials";
    const string SourceMaterial = "Entrada_mat";

    // Escala: 1 m ≈ 0,0129 unidades do modelo
    const float M = 0.0129f;
    public static float EaveHeight = 2.6f * M;  // altura da borda da lona
    public static float ApexHeight = 3.8f * M;  // altura do topo
    public static float PostSize = 0.18f * M;

    public struct Canopy { public Vector3 center; public float baseY; public float size; }

    /// <summary>Encontra as coberturas no Ground (componentes quadrados ~0,072 do material Entrada_mat).</summary>
    public static List<Canopy> FindCanopies(Transform ground, out List<int> otherTriangles, out int subIndex)
    {
        var result = new List<Canopy>();
        otherTriangles = new List<int>();
        var mesh = ground.GetComponent<MeshFilter>().sharedMesh;
        var mats = ground.GetComponent<MeshRenderer>().sharedMaterials;
        subIndex = System.Array.FindIndex(mats, m => m && (m.name == SourceMaterial || m.name == "Invisivel_Coberturas_Antigas"));
        if (subIndex < 0) return result;

        var v = mesh.vertices;
        var idx = mesh.GetIndices(subIndex);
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
        var triVerts = new List<int>();
        for (int i = 0; i < idx.Length; i += 3)
        {
            int a = Id(v[idx[i]]), b = Id(v[idx[i + 1]]), c = Id(v[idx[i + 2]]);
            triVerts.Add(a);
            parent[Find(b)] = Find(a); parent[Find(c)] = Find(a);
        }
        var groups = new Dictionary<int, List<Vector3>>();
        for (int i = 0; i < pos.Count; i++)
        {
            int r = Find(i);
            if (!groups.TryGetValue(r, out var g)) groups[r] = g = new List<Vector3>();
            g.Add(pos[i]);
        }
        var canopyRoots = new HashSet<int>();
        foreach (var kv in groups)
        {
            var g = kv.Value;
            var b = new Bounds(g[0], Vector3.zero);
            foreach (var p in g) b.Encapsulate(p);
            bool square = b.size.x > 0.06f && b.size.x < 0.09f && b.size.z > 0.06f && b.size.z < 0.09f;
            if (!square) continue;
            canopyRoots.Add(kv.Key);
            result.Add(new Canopy { center = new Vector3(b.center.x, b.min.y, b.center.z), baseY = b.min.y, size = Mathf.Min(b.size.x, b.size.z) });
        }
        // triângulos que não são coberturas (ex.: peças da portaria) — serão recriados à parte
        for (int t = 0; t < triVerts.Count; t++)
            if (!canopyRoots.Contains(Find(triVerts[t])))
            { otherTriangles.Add(idx[t * 3]); otherTriangles.Add(idx[t * 3 + 1]); otherTriangles.Add(idx[t * 3 + 2]); }
        return result;
    }

    [MenuItem("Gemeo Digital/Maquete/Gerar coberturas do estacionamento")]
    public static void Generate()
    {
        var modelGo = GameObject.Find("Modelo_Campus");
        if (!modelGo) { Debug.LogError("[CanopyGenerator] Modelo_Campus não encontrado."); return; }
        var model = modelGo.transform;
        var ground = model.Find("Ground");
        var canopies = FindCanopies(ground, out var others, out int sub);
        if (canopies.Count == 0) { Debug.LogWarning("[CanopyGenerator] Nenhuma cobertura encontrada."); return; }

        foreach (var n in new[] { "Coberturas", "Entrada_Extras" })
        {
            var old = model.Find(n);
            if (old) Object.DestroyImmediate(old.gameObject);
        }

        var groundMr = ground.GetComponent<MeshRenderer>();
        var originalMat = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "/" + SourceMaterial + ".mat");

        // 1) Esconde os blocos antigos (só nesta instância do Ground)
        var mats = groundMr.sharedMaterials;
        mats[sub] = InvisibleMat();
        groundMr.sharedMaterials = mats;

        // 2) Recria as peças que não eram coberturas
        if (others.Count > 0)
        {
            var src = ground.GetComponent<MeshFilter>().sharedMesh;
            var map = new Dictionary<int, int>();
            var ev = new List<Vector3>(); var en = new List<Vector3>(); var et = new List<int>();
            var sv = src.vertices; var sn = src.normals;
            foreach (int i in others)
            {
                if (!map.TryGetValue(i, out int ni)) { ni = ev.Count; map[i] = ni; ev.Add(sv[i]); en.Add(sn.Length > i ? sn[i] : Vector3.up); }
                et.Add(ni);
            }
            var em = new Mesh { name = "Entrada_Extras" };
            em.SetVertices(ev); em.SetNormals(en); em.SetTriangles(et, 0); em.RecalculateBounds();
            em = SaveMesh(em, ExtrasMeshPath);
            var eg = new GameObject("Entrada_Extras");
            eg.transform.SetParent(ground, false);
            eg.AddComponent<MeshFilter>().sharedMesh = em;
            eg.AddComponent<MeshRenderer>().sharedMaterial = originalMat;
        }

        // 3) Coberturas novas
        var verts = new List<Vector3>(); var norms = new List<Vector3>();
        var lona = new List<int>(); var poste = new List<int>();
        foreach (var c in canopies)
        {
            float h = c.size * 0.5f;
            float inset = h * 0.82f;
            Vector3 b = new Vector3(c.center.x, c.baseY, c.center.z);
            // postes nos cantos
            foreach (var sx in new[] { -1f, 1f })
            foreach (var sz in new[] { -1f, 1f })
                Box(verts, norms, poste, b + new Vector3(sx * inset, EaveHeight * 0.5f, sz * inset), PostSize, EaveHeight, PostSize);
            // lona em pirâmide (dupla face)
            Vector3 apex = b + Vector3.up * ApexHeight;
            var corners = new[]
            {
                b + new Vector3(-h, EaveHeight, -h), b + new Vector3(h, EaveHeight, -h),
                b + new Vector3(h, EaveHeight, h), b + new Vector3(-h, EaveHeight, h),
            };
            for (int i = 0; i < 4; i++)
            {
                var p0 = corners[i]; var p1 = corners[(i + 1) % 4];
                var n = Vector3.Cross(p1 - p0, apex - p0).normalized;
                if (n.y < 0) n = -n;
                Tri(verts, norms, lona, p0, apex, p1, n);   // face de cima
                Tri(verts, norms, lona, p0, p1, apex, -n);  // face de baixo
            }
        }
        var mesh = new Mesh { name = "Coberturas", indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(verts); mesh.SetNormals(norms);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(lona, 0); mesh.SetTriangles(poste, 1);
        mesh.RecalculateBounds();
        mesh = SaveMesh(mesh, MeshPath);

        var go = new GameObject("Coberturas");
        go.transform.SetParent(model, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = new[] { Mat("Cobertura_Lona", "DADDE0", 0.3f), Mat("Cobertura_Poste", "5A5F66", 0.4f) };

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(modelGo.scene);
        Debug.Log($"[CanopyGenerator] {canopies.Count} coberturas recriadas; {others.Count / 3} triângulos preservados à parte.");
    }

    static Mesh SaveMesh(Mesh mesh, string path)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing) { existing.Clear(); EditorUtility.CopySerialized(mesh, existing); return existing; }
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    static Material InvisibleMat()
    {
        string path = MatFolder + "/Invisivel_Coberturas_Antigas.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        m.SetFloat("_Surface", 1); m.SetFloat("_ZWrite", 0);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000;
        m.SetColor("_BaseColor", new Color(0, 0, 0, 0));
        m.SetShaderPassEnabled("ShadowCaster", false); m.SetShaderPassEnabled("DepthOnly", false);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Material Mat(string name, string hex, float smooth)
    {
        string path = MatFolder + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        ColorUtility.TryParseHtmlString("#" + hex, out var c);
        m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth);
        EditorUtility.SetDirty(m);
        return m;
    }

    static void Tri(List<Vector3> v, List<Vector3> n, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
    {
        int i = v.Count;
        v.Add(a); v.Add(b); v.Add(c);
        n.Add(normal); n.Add(normal); n.Add(normal);
        if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0) { t.Add(i); t.Add(i + 2); t.Add(i + 1); }
        else { t.Add(i); t.Add(i + 1); t.Add(i + 2); }
    }

    static void Box(List<Vector3> v, List<Vector3> n, List<int> t, Vector3 c, float w, float h, float l)
    {
        Vector3 hx = Vector3.right * w * 0.5f, hy = Vector3.up * h * 0.5f, hz = Vector3.forward * l * 0.5f;
        void Face(Vector3 nn, Vector3 a, Vector3 b, Vector3 cc, Vector3 d) { Tri(v, n, t, a, b, cc, nn); Tri(v, n, t, a, cc, d, nn); }
        Face(Vector3.up, c + hy - hx - hz, c + hy - hx + hz, c + hy + hx + hz, c + hy + hx - hz);
        Face(Vector3.right, c + hx - hy - hz, c + hx + hy - hz, c + hx + hy + hz, c + hx - hy + hz);
        Face(Vector3.left, c - hx - hy - hz, c - hx - hy + hz, c - hx + hy + hz, c - hx + hy - hz);
        Face(Vector3.forward, c + hz - hx - hy, c + hz + hx - hy, c + hz + hx + hy, c + hz - hx + hy);
        Face(Vector3.back, c - hz - hx - hy, c - hz - hx + hy, c - hz + hx + hy, c - hz + hx - hy);
    }
}
