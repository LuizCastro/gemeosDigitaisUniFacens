using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Faz os pedestres (Pessoa_Real_*) andarem: para cada um, sorteia um trajeto sobre calçadas/caminhos
/// (validado por raycast no Editor) e adiciona um PathFollower em modo ida-e-volta.
/// Menu: Gemeo Digital > Maquete > Gerar caminhos das pessoas
/// </summary>
public static class WalkerPathGenerator
{
    const float M = 0.0129f;             // 1 m real em unidades do modelo
    public static int Steps = 30;
    public static float StepMeters = 2.2f;
    public static float WalkSpeedMs = 1.3f;

    [MenuItem("Gemeo Digital/Maquete/Gerar caminhos das pessoas")]
    public static void Generate()
    {
        var modelGo = GameObject.Find("Modelo_Campus");
        if (!modelGo) return;
        var model = modelGo.transform;
        var people = model.Find("Pessoas");
        if (!people) { Debug.LogError("[WalkerPathGenerator] Gere as pessoas primeiro."); return; }

        var temp = new List<MeshCollider>();
        var triMap = new Dictionary<MeshCollider, int[]>();
        foreach (var r in model.GetComponentsInChildren<MeshRenderer>())
        {
            if (r.transform.IsChildOf(people) || r.name == "Arvores" || r.name == "Carros" || r.transform.parent?.name == "Transito") continue;
            var mf = r.GetComponent<MeshFilter>();
            if (!mf || !mf.sharedMesh) continue;
            var mc = r.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
            temp.Add(mc);
            var mesh = mf.sharedMesh;
            var map = new int[mesh.triangles.Length / 3];
            int t = 0;
            for (int s = 0; s < mesh.subMeshCount; s++)
                for (int i = 0; i < (int)mesh.GetIndexCount(s) / 3 && t < map.Length; i++) map[t++] = s;
            triMap[mc] = map;
        }
        Physics.SyncTransforms();

        var rng = new System.Random(17);
        float top = model.Find("Ground").GetComponent<MeshFilter>().sharedMesh.bounds.max.y + 1f;
        int count = 0;
        try
        {
            foreach (Transform p in people)
            {
                if (!p.name.StartsWith("Pessoa_Real")) continue;
                var pts = new List<Vector3> { p.localPosition };
                float heading = p.localEulerAngles.y;
                var cur = p.localPosition;
                float step = StepMeters * M;
                for (int s = 0; s < Steps; s++)
                {
                    bool moved = false;
                    foreach (float turn in new[] { 0f, 20f, -20f, 45f, -45f, 90f, -90f, 135f, -135f, 180f })
                    {
                        float h = heading + turn + (float)(rng.NextDouble() - 0.5) * 16f;
                        var dir = Quaternion.Euler(0, h, 0) * Vector3.forward;
                        var next = cur + dir * step;
                        var mid = cur + dir * step * 0.5f;
                        if (!Walk(model, next, top, temp, triMap, out var hitNext)) continue;
                        if (!Walk(model, mid, top, temp, triMap, out _)) continue;
                        cur = hitNext; heading = h; pts.Add(cur); moved = true; break;
                    }
                    if (!moved) break;
                }
                var f = p.GetComponent<PathFollower>() ?? p.gameObject.AddComponent<PathFollower>();
                f.points = pts;
                f.loop = false;
                f.speed = WalkSpeedMs * M * (0.85f + (float)rng.NextDouble() * 0.3f);
                f.startOffset = (float)rng.NextDouble();
                f.bobAmplitude = 0.04f * M * p.localScale.x / M;
                f.bobFrequency = 1.8f;
                f.turnSpeed = 270f;
                count++;
            }
        }
        finally { foreach (var c in temp) if (c) Object.DestroyImmediate(c); }

        EditorSceneManager.MarkSceneDirty(modelGo.scene);
        Debug.Log($"[WalkerPathGenerator] {count} pedestres com trajeto.");
    }

    static bool Walk(Transform model, Vector3 local, float top, List<MeshCollider> cols, Dictionary<MeshCollider, int[]> map, out Vector3 hit)
    {
        hit = local;
        if (!PeopleGenerator.Hit(model, local.x, local.z, top, cols, map, out var p, out string mat)) return false;
        if (!PeopleGenerator.Walkable.Contains(mat)) return false;
        hit = p;
        return true;
    }
}
