using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Cria a partida de futebol animada (11 x 11) no campo da maquete: jogadores, bola e o FootballMatch.
/// Menu: Gemeo Digital > Maquete > Gerar partida de futebol
/// </summary>
public static class FootballGenerator
{
    const string Folder = "Assets/Models/Maquete/Futebol";
    const float M = 0.0129f;               // 1 m real em unidades do modelo
    static readonly string[] SkinHex = { "F1C27D", "C68642", "8D5524", "E0AC69" };

    // kit: camisa, calção, meião
    static readonly (string name, string shirt, string shorts, string socks)[] Kits =
    {
        ("TimeVermelho", "C8382C", "F2F2F2", "C8382C"),
        ("TimeAzul", "2462B0", "1E2A44", "F2F2F2"),
        ("GoleiroVermelho", "E8B33A", "1F1F1F", "E8B33A"),
        ("GoleiroAzul", "3C9D5A", "1F1F1F", "3C9D5A"),
    };

    [MenuItem("Gemeo Digital/Maquete/Gerar partida de futebol")]
    public static void Generate()
    {
        var model = GameObject.Find("Modelo_Campus")?.transform;
        var campo = model ? model.Find("Campo_de_Futebol") : null;
        if (!campo) { Debug.LogError("[FootballGenerator] Campo_de_Futebol não encontrado."); return; }
        var old = campo.Find("Partida");
        if (old) Object.DestroyImmediate(old.gameObject);
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Models/Maquete", "Futebol");

        float campoScale = campo.lossyScale.x / model.lossyScale.x;     // escala do campo dentro do modelo
        float unitsPerMeter = M / campoScale;                            // unidades locais do campo por metro
        var root = new GameObject("Partida").transform;
        root.SetParent(campo, false);
        var match = root.gameObject.AddComponent<FootballMatch>();
        match.metersPerUnit = 1f / unitsPerMeter;

        // Formação 4-4-2 (frações do meio-campo: x de 0 = meio a 1 = linha de fundo; z de -1 a 1)
        var formation = new (float x, float z, bool gk)[]
        {
            (0.95f, 0f, true),
            (0.72f, -0.7f, false), (0.75f, -0.25f, false), (0.75f, 0.25f, false), (0.72f, 0.7f, false),
            (0.42f, -0.65f, false), (0.45f, -0.2f, false), (0.45f, 0.2f, false), (0.42f, 0.65f, false),
            (0.12f, -0.25f, false), (0.12f, 0.25f, false),
        };
        var rng = new System.Random(3);
        for (int team = 0; team < 2; team++)
        {
            float side = team == 0 ? -1f : 1f; // time 0 defende o gol em -x
            for (int i = 0; i < formation.Length; i++)
            {
                var f = formation[i];
                int kit = f.gk ? 2 + team : team;
                int skin = rng.Next(SkinHex.Length);
                var mesh = PlayerMesh(kit, skin, out var mats);
                var go = new GameObject($"Jogador_{(team == 0 ? "V" : "A")}{i + 1}");
                go.transform.SetParent(root, false);
                var home = new Vector3(side * f.x * match.goalLineX, 0f, f.z * match.touchLineZ * 0.85f);
                go.transform.localPosition = home;
                go.transform.localRotation = Quaternion.LookRotation(new Vector3(-side, 0, 0));
                go.transform.localScale = Vector3.one * unitsPerMeter * (0.95f + (float)rng.NextDouble() * 0.1f);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = mats;
                match.players.Add(new FootballMatch.Player { t = go.transform, team = team, keeper = f.gk, home = home });
            }
        }

        // Bola (oficial: 22 cm de diâmetro; levemente aumentada para ser visível)
        var ball = new GameObject("Bola");
        ball.transform.SetParent(root, false);
        float r = 0.11f * 1.6f * unitsPerMeter;
        ball.transform.localScale = Vector3.one * r;
        ball.transform.localPosition = new Vector3(0, r, 0);
        ball.AddComponent<MeshFilter>().sharedMesh = BallMesh();
        ball.AddComponent<MeshRenderer>().sharedMaterials = new[] { Mat("Bola_Branco", "F5F5F5", 0.5f), Mat("Bola_Preto", "1A1A1A", 0.5f) };
        match.ball = ball.transform;
        match.ballRadius = r;

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(campo.gameObject.scene);
        Debug.Log("[FootballGenerator] Partida criada: 22 jogadores + bola.");
    }

    // ---------- Malha do jogador (em metros; o objeto é escalado para o campo) ----------
    static Mesh PlayerMesh(int kit, int skin, out Material[] mats)
    {
        var k = Kits[kit];
        string path = $"{Folder}/Jogador_{k.name}_{skin}.asset";
        mats = new[]
        {
            Mat("Futebol_" + k.name + "_Camisa", k.shirt, 0.25f),
            Mat("Futebol_" + k.name + "_Calcao", k.shorts, 0.25f),
            Mat("Futebol_" + k.name + "_Meiao", k.socks, 0.25f),
            Mat("Pessoa_Pele_" + skin, SkinHex[skin], 0.2f),
            Mat("Futebol_Chuteira", "151515", 0.3f),
            Mat("Futebol_Cabelo", "241A12", 0.1f),
        };
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing) return existing;

