using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Cria as vagas "vivas" (ParkingLife): para cada vaga reservada pelo CarGenerator,
/// um carro próprio e os trajetos dirigíveis de chegada (portaria -> anel -> vaga)
/// e de saída (ré para fora da vaga -> anel -> portaria), respeitando o sentido único do anel.
/// </summary>
public static class DynamicParkingBuilder
{
    const float M = 0.0129f;

    public static void Build(Transform model, List<(Vector3 pos, Vector2 dir, float gap, int color)> stalls)
    {
        var old = model.Find("Estacionamento_Vivo");
        if (old) Object.DestroyImmediate(old.gameObject);
        if (stalls.Count == 0) return;

        var root = new GameObject("Estacionamento_Vivo").transform;
        root.SetParent(model, false);
        var life = root.gameObject.AddComponent<ParkingLife>();
        life.speed = 11f / 3.6f * M;

        // anel viário (mesmo do trânsito) e sentido de circulação
        var traffic = Object.FindFirstObjectByType<TrafficController>();
        List<Vector3> ring = traffic && traffic.ring.Count > 0 ? traffic.ring : TrafficGenerator.ComputeRing(model, out _);
        var grid = DriveGrid.Build(model);

        // portaria: ponto de fora (avenida) e ponto do anel mais próximo
        var portaria = model.Find("Predio_Entrada1").localPosition;
        Vector3 ringCenter = Vector3.zero; foreach (var r in ring) ringCenter += r; ringCenter /= ring.Count;
        var outward = new Vector3(portaria.x - ringCenter.x, 0, portaria.z - ringCenter.z).normalized;
        var outside = portaria + outward * 0.12f;
        int gateIdx = NearestRing(ring, portaria);

        var vehicles = CarGenerator.LoadVehicles(out var lengths);
        var rng = new System.Random(21);
        int n = 0;
        foreach (var s in stalls)
        {
            int v = TrafficGenerator.Pick(rng);
            var mesh = TrafficGenerator.BakeCar(vehicles[v], lengths[v], v, s.color, out var mats);
            if (!mesh) continue;
            var car = new GameObject("CarroVivo_" + n);
            car.transform.SetParent(root, false);
            car.AddComponent<MeshFilter>().sharedMesh = mesh;
            car.AddComponent<MeshRenderer>().sharedMaterials = mats;

            var dir = new Vector3(s.dir.x, 0, s.dir.y).normalized;   // para onde a frente aponta na vaga
            var parked = s.pos;
            var aisle = parked + dir * CarGenerator.CarLength * 1.1f; // ponto no corredor, em frente à vaga
            int accessIdx = NearestRing(ring, parked);

            // chegada: avenida -> portaria -> anel (sentido único) -> corredor -> vaga (entra de frente)
            var inPath = new List<Vector3>();
            inPath.AddRange(grid.FindPath(outside, ring[gateIdx]));
            inPath.AddRange(RingForward(ring, gateIdx, accessIdx));
            inPath.AddRange(grid.FindPath(ring[accessIdx], aisle));
            inPath.Add(parked);

            // saída: ré até o corredor -> anel -> portaria -> avenida
            var outPath = new List<Vector3> { parked, aisle };
            int exitIdx = NearestRing(ring, aisle);
            outPath.AddRange(grid.FindPath(aisle, ring[exitIdx]));
            outPath.AddRange(RingForward(ring, exitIdx, gateIdx));
            outPath.AddRange(grid.FindPath(ring[gateIdx], outside));

            life.stalls.Add(new ParkingLife.Stall
            {
                car = car.transform,
                parkedPos = parked,
                parkedRot = Quaternion.LookRotation(-dir, Vector3.up), // entra de frente na vaga; sai de ré
                inPath = Dedup(inPath),
                outPath = Dedup(outPath),
                reversePoints = 2,
            });
            car.SetActive(false);
            n++;
        }
        EditorUtility.SetDirty(life);
        Debug.Log($"[DynamicParkingBuilder] {n} vagas vivas criadas.");
    }

    static int NearestRing(List<Vector3> ring, Vector3 p)
    {
        int best = 0; float bd = float.MaxValue;
        for (int i = 0; i < ring.Count; i++) { float d = new Vector2(ring[i].x - p.x, ring[i].z - p.z).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
        return best;
    }

    // percorre o anel no sentido de circulação (ordem da lista) de a até b
    static List<Vector3> RingForward(List<Vector3> ring, int a, int b)
    {
        var l = new List<Vector3>();
        for (int i = a; ; i = (i + 1) % ring.Count) { l.Add(ring[i]); if (i == b || l.Count > ring.Count) break; }
        return l;
    }

    static List<Vector3> Dedup(List<Vector3> p)
    {
        var r = new List<Vector3>();
        foreach (var q in p) if (r.Count == 0 || (r[r.Count - 1] - q).sqrMagnitude > 1e-8f) r.Add(q);
        return r;
    }
}
