using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Management;

/// <summary>
/// Modo de teste SEM headset (Editor/PC): manipula a maquete com mouse.
///  - Botão esquerdo + arrastar na maquete: mover (no plano horizontal)
///  - Botão direito + arrastar: girar em torno do eixo vertical
///  - Roda do mouse: escalar
///  - Clique no pin: abre/fecha o feed da câmera
///  - R: volta a maquete para a posição inicial | Esc: fecha o painel
/// Com headset ativo, este componente se desliga e a interação é pelo XR Interaction Toolkit.
/// </summary>
public class DesktopMaquetteControls : MonoBehaviour
{
    public Transform maquete;
    public Camera cam;
    [Tooltip("Objeto do XR Interaction Simulator; é desativado no modo mouse para não disputar o mouse")]
    public GameObject xrSimulator;
    public float rotateSpeed = 0.3f;
    public float scaleSpeed = 0.0015f;
    public float minScaleRatio = 0.1f, maxScaleRatio = 5f;

    bool _active;
    Vector3 _startPos, _startScale; Quaternion _startRot;
    bool _dragging; Plane _dragPlane; Vector3 _dragOffset;
    Vector2 _pressPos; CameraPin _pressedPin;

    IEnumerator Start()
    {
        yield return null; yield return null; // espera o XR Management tentar iniciar
        var mgr = XRGeneralSettings.Instance ? XRGeneralSettings.Instance.Manager : null;
        bool hasHeadset = mgr != null && mgr.activeLoader != null && UnityEngine.XR.XRSettings.isDeviceActive;
        if (hasHeadset || Mouse.current == null) { enabled = false; yield break; }

        if (!cam) cam = Camera.main;
        if (xrSimulator) xrSimulator.SetActive(false);
        _startPos = maquete.position; _startRot = maquete.rotation; _startScale = maquete.localScale;

        // Enquadra a maquete: câmera olhando para ela de cima/frente.
        yield return null;
        // A câmera é controlada pelo Tracked Pose Driver, então giramos o rig (yaw) e o Camera Offset (pitch).
        var head = cam.transform;
        Vector3 target = maquete.position + Vector3.up * 0.1f;
        Vector3 toTarget = target - head.position;
        Vector3 flat = Vector3.ProjectOnPlane(toTarget, Vector3.up);
        var rig = head.root;
        if (flat.sqrMagnitude > 1e-4f) rig.rotation = Quaternion.LookRotation(flat, Vector3.up);
        if (head.parent) head.parent.localRotation = Quaternion.Euler(Vector3.Angle(flat, toTarget), 0f, 0f);

        _active = true;
        Debug.Log("[DesktopMaquetteControls] Modo mouse: Esq=mover, Dir=girar, Roda=escalar, clique no pin=feed, R=reset, Esc=fechar painel.");
    }

    void Update()
    {
        if (!_active) return;
        var mouse = Mouse.current; var kb = Keyboard.current;
        Vector2 mp = mouse.position.ReadValue();
        Ray ray = cam.ScreenPointToRay(mp);

        // Clique esquerdo: pin ou início de arrasto
        if (mouse.leftButton.wasPressedThisFrame)
        {
            _pressPos = mp; _pressedPin = null;
            // O pin tem prioridade: se estiver em qualquer ponto da linha do clique, ele é escolhido
            foreach (var h in Physics.RaycastAll(ray, 20f))
            {
                var pin = h.collider.GetComponentInParent<CameraPin>();
                if (pin) { _pressedPin = pin; break; }
            }
            if (!_pressedPin && Physics.Raycast(ray, out var hit, 20f))
            {
                if (hit.collider.transform.IsChildOf(maquete))
                {
                    _dragging = true;
                    _dragPlane = new Plane(Vector3.up, hit.point);
                    _dragOffset = maquete.position - hit.point;
                }
            }
        }
        if (mouse.leftButton.wasReleasedThisFrame)
        {
            if (_pressedPin && (mp - _pressPos).sqrMagnitude < 25f && _pressedPin.panel)
                _pressedPin.panel.Toggle(_pressedPin);
            _dragging = false; _pressedPin = null;
        }
        if (_dragging && _dragPlane.Raycast(ray, out float d))
            maquete.position = ray.GetPoint(d) + _dragOffset;

        // Botão direito: girar
        if (mouse.rightButton.isPressed)
        {
            float dx = mouse.delta.ReadValue().x;
            maquete.Rotate(Vector3.up, -dx * rotateSpeed, Space.World);
        }

        // Roda: escalar
        float scroll = mouse.scroll.ReadValue().y;
        if (Mathf.Abs(scroll) > 0.01f)
        {
            float ratio = maquete.localScale.x / _startScale.x;
            ratio = Mathf.Clamp(ratio * (1f + scroll * scaleSpeed), minScaleRatio, maxScaleRatio);
            maquete.localScale = _startScale * ratio;
        }

        if (kb != null && kb.rKey.wasPressedThisFrame)
        {
            maquete.SetPositionAndRotation(_startPos, _startRot);
            maquete.localScale = _startScale;
        }
        // Horário da maquete: [ e ] ajustam 1 hora, T = hora real, L = dia acelerado
        var dn = FindFirstObjectByType<DayNightController>();
        if (dn && kb != null)
        {
            if (kb.leftBracketKey.wasPressedThisFrame) dn.SetManualHour(dn.CurrentHour - 1f);
            if (kb.rightBracketKey.wasPressedThisFrame) dn.SetManualHour(dn.CurrentHour + 1f);
            if (kb.tKey.wasPressedThisFrame) dn.mode = DayNightController.Mode.HoraReal;
            if (kb.lKey.wasPressedThisFrame) dn.mode = DayNightController.Mode.Acelerado;
        }

        if (kb != null && kb.escapeKey.wasPressedThisFrame)
        {
            var panel = FindFirstObjectByType<CameraFeedPanel>();
            if (panel) panel.Close();
        }
    }
}
