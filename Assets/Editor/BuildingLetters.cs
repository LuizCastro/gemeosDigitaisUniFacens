using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Coloca a letra de cada prédio (A, B, C...) na fachada, no lugar exato das placas originais do modelo
/// (material "Letras_Predios_mat", cuja textura não veio). Usa TextMeshPro 3D, filho de Modelo_Campus.
/// Menu: Gemeo Digital > Maquete > Letras dos prédios
/// </summary>
public static class BuildingLetters
{
    public static Color LetterColor = Color.white;   // branco sobre a placa circular azul (Atlas_A1)
    const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

    [MenuItem("Gemeo Digital/Maquete/Letras dos prédios")]
    public static void Build()
    {
        var model = GameObject.Find("Modelo_Campus")?.transform;
        if (!model) return;
        var old = model.Find("Letras_Predios");
        if (old) Object.DestroyImmediate(old.gameObject);
        var root = new GameObject("Letras_Predios").transform;
        root.SetParent(model, false);
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);

        int count = 0;
        foreach (var r in model.GetComponentsInChildren<MeshRenderer>())
        {
            if (!r.name.StartsWith("Predio_")) continue;
            var mats = r.sharedMaterials;
            int s = System.Array.FindIndex(mats, m => m && m.name == "Letras_Predios_mat");
            if (s < 0) continue;
            var mesh = r.GetComponent<MeshFilter>().sharedMesh;
            var v = mesh.vertices;
            var pts = mesh.GetIndices(s).Distinct().Select(i => model.InverseTransformPoint(r.transform.TransformPoint(v[i]))).ToList();
            if (pts.Count < 3) continue;

            Vector3 c = Vector3.zero; foreach (var p in pts) c += p; c /= pts.Count;
            var n = Vector3.Cross(pts[1] - pts[0], pts[2] - pts[0]).normalized;
            var center = model.InverseTransformPoint(r.bounds.center);
            if (Vector3.Dot(n, c - center) < 0) n = -n;     // normal para fora do prédio
            n.y = 0; n.Normalize();
            float size = 0f; foreach (var p in pts) size = Mathf.Max(size, Mathf.Abs(p.y - c.y) * 2f);

            string letter = r.name.Substring("Predio_".Length);
            var go = new GameObject("Letra_" + letter);
            go.transform.SetParent(root, false);
            go.transform.localPosition = c + n * 0.0008f;
            go.transform.localRotation = Quaternion.LookRotation(-n, Vector3.up); // frente do texto voltada para fora

            var tmp = go.AddComponent<TextMeshPro>();
            if (font) tmp.font = font;
            tmp.text = letter;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = LetterColor;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.001f; tmp.fontSizeMax = 10f;
            tmp.rectTransform.sizeDelta = new Vector2(size, size);
            tmp.margin = Vector4.zero;
            count++;
        }
        EditorSceneManager.MarkSceneDirty(model.gameObject.scene);
        Debug.Log($"[BuildingLetters] {count} letras colocadas.");
    }
}
