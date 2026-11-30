using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Management;

/// <summary>
/// Quando não há headset (ex.: testando no Editor com o XR Interaction Simulator):
///  - posiciona a cabeça simulada a uma altura de pessoa em pé;
///  - troca o fundo transparente (usado pelo Passthrough) por uma cor sólida, para enxergar a cena.
/// Com headset ativo, não faz nada: o fundo continua transparente e o Passthrough aparece.
/// </summary>
public class EditorSimulatorFallback : MonoBehaviour
{
    public XROrigin origin;
    public float simulatedHeadHeight = 1.6f;
    public Color fallbackBackground = new Color(0.18f, 0.2f, 0.23f, 1f);

    IEnumerator Start()
    {
        // Espera o XR Management tentar inicializar o loader (OpenXR).
        yield return null;
        yield return null;

        var mgr = XRGeneralSettings.Instance ? XRGeneralSettings.Instance.Manager : null;
        bool hasHeadset = mgr != null && mgr.activeLoader != null && UnityEngine.XR.XRSettings.isDeviceActive;
        if (hasHeadset) yield break;

        if (!origin) origin = FindFirstObjectByType<XROrigin>();
        if (origin)
        {
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Device;
            origin.CameraYOffset = simulatedHeadHeight;
            if (origin.CameraFloorOffsetObject)
                origin.CameraFloorOffsetObject.transform.localPosition = new Vector3(0f, simulatedHeadHeight, 0f);
        }

        var cam = origin ? origin.Camera : Camera.main;
        if (cam)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = fallbackBackground;
        }

        Debug.Log("[EditorSimulatorFallback] Sem headset: modo simulador (altura " + simulatedHeadHeight + " m, fundo sólido).");
    }
}
