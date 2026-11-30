using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Vagas "vivas": carros que chegam pela portaria, estacionam (motorista desce e vai para a aula)
/// e, no fim do período, saem de ré da vaga e vão embora pela portaria.
/// Usado pela CampusLife. Coordenadas locais de Modelo_Campus.
/// </summary>
public class ParkingLife : MonoBehaviour
{
    [System.Serializable]
    public class Stall
    {
        public Transform car;
        public Vector3 parkedPos;
        public Quaternion parkedRot;
        public List<Vector3> inPath = new List<Vector3>();    // portaria -> anel -> vaga
        public List<Vector3> outPath = new List<Vector3>();   // vaga (ré) -> anel -> portaria
        public int reversePoints = 2;                         // primeiros pontos do outPath feitos de ré
        public int navNode = -1;                              // ponto de calçada/estacionamento onde o motorista desce
    }

    public List<Stall> stalls = new List<Stall>();
    public float speed = 0.04f;      // unidades/s (≈ 11 km/h dentro do campus)

    enum S { Empty, Arriving, Parked, Leaving }
    class Run { public S state; public float dist; public float[] cum; public float len; public List<Vector3> path; public System.Action done; public bool reverse; }
    Run[] _run;
    DayNightController _clock;

    void Awake()
    {
        _clock = FindFirstObjectByType<DayNightController>();
        _run = new Run[stalls.Count];
        for (int i = 0; i < stalls.Count; i++) { _run[i] = new Run(); SetEmpty(i); }
    }

    /// <summary>Tempo de chegada (em horas simuladas) da portaria até a vaga.</summary>
    public float DriveHours(int s) => Length(stalls[s].inPath) / Mathf.Max(1e-6f, speed) / 3600f;

    public void SetParked(int s)
    {
        var st = stalls[s]; _run[s].state = S.Parked;
        if (!st.car) return;
        st.car.gameObject.SetActive(true);
        st.car.localPosition = st.parkedPos; st.car.localRotation = st.parkedRot;
    }

    public void SetEmpty(int s)
    {
        _run[s].state = S.Empty;
        if (stalls[s].car) stalls[s].car.gameObject.SetActive(false);
    }

    public bool IsParked(int s) => _run[s].state == S.Parked;

    public void Arrive(int s, System.Action onParked) => Begin(s, stalls[s].inPath, S.Arriving, onParked);
    public void Depart(int s, System.Action onGone = null) => Begin(s, stalls[s].outPath, S.Leaving, onGone);

    void Begin(int s, List<Vector3> path, S state, System.Action done)
    {
        var r = _run[s];
        if (path.Count < 2 || !stalls[s].car) { if (state == S.Arriving) SetParked(s); else SetEmpty(s); done?.Invoke(); return; }
        r.state = state; r.path = path; r.done = done; r.dist = 0;
        r.cum = new float[path.Count]; for (int i = 1; i < path.Count; i++) r.cum[i] = r.cum[i - 1] + Vector3.Distance(path[i - 1], path[i]);
        r.len = r.cum[path.Count - 1];
        stalls[s].car.gameObject.SetActive(true);
        Place(s, true);
    }

    void Update()
    {
        float rate = (_clock ? Mathf.Min(Mathf.Max(1f, _clock.SimSecondsPerSecond), 40f) : 1f) * PathFollower.GlobalSpeed;
        for (int s = 0; s < stalls.Count; s++)
        {
            var r = _run[s];
            if (r.state != S.Arriving && r.state != S.Leaving) continue;
            r.dist += speed * rate * Time.deltaTime;
            if (r.dist >= r.len)
            {
                var done = r.done; r.done = null;
                if (r.state == S.Arriving) SetParked(s); else SetEmpty(s);
                done?.Invoke();
                continue;
            }
            Place(s, false);
        }
    }

    void Place(int s, bool instant)
    {
        var r = _run[s]; var st = stalls[s];
        int i = 0;
        while (i < r.cum.Length - 2 && r.cum[i + 1] < r.dist) i++;
        float seg = r.cum[i + 1] - r.cum[i];
        float k = seg > 1e-8f ? (r.dist - r.cum[i]) / seg : 0f;
        var pos = Vector3.Lerp(r.path[i], r.path[i + 1], k);
        var tan = r.path[i + 1] - r.path[i]; tan.y = 0;
        bool reversing = r.state == S.Leaving && i < st.reversePoints - 1;
        if (reversing) tan = -tan;   // de ré: a frente aponta para o lado oposto ao movimento
        st.car.localPosition = pos;
        if (tan.sqrMagnitude > 1e-12f)
        {
            var rot = Quaternion.LookRotation(tan.normalized, Vector3.up);
            st.car.localRotation = instant ? rot : Quaternion.RotateTowards(st.car.localRotation, rot, 200f * Time.deltaTime);
        }
    }

    static float Length(List<Vector3> p) { float l = 0; for (int i = 1; i < p.Count; i++) l += Vector3.Distance(p[i - 1], p[i]); return l; }
}
