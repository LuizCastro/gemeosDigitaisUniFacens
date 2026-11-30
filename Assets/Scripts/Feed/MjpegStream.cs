using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

/// <summary>
/// Mostra um stream MJPEG (multipart/x-mixed-replace) num RawImage ou num Renderer.
/// Baseado no script fornecido pelo professor (Docs/MjpegStream.cs).
/// Adaptações: URL pública da câmera como padrão e o stream só roda enquanto o
/// componente está ativo (OnEnable/OnDisable), para não baixar vídeo com o painel fechado.
/// Requer: Project Settings > Player > "Allow downloads over HTTP" = Always allowed (já configurado).
/// </summary>
public class MjpegStream : MonoBehaviour
{
    public string url = "http://174.129.246.105:5000/video_feed";
    public RawImage targetRawImage;
    public Renderer targetRenderer;
    [Tooltip("Segundos para tentar reconectar se o stream cair")]
    public float reconnectDelay = 2f;

    Texture2D _tex;
    MjpegDownloadHandler _handler;
    UnityWebRequest _req;
    Coroutine _loop;

    void Awake()
    {
        _tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
        if (targetRawImage) targetRawImage.texture = _tex;
        if (targetRenderer) targetRenderer.material.mainTexture = _tex;
    }

    void OnEnable()
    {
        _loop = StartCoroutine(Run());
    }

    void OnDisable()
    {
        if (_loop != null) StopCoroutine(_loop);
        _loop = null;
        StopRequest();
    }

    IEnumerator Run()
    {
        while (true)
        {
            _handler = new MjpegDownloadHandler();
            _req = new UnityWebRequest(url, "GET", _handler, null);
            yield return _req.SendWebRequest(); // só retorna quando o stream cai
            Debug.LogWarning($"[MjpegStream] Stream encerrado: {_req.error}. Reconectando...");
            StopRequest();
            yield return new WaitForSeconds(reconnectDelay);
        }
    }

    void StopRequest()
    {
        if (_req == null) return;
        _req.Abort();
        _req.Dispose();
        _req = null;
        _handler = null;
    }

    void Update()
    {
        // Pega só o frame mais recente (descarta os antigos se o jogo estiver lento)
        byte[] frame = _handler?.TakeLatestFrame();
        if (frame != null) _tex.LoadImage(frame); // decodifica JPEG e redimensiona a textura
    }

    void OnDestroy()
    {
        StopRequest();
        if (_tex) Destroy(_tex);
    }

    /// <summary>Lê os bytes do stream e separa cada JPEG pelos marcadores FFD8 (início) e FFD9 (fim).</summary>
    class MjpegDownloadHandler : DownloadHandlerScript
    {
        byte[] _buf = new byte[1024 * 1024];
        int _len;
        byte[] _latest;
        readonly object _lock = new object();

        public MjpegDownloadHandler() : base(new byte[64 * 1024]) { }

        public byte[] TakeLatestFrame()
        {
            lock (_lock) { var f = _latest; _latest = null; return f; }
        }

        protected override bool ReceiveData(byte[] data, int dataLength)
        {
            if (data == null || dataLength == 0) return false;
            if (_len + dataLength > _buf.Length) Array.Resize(ref _buf, Math.Max(_buf.Length * 2, _len + dataLength));
            Buffer.BlockCopy(data, 0, _buf, _len, dataLength);
            _len += dataLength;
            ExtractFrames();
            return true;
        }

        void ExtractFrames()
        {
            int consumed = 0;
            while (true)
            {
                int soi = IndexOf(0xFF, 0xD8, consumed);
                if (soi < 0) break;
                int eoi = IndexOf(0xFF, 0xD9, soi + 2);
                if (eoi < 0) { consumed = soi; break; }
                int size = eoi + 2 - soi;
                var frame = new byte[size];
                Buffer.BlockCopy(_buf, soi, frame, 0, size);
                lock (_lock) _latest = frame;
                consumed = eoi + 2;
            }
            if (consumed > 0)
            {
                _len -= consumed;
                Buffer.BlockCopy(_buf, consumed, _buf, 0, _len);
            }
        }

        int IndexOf(byte a, byte b, int start)
        {
            for (int i = start; i < _len - 1; i++)
                if (_buf[i] == a && _buf[i + 1] == b) return i;
            return -1;
        }
    }
}