        var ico = Icosphere();
        var v = new List<Vector3>(); var n = new List<Vector3>();
        var subs = new List<int>[6]; for (int i = 0; i < 6; i++) subs[i] = new List<int>();
        void E(int sub, Vector3 c, Vector3 size) => Ellipsoid(v, n, subs[sub], ico, c, size * 0.56f);
        const int Shirt = 0, Shorts = 1, Socks = 2, Skin = 3, Boot = 4, Hair = 5;
        foreach (var s in new[] { -1f, 1f })
        {
            E(Boot, new Vector3(s * 0.1f, 0.05f, 0.05f), new Vector3(0.11f, 0.09f, 0.26f));
            E(Socks, new Vector3(s * 0.1f, 0.3f, 0f), new Vector3(0.12f, 0.46f, 0.13f));
            E(Skin, new Vector3(s * 0.1f, 0.56f, 0f), new Vector3(0.13f, 0.14f, 0.14f));  // joelho
            E(Shorts, new Vector3(s * 0.1f, 0.76f, 0f), new Vector3(0.17f, 0.34f, 0.18f));
            E(Shirt, new Vector3(s * 0.25f, 1.33f, 0f), new Vector3(0.11f, 0.3f, 0.11f));  // manga
            E(Skin, new Vector3(s * 0.26f, 1.05f, 0.02f), new Vector3(0.085f, 0.3f, 0.085f)); // antebraço
            E(Skin, new Vector3(s * 0.265f, 0.87f, 0.03f), new Vector3(0.07f, 0.1f, 0.06f));  // mão
        }
        E(Shorts, new Vector3(0, 0.95f, 0), new Vector3(0.37f, 0.22f, 0.22f));
        E(Shirt, new Vector3(0, 1.24f, 0), new Vector3(0.38f, 0.5f, 0.22f));
        E(Shirt, new Vector3(0, 1.44f, 0), new Vector3(0.46f, 0.18f, 0.24f));
        E(Skin, new Vector3(0, 1.57f, 0), new Vector3(0.1f, 0.1f, 0.1f));
        Ellipsoid(v, n, subs[Skin], ico, new Vector3(0, 1.72f, 0.005f), new Vector3(0.105f, 0.125f, 0.115f));
        Ellipsoid(v, n, subs[Hair], ico, new Vector3(0, 1.755f, -0.025f), new Vector3(0.11f, 0.105f, 0.115f));

        var mesh = new Mesh { name = System.IO.Path.GetFileNameWithoutExtension(path) };
        mesh.SetVertices(v); mesh.SetNormals(n);
        mesh.subMeshCount = 6;
        for (int i = 0; i < 6; i++) mesh.SetTriangles(subs[i], i);
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    // Bola: icosfera com os 12 "pentágonos" (vértices originais) em preto
    static Mesh BallMesh()
    {
        string path = Folder + "/Bola.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing) return existing;
        var ico = Icosphere(2);
        var v = new List<Vector3>(); var n = new List<Vector3>(); var white = new List<int>(); var black = new List<int>();
        for (int i = 0; i < ico.t.Length; i += 3)
        {
            int b = v.Count;
            Vector3 a = ico.v[ico.t[i]], c = ico.v[ico.t[i + 1]], d = ico.v[ico.t[i + 2]];
            v.Add(a); v.Add(c); v.Add(d); n.Add(a); n.Add(c); n.Add(d);
            bool isBlack = ico.t[i] < 12 || ico.t[i + 1] < 12 || ico.t[i + 2] < 12;
            (isBlack ? black : white).AddRange(new[] { b, b + 1, b + 2 });
        }
        var mesh = new Mesh { name = "Bola" };
        mesh.SetVertices(v); mesh.SetNormals(n);
        mesh.subMeshCount = 2; mesh.SetTriangles(white, 0); mesh.SetTriangles(black, 1);
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    static void Ellipsoid(List<Vector3> v, List<Vector3> n, List<int> t, (Vector3[] v, int[] t) ico, Vector3 c, Vector3 r)
    {
        int b = v.Count;
        foreach (var p in ico.v) { v.Add(c + Vector3.Scale(p, r)); n.Add(new Vector3(p.x / r.x, p.y / r.y, p.z / r.z).normalized); }
        foreach (var i in ico.t) t.Add(b + i);
    }

    static (Vector3[] v, int[] t) Icosphere(int subdiv = 1)
    {
        float g = (1f + Mathf.Sqrt(5f)) / 2f;
        var v = new List<Vector3>
        {
            new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0),
            new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g),
            new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1),
        };
        for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
        var t = new List<int>
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        };
        for (int s = 0; s < subdiv; s++)
        {
            var cache = new Dictionary<long, int>();
            int Mid(int a, int c)
            {
                long key = a < c ? ((long)a << 32) + c : ((long)c << 32) + a;
                if (cache.TryGetValue(key, out int idx)) return idx;
                v.Add(((v[a] + v[c]) * 0.5f).normalized); cache[key] = v.Count - 1; return v.Count - 1;
            }
            var nt = new List<int>();
            for (int i = 0; i < t.Count; i += 3)
            {
                int a = t[i], b = t[i + 1], c = t[i + 2];
                int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                nt.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            t = nt;
        }
        return (v.ToArray(), t.ToArray());
    }

    static Material Mat(string name, string hex, float smooth)
    {
        string path = "Assets/Models/Maquete/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        ColorUtility.TryParseHtmlString("#" + hex, out var c);
        m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.enableInstancing = true;
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
}
