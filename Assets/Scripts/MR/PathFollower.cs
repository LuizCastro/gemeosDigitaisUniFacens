using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Move o objeto por uma lista de pontos (em coordenadas locais do pai), em loop ou indo e voltando.
/// Usado para carros circulando no anel viário e pessoas andando nas calçadas.
/// Por usar coordenadas locais, acompanha a maquete quando ela é movida, girada ou escalada.
/// </summary>
public class PathFollower : MonoBehaviour
{
    public List<Vector3> points = new List<Vector3>();
    public bool loop = true;                 // true = circuito fechado; false = vai e volta
    [Tooltip("Velocidade em unidades locais por segundo")]
    public float speed = 0.05f;
    [Tooltip("Posição inicial ao longo do caminho (0 a 1)")]
    [Range(0f, 1f)] public float startOffset;
    [Tooltip("Balanço vertical ao andar (pessoas). 0 = sem balanço")]
    public float bobAmplitude;
    public float bobFrequency = 2f;
    [Tooltip("Velocidade de giro ao mudar de direção (graus/s)")]
    public float turnSpeed = 360f;

    /// <summary>Multiplicador global (ex.: acelerar tudo para demonstração).</summary>
    public static float GlobalSpeed = 1f;

    float[] _cum;
    float _length;
    float _dist;
    int _dirSign = 1;
    float _phase;

    void Start()
    {
        Rebuild();
        _dist = startOffset * _length;
        _phase = Random.value * 10f;
        Place(true);
    }

    public void Rebuild()
    {
        int n = points.Count;
        if (n < 2) { _length = 0; return; }
        int segs = loop ? n : n - 1;
        _cum = new float[segs + 1];
        for (int i = 0; i < segs; i++)
            _cum[i + 1] = _cum[i] + Vector3.Distance(points[i], points[(i + 1) % n]);
        _length = _cum[segs];
    }

    void Update()
    {
        if (_length <= 0f) return;
        float d = speed * GlobalSpeed * Time.deltaTime;
        if (loop) _dist = Mathf.Repeat(_dist + d, _length);
        else
        {
            _dist += d * _dirSign;
            if (_dist >= _length) { _dist = _length; _dirSign = -1; }
            else if (_dist <= 0f) { _dist = 0f; _dirSign = 1; }
        }
        Place(false);
    }

    void Place(bool instant)
    {
        if (_length <= 0f) return;
        Sample(_dist, out var pos, out var tangent);
        if (!loop && _dirSign < 0) tangent = -tangent;
        if (bobAmplitude > 0f)
            pos.y += Mathf.Abs(Mathf.Sin((Time.time + _phase) * bobFrequency * Mathf.PI)) * bobAmplitude;
        transform.localPosition = pos;
        tangent.y = 0f;
        if (tangent.sqrMagnitude > 1e-10f)
        {
            var target = Quaternion.LookRotation(tangent.normalized, Vector3.up);
            transform.localRotation = instant ? target : Quaternion.RotateTowards(transform.localRotation, target, turnSpeed * Time.deltaTime);
        }
    }

    void Sample(float dist, out Vector3 pos, out Vector3 tangent)
    {
        int n = points.Count;
        int segs = _cum.Length - 1;
        int lo = 0, hi = segs - 1;
        while (lo < hi) { int mid = (lo + hi + 1) / 2; if (_cum[mid] <= dist) lo = mid; else hi = mid - 1; }
        var a = points[lo]; var b = points[(lo + 1) % n];
        float segLen = _cum[lo + 1] - _cum[lo];
        float t = segLen > 1e-8f ? (dist - _cum[lo]) / segLen : 0f;
        pos = Vector3.Lerp(a, b, t);
        tangent = b - a;
    }
}
