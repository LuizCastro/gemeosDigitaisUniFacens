using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Marcador (pin) de uma câmera de segurança real na maquete.
/// Deve ser filho da maquete, para acompanhar translação, rotação e escala.
/// Ao ser selecionado (gatilho/pinça no raio ou toque), abre/fecha o painel com o feed.
/// </summary>
[RequireComponent(typeof(XRSimpleInteractable))]
public class CameraPin : MonoBehaviour
{
    [Header("Câmera real")]
    public string cameraName = "Câmera de Segurança";
    public string streamUrl = "http://174.129.246.105:5000/video_feed";

    [Header("Referências")]
    public CameraFeedPanel panel;
    [Tooltip("Ponto de onde o painel abre (normalmente o topo do pin)")]
    public Transform panelAnchor;
    public Renderer[] highlightRenderers;

    [Header("Aparência")]
    public Color normalColor = new Color(0.9f, 0.15f, 0.15f);
    public Color hoverColor = new Color(1f, 0.8f, 0.1f);
    [Tooltip("Amplitude do 'flutuar' do pin, em unidades locais")]
    public float bobAmplitude = 0.05f;
    public float bobSpeed = 2f;
    public Transform bobTarget;

    XRSimpleInteractable _interactable;
    MaterialPropertyBlock _mpb;
    Vector3 _bobBase;

    void Awake()
    {
        _interactable = GetComponent<XRSimpleInteractable>();
        _mpb = new MaterialPropertyBlock();
        if (bobTarget) _bobBase = bobTarget.localPosition;
        SetColor(normalColor);
    }

    void OnEnable()
    {
        _interactable.selectEntered.AddListener(OnSelect);
        _interactable.hoverEntered.AddListener(OnHoverEnter);
        _interactable.hoverExited.AddListener(OnHoverExit);
    }

    void OnDisable()
    {
        _interactable.selectEntered.RemoveListener(OnSelect);
        _interactable.hoverEntered.RemoveListener(OnHoverEnter);
        _interactable.hoverExited.RemoveListener(OnHoverExit);
    }

    void Update()
    {
        if (bobTarget)
            bobTarget.localPosition = _bobBase + Vector3.up * (Mathf.Sin(Time.time * bobSpeed) * bobAmplitude);
    }

    void OnSelect(SelectEnterEventArgs args)
    {
        if (panel) panel.Toggle(this);
    }

    void OnHoverEnter(HoverEnterEventArgs args) => SetColor(hoverColor);

    void OnHoverExit(HoverExitEventArgs args)
    {
        if (!_interactable.isHovered) SetColor(normalColor);
    }

    void SetColor(Color c)
    {
        if (highlightRenderers == null) return;
        foreach (var r in highlightRenderers)
        {
            if (!r) continue;
            r.GetPropertyBlock(_mpb);
            _mpb.SetColor("_BaseColor", c);
            r.SetPropertyBlock(_mpb);
        }
    }

    public Vector3 PanelAnchorPosition => panelAnchor ? panelAnchor.position : transform.position;
}
