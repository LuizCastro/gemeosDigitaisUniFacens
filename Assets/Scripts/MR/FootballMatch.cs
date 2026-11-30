using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Partida de futebol simulada no campo da maquete (11 x 11).
/// Coordenadas locais do campo: x = comprimento (gols em ±goalLineX), z = largura, y = 0 no gramado.
/// - A bola é passada entre jogadores (com rolamento); às vezes há roubada ou chute a gol.
/// - Os 2 jogadores de cada time mais próximos da bola vão nela; os demais mantêm a formação,
///   que avança/recua acompanhando a bola.
/// </summary>
public class FootballMatch : MonoBehaviour
{
    [System.Serializable]
    public class Player
    {
        public Transform t;
        public int team;          // 0 ataca para +x, 1 ataca para -x
        public bool keeper;
        public Vector3 home;      // posição base na formação
        [HideInInspector] public Vector3 vel;
        [HideInInspector] public float phase;
    }

    public List<Player> players = new List<Player>();
    public Transform ball;
    [Tooltip("Metros reais por unidade local do campo")]
    public float metersPerUnit = 199f;
    public float goalLineX = 0.17f;
    public float touchLineZ = 0.118f;
    public float runSpeedMs = 6f;
    public float passSpeedMs = 15f;
    public float ballRadius = 0.0011f;

    int _holder = -1, _target = -1;
    Vector3 _ballFrom, _ballTo;
    float _flightT, _flightDur, _holdTimer;
    bool _shot;

    float U(float meters) => meters / metersPerUnit;

    void Start()
    {
        foreach (var p in players) { p.phase = Random.value * 10f; p.t.localPosition = p.home; }
        // saída de bola: jogador mais central do time 0
        _holder = NearestOfTeam(Vector3.zero, 0, true);
        _holdTimer = 1.5f;
    }

    void Update()
    {
        float dt = Time.deltaTime * PathFollower.GlobalSpeed;
        UpdateBall(dt);
        UpdatePlayers(dt);
    }

    void UpdateBall(float dt)
    {
        if (_target >= 0)
        {
            // bola em trânsito (passe ou chute)
            _flightT += dt;
            float k = Mathf.Clamp01(_flightT / _flightDur);
            var pos = Vector3.Lerp(_ballFrom, _ballTo, k);
            float dist = Vector3.Distance(_ballFrom, _ballTo);
            pos.y = ballRadius + Mathf.Sin(k * Mathf.PI) * dist * (dist > U(25f) ? 0.18f : 0.03f);
            Roll(pos - ball.localPosition);
            ball.localPosition = pos;
            if (k >= 1f)
            {
                _holder = _target; _target = -1;
                _holdTimer = Random.Range(0.6f, 2.2f);
                if (_shot) { _shot = false; _holdTimer = 2f; } // tiro de meta: goleiro segura
            }
            return;
        }
        if (_holder < 0) return;

        // jogador conduz a bola um pouco à frente do pé
        var h = players[_holder];
        var fwd = h.t.localRotation * Vector3.forward;
        var target = h.t.localPosition + fwd * U(0.6f);
        target.y = ballRadius;
        Roll(target - ball.localPosition);
        ball.localPosition = target;

        _holdTimer -= dt;
        if (_holdTimer <= 0f) Kick(h);
    }

    void Kick(Player h)
    {
        float attackDir = h.team == 0 ? 1f : -1f;
        float distToGoal = Mathf.Abs(attackDir * goalLineX - h.t.localPosition.x);
        int receiver;
        if (!h.keeper && distToGoal < U(22f) && Random.value < 0.5f)
        {
            // chute a gol -> o goleiro adversário fica com a bola
            receiver = KeeperOf(1 - h.team);
            _shot = true;
            _ballTo = new Vector3(attackDir * goalLineX, 0, Random.Range(-U(3f), U(3f)));
        }
        else if (Random.value < 0.18f)
        {
            receiver = NearestOfTeam(ball.localPosition, 1 - h.team, false); // roubada / passe errado
            _ballTo = players[receiver].t.localPosition;
        }
        else
        {
            receiver = PickTeammate(h, attackDir);
            _ballTo = players[receiver].t.localPosition + players[receiver].vel * 0.5f;
        }
        _ballFrom = ball.localPosition;
        _ballTo.x = Mathf.Clamp(_ballTo.x, -goalLineX, goalLineX);
        _ballTo.z = Mathf.Clamp(_ballTo.z, -touchLineZ, touchLineZ);
        _ballTo.y = ballRadius;
        _target = receiver; _holder = -1;
        _flightT = 0f;
        _flightDur = Mathf.Max(0.25f, Vector3.Distance(_ballFrom, _ballTo) / U(passSpeedMs));
    }

