using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Rotina do campus ligada ao relógio da maquete (DayNightController):
/// chegada pela portaria/estacionamento, aulas (pessoa "dentro" do prédio, oculta), intervalos
/// (cantina, parque, conversa na porta), idas ao banheiro, almoço e saída.
/// Professores circulam entre prédios e, ao cruzar com alunos, podem parar para conversar.
/// Movimento pela rede de caminhos (calçadas, caminhos do parque, estacionamentos e faixas de pedestre).
/// </summary>
public class CampusLife : MonoBehaviour
{
    [System.Serializable] public class Period { public string name; public float start, end, breakStart, breakEnd; }

    [Header("Rede de caminhos (gerada no Editor)")]
    public List<Vector3> nodes = new List<Vector3>();
    public List<int> adjStart = new List<int>();   // índice inicial em adj para cada nó (tamanho = nós + 1)
    public List<int> adj = new List<int>();
    public List<int> nodeKind = new List<int>();   // 0 calçada, 1 estacionamento, 2 faixa, 3 parque

    [Header("Lugares (índices de nós)")]
    public List<int> classroomDoors = new List<int>();
    public int cafeteriaDoor = -1, libraryDoor = -1;
    public List<int> entrances = new List<int>();   // portaria e estacionamentos
    public List<int> parkSpots = new List<int>();

    [Header("Pessoas")]
    public List<Transform> people = new List<Transform>();
    [Tooltip("Vagas vivas: alguns alunos/professores chegam e vão embora de carro")]
    public ParkingLife parking;
    [Range(0, 1)] public float professorShare = 0.1f;

    [Header("Grade horária (horas decimais)")]
    public List<Period> periods = new List<Period>
    {
        new Period { name = "Manhã", start = 7.667f, end = 12.167f, breakStart = 9.833f, breakEnd = 10.167f },
        new Period { name = "Tarde", start = 13.5f, end = 17.5f, breakStart = 15.333f, breakEnd = 15.667f },
        new Period { name = "Noite", start = 19f, end = 22.667f, breakStart = 20.667f, breakEnd = 21f },
    };

    public float walkSpeedMs = 1.3f;
    const float M = 0.0129f;

    enum State { Away, Walking, Inside, Idle, Talking, WaitingCar }
    enum Goal { None, ToClass, ToBreakSpot, ToExit, ToOtherBuilding, ToCar }

    class Agent
    {
        public Transform t; public Renderer[] rends;
        public bool professor; public int period; public int classroom; public int home;
        public State state; public Goal goal;
        public List<int> path = new List<int>(); public int pathIdx;
        public float idleUntil;   // hora simulada
        public float arriveAt, leaveAt, breakOutAt, nextWanderAt;
        public bool didBreak, arrived;
        public int talkWith = -1;
        public float speed, phase;
        public int car = -1;      // índice da vaga viva (motorista) ou -1
    }

    readonly List<Agent> _agents = new List<Agent>();
    DayNightController _clock;
    System.Random _rng = new System.Random(42);
    float _lastHour = -1;
    float _encounterTimer;

