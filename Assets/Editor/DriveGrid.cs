using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Grade (vista de cima) das áreas onde carros podem andar: pista, estacionamentos e faixas.
/// Usada para traçar o caminho entre o anel viário, as vagas e a portaria.
/// Coordenadas: locais de Modelo_Campus.
/// </summary>
public class DriveGrid
{
    public const float Cell = 0.01f;
    float minX, minZ; int W, H;
    bool[,] drive; float[,] height; float[,] clearance;

    static readonly (string obj, string[] mats)[] Sources =
    {
        ("Pista1", new[] { "Pista", "Faixa", "Faixa2" }),
        ("Ground", new[] { "Pista", "Faixa3", "Calssada_Estacionamento", "Chao_Saida2" }),
    };

    public static DriveGrid Build(Transform model)
    {
        var g = new DriveGrid();
        var tris = new List<(Vector3 a, Vector3 b, Vector3 c)>();
        foreach (var (obj, names) in Sources)
        {
            var t = model.Find(obj); if (!t) continue;
            var mesh = t.GetComponent<MeshFilter>().sharedMesh; var v = mesh.vertices;
            var mats = t.GetComponent<MeshRenderer>().sharedMaterials;
            for (int s = 0; s < mats.Length && s < mesh.subMeshCount; s++)
            {
                if (!mats[s] || !names.Contains(mats[s].name)) continue;
                var idx = mesh.GetIndices(s);
                for (int i = 0; i < idx.Length; i += 3)
                {
                    Vector3 a = model.InverseTransformPoint(t.TransformPoint(v[idx[i]]));
                    Vector3 b = model.InverseTransformPoint(t.TransformPoint(v[idx[i + 1]]));
                    Vector3 c = model.InverseTransformPoint(t.TransformPoint(v[idx[i + 2]]));
                    if (Mathf.Abs(Vector3.Cross(b - a, c - a).normalized.y) < 0.7f) continue;
                    tris.Add((a, b, c));
                }
            }
        }
        g.minX = tris.Min(t => Mathf.Min(t.a.x, Mathf.Min(t.b.x, t.c.x))) - Cell;
        g.minZ = tris.Min(t => Mathf.Min(t.a.z, Mathf.Min(t.b.z, t.c.z))) - Cell;
        float maxX = tris.Max(t => Mathf.Max(t.a.x, Mathf.Max(t.b.x, t.c.x))) + Cell;
        float maxZ = tris.Max(t => Mathf.Max(t.a.z, Mathf.Max(t.b.z, t.c.z))) + Cell;
        g.W = Mathf.CeilToInt((maxX - g.minX) / Cell) + 1; g.H = Mathf.CeilToInt((maxZ - g.minZ) / Cell) + 1;
        g.drive = new bool[g.W, g.H]; g.height = new float[g.W, g.H];
        foreach (var t in tris)
        {
            int x0 = g.X(Mathf.Min(t.a.x, Mathf.Min(t.b.x, t.c.x))) - 1, x1 = g.X(Mathf.Max(t.a.x, Mathf.Max(t.b.x, t.c.x))) + 1;
            int z0 = g.Z(Mathf.Min(t.a.z, Mathf.Min(t.b.z, t.c.z))) - 1, z1 = g.Z(Mathf.Max(t.a.z, Mathf.Max(t.b.z, t.c.z))) + 1;
            for (int x = Mathf.Max(0, x0); x <= Mathf.Min(g.W - 1, x1); x++)
                for (int z = Mathf.Max(0, z0); z <= Mathf.Min(g.H - 1, z1); z++)
                    if (InTri(g.minX + x * Cell, g.minZ + z * Cell, t.a, t.b, t.c, out float y)) { g.drive[x, z] = true; g.height[x, z] = Mathf.Max(g.height[x, z], y); }
        }
        // distância até a borda (para preferir o meio da pista)
        g.clearance = new float[g.W, g.H];
        for (int x = 0; x < g.W; x++) for (int z = 0; z < g.H; z++)
        {
            if (!g.drive[x, z]) continue;
            int r = 0;
            while (r < 4 && g.Free(x - r - 1, z) && g.Free(x + r + 1, z) && g.Free(x, z - r - 1) && g.Free(x, z + r + 1)) r++;
            g.clearance[x, z] = r;
        }
        return g;
    }

