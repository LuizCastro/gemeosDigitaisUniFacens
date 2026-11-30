using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Carros circulando no anel viário (sentido único: entra pela portaria e vira à direita).
/// 1) Rasteriza a pista vista de cima; 2) a partir do centro do parque central, lança raios em 360°
///    e pega a primeira faixa contínua de asfalto (o anel) -> linha central; 3) define o sentido;
/// 4) cria carros (modelos CC0 da Rgsdev) com PathFollower.
/// Menu: Gemeo Digital > Maquete > Gerar trânsito
/// </summary>
public static class TrafficGenerator
{
    public static int CarCount = 10;
    public static float SpeedKmh = 20f;
    const float M = 0.0129f;                 // 1 metro real em unidades do modelo
    const float Cell = 0.008f;               // resolução da grade (unidades do modelo)
    const string MeshFolder = "Assets/Models/Maquete/Veiculos";

    [MenuItem("Gemeo Digital/Maquete/Gerar trânsito")]
    public static void Generate()
    {
        var modelGo = GameObject.Find("Modelo_Campus");
        if (!modelGo) { Debug.LogError("[TrafficGenerator] Modelo_Campus não encontrado."); return; }
        var model = modelGo.transform;
        var old = model.Find("Transito");
        if (old) Object.DestroyImmediate(old.gameObject);

        var ring = ComputeRing(model, out Vector3 center);
        if (ring.Count < 20) { Debug.LogError("[TrafficGenerator] Não consegui traçar o anel viário."); return; }

        // Sentido: quem entra pela portaria (Predio_Entrada1) em direção ao centro vira à direita
        var entrance = model.Find("Predio_Entrada1").localPosition;
        var d = new Vector3(center.x - entrance.x, 0, center.z - entrance.z).normalized;
        var right = new Vector3(d.z, 0, -d.x);
        int k = 0; float best = float.MaxValue;
        for (int i = 0; i < ring.Count; i++) { float dd = (ring[i] - entrance).sqrMagnitude; if (dd < best) { best = dd; k = i; } }
        var tan = ring[(k + 1) % ring.Count] - ring[k];
        if (Vector3.Dot(tan, right) < 0) ring.Reverse();

        // Carros
        var root = new GameObject("Transito").transform;
        root.SetParent(model, false);
        var vehicles = CarGenerator.LoadVehicles(out var lengths);
        if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder("Assets/Models/Maquete", "Veiculos");
        var rng = new System.Random(5);
        float speed = SpeedKmh / 3.6f * M;
        var ctrl = root.gameObject.AddComponent<TrafficController>();
        ctrl.ring = new List<Vector3>(ring);
        ctrl.speed = speed;
        ctrl.carLength = CarGenerator.CarLength;
        ctrl.crosswalks = CrosswalksOnRing(model, ring);
        var beamMesh = BeamMesh();
        var beamMat = BeamMaterial();
        for (int i = 0; i < CarCount; i++)
        {
            int v = Pick(rng);
            int color = rng.Next(CarGenerator.BodyColors.Length);
            var mesh = BakeCar(vehicles[v], lengths[v], v, color, out var mats);
            if (!mesh) continue;
            var car = new GameObject("Carro_" + i);
            car.transform.SetParent(root, false);
            car.AddComponent<MeshFilter>().sharedMesh = mesh;
            car.AddComponent<MeshRenderer>().sharedMaterials = mats;
            // facho dos faróis projetado na pista (aparece à noite)
            var beam = new GameObject("Facho_Farol");
            beam.transform.SetParent(car.transform, false);
            beam.AddComponent<MeshFilter>().sharedMesh = beamMesh;
            var br = beam.AddComponent<MeshRenderer>();
            br.sharedMaterial = beamMat;
            br.shadowCastingMode = ShadowCastingMode.Off;
            br.receiveShadows = false;
            ctrl.cars.Add(car.transform);
            ctrl.carStart.Add((i + (float)rng.NextDouble() * 0.3f) / CarCount);
        }

        // liga os faróis ao ciclo dia/noite
        var dn = Object.FindFirstObjectByType<DayNightController>();
        if (dn)
        {
            dn.carHeadlights = CarGenerator.Mat("Carro_Farol_Transito", "F2F4F7", 0.8f);
            dn.carTaillights = CarGenerator.Mat("Carro_Lanterna_Transito", "8A0C0C", 0.6f);
            dn.carBeam = beamMat;
            EditorUtility.SetDirty(dn);
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(modelGo.scene);
        Debug.Log($"[TrafficGenerator] Anel com {ring.Count} pontos; {CarCount} carros a {SpeedKmh} km/h.");
    }

    /// <summary>Centros das faixas de pedestre que cruzam o anel (projetados na linha central).</summary>
    static List<Vector3> CrosswalksOnRing(Transform model, List<Vector3> ring)
    {
        var pts = new List<Vector3>();
        foreach (var (obj, names) in new[] { ("Pista1", new[] { "Faixa", "Faixa2" }), ("Ground", new[] { "Faixa3" }) })
        {
            var t = model.Find(obj); if (!t) continue;
            var mesh = t.GetComponent<MeshFilter>().sharedMesh; var v = mesh.vertices;
            var mats = t.GetComponent<MeshRenderer>().sharedMaterials;
            for (int s = 0; s < mats.Length && s < mesh.subMeshCount; s++)
            {
                if (!mats[s] || !names.Contains(mats[s].name)) continue;
                foreach (var i in new HashSet<int>(mesh.GetIndices(s))) pts.Add(model.InverseTransformPoint(t.TransformPoint(v[i])));
            }
        }
        // agrupa listras próximas em uma faixa só
        var centers = new List<Vector3>(); var counts = new List<int>();
        foreach (var p in pts)
        {
            int k = -1;
            for (int c = 0; c < centers.Count; c++) if (new Vector2(centers[c].x - p.x, centers[c].z - p.z).magnitude < 0.11f) { k = c; break; }
            if (k < 0) { centers.Add(p); counts.Add(1); }
            else { centers[k] = (centers[k] * counts[k] + p) / (counts[k] + 1); counts[k]++; }
        }
        // só as que ficam sobre o anel
        var result = new List<Vector3>();
        foreach (var c in centers)
        {
            float best = float.MaxValue; Vector3 bp = c;
            foreach (var r in ring) { float d = new Vector2(r.x - c.x, r.z - c.z).sqrMagnitude; if (d < best) { best = d; bp = r; } }
            if (Mathf.Sqrt(best) < 0.06f) result.Add(new Vector3(c.x, bp.y, c.z));
        }
        return result;
    }

    // Facho de luz no chão à frente do carro (trapézio com degradê de transparência)
    static Mesh BeamMesh()
    {
        string path = MeshFolder + "/Facho_Farol.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing) return existing;
        float L = CarGenerator.CarLength, y = 0.03f * M;
        float z0 = L * 0.5f, z1 = L * 0.5f + 9f * M, w0 = 0.85f * M, w1 = 2.6f * M;
        var mesh = new Mesh { name = "Facho_Farol" };
        mesh.vertices = new[] { new Vector3(-w0, y, z0), new Vector3(w0, y, z0), new Vector3(w1, y, z1), new Vector3(-w1, y, z1) };
        mesh.colors = new[] { Color.white, Color.white, new Color(1, 1, 1, 0), new Color(1, 1, 1, 0) };
        mesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
        mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
        mesh.triangles = new[] { 0, 3, 2, 0, 2, 1 };
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    static Material BeamMaterial()
    {
        string path = "Assets/Models/Maquete/Materials/Carro_Facho_Farol.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        m.SetFloat("_Surface", 1);
        m.SetFloat("_Blend", 2); // aditivo
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.One);
        m.SetFloat("_ZWrite", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = 3000;
        m.SetColor("_BaseColor", new Color(1f, 0.93f, 0.75f, 0f));
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    internal static int Pick(System.Random rng)
    {
        double r = rng.NextDouble(), acc = 0;
        for (int i = 0; i < CarGenerator.VehicleModels.Length; i++) { acc += CarGenerator.VehicleModels[i].weight; if (r <= acc) return i; }
        return 0;
    }

    /// <summary>Linha central do anel viário, em coordenadas locais de Modelo_Campus.</summary>
    public static List<Vector3> ComputeRing(Transform model, out Vector3 center)
    {
        // --- triângulos de pista (asfalto + faixas de pedestre) ---
        var tris = new List<(Vector3 a, Vector3 b, Vector3 c)>();
        void Collect(string obj, params string[] matNames)
        {
            var t = model.Find(obj); if (!t) return;
            var mesh = t.GetComponent<MeshFilter>().sharedMesh; var v = mesh.vertices;
            var mats = t.GetComponent<MeshRenderer>().sharedMaterials;
            for (int s = 0; s < mats.Length && s < mesh.subMeshCount; s++)
            {
                if (!mats[s] || !matNames.Contains(mats[s].name)) continue;
                var idx = mesh.GetIndices(s);
                for (int i = 0; i < idx.Length; i += 3)
                {
                    Vector3 a = model.InverseTransformPoint(t.TransformPoint(v[idx[i]]));
                    Vector3 b = model.InverseTransformPoint(t.TransformPoint(v[idx[i + 1]]));
                    Vector3 c = model.InverseTransformPoint(t.TransformPoint(v[idx[i + 2]]));
                    if (Vector3.Cross(b - a, c - a).normalized.y < 0.5f && Vector3.Cross(b - a, c - a).normalized.y > -0.5f) continue; // só faces horizontais
                    tris.Add((a, b, c));
                }
            }
        }
        Collect("Pista1", "Pista", "Faixa", "Faixa2");
        Collect("Ground", "Pista");

        float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
        foreach (var t in tris) foreach (var p in new[] { t.a, t.b, t.c }) { minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z); }
        int W = Mathf.CeilToInt((maxX - minX) / Cell) + 1, H = Mathf.CeilToInt((maxZ - minZ) / Cell) + 1;
        var road = new bool[W, H]; var height = new float[W, H];
        foreach (var t in tris)
        {
            int x0 = Mathf.FloorToInt((Mathf.Min(t.a.x, Mathf.Min(t.b.x, t.c.x)) - minX) / Cell), x1 = Mathf.CeilToInt((Mathf.Max(t.a.x, Mathf.Max(t.b.x, t.c.x)) - minX) / Cell);
            int z0 = Mathf.FloorToInt((Mathf.Min(t.a.z, Mathf.Min(t.b.z, t.c.z)) - minZ) / Cell), z1 = Mathf.CeilToInt((Mathf.Max(t.a.z, Mathf.Max(t.b.z, t.c.z)) - minZ) / Cell);
            for (int x = Mathf.Max(0, x0); x <= Mathf.Min(W - 1, x1); x++)
                for (int z = Mathf.Max(0, z0); z <= Mathf.Min(H - 1, z1); z++)
                {
                    var p = new Vector2(minX + x * Cell, minZ + z * Cell);
                    if (InTri(p, t.a, t.b, t.c, out float y)) { road[x, z] = true; height[x, z] = Mathf.Max(height[x, z], y); }
                }
        }
        bool IsRoad(float px, float pz, out float y)
        {
            int x = Mathf.RoundToInt((px - minX) / Cell), z = Mathf.RoundToInt((pz - minZ) / Cell);
            y = 0;
            if (x < 0 || z < 0 || x >= W || z >= H) return false;
            y = height[x, z];
            return road[x, z];
        }

        // --- centro: meio do parque central (gramado envolvido pelo anel) ---
        center = CentralLawnCenter(model);

        // --- raios em 360°: primeira faixa contínua de asfalto ---
        var radii = new List<(float ang, float r, float w, float y)>();
        for (int a = 0; a < 360; a += 2)
        {
            float ang = a * Mathf.Deg2Rad;
            var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
            float rin = -1, rout = -1, ySum = 0; int yN = 0, gap = 0;
            for (float r = 0.05f; r < 3.5f; r += Cell * 0.5f)
            {
                bool on = IsRoad(center.x + dir.x * r, center.z + dir.y * r, out float y);
                if (rin < 0) { if (on) { rin = r; ySum += y; yN++; } }
                else
                {
                    if (on) { gap = 0; rout = r; ySum += y; yN++; }
                    else if (++gap > 4) break; // tolera pequenas falhas
                }
            }
            if (rin > 0 && rout > rin) radii.Add((ang, (rin + rout) * 0.5f, rout - rin, ySum / Mathf.Max(1, yN)));
        }
        if (radii.Count < 20) return new List<Vector3>();

        // largura típica; em cruzamentos a faixa fica larga demais -> usa a mediana dos vizinhos
        float medW = radii.Select(r => r.w).OrderBy(x => x).ElementAt(radii.Count / 2);
        var clean = new List<(float ang, float r, float y)>();
        for (int i = 0; i < radii.Count; i++)
        {
            if (radii[i].w > medW * 1.8f) continue;
            clean.Add((radii[i].ang, radii[i].r, radii[i].y));
        }
        // suaviza o raio (média móvel circular)
        var pts = new List<Vector3>();
        for (int i = 0; i < clean.Count; i++)
        {
            float rs = 0, ys = 0; int n = 0;
            for (int j = -3; j <= 3; j++) { var c = clean[(i + j + clean.Count) % clean.Count]; rs += c.r; ys += c.y; n++; }
            float r = rs / n, y = ys / n;
            pts.Add(new Vector3(center.x + Mathf.Cos(clean[i].ang) * r, y + 0.0005f, center.z + Mathf.Sin(clean[i].ang) * r));
        }
        return pts;
    }

    static Vector3 CentralLawnCenter(Transform model)
    {
        var ground = model.Find("Ground");
        var mesh = ground.GetComponent<MeshFilter>().sharedMesh; var v = mesh.vertices;
        var mats = ground.GetComponent<MeshRenderer>().sharedMaterials;
        int s = System.Array.FindIndex(mats, m => m && m.name == "GramadoCentral");
        Vector3 c = Vector3.zero; int n = 0;
        if (s >= 0) foreach (var i in new HashSet<int>(mesh.GetIndices(s))) { c += v[i]; n++; }
        return n > 0 ? c / n : Vector3.zero;
    }

    static bool InTri(Vector2 p, Vector3 a, Vector3 b, Vector3 c, out float y)
    {
        y = 0;
        Vector2 A = new Vector2(a.x, a.z), B = new Vector2(b.x, b.z), C = new Vector2(c.x, c.z);
        float d = (B.y - C.y) * (A.x - C.x) + (C.x - B.x) * (A.y - C.y);
        if (Mathf.Abs(d) < 1e-12f) return false;
        float l1 = ((B.y - C.y) * (p.x - C.x) + (C.x - B.x) * (p.y - C.y)) / d;
        float l2 = ((C.y - A.y) * (p.x - C.x) + (A.x - C.x) * (p.y - C.y)) / d;
        float l3 = 1 - l1 - l2;
        if (l1 < -1e-4f || l2 < -1e-4f || l3 < -1e-4f) return false;
        y = l1 * a.y + l2 * b.y + l3 * c.y;
        return true;
    }

    /// <summary>Cria (ou reaproveita) a malha de um carro: modelo v com a cor de lataria escolhida.</summary>
    internal static Mesh BakeCar(List<CarGenerator.PartMesh> parts, float length, int v, int color, out Material[] mats)
    {
        mats = null;
        if (parts == null || parts.Count == 0 || length <= 0) return null;
        string path = $"{MeshFolder}/Carro_{CarGenerator.VehicleModels[v].file}_{CarGenerator.BodyColors[color].name}.asset";
        float scale = CarGenerator.CarLength / length;

        // frente do modelo: lado onde estão os faróis -> deve apontar para +Z
        float headZ = 0; int hn = 0;
        foreach (var p in parts.Where(p => p.category == (int)CarGenerator.Part.HeadLight))
        {
            var sm = p.mesh.GetSubMesh(p.sub);
            var verts = p.mesh.vertices;
            var idx = p.mesh.GetIndices(p.sub);
            foreach (var i in idx.Take(30)) { headZ += p.local.MultiplyPoint3x4(verts[i]).z; hn++; }
        }
        var flip = hn > 0 && headZ / hn < 0 ? Matrix4x4.Rotate(Quaternion.Euler(0, 180, 0)) : Matrix4x4.identity;
        var trs = Matrix4x4.Scale(Vector3.one * scale) * flip;

        var groups = new Dictionary<int, List<CombineInstance>>();
        foreach (var p in parts)
        {
            int key = p.category; // -1 = lataria
            if (!groups.TryGetValue(key, out var l)) groups[key] = l = new List<CombineInstance>();
            l.Add(new CombineInstance { mesh = p.mesh, subMeshIndex = p.sub, transform = trs * p.local });
        }
        var subs = new List<CombineInstance>(); var matList = new List<Material>();
        foreach (var kv in groups.OrderBy(k => k.Key))
        {
            var gm = new Mesh { indexFormat = IndexFormat.UInt32 };
            gm.CombineMeshes(kv.Value.ToArray(), true, true);
            subs.Add(new CombineInstance { mesh = gm, transform = Matrix4x4.identity });
            Material mat;
            if (kv.Key < 0) mat = CarGenerator.Mat(CarGenerator.BodyColors[color].name, CarGenerator.BodyColors[color].hex, 0.6f);
            else if (kv.Key == (int)CarGenerator.Part.HeadLight) mat = CarGenerator.Mat("Carro_Farol_Transito", "F2F4F7", 0.8f);   // acende à noite
            else if (kv.Key == (int)CarGenerator.Part.RearLight) mat = CarGenerator.Mat("Carro_Lanterna_Transito", "8A0C0C", 0.6f); // acende à noite
            else mat = CarGenerator.Mat(CarGenerator.PartMats[kv.Key].name, CarGenerator.PartMats[kv.Key].hex, CarGenerator.PartMats[kv.Key].smooth);
            matList.Add(mat);
        }
        var mesh = new Mesh { name = System.IO.Path.GetFileNameWithoutExtension(path) };
        mesh.CombineMeshes(subs.ToArray(), false, false);
        mesh.RecalculateBounds();
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing) { existing.Clear(); EditorUtility.CopySerialized(mesh, existing); mesh = existing; }
        else AssetDatabase.CreateAsset(mesh, path);
        mats = matList.ToArray();
        return mesh;
    }
}