    int PickTeammate(Player h, float attackDir)
    {
        int best = -1; float bestScore = float.MinValue;
        for (int i = 0; i < players.Count; i++)
        {
            var p = players[i];
            if (p == h || p.team != h.team || p.keeper) continue;
            float d = Vector3.Distance(p.t.localPosition, h.t.localPosition);
            if (d < U(6f) || d > U(40f)) continue;
            float advance = (p.t.localPosition.x - h.t.localPosition.x) * attackDir;
            float score = advance * 2f - d * 0.5f + Random.Range(-U(12f), U(12f));
            if (score > bestScore) { bestScore = score; best = i; }
        }
        return best >= 0 ? best : NearestOfTeam(h.t.localPosition, h.team, true, h);
    }

    void UpdatePlayers(float dt)
    {
        var ballPos = ball.localPosition;
        // formação acompanha a bola (avança/recua)
        float shift = Mathf.Clamp(ballPos.x * 0.45f, -goalLineX * 0.45f, goalLineX * 0.45f);
        var chasers = new HashSet<int>();
        for (int team = 0; team < 2; team++)
        {
            var near = new List<int>();
            for (int i = 0; i < players.Count; i++) if (players[i].team == team && !players[i].keeper) near.Add(i);
            near.Sort((a, b) => (players[a].t.localPosition - ballPos).sqrMagnitude.CompareTo((players[b].t.localPosition - ballPos).sqrMagnitude));
            for (int i = 0; i < Mathf.Min(2, near.Count); i++) chasers.Add(near[i]);
        }

        for (int i = 0; i < players.Count; i++)
        {
            var p = players[i];
            Vector3 target;
            if (i == _holder)
            {
                // conduz em direção ao gol adversário
                float dir = p.team == 0 ? 1f : -1f;
                target = p.t.localPosition + new Vector3(dir * U(6f), 0, Mathf.Sin(Time.time + p.phase) * U(3f));
            }
            else if (p.keeper)
            {
                float gx = p.team == 0 ? -goalLineX + U(2f) : goalLineX - U(2f);
                target = new Vector3(gx, 0, Mathf.Clamp(ballPos.z * 0.35f, -U(3.5f), U(3.5f)));
            }
            else if (i == _target) target = _ballTo;
            else if (chasers.Contains(i)) target = ballPos;
            else
            {
                var wobble = new Vector3(Mathf.Sin(Time.time * 0.4f + p.phase), 0, Mathf.Cos(Time.time * 0.3f + p.phase * 1.7f)) * U(3f);
                target = p.home + new Vector3(shift, 0, (ballPos.z - p.home.z) * 0.2f) + wobble;
            }
            target.x = Mathf.Clamp(target.x, -goalLineX - U(1f), goalLineX + U(1f));
            target.z = Mathf.Clamp(target.z, -touchLineZ - U(1f), touchLineZ + U(1f));
            target.y = 0f;

            var to = target - p.t.localPosition; to.y = 0;
            float maxSpeed = U(runSpeedMs) * (chasers.Contains(i) || i == _target ? 1f : 0.55f);
            var desired = to.magnitude > U(0.8f) ? to.normalized * maxSpeed : Vector3.zero;
            p.vel = Vector3.MoveTowards(p.vel, desired, U(8f) * dt);
            var pos = p.t.localPosition + p.vel * dt;
            float moving = p.vel.magnitude / Mathf.Max(1e-6f, U(runSpeedMs));
            pos.y = Mathf.Abs(Mathf.Sin((Time.time + p.phase) * 9f)) * U(0.08f) * moving;
            p.t.localPosition = pos;

            var look = p.vel.sqrMagnitude > 1e-10f ? p.vel : (ballPos - p.t.localPosition);
            look.y = 0;
            if (look.sqrMagnitude > 1e-12f)
                p.t.localRotation = Quaternion.RotateTowards(p.t.localRotation, Quaternion.LookRotation(look.normalized), 540f * dt);
        }
    }

    void Roll(Vector3 delta)
    {
        delta.y = 0;
        float d = delta.magnitude;
        if (d < 1e-7f) return;
        var axis = Vector3.Cross(Vector3.up, delta / d);
        ball.Rotate(axis, d / ballRadius * Mathf.Rad2Deg, Space.Self);
    }

    int NearestOfTeam(Vector3 pos, int team, bool excludeKeeper, Player exclude = null)
    {
        int best = -1; float bd = float.MaxValue;
        for (int i = 0; i < players.Count; i++)
        {
            var p = players[i];
            if (p.team != team || p == exclude || (excludeKeeper && p.keeper)) continue;
            float d = (p.t.localPosition - pos).sqrMagnitude;
            if (d < bd) { bd = d; best = i; }
        }
        return best;
    }

    int KeeperOf(int team)
    {
        for (int i = 0; i < players.Count; i++) if (players[i].team == team && players[i].keeper) return i;
        return NearestOfTeam(Vector3.zero, team, false);
    }
}
