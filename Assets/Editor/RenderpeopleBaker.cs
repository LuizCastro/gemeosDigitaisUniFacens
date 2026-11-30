using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Prepara as pessoas escaneadas da Renderpeople (gratuitas) para a maquete:
/// abaixa os braços (pose T -> em pé), "congela" a pose numa malha estática,
/// gera LODs (Mesh LOD do Unity 6) e cria o material URP.
/// Menu: Gemeo Digital > Maquete > Preparar pessoas Renderpeople
/// Saída: Assets/ThirdParty/Renderpeople/Baked/
/// </summary>
public static class RenderpeopleBaker
{
    public const string Root = "Assets/ThirdParty/Renderpeople";
    public const string OutDir = Root + "/Baked";
    public static readonly string[] Models = { "rp_carla_rigged_001", "rp_claudia_rigged_002", "rp_eric_rigged_001" };

    [MenuItem("Gemeo Digital/Maquete/Preparar pessoas Renderpeople")]
    public static void BakeAll()
    {
        if (!AssetDatabase.IsValidFolder(OutDir)) AssetDatabase.CreateFolder(Root, "Baked");
        foreach (var n in Models) Bake(n);
        AssetDatabase.SaveAssets();
    }

    static void Bake(string n)
    {
        string dir = Root + "/" + n + "/";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(dir + n + "_u3d.fbx");
        if (!prefab) { Debug.LogError("[RenderpeopleBaker] FBX não encontrado: " + n); return; }

        var inst = (GameObject)Object.Instantiate(prefab);
        inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        inst.transform.localScale = Vector3.one;
        try
        {
            var smr = inst.GetComponentInChildren<SkinnedMeshRenderer>();
            var bones = new Dictionary<string, Transform>();
            foreach (var t in inst.GetComponentsInChildren<Transform>()) bones[t.name] = t;

            // Braços para baixo, levemente afastados do corpo e um pouco à frente
            LowerArm(bones, "upperarm_l", "lowerarm_l", -1f);
            LowerArm(bones, "upperarm_r", "lowerarm_r", +1f);
            // Antebraço levemente dobrado
            Bend(bones, "lowerarm_l", "hand_l", -1f);
            Bend(bones, "lowerarm_r", "hand_r", +1f);

            var baked = new Mesh { name = n + "_pose" };
            smr.BakeMesh(baked, true);

            // Leva os vértices para o espaço do objeto raiz e apoia os pés em y = 0
            var m = inst.transform.worldToLocalMatrix * smr.transform.localToWorldMatrix;
            var v = baked.vertices; var nr = baked.normals; var tg = baked.tangents;
            float minY = float.MaxValue;
            for (int i = 0; i < v.Length; i++) { v[i] = m.MultiplyPoint3x4(v[i]); minY = Mathf.Min(minY, v[i].y); }
            for (int i = 0; i < v.Length; i++) v[i].y -= minY;
            for (int i = 0; i < nr.Length; i++) nr[i] = m.MultiplyVector(nr[i]).normalized;
            for (int i = 0; i < tg.Length; i++) { var d = m.MultiplyVector(new Vector3(tg[i].x, tg[i].y, tg[i].z)).normalized; tg[i] = new Vector4(d.x, d.y, d.z, tg[i].w); }
            baked.vertices = v; baked.normals = nr; if (tg.Length == v.Length) baked.tangents = tg;
            baked.boneWeights = null; baked.bindposes = new Matrix4x4[0];
            baked.RecalculateBounds();

            // LODs automáticos (Unity 6): de longe usa versões bem mais simples
            MeshLodUtility.GenerateMeshLods(baked, 6);

            string meshPath = OutDir + "/" + n + "_pose.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing) { existing.Clear(); EditorUtility.CopySerialized(baked, existing); }
            else AssetDatabase.CreateAsset(baked, meshPath);

            string matPath = OutDir + "/" + n + "_mat.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, matPath); }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(dir + n + "_dif.jpg"));
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(dir + n + "_norm.jpg"));
            mat.EnableKeyword("_NORMALMAP");
            mat.SetFloat("_Smoothness", 0.2f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);

            Debug.Log($"[RenderpeopleBaker] {n}: {baked.vertexCount} vértices, {baked.lodCount} LODs.");
        }
        finally { Object.DestroyImmediate(inst); }
    }

    static void LowerArm(Dictionary<string, Transform> b, string upper, string lower, float side)
    {
        if (!b.TryGetValue(upper, out var u) || !b.TryGetValue(lower, out var l)) return;
        var cur = (l.position - u.position).normalized;
        var target = new Vector3(side * 0.18f, -1f, 0.06f).normalized;
        u.rotation = Quaternion.FromToRotation(cur, target) * u.rotation;
    }

    static void Bend(Dictionary<string, Transform> b, string lower, string hand, float side)
    {
        if (!b.TryGetValue(lower, out var l) || !b.TryGetValue(hand, out var h)) return;
        var cur = (h.position - l.position).normalized;
        var target = new Vector3(side * 0.12f, -1f, 0.25f).normalized;
        l.rotation = Quaternion.FromToRotation(cur, target) * l.rotation;
    }
}
