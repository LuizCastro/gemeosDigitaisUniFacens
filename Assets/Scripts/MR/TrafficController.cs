using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Trânsito no anel viário (sentido único) com regras simples:
///  - cada carro mantém distância do carro da frente (freia/acelera suavemente);
///  - para antes da faixa de pedestre quando há alguém atravessando, e segue quando a faixa libera.
/// Coordenadas: locais do pai (Modelo_Campus), então acompanha a maquete.
/// </summary>
public class TrafficController : MonoBehaviour
{
    public List<Vector3> ring = new List<Vector3>();
    public List<Transform> cars = new List<Transform>();
    public List<float> carStart = new List<float>();          // posição inicial (0..1) de cada carro
    public List<Vector3> crosswalks = new List<Vector3>();     // centro de cada faixa no anel
    public float speed = 0.07f;                                // unidades/s (≈ 20 km/h)
    public float carLength = 0.056f;
    public float crosswalkRadius = 0.035f;                     // raio da área de travessia
    public float accel = 0.05f;                                // unidades/s²

    /// <summary>Consulta de pedestre (posição local do modelo, raio). Definida pela simulação do campus.</summary>
    public static System.Func<Vector3, float, bool> PedestrianNear;

    float[] _cum; float _len;
    float[] _dist, _vel, _cwDist;
    int[] _order;

    void Start()
    {
        int n = ring.Count;
        _cum = new float[n + 1];
        for (int i = 0; i < n; i++) _cum[i + 1] = _cum[i] + Vector3.Distance(ring[i], ring[(i + 1) % n]);
        _len = _cum[n];
        _dist = new float[cars.Count]; _vel = new float[cars.Count]; _order = new int[cars.Count];
        for (int i = 0; i < cars.Count; i++) { _dist[i] = (i < carStart.Count ? carStart[i] : (float)i / cars.Count) * _len; _vel[i] = speed; _order[i] = i; }
        _cwDist = new float[crosswalks.Count];
        for (int c = 0; c < crosswalks.Count; c++) _cwDist[c] = Project(crosswalks[c]);
        for (int i = 0; i < cars.Count; i++) Place(i, true);
    }

    void Update()
    {
        if (_len <= 0f || cars.Count == 0) return;
        float dt = Time.deltaTime * PathFollower.GlobalSpeed;
        float brakeDist = carLength * 2.5f;

        for (int i = 0; i < cars.Count; i++)
        {
            // carro da frente (menor distância positiva ao longo do anel)
            float gap = float.MaxValue;
            for (int j = 0; j < cars.Count; j++)
            {
                if (j == i) continue;
                float d = Mathf.Repeat(_dist[j] - _dist[i], _len);
                if (d < gap) gap = d;
            }
            float clear = gap - carLength;                       // espaço livre até o carro da frente
            float desired = speed * Mathf.Clamp01((clear - carLength * 0.4f) / (carLength * 1.5f));

            // faixas de pedestre à frente
            float front = _dist[i] + carLength * 0.5f;
            for (int c = 0; c < _cwDist.Length; c++)
            {
                float d = Mathf.Repeat(_cwDist[c] - front, _len);
                if (d > brakeDist + crosswalkRadius) continue;
                float toLine = d - crosswalkRadius;               // distância até a borda da faixa
                if (toLine < -carLength * 0.2f) continue;         // já está em cima/passou: segue
                if (PedestrianNear != null && PedestrianNear(crosswalks[c], crosswalkRadius * 1.3f))
                    desired = Mathf.Min(desired, speed * Mathf.Clamp01((toLine - carLength * 0.15f) / brakeDist));
            }

            _vel[i] = Mathf.MoveTowards(_vel[i], desired, accel * dt * (desired < _vel[i] ? 2f : 1f));
            _dist[i] = Mathf.Repeat(_dist[i] + _vel[i] * dt, _len);
            Place(i, false);
        }
    }

    void Place(int i, bool instant)
    {
        Sample(_dist[i], out var pos, out var tan);
        var t = cars[i];
        t.localPosition = pos;
        tan.y = 0;
        if (tan.sqrMagnitude > 1e-10f)
        {
            var rot = Quaternion.LookRotation(tan.normalized, Vector3.up);
            t.localRotation = instant ? rot : Quaternion.RotateTowards(t.localRotation, rot, 240f * Time.deltaTime);
        }
    }

    void Sample(float dist, out Vector3 pos, out Vector3 tangent)
    {
        int n = ring.Count;
        int lo = 0, hi = n - 1;
        while (lo < hi) { int mid = (lo + hi + 1) / 2; if (_cum[mid] <= dist) lo = mid; else hi = mid - 1; }
        var a = ring[lo]; var b = ring[(lo + 1) % n];
        float seg = _cum[lo + 1] - _cum[lo];
        float k = seg > 1e-8f ? (dist - _cum[lo]) / seg : 0f;
        pos = Vector3.Lerp(a, b, k);
        tangent = b - a;
    }

    float Project(Vector3 p)
    {
        float best = float.MaxValue, bestD = 0;
        for (int i = 0; i < ring.Count; i++)
        {
            var a = ring[i]; var b = ring[(i + 1) % ring.Count];
            var ab = b - a; float l2 = ab.sqrMagnitude;
            float k = l2 > 1e-10f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / l2) : 0f;
            float d = (a + ab * k - p).sqrMagnitude;
            if (d < best) { best = d; bestD = _cum[i] + Mathf.Sqrt(l2) * k; }
        }
        return bestD;
    }
}
