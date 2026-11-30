using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Management;

/// <summary>
/// Quando não há headset (Play no Editor sem o Quest, só para ver a cena):
///  - recua e abaixa o rig para a maquete aparecer na aba Game (sem girar nada:
///    girar o rig/Camera Offset desalinha a visão se o óculos for detectado depois);
///  - troca o fundo transparente (usado pelo Passthrough) por uma cor sólida, para enxergar a cena.
/// Com headset ativo, não faz nada. Se o óculos só for detectado depois, tudo volta ao original.
/// </summary>
public class EditorSimulatorFallback : MonoBehaviour
{
    public XROrigin origin;
    [Tooltip("Posição (mundo) da câmera no modo sem óculos; a maquete fica em (0; 0,85; 0,8)")]
    public Vector3 previewCameraPosition = new Vector3(0f, 1.12f, 0f);
    public Color fallbackBackground = new Color(0.18f, 0.2f, 0.23f, 1f);

    bool _applied;
    Vector3 _origPos, _origOffsetPos;
    float _origYOffset;
    XROrigin.TrackingOriginMode _origMode;
    CameraClearFlags _origClear;
    Color _origBg;

    static bool HeadsetActive()
    {
        var mgr = XRGeneralSettings.Instance ? XRGeneralSettings.Instance.Manager : null;
        return mgr != null && mgr.activeLoader != null && UnityEngine.XR.XRSettings.isDeviceActive;
    }

    IEnumerator Start()
    {
        // Espera o XR Management tentar inicializar o loader (OpenXR).
        yield return null;
        yield return null;
        if (HeadsetActive()) yield break;

        if (!origin) origin = FindFirstObjectByType<XROrigin>();
        if (!origin) yield break;

        _origPos = origin.transform.position;
        _origMode = origin.RequestedTrackingOriginMode;
        _origYOffset = origin.CameraYOffset;
        var off = origin.CameraFloorOffsetObject;
        if (off) _origOffsetPos = off.transform.localPosition;
        var cam = origin.Camera;
        if (cam) { _origClear = cam.clearFlags; _origBg = cam.backgroundColor; }

        origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Device;
        origin.CameraYOffset = previewCameraPosition.y - _origPos.y;
        if (off) off.transform.localPosition = new Vector3(0f, origin.CameraYOffset, 0f);
        origin.transform.position = new Vector3(previewCameraPosition.x, _origPos.y, previewCameraPosition.z);
        if (cam) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = fallbackBackground; }
        _applied = true;

        Debug.Log("[EditorSimulatorFallback] Sem headset: visualização no Editor (câmera em " + previewCameraPosition + ", fundo sólido).");
    }

    void Update()
    {
        // O Link às vezes ativa o óculos depois dos primeiros frames: desfaz tudo.
        if (!_applied || !HeadsetActive()) return;
        _applied = false;
        origin.transform.position = _origPos;
        origin.RequestedTrackingOriginMode = _origMode;
        origin.CameraYOffset = _origYOffset;
        if (origin.CameraFloorOffsetObject) origin.CameraFloorOffsetObject.transform.localPosition = _origOffsetPos;
        if (origin.Camera) { origin.Camera.clearFlags = _origClear; origin.Camera.backgroundColor = _origBg; }
        Debug.Log("[EditorSimulatorFallback] Óculos detectado: rig e fundo restaurados.");
    }
}
