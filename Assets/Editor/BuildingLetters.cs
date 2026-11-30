using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Coloca a letra de cada prédio (A, B, C...) num rótulo flutuando acima do telhado, sempre virado para quem olha.
/// Os prédios com letra são os que têm a placa original do modelo ("Letras_Predios_mat"); as placas da fachada ficam ocultas.
/// Menu: Gemeo Digital > Maquete > Letras dos prédios
/// </summary>
public static class BuildingLetters
{
    public static Color LetterColor = Color.white;   // branco sobre a placa circular azul
    public static float LabelSize = 0.08f;           // diâmetro do rótulo (unidades do modelo; prédios têm ~0,2 de altura)
    public static float FloatHeight = 0.04f;         // altura do rótulo acima do telhado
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

            string letter = r.name.Substring("Predio_".Length);

            // Rótulo flutuando acima do telhado, sempre virado para quem olha (FaceCamera)
            var b = r.bounds;
            var top = model.InverseTransformPoint(new Vector3(b.center.x, b.max.y, b.center.z));
            float size = LabelSize;
            var label = new GameObject("Rotulo_" + letter);
            label.transform.SetParent(root, false);
            label.transform.localPosition = top + Vector3.up * (FloatHeight + size * 0.5f);
            label.AddComponent<FaceCamera>();

            // disco azul (eixo do cilindro apontando para a câmera)
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            plate.name = "Placa";
            Object.DestroyImmediate(plate.GetComponent<Collider>());
            plate.transform.SetParent(label.transform, false);
            plate.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            plate.transform.localScale = new Vector3(size, 0.0006f, size);
            var pr = plate.GetComponent<MeshRenderer>();
            pr.sharedMaterial = PlateMaterial();
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // letra branca na frente do disco
            var go = new GameObject("Letra");
            go.transform.SetParent(label.transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, -0.0008f);
            size *= 0.8f;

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
        HideOriginalPlates(model);
        EditorSceneManager.MarkSceneDirty(model.gameObject.scene);
        Debug.Log($"[BuildingLetters] {count} rótulos flutuantes colocados.");
    }

    static Material PlateMaterial()
    {
        const string path = "Assets/Models/Maquete/Materials/Placa_Predio.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        ColorUtility.TryParseHtmlString("#1F4E8C", out var c);
        m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.4f);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // Esconde só as placas circulares originais dos prédios (Atlas_A1 nos Predio_*), trocando o material
    // daquele submesh por um invisível nesta instância; o Atlas_A1 do Ground não é afetado.
    static void HideOriginalPlates(Transform model)
    {
        var invisible = AssetDatabase.LoadAssetAtPath<Material>("Assets/Models/Maquete/Materials/Invisivel_Coberturas_Antigas.mat");
        if (!invisible) return;
        foreach (var r in model.GetComponentsInChildren<MeshRenderer>())
        {
            if (!r.name.StartsWith("Predio_")) continue;
            var mats = r.sharedMaterials; bool changed = false;
            for (int i = 0; i < mats.Length; i++) if (mats[i] && mats[i].name == "Atlas_A1") { mats[i] = invisible; changed = true; }
            if (changed) r.sharedMaterials = mats;
        }
    }
}