    float R(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

    void Start()
    {
        _clock = FindFirstObjectByType<DayNightController>();
        for (int i = 0; i < people.Count; i++)
        {
            var t = people[i]; if (!t) continue;
            var a = new Agent { t = t, rends = t.GetComponentsInChildren<Renderer>() };
            a.professor = _rng.NextDouble() < professorShare;
            double p = _rng.NextDouble();
            a.period = a.professor ? -1 : (p < 0.4 ? 0 : p < 0.6 ? 1 : 2);
            a.classroom = classroomDoors.Count > 0 ? classroomDoors[_rng.Next(classroomDoors.Count)] : 0;
            a.home = a.classroom;
            a.speed = walkSpeedMs * M * R(0.85f, 1.15f);
            a.phase = R(0, 10);
            _agents.Add(a);
        }
        TrafficController.PedestrianNear = PedestrianNear;
        // motoristas: um por vaga viva, espalhados entre os períodos
        if (parking && _agents.Count > 0)
        {
            int step = Mathf.Max(1, _agents.Count / Mathf.Max(1, parking.stalls.Count));
            for (int s = 0; s < parking.stalls.Count; s++)
            {
                int idx = (s * step + 3) % _agents.Count;
                if (parking.stalls[s].navNode >= 0) _agents[idx].car = s;
            }
        }
        float h = Hour();
        foreach (var a in _agents) PlanDay(a, h, true);
    }

    void OnDestroy() { if (TrafficController.PedestrianNear == PedestrianNear) TrafficController.PedestrianNear = null; }

    float Hour() => _clock ? _clock.CurrentHour : 12f;
    float SimRate() => _clock ? Mathf.Max(1f, _clock.SimSecondsPerSecond) : 1f;

    // ---------- Planejamento do dia de cada pessoa ----------
    void PlanDay(Agent a, float h, bool snap)
    {
        float start, end;
        if (a.professor) { start = 7.3f; end = 22.8f; }
        else { var p = periods[a.period]; start = p.start; end = p.end; }
        a.arriveAt = start - R(0.08f, 0.6f);
        a.leaveAt = end + R(0.0f, 0.25f);
        a.didBreak = false; a.arrived = false;
        a.nextWanderAt = a.arriveAt + R(0.5f, 1.5f);
        if (snap)
        {
            // estado coerente com a hora atual ao iniciar
            if (h >= a.arriveAt && h < a.leaveAt) { a.arrived = true; SetInside(a, a.classroom); if (!a.professor && InBreak(a, h)) a.didBreak = false; }
            else SetAway(a);
            if (a.car >= 0 && parking) { if (a.state == State.Inside) parking.SetParked(a.car); else parking.SetEmpty(a.car); }
        }
    }

    bool InBreak(Agent a, float h)
    {
        if (a.professor) return false;
        var p = periods[a.period];
        return h >= p.breakStart && h < p.breakEnd;
    }

    void Update()
    {
        float h = Hour();
        if (_lastHour >= 0 && h + 0.5f < _lastHour) foreach (var a in _agents) PlanDay(a, h, false); // virou o dia
        _lastHour = h;
        float dt = Time.deltaTime;
        float moveRate = Mathf.Min(SimRate(), 40f) * PathFollower.GlobalSpeed;

        for (int i = 0; i < _agents.Count; i++)
        {
            var a = _agents[i];
            switch (a.state)
            {
                case State.Away:
                    if (a.car >= 0 && parking && !a.arrived && h >= a.arriveAt - parking.DriveHours(a.car) && h < a.leaveAt)
                    {
                        // chega de carro: o carro entra pela portaria e estaciona; o motorista desce
                        a.arrived = true;
                        a.state = State.WaitingCar;
                        var agent = a;
                        parking.Arrive(a.car, () => StartTrip(agent, parking.stalls[agent.car].navNode, agent.classroom, Goal.ToClass));
                        break;
                    }
                    if (a.car < 0 && !a.arrived && h >= a.arriveAt && h < a.leaveAt)
                    {
                        a.arrived = true;
                        int from = entrances.Count > 0 ? entrances[_rng.Next(entrances.Count)] : a.classroom;
                        StartTrip(a, from, a.classroom, Goal.ToClass);
                    }
                    break;

                case State.Inside:
                    if (h >= a.leaveAt) { Leave(a, a.home); break; }
                    if (!a.professor)
                    {
                        var p = periods[a.period];
                        if (!a.didBreak && h >= p.breakStart && h < p.breakEnd - 0.05f)
                        {
                            a.didBreak = true;
                            double r = _rng.NextDouble();
                            int target = r < 0.5 && cafeteriaDoor >= 0 ? cafeteriaDoor : r < 0.8 && parkSpots.Count > 0 ? parkSpots[_rng.Next(parkSpots.Count)] : NearNode(a.home);
                            StartTrip(a, a.home, target, Goal.ToBreakSpot);
                        }
                        else if (h >= a.nextWanderAt)
                        {
                            a.nextWanderAt = h + R(0.6f, 2f);
                            if (_rng.NextDouble() < 0.12) StartTrip(a, a.home, NearNode(a.home), Goal.ToBreakSpot); // banheiro/bebedouro
                        }
                    }
                    else if (h >= a.nextWanderAt)
                    {
                        // professor muda de prédio (outra aula, biblioteca, cantina)
                        a.nextWanderAt = h + R(0.5f, 1.5f);
                        int target = _rng.NextDouble() < 0.2 && libraryDoor >= 0 ? libraryDoor : _rng.NextDouble() < 0.2 && cafeteriaDoor >= 0 ? cafeteriaDoor : classroomDoors[_rng.Next(classroomDoors.Count)];
                        StartTrip(a, a.home, target, Goal.ToOtherBuilding);
                    }
                    break;

                case State.Idle:
                    if (h >= a.leaveAt) { Leave(a, a.path.Count > 0 ? a.path[a.path.Count - 1] : a.home); break; }
                    if (h >= a.idleUntil) StartTrip(a, a.path.Count > 0 ? a.path[a.path.Count - 1] : a.home, a.classroom, Goal.ToClass);
                    else Face(a, Mathf.Sin((Time.time + a.phase) * 0.3f));
                    break;

                case State.Talking:
                    if (h >= a.idleUntil || a.talkWith < 0)
                    {
                        a.state = State.Walking; a.talkWith = -1;
                    }
                    break;

                case State.Walking:
                    Move(a, dt * moveRate, h);
                    break;
            }
        }

        // encontros aluno x professor (checados a cada 0,5 s)
        _encounterTimer -= dt;
        if (_encounterTimer <= 0f) { _encounterTimer = 0.5f; Encounters(h); }
    }

    void Move(Agent a, float dt, float h)
    {
        if (a.pathIdx >= a.path.Count) { Arrive(a, h); return; }
        var target = nodes[a.path[a.pathIdx]];
        var pos = a.t.localPosition; pos.y = target.y;
        var to = target - pos;
        float step = a.speed * dt;
        if (to.magnitude <= step) { pos = target; a.pathIdx++; }
        else pos += to.normalized * step;
        pos.y = target.y + Mathf.Abs(Mathf.Sin((Time.time + a.phase) * 1.8f * Mathf.PI)) * 0.04f * M;
        a.t.localPosition = pos;
        to.y = 0;
        if (to.sqrMagnitude > 1e-12f)
            a.t.localRotation = Quaternion.RotateTowards(a.t.localRotation, Quaternion.LookRotation(to.normalized), 360f * Time.deltaTime);
    }

    void Arrive(Agent a, float h)
    {
        switch (a.goal)
        {
            case Goal.ToClass: SetInside(a, a.classroom); break;
            case Goal.ToOtherBuilding: a.home = a.path[a.path.Count - 1]; SetInside(a, a.home); break;
            case Goal.ToExit: SetAway(a); break;
            case Goal.ToCar:
                // entra no carro: some, e o carro sai de ré da vaga e vai embora pela portaria
                SetAway(a);
                if (parking && a.car >= 0) parking.Depart(a.car);
                break;
            case Goal.ToBreakSpot:
                a.state = State.Idle;
                float end = a.professor ? h + R(0.2f, 0.5f) : Mathf.Min(periods[a.period].breakEnd - 0.03f, h + R(0.1f, 0.3f));
                if (a.path.Count > 0 && a.path[a.path.Count - 1] != cafeteriaDoor && !parkSpots.Contains(a.path[a.path.Count - 1]))
                    end = h + R(0.05f, 0.12f); // ida rápida (banheiro/bebedouro)
                a.idleUntil = Mathf.Max(h + 0.03f, end);
                break;
        }
    }

    void StartTrip(Agent a, int from, int to, Goal goal)
    {
        a.goal = goal;
        a.path = FindPath(from, to);
        if (a.path.Count == 0) a.path.Add(to);
        a.pathIdx = 0;
        a.t.localPosition = nodes[a.path[0]];
        a.state = State.Walking;
        Show(a, true);
    }

    void Leave(Agent a, int from)
    {
        if (a.car >= 0 && parking && parking.IsParked(a.car)) StartTrip(a, from, parking.stalls[a.car].navNode, Goal.ToCar);
        else StartTrip(a, from, entrances.Count > 0 ? entrances[_rng.Next(entrances.Count)] : from, Goal.ToExit);
    }

    void SetInside(Agent a, int door) { a.state = State.Inside; a.home = door; a.t.localPosition = nodes[door]; Show(a, false); }
    void SetAway(Agent a) { a.state = State.Away; Show(a, false); }
    void Show(Agent a, bool v) { foreach (var r in a.rends) if (r) r.enabled = v; }
    void Face(Agent a, float wobble) { a.t.localRotation *= Quaternion.Euler(0, wobble * 10f * Time.deltaTime, 0); }

    int NearNode(int n)
    {
        // nó próximo (alguns passos pela rede) para idas rápidas
        int cur = n;
        for (int s = 0; s < 6; s++)
        {
            int a0 = adjStart[cur], a1 = adjStart[cur + 1];
            if (a1 <= a0) break;
            cur = adj[a0 + _rng.Next(a1 - a0)];
        }
        return cur;
    }

    void Encounters(float h)
    {
        for (int i = 0; i < _agents.Count; i++)
        {
            var p = _agents[i];
            if (!p.professor || p.state != State.Walking) continue;
            for (int j = 0; j < _agents.Count; j++)
            {
                var s = _agents[j];
                if (s.professor || s.state != State.Walking) continue;
                if ((s.t.localPosition - p.t.localPosition).sqrMagnitude > (2.5f * M) * (2.5f * M)) continue;
                if (_rng.NextDouble() > 0.35) continue;
                float until = h + R(0.017f, 0.05f); // conversa de ~1 a 3 minutos (simulados)
                p.state = s.state = State.Talking;
                p.idleUntil = s.idleUntil = until;
                p.talkWith = j; s.talkWith = i;
                var d = p.t.localPosition - s.t.localPosition; d.y = 0;
                if (d.sqrMagnitude > 1e-12f)
                {
                    s.t.localRotation = Quaternion.LookRotation(d.normalized);
                    p.t.localRotation = Quaternion.LookRotation(-d.normalized);
                }
                break;
            }
        }
    }

    /// <summary>Há pedestre visível perto deste ponto (usado pelos carros nas faixas)?</summary>
    public bool PedestrianNear(Vector3 pos, float radius)
    {
        float r2 = radius * radius;
        foreach (var a in _agents)
        {
            if (a.state != State.Walking && a.state != State.Talking) continue;
            var d = a.t.localPosition - pos; d.y = 0;
            if (d.sqrMagnitude < r2) return true;
        }
        return false;
    }

    // ---------- A* na rede de caminhos ----------
    List<int> FindPath(int from, int to)
    {
        var result = new List<int>();
        int n = nodes.Count;
        if (from < 0 || to < 0 || from >= n || to >= n) return result;
        var g = new float[n]; var came = new int[n]; var closed = new bool[n];
        for (int i = 0; i < n; i++) { g[i] = float.MaxValue; came[i] = -1; }
        var open = new MinHeap();
        g[from] = 0; open.Push(from, Vector3.Distance(nodes[from], nodes[to]));
        while (open.Count > 0)
        {
            int cur = open.Pop();
            if (cur == to) break;
            if (closed[cur]) continue;
            closed[cur] = true;
            for (int k = adjStart[cur]; k < adjStart[cur + 1]; k++)
            {
                int nb = adj[k];
                if (closed[nb]) continue;
                float ng = g[cur] + Vector3.Distance(nodes[cur], nodes[nb]) * (nodeKind[nb] == 1 ? 1.3f : 1f);
                if (ng < g[nb]) { g[nb] = ng; came[nb] = cur; open.Push(nb, ng + Vector3.Distance(nodes[nb], nodes[to])); }
            }
        }
        if (came[to] < 0 && from != to) { result.Add(from); result.Add(to); return result; }
        for (int c = to; c >= 0; c = came[c]) { result.Add(c); if (c == from) break; }
        result.Reverse();
        return result;
    }

    class MinHeap
    {
        readonly List<(int id, float f)> h = new List<(int, float)>();
        public int Count => h.Count;
        public void Push(int id, float f)
        {
            h.Add((id, f)); int i = h.Count - 1;
            while (i > 0) { int p = (i - 1) / 2; if (h[p].f <= h[i].f) break; (h[p], h[i]) = (h[i], h[p]); i = p; }
        }
        public int Pop()
        {
            var top = h[0].id; var last = h[h.Count - 1]; h.RemoveAt(h.Count - 1);
            if (h.Count > 0)
            {
                h[0] = last; int i = 0;
                while (true)
                {
                    int l = i * 2 + 1, r = l + 1, m = i;
                    if (l < h.Count && h[l].f < h[m].f) m = l;
                    if (r < h.Count && h[r].f < h[m].f) m = r;
                    if (m == i) break;
                    (h[m], h[i]) = (h[i], h[m]); i = m;
                }
            }
            return top;
        }
    }
}