    int X(float x) => Mathf.RoundToInt((x - minX) / Cell);
    int Z(float z) => Mathf.RoundToInt((z - minZ) / Cell);
    bool Free(int x, int z) => x >= 0 && z >= 0 && x < W && z < H && drive[x, z];
    Vector3 P(int x, int z) => new Vector3(minX + x * Cell, height[x, z] + 0.0003f, minZ + z * Cell);

    Vector2Int NearestFree(Vector3 p)
    {
        int cx = X(p.x), cz = Z(p.z);
        for (int r = 0; r < 30; r++)
            for (int dx = -r; dx <= r; dx++) for (int dz = -r; dz <= r; dz++)
                if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) == r && Free(cx + dx, cz + dz)) return new Vector2Int(cx + dx, cz + dz);
        return new Vector2Int(Mathf.Clamp(cx, 0, W - 1), Mathf.Clamp(cz, 0, H - 1));
    }

    /// <summary>Caminho dirigível entre dois pontos (A* na grade), simplificado e suavizado.</summary>
    public List<Vector3> FindPath(Vector3 from, Vector3 to)
    {
        var s = NearestFree(from); var e = NearestFree(to);
        var g = new Dictionary<Vector2Int, float> { [s] = 0 };
        var came = new Dictionary<Vector2Int, Vector2Int>();
        var open = new SortedSet<(float f, int id, Vector2Int p)>(Comparer<(float f, int id, Vector2Int p)>.Create((a, b) => a.f != b.f ? a.f.CompareTo(b.f) : a.id.CompareTo(b.id)));
        int uid = 0;
        open.Add((Vector2Int.Distance(s, e), uid++, s));
        var closed = new HashSet<Vector2Int>();
        var dirs = new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1), new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1) };
        bool found = false;
        while (open.Count > 0)
        {
            var cur = open.Min; open.Remove(cur);
            if (cur.p == e) { found = true; break; }
            if (!closed.Add(cur.p)) continue;
            foreach (var d in dirs)
            {
                var n = cur.p + d;
                if (!Free(n.x, n.y) || closed.Contains(n)) continue;
                float cost = d.magnitude * (1f + 0.6f * (4 - clearance[n.x, n.y]) / 4f); // prefere o meio da pista
                float ng = g[cur.p] + cost;
                if (g.TryGetValue(n, out float og) && og <= ng) continue;
                g[n] = ng; came[n] = cur.p;
                open.Add((ng + Vector2Int.Distance(n, e), uid++, n));
            }
        }
        var cells = new List<Vector2Int>();
        if (found) { for (var c = e; ; c = came[c]) { cells.Add(c); if (c == s) break; } cells.Reverse(); }
        else { cells.Add(s); cells.Add(e); }

        // simplifica (um ponto a cada ~4 células) e suaviza
        var pts = new List<Vector3>();
        for (int i = 0; i < cells.Count; i += 4) pts.Add(P(cells[i].x, cells[i].y));
        pts.Add(P(cells[cells.Count - 1].x, cells[cells.Count - 1].y));
        for (int it = 0; it < 2; it++)
            for (int i = 1; i < pts.Count - 1; i++) pts[i] = (pts[i - 1] + pts[i] * 2f + pts[i + 1]) * 0.25f;
        return pts;
    }

    static bool InTri(float px, float pz, Vector3 a, Vector3 b, Vector3 c, out float y)
    {
        y = 0;
        float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
        if (Mathf.Abs(d) < 1e-12f) return false;
        float l1 = ((b.z - c.z) * (px - c.x) + (c.x - b.x) * (pz - c.z)) / d;
        float l2 = ((c.z - a.z) * (px - c.x) + (a.x - c.x) * (pz - c.z)) / d;
        float l3 = 1 - l1 - l2;
        if (l1 < -1e-4f || l2 < -1e-4f || l3 < -1e-4f) return false;
        y = l1 * a.y + l2 * b.y + l3 * c.y;
        return true;
    }
}
