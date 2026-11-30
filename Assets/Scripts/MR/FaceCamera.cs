using UnityEngine;

/// <summary>
/// Mantém o objeto (rótulo) virado para a câmera, em pé (gira só em torno do eixo vertical).
/// Funciona no Editor (aba Scene/Game) e no óculos.
/// </summary>
[ExecuteAlways]
public class FaceCamera : MonoBehaviour
{
    void LateUpdate()
    {
        var cam = Camera.main;
#if UNITY_EDITOR
        if (!Application.isPlaying && UnityEditor.SceneView.lastActiveSceneView)
            cam = UnityEditor.SceneView.lastActiveSceneView.camera;
#endif
        if (!cam) return;
        var away = transform.position - cam.transform.position;   // frente do texto (−Z) voltada para a câmera
        away.y = 0f;
        if (away.sqrMagnitude > 1e-10f) transform.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
    }
}
