using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Gera a rede de caminhos para a rotina do campus (CampusLife):
/// grade de pontos sobre calçadas, caminhos do parque, estacionamentos e faixas de pedestre,
/// ligados aos vizinhos quando o trecho entre eles também é caminhável.
/// Marca as "portas" dos prédios (salas, cantina, biblioteca), portaria/estacionamentos e pontos do parque.
/// Menu: Gemeo Digital > Maquete > Gerar rotina do campus
/// </summary>
public static class CampusNavBuilder
{
    const float Spacing = 0.02f;   // ~1,5 m reais
    static readonly Dictionary<string, int> Kind = new Dictionary<string, int>
    {
        { "Calssada_Externa", 0 }, { "Chao_Saida2", 0 },
        { "Calssada_Estacionamento", 1 },
        { "Faixa", 2 }, { "Faixa2", 2 }, { "Faixa3", 2 },
        { "Calssada_Interno", 3 },
    };
    static readonly string[] Classrooms = { "Predio_A", "Predio_B", "Predio_C", "Predio_D", "Predio_E", "Predio_I", "Predio_J", "Predio_K", "Predio_L" };
    const string Cafeteria = "Predio_G", Library = "Predio_H";

    [MenuItem("Gemeo Digital/Maquete/Gerar rotina do campus")]
    public static void Build()
    {
        var modelGo = GameObject.Find("Modelo_Campus");
        if (!modelGo) return;
        var model = modelGo.transform;
        var people = model.Find("Pessoas");

        // colliders temporários
        var temp = new List<MeshCollider>();
        var triMap = new Dictionary<MeshCollider, int[]>();
        foreach (var r in model.GetComponentsInChildren<MeshRenderer>())
        {
            if ((people && r.transform.IsChildOf(people)) || r.name == "Arvores" || r.name == "Carros" || r.name == "Coberturas" || r.GetComponentInParent<TrafficController>() || r.GetComponentInParent<FootballMatch>()) continue;
            var mf = r.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
            var mc = r.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; temp.Add(mc);
            var mesh = mf.sharedMesh; var map = new int[mesh.triangles.Length / 3]; int t = 0;
            for (int s = 0; s < mesh.subMeshCount; s++) for (int i = 0; i < (int)mesh.GetIndexCount(s) / 3 && t < map.Length; i++) map[t++] = s;
            triMap[mc] = map;
        }
        Physics.SyncTransforms();

        var nodes = new List<Vector3>(); var kinds = new List<int>();
        var grid = new Dictionary<Vector2Int, int>();
        int edgeCount = 0;
        var adjList = new List<List<int>>();
        try
        {
            var gb = model.Find("Ground").GetComponent<MeshFilter>().sharedMesh.bounds;
            float top = gb.max.y + 1f;
            int nx = Mathf.CeilToInt(gb.size.x / Spacing), nz = Mathf.CeilToInt(gb.size.z / Spacing);
            for (int ix = 0; ix <= nx; ix++)
                for (int iz = 0; iz <= nz; iz++)
                {
                    float x = gb.min.x + ix * Spacing, z = gb.min.z + iz * Spacing;
                    if (!Walkable(model, x, z, top, temp, triMap, out var p, out int k)) continue;
                    grid[new Vector2Int(ix, iz)] = nodes.Count;
                    nodes.Add(p); kinds.Add(k); adjList.Add(new List<int>());
                }
            // arestas (8 vizinhos) se o ponto do meio também é caminhável
            var dirs = new[] { new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(1, -1) };
            foreach (var kv in grid)
                foreach (var d in dirs)
                {
                    if (!grid.TryGetValue(kv.Key + d, out int j)) continue;
                    int i = kv.Value;
                    var mid = (nodes[i] + nodes[j]) * 0.5f;
                    if (!Walkable(model, mid.x, mid.z, top, temp, triMap, out _, out _)) continue;
                    if (Mathf.Abs(nodes[i].y - nodes[j].y) > 0.02f) continue; // degrau/meio-fio alto
                    adjList[i].Add(j); adjList[j].Add(i); edgeCount++;
                }
        }
        finally { foreach (var c in temp) if (c) Object.DestroyImmediate(c); }

        // mantém só o maior componente conectado
        var comp = new int[nodes.Count]; for (int i = 0; i < comp.Length; i++) comp[i] = -1;
        int bestComp = -1, bestSize = 0, cid = 0;
        for (int s = 0; s < nodes.Count; s++)
        {
            if (comp[s] >= 0) continue;
            var q = new Queue<int>(); q.Enqueue(s); comp[s] = cid; int size = 0;
            while (q.Count > 0) { int c = q.Dequeue(); size++; foreach (var nb in adjList[c]) if (comp[nb] < 0) { comp[nb] = cid; q.Enqueue(nb); } }
            if (size > bestSize) { bestSize = size; bestComp = cid; }
            cid++;
        }
        var remap = new int[nodes.Count]; var fNodes = new List<Vector3>(); var fKinds = new List<int>();
        for (int i = 0; i < nodes.Count; i++) { if (comp[i] == bestComp) { remap[i] = fNodes.Count; fNodes.Add(nodes[i]); fKinds.Add(kinds[i]); } else remap[i] = -1; }
        var adjStart = new List<int>(); var adj = new List<int>();
        for (int i = 0; i < nodes.Count; i++)
        {
            if (remap[i] < 0) continue;
            adjStart.Add(adj.Count);
            foreach (var nb in adjList[i]) if (remap[nb] >= 0) adj.Add(remap[nb]);
        }
        adjStart.Add(adj.Count);

        // lugares
        int Nearest(Vector3 p, System.Func<int, bool> filter = null)
        {
            int best = -1; float bd = float.MaxValue;
            for (int i = 0; i < fNodes.Count; i++)
            {
                if (filter != null && !filter(i)) continue;
                float d = new Vector2(fNodes[i].x - p.x, fNodes[i].z - p.z).sqrMagnitude;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }
        int Door(string building)
        {
            var b = model.Find(building); if (!b) return -1;
            var bounds = b.GetComponent<Renderer>().bounds;
            var c = model.InverseTransformPoint(bounds.center);
            return Nearest(c, i => fKinds[i] != 1 && fKinds[i] != 2); // porta em calçada/caminho, não no estacionamento
        }

        var life = people.GetComponent<CampusLife>() ?? people.gameObject.AddComponent<CampusLife>();
        life.nodes = fNodes; life.nodeKind = fKinds; life.adjStart = adjStart; life.adj = adj;
        life.classroomDoors = Classrooms.Select(Door).Where(d => d >= 0).Distinct().ToList();
        life.cafeteriaDoor = Door(Cafeteria);
        life.libraryDoor = Door(Library);
        life.entrances = new List<int>();
        var portaria = model.Find("Predio_Entrada1");
        if (portaria) life.entrances.Add(Nearest(portaria.localPosition, i => fKinds[i] == 0));
        // pontos de estacionamento (entrada/saída de quem vem de carro)
        var lots = Enumerable.Range(0, fNodes.Count).Where(i => fKinds[i] == 1).ToList();
        var rng = new System.Random(9);
        for (int i = 0; i < 6 && lots.Count > 0; i++) life.entrances.Add(lots[rng.Next(lots.Count)]);
        var park = Enumerable.Range(0, fNodes.Count).Where(i => fKinds[i] == 3).ToList();
        life.parkSpots = Enumerable.Range(0, Mathf.Min(25, park.Count)).Select(_ => park[rng.Next(park.Count)]).Distinct().ToList();

        // vagas vivas: ponto onde o motorista desce/entra no carro
        var parkingT = model.Find("Estacionamento_Vivo");
        var parkingLife = parkingT ? parkingT.GetComponent<ParkingLife>() : null;
        life.parking = parkingLife;
        if (parkingLife)
        {
            foreach (var st in parkingLife.stalls) st.navNode = Nearest(st.parkedPos, i => fKinds[i] == 1 || fKinds[i] == 0);
            EditorUtility.SetDirty(parkingLife);
        }

        // pessoas controladas pela rotina (desliga o vai-e-vem simples)
        life.people = new List<Transform>();
        foreach (Transform p in people)
        {
            if (!p.name.StartsWith("Pessoa_Real")) continue;
            var f = p.GetComponent<PathFollower>(); if (f) Object.DestroyImmediate(f);
            life.people.Add(p);
        }

        // Faixas do trânsito = grupos conectados de pontos de faixa que ficam sobre o anel viário
        var traffic = Object.FindFirstObjectByType<TrafficController>();
        if (traffic && traffic.ring.Count > 0)
        {
            var seen = new bool[fNodes.Count];
            var cws = new List<Vector3>();
            for (int s = 0; s < fNodes.Count; s++)
            {
                if (seen[s] || fKinds[s] != 2) continue;
                var q = new Queue<int>(); q.Enqueue(s); seen[s] = true;
                Vector3 sum = Vector3.zero; int n = 0;
                while (q.Count > 0)
                {
                    int c = q.Dequeue(); sum += fNodes[c]; n++;
                    for (int k = adjStart[c]; k < adjStart[c + 1]; k++) { int nb = adj[k]; if (!seen[nb] && fKinds[nb] == 2) { seen[nb] = true; q.Enqueue(nb); } }
                }
                var center = sum / n;
                float best = traffic.ring.Min(r => new Vector2(r.x - center.x, r.z - center.z).sqrMagnitude);
                if (Mathf.Sqrt(best) < 0.06f) cws.Add(center);
            }
            traffic.crosswalks = cws;
            EditorUtility.SetDirty(traffic);
            Debug.Log($"[CampusNavBuilder] {cws.Count} faixas de pedestre no anel ligadas ao trânsito.");
        }

        EditorUtility.SetDirty(life);
        EditorSceneManager.MarkSceneDirty(modelGo.scene);
        Debug.Log($"[CampusNavBuilder] {fNodes.Count} pontos, {adj.Count / 2} ligações; salas={life.classroomDoors.Count}, entradas={life.entrances.Count}, parque={life.parkSpots.Count}, pessoas={life.people.Count}.");
    }

    // Considera todas as superfícies praticamente coincidentes no ponto (faixa de pedestre fica colada ao asfalto)
    // e dá prioridade às caminháveis, sobretudo à faixa.
    static bool Walkable(Transform model, float x, float z, float top, List<MeshCollider> cols, Dictionary<MeshCollider, int[]> map, out Vector3 local, out int kind)
    {
        kind = -1; local = default;
        var origin = model.TransformPoint(new Vector3(x, top, z));
        var hits = Physics.RaycastAll(origin, -model.up, 1000f);
        float nearest = float.MaxValue;
        foreach (var h in hits) if (h.collider is MeshCollider mc && map.ContainsKey(mc) && h.distance < nearest) nearest = h.distance;
        if (nearest == float.MaxValue) return false;
        float tol = 0.004f * model.lossyScale.y;
        int bestKind = -1; float bestPri = -1;
        foreach (var h in hits)
        {
            if (!(h.collider is MeshCollider mc) || !map.TryGetValue(mc, out var tris)) continue;
            if (h.distance > nearest + tol) continue;
            if (Vector3.Dot(h.normal, model.up) < 0.85f) continue;
            if (h.triangleIndex < 0 || h.triangleIndex >= tris.Length) continue;
            var mats = mc.GetComponent<MeshRenderer>().sharedMaterials;
            int sub = tris[h.triangleIndex];
            if (sub >= mats.Length || !mats[sub]) continue;
            if (!Kind.TryGetValue(mats[sub].name, out int k)) continue;
            float pri = k == 2 ? 2 : 1;
            if (pri > bestPri) { bestPri = pri; bestKind = k; local = model.InverseTransformPoint(h.point); }
        }
        kind = bestKind;
        return bestKind >= 0;
    }
}
