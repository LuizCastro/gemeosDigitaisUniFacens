using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Painel flutuante (Canvas em World Space) que mostra o feed de uma câmera.
/// Abre acima do pin selecionado, virado para o usuário. Não é filho da maquete,
/// para continuar legível mesmo quando a maquete é escalada.
/// O stream (MjpegStream) só baixa vídeo enquanto o painel está aberto.
/// </summary>
public class CameraFeedPanel : MonoBehaviour
{
    public MjpegStream stream;
    public Text titleText;
    [Tooltip("Altura acima do pin onde o painel aparece (metros)")]
    public float heightAbovePin = 0.25f;
    [Tooltip("Se verdadeiro, o painel segue o pin enquanto aberto (ex.: maquete sendo movida)")]
    public bool followPin = true;

    CameraPin _current;
    Transform _cam;

    public bool IsOpen => gameObject.activeSelf;

    void Awake()
    {
        if (!_cam && Camera.main) _cam = Camera.main.transform;
    }

    public void Toggle(CameraPin pin)
    {
        if (IsOpen && _current == pin) Close();
        else Open(pin);
    }

    public void Open(CameraPin pin)
    {
        _current = pin;
        if (titleText) titleText.text = pin.cameraName;

        if (stream)
        {
            bool urlChanged = stream.url != pin.streamUrl;
            stream.url = pin.streamUrl;
            if (urlChanged && stream.isActiveAndEnabled)
            {
                stream.enabled = false; // reinicia a conexão com a nova URL
                stream.enabled = true;
            }
        }

        Place();
        gameObject.SetActive(true);
    }

    public void Close()
    {
        gameObject.SetActive(false);
    }

    void LateUpdate()
    {
        if (followPin && _current) Place();
    }

    void Place()
    {
        if (!_current) return;
        if (!_cam && Camera.main) _cam = Camera.main.transform;

        transform.position = _current.PanelAnchorPosition + Vector3.up * heightAbovePin;
        if (_cam)
        {
            // Canvas UI: a frente visível aponta para -Z, então olhamos na direção oposta à câmera.
            Vector3 dir = transform.position - _cam.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }
    }
}
