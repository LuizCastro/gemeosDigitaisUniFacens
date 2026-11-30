using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Troca o visual do pin por um ícone de câmera de segurança (corpo + lente + suporte)
/// com um marcador flutuante acima, e rebaixa a caixa de "pegar" da maquete
/// para que ela não cubra o pin (senão o clique/raio acerta a maquete antes do pin).
/// Menu: Gemeo Digital > Maquete > Ícone de câmera no pin
/// </summary>
public static class PinIconBuilder
{
    [MenuItem("Gemeo Digital/Maquete/Ícone de câmera no pin")]
    public static void Build()
    {
        var maq = GameObject.Find("Maquete");
        var pinT = maq ? maq.transform.Find("CameraPin_01") : null;
        if (!pinT) { Debug.LogError("[PinIconBuilder] CameraPin_01 não encontrado."); return; }
        var pin = pinT.GetComponent<CameraPin>();

        // Remove o visual antigo
        var oldVisual = pinT.Find("Visual");
        if (oldVisual) Object.DestroyImmediate(oldVisual.gameObject);

        var housingMat = Mat("Pin_Camera_Corpo", new Color(0.93f, 0.93f, 0.92f), 0.5f, false);
        var darkMat = Mat("Pin_Camera_Lente", new Color(0.08f, 0.09f, 0.1f), 0.9f, false);
        var markerMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Pin_mat.mat");

        // Unidades: espaço local da maquete (1 m real ≈ 0,0129). O ícone é exagerado para ser visível/clicável.
        var visual = new GameObject("Visual").transform;
        visual.SetParent(pinT, false);

        // Suporte (braço saindo do topo do poste)
        var arm = Part(PrimitiveType.Cube, "Suporte", visual, new Vector3(0, 0.03f, 0.015f), new Vector3(0.012f, 0.012f, 0.05f), darkMat);
        // Câmera (corpo levemente inclinado para baixo, olhando para a rua)
        var cam = new GameObject("Camera").transform;
        cam.SetParent(visual, false);
        cam.localPosition = new Vector3(0, 0.05f, 0.045f);
        cam.localRotation = Quaternion.Euler(18f, 0, 0);
        var body = Part(PrimitiveType.Cube, "Corpo", cam, Vector3.zero, new Vector3(0.045f, 0.04f, 0.085f), housingMat);
        Part(PrimitiveType.Cube, "Viseira", cam, new Vector3(0, 0.025f, 0.012f), new Vector3(0.055f, 0.006f, 0.1f), housingMat);
        var lens = Part(PrimitiveType.Cylinder, "Lente", cam, new Vector3(0, 0, 0.045f), new Vector3(0.03f, 0.006f, 0.03f), darkMat);
        lens.localRotation = Quaternion.Euler(90, 0, 0);
        var led = Part(PrimitiveType.Sphere, "LED", cam, new Vector3(0.014f, -0.012f, 0.044f), Vector3.one * 0.007f, Mat("Pin_Camera_LED", new Color(1f, 0.1f, 0.1f), 0.8f, true));

        // Marcador flutuante (losango vermelho) acima da câmera: é o que pisca/flutua e muda de cor no hover
        var marker = new GameObject("Marcador").transform;
        marker.SetParent(visual, false);
        marker.localPosition = new Vector3(0, 0.14f, 0.03f);
        var diamond = Part(PrimitiveType.Cube, "Losango", marker, Vector3.zero, Vector3.one * 0.03f, markerMat);
        diamond.localRotation = Quaternion.Euler(45, 0, 45);

        pin.bobTarget = marker;
        pin.bobAmplitude = 0.012f;
        pin.highlightRenderers = new[] { diamond.GetComponent<Renderer>() };
        pin.panelAnchor.localPosition = new Vector3(0, 0.18f, 0.03f);

        var sc = pinT.GetComponent<SphereCollider>();
        sc.center = new Vector3(0, 0.08f, 0.03f);
        sc.radius = 0.09f;

        // Caixa de "pegar" a maquete: só a base do terreno (não cobre o pin nem os prédios)
        var box = maq.GetComponent<BoxCollider>();
        float baseTop = pinT.localPosition.y - 0.02f;
        box.center = new Vector3(box.center.x, baseTop * 0.5f, box.center.z);
        box.size = new Vector3(box.size.x, baseTop, box.size.z);

        EditorUtility.SetDirty(pin);
        EditorSceneManager.MarkSceneDirty(maq.scene);
        Debug.Log("[PinIconBuilder] Ícone de câmera aplicado; caixa da maquete com altura " + baseTop.ToString("F3"));
    }

    static Transform Part(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
    {
        var g = GameObject.CreatePrimitive(type);
        g.name = name;
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = scale;
        var r = g.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return g.transform;
    }

    static Material Mat(string name, Color c, float smooth, bool emissive)
    {
        string path = "Assets/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smooth);
        if (emissive) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * 2f); }
        EditorUtility.SetDirty(m);
        return m;
    }
}
