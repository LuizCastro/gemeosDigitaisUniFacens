using UnityEngine;

/// <summary>
/// Informa ao shader "Facens/Fachada" a base e o topo (em espaço de objeto) de cada prédio,
/// para que as faixas de janela comecem no térreo de cada um. Roda no Editor e em Play.
/// Coloque no objeto raiz do modelo da maquete.
/// </summary>
[ExecuteAlways]
public class FacadeSetup : MonoBehaviour
{
    static readonly int BaseY = Shader.PropertyToID("_BaseY");
    static readonly int TopY = Shader.PropertyToID("_TopY");

    void OnEnable() => Apply();
    void OnValidate() => Apply();

    [ContextMenu("Aplicar")]
    public void Apply()
    {
        var mpb = new MaterialPropertyBlock();
        foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
        {
            var mf = r.GetComponent<MeshFilter>();
            if (!mf || !mf.sharedMesh) continue;
            var b = mf.sharedMesh.bounds;
            r.GetPropertyBlock(mpb);
            mpb.SetFloat(BaseY, b.min.y);
            mpb.SetFloat(TopY, b.max.y);
            r.SetPropertyBlock(mpb);
        }
    }
}
