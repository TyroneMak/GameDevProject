using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class GroundLookBuilder
{
    const string BaseDir = "Assets/Environment/Ground";
    const string TexDir = BaseDir + "/Textures", MatDir = BaseDir + "/Materials", GenDir = BaseDir + "/Generated";
    const string SoilMatPath = MatDir + "/CrackedSoil.mat";
    const string AiLabel = "AIGenerated";
    static readonly string[] BlockPrefabs =
    {
        "Assets/ground/AlienGround/Blocks/AlienGroundBlock_West.prefab",
        "Assets/ground/AlienGround/Blocks/AlienGroundBlock_Center.prefab",
        "Assets/ground/AlienGround/Blocks/AlienGroundBlock_East.prefab",
    };

    // The block meshes are mapped as planar world XZ / 1.9, so the tiling values below are in units of that.
    const float MeshUvWorld = 1.9f;
    // The three block meshes carry their own baked UVs and the south, middle and north rows share one mesh,
    // so v jumps by 7.5 * 0.5263 = 3.947 at every row seam. A v tiling of 1.52 makes that jump exactly 6 base tiles
    // and a macro v tiling of 1/6 makes it exactly one macro tile, so no seam shows in either layer.
    static readonly Vector2 BaseTiling = new Vector2(1.5f, 1.52f) * MapSize.Scale;       // one base tile = about 1.27 world units
    static readonly Vector2 MacroTiling = new Vector2(0.109f, Mathf.Max(1, Mathf.RoundToInt(MapSize.Scale)) / (6f * MapSize.Scale));   // relative to the base

    [MenuItem("Tools/Environment/Build Ground Look")]
    static void MenuBuild() { BuildAll(false); }

    [MenuItem("Tools/Environment/Build Ground Look (rebake textures)")]
    static void MenuRebake() { BuildAll(true); }

    [MenuItem("Tools/Environment/Build Ground Detail (grass and gravel only)")]
    static void MenuDetail()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Ground look: exit Play mode first."); return; }
        BuildDetail();
        AssetDatabase.SaveAssets();
    }

    public static void BuildAll(bool rebake)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Ground look: exit Play mode first."); return; }
        BuildSoil(rebake);
        BuildDetail();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Ground look built.");
    }

    public static Material BuildSoil(bool rebake)
    {
        EnsureFolder(TexDir); EnsureFolder(MatDir); EnsureFolder(GenDir);
        BakeTextures(rebake);
        var mat = BuildMaterial();
        AssignToBlocks(mat);
        return mat;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    static string TexPath(string name) { return TexDir + "/CrackedSoil_" + name + ".png"; }

    static void BakeTextures(bool force)
    {
        string[] names = { "Albedo", "Normal", "Mask", "MacroAlbedo", "MacroNormal" };
        bool missing = false;
        foreach (var n in names) if (!File.Exists(Path.GetFullPath(TexPath(n)))) missing = true;
        if (force || missing)
        {
            var r = GroundTextureBaker.Bake(new GroundTextureBaker.Settings());
            WriteTex(TexPath("Albedo"), r.albedo, r.size, true);
            WriteTex(TexPath("Normal"), r.normal, r.size, false);
            WriteTex(TexPath("Mask"), r.mask, r.maskSize, false);
            WriteTex(TexPath("MacroAlbedo"), r.macroAlbedo, r.macroSize, false);
            WriteTex(TexPath("MacroNormal"), r.macroNormal, r.macroSize, false);
        }
        SetupImporter(TexPath("Albedo"), TextureImporterType.Default, true, 2048, false);
        SetupImporter(TexPath("Normal"), TextureImporterType.NormalMap, false, 2048, false);
        SetupImporter(TexPath("Mask"), TextureImporterType.Default, false, 1024, true);
        SetupImporter(TexPath("MacroAlbedo"), TextureImporterType.Default, false, 512, false);
        SetupImporter(TexPath("MacroNormal"), TextureImporterType.NormalMap, false, 512, false);
    }

    static void WriteTex(string path, byte[] rgba, int size, bool srgb)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, !srgb);
        tex.SetPixelData(rgba, 0);
        tex.Apply(false);
        File.WriteAllBytes(Path.GetFullPath(path), tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    static void SetupImporter(string path, TextureImporterType type, bool srgb, int maxSize, bool alpha)
    {
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.textureType = type;
        if (type != TextureImporterType.NormalMap) ti.sRGBTexture = srgb;
        ti.maxTextureSize = maxSize;
        ti.textureCompression = TextureImporterCompression.Compressed;
        ti.crunchedCompression = false;
        ti.mipmapEnabled = true;
        ti.wrapMode = TextureWrapMode.Repeat;
        ti.filterMode = FilterMode.Trilinear;
        ti.anisoLevel = 8;
        ti.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
        ti.alphaIsTransparency = false;
        ti.SaveAndReimport();
        Label(AssetDatabase.LoadAssetAtPath<Object>(path));
    }

    static void Label(Object o)
    {
        if (o == null) return;
        var labels = new System.Collections.Generic.List<string>(AssetDatabase.GetLabels(o));
        if (!labels.Contains(AiLabel)) { labels.Add(AiLabel); AssetDatabase.SetLabels(o, labels.ToArray()); }
    }

    static Texture2D Tex(string name) { return AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath(name)); }

    static Material BuildMaterial()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(SoilMatPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, SoilMatPath);
        }
        mat.shader = Shader.Find("Universal Render Pipeline/Lit");
        mat.name = "CrackedSoil";
        mat.SetColor("_BaseColor", Color.white);
        mat.SetTexture("_BaseMap", Tex("Albedo"));
        mat.SetTextureScale("_BaseMap", BaseTiling);
        mat.SetTexture("_BumpMap", Tex("Normal"));
        mat.SetFloat("_BumpScale", 1f);
        mat.SetTexture("_MetallicGlossMap", Tex("Mask"));
        mat.SetTexture("_OcclusionMap", Tex("Mask"));
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", 1f);
        mat.SetFloat("_OcclusionStrength", 1f);
        mat.SetTexture("_DetailAlbedoMap", Tex("MacroAlbedo"));
        mat.SetTexture("_DetailNormalMap", Tex("MacroNormal"));
        mat.SetTextureScale("_DetailAlbedoMap", MacroTiling);
        mat.SetFloat("_DetailAlbedoMapScale", 1f);
        mat.SetFloat("_DetailNormalMapScale", 1f);
        mat.EnableKeyword("_NORMALMAP");
        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        mat.EnableKeyword("_OCCLUSIONMAP");
        mat.EnableKeyword("_DETAIL_MULX2");
        mat.SetFloat("_SpecularHighlights", 1f);
        mat.SetFloat("_EnvironmentReflections", 1f);
        EditorUtility.SetDirty(mat);
        Label(mat);
        return mat;
    }

    static void AssignToBlocks(Material mat)
    {
        foreach (var path in BlockPrefabs)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                bool changed = false;
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.sharedMaterial != mat) { r.sharedMaterial = mat; changed = true; }
                if (changed) PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }

    // ------------------------------------------------------------------
    // Ground detail: grass tufts and gravel, combined into chunk meshes
    // ------------------------------------------------------------------

    const string DetailRootName = "Ground Detail";
    const int GrassTriBudget = 96000, GravelTriBudget = 40000;
    const float CellSize = Grid.Size;   // raster cell for rock footprints and keep-clear zones
    const float ChunkSize = 5.6f;       // chunk mesh size in world units
    const int DetailSeed = 7719;
    static readonly string[] BasaltLayoutPaths =
    {
        "Assets/Environment/Basalt/basalt_layout.json",
        "Assets/Environment/Rocks/basalt_layout.json",
    };

    class GroundInfo { public float x0, x1, z0, z1, y; }

    class Grid
    {
        public const float Size = 0.04f;
        public int nx, nz; public float ox, oz;
        public bool[] rock, blocked, attract; public float[] dist;
        public int Idx(int ix, int iz) { return iz * nx + ix; }
        public bool Cell(float x, float z, out int ix, out int iz)
        {
            ix = Mathf.FloorToInt((x - ox) / Size); iz = Mathf.FloorToInt((z - oz) / Size);
            return ix >= 0 && iz >= 0 && ix < nx && iz < nz;
        }
    }

    class MeshAcc
    {
        public List<Vector3> v = new List<Vector3>(); public List<Vector3> n = new List<Vector3>();
        public List<Vector2> uv = new List<Vector2>(); public List<int> idx = new List<int>();
    }

    class Clump { public float x, z, w; }

    static GroundInfo FindGround()
    {
        var root = GameObject.Find("Alien Ground");
        if (root == null) return null;
        var gi = new GroundInfo { x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue, y = float.MinValue };
        bool any = false;
        foreach (var r in root.GetComponentsInChildren<MeshRenderer>(false))
        {
            if (!r.name.StartsWith("Alien Ground Block")) continue;
            any = true; var b = r.bounds;
            gi.x0 = Mathf.Min(gi.x0, b.min.x); gi.z0 = Mathf.Min(gi.z0, b.min.z);
            gi.x1 = Mathf.Max(gi.x1, b.max.x); gi.z1 = Mathf.Max(gi.z1, b.max.z); gi.y = Mathf.Max(gi.y, b.max.y);
        }
        return any ? gi : null;
    }

    static bool IsRockRoot(string n)
    {
        return n.StartsWith("Mountain_LowTex") || n == "Rocks" || n == "Crystals" || n.Contains("Basalt");
    }

    public static void BuildDetail()
    {
        var ground = FindGround();
        if (ground == null) { Debug.LogError("Ground detail: no ground blocks found."); return; }
        EnsureFolder(GenDir); EnsureFolder(MatDir); EnsureFolder(TexDir);
        var grassMat = BuildDetailMaterial("GroundGrass", "GrassPalette", true);
        var gravelMat = BuildDetailMaterial("GroundGravel", "GravelPalette", false);

        var old = GameObject.Find(DetailRootName);
        if (old != null) Object.DestroyImmediate(old);

        // raster over the ground plus a margin
        var g = new Grid();
        float m = 1.2f;
        g.ox = ground.x0 - m; g.oz = ground.z0 - m;
        g.nx = Mathf.CeilToInt((ground.x1 - ground.x0 + 2f * m) / CellSize); g.nz = Mathf.CeilToInt((ground.z1 - ground.z0 + 2f * m) / CellSize);
        int total = g.nx * g.nz;
        g.rock = new bool[total]; g.blocked = new bool[total]; g.attract = new bool[total]; g.dist = new float[total];

        int rockSources = CollectRockFootprints(g, ground.y);
        int layoutShapes = AddBasaltLayout(g);
        FillInteriors(g);
        DistanceTransform(g);
        BlockZones(g);

        var rng = new System.Random(DetailSeed);
        var grassClumps = PlaceClumps(g, ground, rng, 80f, 16f, 0.32f, 0.07f, 0.7f);
        var gravelClumps = PlaceClumps(g, ground, rng, 36f, 4f, 0.38f, 0.10f, 0.75f);

        var root = new GameObject(DetailRootName);
        int grassTris = 0, gravelTris = 0, tufts = 0, stones = 0;
        var grassAcc = new Dictionary<long, MeshAcc>(); var gravelAcc = new Dictionary<long, MeshAcc>();

        // thin to the triangle budgets (approximate costs per clump)
        const float TrisPerTuft = 13f, TrisPerClumpTufts = 4.5f;
        int maxGrassClumps = Mathf.FloorToInt(GrassTriBudget / (TrisPerTuft * TrisPerClumpTufts));
        Shuffle(grassClumps, rng); if (grassClumps.Count > maxGrassClumps) grassClumps.RemoveRange(maxGrassClumps, grassClumps.Count - maxGrassClumps);
        int maxGravelClumps = Mathf.FloorToInt(GravelTriBudget / (9f * 4.5f));
        Shuffle(gravelClumps, rng); if (gravelClumps.Count > maxGravelClumps) gravelClumps.RemoveRange(maxGravelClumps, gravelClumps.Count - maxGravelClumps);

        foreach (var c in grassClumps)
        {
            int count = 3 + rng.Next(0, 4);
            float radius = 0.055f + 0.07f * (float)rng.NextDouble();
            float variant = rng.Next(0, 8);
            for (int i = 0; i < count; i++)
            {
                float a = (float)(rng.NextDouble() * Mathf.PI * 2f), d = radius * Mathf.Sqrt((float)rng.NextDouble());
                float x = c.x + Mathf.Cos(a) * d, z = c.z + Mathf.Sin(a) * d;
                if (!Usable(g, ground, x, z, 0.012f)) continue;
                float centre = 1f - d / radius;
                float h = Mathf.Clamp(0.02f + 0.02f * ((float)rng.NextDouble() * 0.6f + 0.5f * centre * (0.5f + c.w * 0.5f)), 0.02f, 0.04f);
                AddTuft(Acc(grassAcc, ground, x, z), rng, x, z, ground.y, h, (variant + (rng.Next(0, 3) == 0 ? 1 : 0)) % 8);
                tufts++;
                if (DebugMapPath != null) debugDots.Add(new DebugDot { x = x, z = z, c = new Color32(255, 255, 255, 255) });
            }
        }
        foreach (var c in gravelClumps)
        {
            int count = 2 + rng.Next(0, 6);
            float radius = 0.03f + 0.05f * (float)rng.NextDouble();
            for (int i = 0; i < count; i++)
            {
                float a = (float)(rng.NextDouble() * Mathf.PI * 2f), d = radius * Mathf.Sqrt((float)rng.NextDouble());
                float x = c.x + Mathf.Cos(a) * d, z = c.z + Mathf.Sin(a) * d;
                if (!Usable(g, ground, x, z, 0.004f)) continue;
                float size = 0.0045f + 0.011f * Mathf.Pow((float)rng.NextDouble(), 2.2f);
                if (rng.Next(0, 40) == 0) size *= 1.9f;
                AddStone(Acc(gravelAcc, ground, x, z), rng, x, z, ground.y, size, rng.Next(0, 8));
                stones++;
                if (DebugMapPath != null) debugDots.Add(new DebugDot { x = x, z = z, c = new Color32(255, 220, 40, 255) });
            }
        }

        if (DebugMapPath != null) { DumpDebugMap(g); debugDots.Clear(); }
        var grassRoot = new GameObject("Grass"); grassRoot.transform.SetParent(root.transform, false);
        var gravelRoot = new GameObject("Gravel"); gravelRoot.transform.SetParent(root.transform, false);
        grassTris = EmitChunks(grassAcc, "Grass", grassRoot.transform, grassMat);
        gravelTris = EmitChunks(gravelAcc, "Gravel", gravelRoot.transform, gravelMat);
        Debug.Log("Ground detail: rock sources " + rockSources + ", layout shapes " + layoutShapes + ", tufts " + tufts + " (" + grassTris + " tris, " + grassAcc.Count + " chunks), stones " + stones + " (" + gravelTris + " tris, " + gravelAcc.Count + " chunks)");
        lastStats = tufts + " tufts " + grassTris + " grass tris in " + grassAcc.Count + " chunks; " + stones + " stones " + gravelTris + " gravel tris in " + gravelAcc.Count + " chunks; rock sources " + rockSources + "; layout shapes " + layoutShapes + "; grass clumps " + grassClumps.Count + " gravel clumps " + gravelClumps.Count;
    }

    public static string lastStats = "";
    public static string DebugMapPath;      // set to a PNG path to dump the footprint raster and placed tufts

    class DebugDot { public float x, z; public Color32 c; }
    static List<DebugDot> debugDots = new List<DebugDot>();

    static void DumpDebugMap(Grid g)
    {
        var tex = new Texture2D(g.nx, g.nz, TextureFormat.RGBA32, false);
        var px = new Color32[g.nx * g.nz];
        for (int i = 0; i < px.Length; i++)
        {
            if (g.rock[i]) px[i] = new Color32(200, 50, 40, 255);
            else if (g.blocked[i]) px[i] = new Color32(30, 50, 140, 255);
            else { byte v = (byte)(30 + Mathf.Clamp01(1f - g.dist[i] / 1.0f) * 60f); px[i] = new Color32(v, v, v, 255); }
        }
        foreach (var d in debugDots)
        {
            int ix, iz; if (g.Cell(d.x, d.z, out ix, out iz)) px[g.Idx(ix, iz)] = d.c;
        }
        tex.SetPixels32(px); tex.Apply(false);
        File.WriteAllBytes(DebugMapPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    static void Shuffle<T>(List<T> list, System.Random rng)
    {
        for (int i = list.Count - 1; i > 0; i--) { int j = rng.Next(0, i + 1); T t = list[i]; list[i] = list[j]; list[j] = t; }
    }

    static MeshAcc Acc(Dictionary<long, MeshAcc> dict, GroundInfo gi, float x, float z)
    {
        int cx = Mathf.FloorToInt((x - gi.x0) / ChunkSize), cz = Mathf.FloorToInt((z - gi.z0) / ChunkSize);
        long key = ((long)(cx + 100) << 16) | (long)(cz + 100);
        MeshAcc a;
        if (!dict.TryGetValue(key, out a)) { a = new MeshAcc(); dict[key] = a; }
        return a;
    }

    // a point can take detail if it's on the ground, not inside a rock and not in a keep-clear zone
    static bool Usable(Grid g, GroundInfo gi, float x, float z, float rockGap)
    {
        if (x < gi.x0 + 0.05f || x > gi.x1 - 0.05f || z < gi.z0 + 0.05f || z > gi.z1 - 0.05f) return false;
        int ix, iz; if (!g.Cell(x, z, out ix, out iz)) return false;
        int i = g.Idx(ix, iz);
        return !g.rock[i] && !g.blocked[i] && g.dist[i] >= rockGap;
    }

    // ---- rock footprints ----

    class MeshData { public Vector3[] v; public int[] t; }

    static int CollectRockFootprints(Grid g, float groundY)
    {
        int sources = 0;
        var cache = new Dictionary<UnityEngine.Mesh, MeshData>();
        float yLim = groundY + 0.30f;
        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (!root.activeInHierarchy || !IsRockRoot(root.name)) continue;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(false))
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || !mr.enabled || mf.sharedMesh == null) continue;
                if (mr.bounds.min.y > groundY + 0.5f) continue;
                MeshData md;
                if (!cache.TryGetValue(mf.sharedMesh, out md)) { md = new MeshData { v = mf.sharedMesh.vertices, t = mf.sharedMesh.triangles }; cache[mf.sharedMesh] = md; }
                var mat = mf.transform.localToWorldMatrix;
                var wv = new Vector3[md.v.Length];
                for (int i = 0; i < wv.Length; i++) wv[i] = mat.MultiplyPoint3x4(md.v[i]);
                var poly = new Vector2[4]; var tri = new Vector3[3];
                for (int i = 0; i < md.t.Length; i += 3)
                {
                    tri[0] = wv[md.t[i]]; tri[1] = wv[md.t[i + 1]]; tri[2] = wv[md.t[i + 2]];
                    if (Mathf.Min(tri[0].y, Mathf.Min(tri[1].y, tri[2].y)) > yLim) continue;
                    int n = ClipBelow(tri, yLim, poly);
                    if (n < 2) continue;
                    for (int k = 0; k < n; k++) MarkLine(g, poly[k], poly[(k + 1) % n]);
                    for (int k = 1; k + 1 < n; k++) FillTriangle(g, poly[0], poly[k], poly[k + 1]);
                }
                sources++;
            }
        }
        return sources;
    }

    static int ClipBelow(Vector3[] tri, float yl, Vector2[] outp)
    {
        int n = 0;
        for (int i = 0; i < 3; i++)
        {
            Vector3 cur = tri[i], nxt = tri[(i + 1) % 3];
            bool cin = cur.y <= yl, nin = nxt.y <= yl;
            if (cin) outp[n++] = new Vector2(cur.x, cur.z);
            if (cin != nin)
            {
                float t = (yl - cur.y) / (nxt.y - cur.y);
                outp[n++] = new Vector2(Mathf.Lerp(cur.x, nxt.x, t), Mathf.Lerp(cur.z, nxt.z, t));
            }
        }
        return n;
    }

    static void MarkLine(Grid g, Vector2 a, Vector2 b) { MarkLine(g, a, b, g.rock); }

    static void MarkLine(Grid g, Vector2 a, Vector2 b, bool[] target)
    {
        float len = Vector2.Distance(a, b);
        int steps = Mathf.Max(1, Mathf.CeilToInt(len / (CellSize * 0.5f)));
        for (int s = 0; s <= steps; s++)
        {
            var p = Vector2.Lerp(a, b, s / (float)steps);
            int ix, iz; if (g.Cell(p.x, p.y, out ix, out iz)) target[g.Idx(ix, iz)] = true;
        }
    }

    static void FillTriangle(Grid g, Vector2 a, Vector2 b, Vector2 c)
    {
        float minX = Mathf.Min(a.x, Mathf.Min(b.x, c.x)), maxX = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
        float minZ = Mathf.Min(a.y, Mathf.Min(b.y, c.y)), maxZ = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
        int ix0 = Mathf.Max(0, Mathf.FloorToInt((minX - g.ox) / CellSize)), ix1 = Mathf.Min(g.nx - 1, Mathf.FloorToInt((maxX - g.ox) / CellSize));
        int iz0 = Mathf.Max(0, Mathf.FloorToInt((minZ - g.oz) / CellSize)), iz1 = Mathf.Min(g.nz - 1, Mathf.FloorToInt((maxZ - g.oz) / CellSize));
        float den = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y);
        if (Mathf.Abs(den) < 1e-12f) return;
        for (int iz = iz0; iz <= iz1; iz++)
            for (int ix = ix0; ix <= ix1; ix++)
            {
                float px = g.ox + (ix + 0.5f) * CellSize, pz = g.oz + (iz + 0.5f) * CellSize;
                float w0 = ((b.y - c.y) * (px - c.x) + (c.x - b.x) * (pz - c.y)) / den;
                float w1 = ((c.y - a.y) * (px - c.x) + (a.x - c.x) * (pz - c.y)) / den;
                float w2 = 1f - w0 - w1;
                if (w0 >= 0f && w1 >= 0f && w2 >= 0f) g.rock[g.Idx(ix, iz)] = true;
            }
    }

    // Closed outlines leave their inside unmarked: small enclosed pockets of free cells count as rock.
    // The big open area is far larger than MaxPocket, so it stays free even when walls enclose it.
    const int MaxPocket = 3600;     // about 5.8 square units

    static void FillInteriors(Grid g)
    {
        int total = g.nx * g.nz;
        var seen = new bool[total]; var stack = new Stack<int>(); var cells = new List<int>();
        for (int start = 0; start < total; start++)
        {
            if (seen[start] || g.rock[start]) continue;
            cells.Clear(); stack.Push(start); seen[start] = true;
            while (stack.Count > 0)
            {
                int i = stack.Pop(); cells.Add(i);
                int ix = i % g.nx, iz = i / g.nx;
                if (ix > 0) Visit(g, seen, stack, i - 1);
                if (ix < g.nx - 1) Visit(g, seen, stack, i + 1);
                if (iz > 0) Visit(g, seen, stack, i - g.nx);
                if (iz < g.nz - 1) Visit(g, seen, stack, i + g.nx);
            }
            if (cells.Count <= MaxPocket) foreach (var c in cells) g.rock[c] = true;
        }
    }

    static void Visit(Grid g, bool[] seen, Stack<int> stack, int i)
    {
        if (seen[i] || g.rock[i]) return;
        seen[i] = true; stack.Push(i);
    }

    static void DistanceTransform(Grid g)
    {
        int total = g.nx * g.nz; const float inf = 1e6f;
        for (int i = 0; i < total; i++) g.dist[i] = (g.rock[i] || g.attract[i]) ? 0f : inf;
        const float diag = 1.4142f;
        for (int iz = 0; iz < g.nz; iz++)
            for (int ix = 0; ix < g.nx; ix++)
            {
                int i = g.Idx(ix, iz); float d = g.dist[i];
                if (ix > 0) d = Mathf.Min(d, g.dist[i - 1] + 1f);
                if (iz > 0) { d = Mathf.Min(d, g.dist[i - g.nx] + 1f); if (ix > 0) d = Mathf.Min(d, g.dist[i - g.nx - 1] + diag); if (ix < g.nx - 1) d = Mathf.Min(d, g.dist[i - g.nx + 1] + diag); }
                g.dist[i] = d;
            }
        for (int iz = g.nz - 1; iz >= 0; iz--)
            for (int ix = g.nx - 1; ix >= 0; ix--)
            {
                int i = g.Idx(ix, iz); float d = g.dist[i];
                if (ix < g.nx - 1) d = Mathf.Min(d, g.dist[i + 1] + 1f);
                if (iz < g.nz - 1) { d = Mathf.Min(d, g.dist[i + g.nx] + 1f); if (ix > 0) d = Mathf.Min(d, g.dist[i + g.nx - 1] + diag); if (ix < g.nx - 1) d = Mathf.Min(d, g.dist[i + g.nx + 1] + diag); }
                g.dist[i] = d;
            }
        for (int i = 0; i < total; i++) g.dist[i] *= CellSize;
    }

    // ---- basalt layout published by the rocks work (optional) ----
    // Closed outlines (mounds, spires, debris) count as rock. Open ones are wall fronts, where rock bases sit:
    // they only pull grass and gravel towards them.

    // reads the number pairs of a "points": [[x, z], ...] array starting at 'at'
    static List<Vector2> ReadPoints(string text, ref int at)
    {
        var nums = new List<float>();
        int i = text.IndexOf('[', at), depth = 0;
        if (i < 0) { at = text.Length; return new List<Vector2>(); }
        for (; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '[') depth++;
            else if (c == ']') { depth--; if (depth == 0) break; }
            else if (c == '-' || c == '.' || (c >= '0' && c <= '9'))
            {
                int j = i;
                while (j < text.Length && (text[j] == '-' || text[j] == '.' || text[j] == 'e' || text[j] == 'E' || text[j] == '+' || (text[j] >= '0' && text[j] <= '9'))) j++;
                float v;
                if (float.TryParse(text.Substring(i, j - i), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) nums.Add(v);
                i = j - 1;
            }
        }
        at = i + 1;
        var pts = new List<Vector2>();
        for (int k = 0; k + 1 < nums.Count; k += 2) pts.Add(new Vector2(nums[k], nums[k + 1]));
        return pts;
    }

    static int AddBasaltLayout(Grid g)
    {
        string layoutPath = null;
        foreach (var candidate in BasaltLayoutPaths) if (File.Exists(candidate)) { layoutPath = candidate; break; }
        if (layoutPath == null) return 0;
        string text = File.ReadAllText(layoutPath);
        int shapes = 0, at = 0;
        while ((at = text.IndexOf("\"points\"", at, System.StringComparison.Ordinal)) >= 0)
        {
            var pts = ReadPoints(text, ref at);
            if (pts.Count < 2) continue;
            bool closed = pts.Count > 3 && (pts[0] - pts[pts.Count - 1]).sqrMagnitude < 1e-6f;
            if (closed)
            {
                for (int k = 1; k + 1 < pts.Count; k++) FillTriangle(g, pts[0], pts[k], pts[k + 1]);
                for (int k = 0; k + 1 < pts.Count; k++) MarkLine(g, pts[k], pts[k + 1]);
            }
            else
            {
                for (int k = 0; k + 1 < pts.Count; k++) MarkLine(g, pts[k], pts[k + 1], g.attract);
            }
            shapes++;
        }
        return shapes;
    }

    // ---- keep-clear zones ----

    static void BlockCircle(Grid g, float cx, float cz, float r)
    {
        int ix0 = Mathf.Max(0, Mathf.FloorToInt((cx - r - g.ox) / CellSize)), ix1 = Mathf.Min(g.nx - 1, Mathf.FloorToInt((cx + r - g.ox) / CellSize));
        int iz0 = Mathf.Max(0, Mathf.FloorToInt((cz - r - g.oz) / CellSize)), iz1 = Mathf.Min(g.nz - 1, Mathf.FloorToInt((cz + r - g.oz) / CellSize));
        for (int iz = iz0; iz <= iz1; iz++)
            for (int ix = ix0; ix <= ix1; ix++)
            {
                float px = g.ox + (ix + 0.5f) * CellSize - cx, pz = g.oz + (iz + 0.5f) * CellSize - cz;
                if (px * px + pz * pz <= r * r) g.blocked[g.Idx(ix, iz)] = true;
            }
    }

    static void BlockRect(Grid g, float x0, float z0, float x1, float z1)
    {
        int ix0 = Mathf.Max(0, Mathf.FloorToInt((x0 - g.ox) / CellSize)), ix1 = Mathf.Min(g.nx - 1, Mathf.FloorToInt((x1 - g.ox) / CellSize));
        int iz0 = Mathf.Max(0, Mathf.FloorToInt((z0 - g.oz) / CellSize)), iz1 = Mathf.Min(g.nz - 1, Mathf.FloorToInt((z1 - g.oz) / CellSize));
        for (int iz = iz0; iz <= iz1; iz++) for (int ix = ix0; ix <= ix1; ix++) g.blocked[g.Idx(ix, iz)] = true;
    }

    static void BlockCapsule(Grid g, Vector2 a, Vector2 b, float r)
    {
        float len = Vector2.Distance(a, b);
        int steps = Mathf.Max(1, Mathf.CeilToInt(len / (CellSize * 2f)));
        for (int s = 0; s <= steps; s++) { var p = Vector2.Lerp(a, b, s / (float)steps); BlockCircle(g, p.x, p.y, r); }
    }

    static void BlockZones(Grid g)
    {
        // ship: clear circle plus the walk-out corridor from the bay mouth
        BlockCircle(g, 17.7f, 11.1f, 3.1f);
        Vector2 mouth = new Vector2(17.47f, 11.32f), dir = new Vector2(-0.72f, 0.69f).normalized;
        BlockCapsule(g, mouth, mouth + dir * 3.4f, 0.95f);
        // puzzle compounds with a margin, and the Lightwell area
        BlockRect(g, 13.0f, 17.2f, 19.1f, 23.8f);
        BlockRect(g, 5.2f, 10.1f, 12.1f, 15.6f);
        // parkour cubes and the grenade crate
        BlockRect(g, 20.5f, 12.4f, 24.2f, 14.9f);
        // routes walked all the time: ship to the Weighing Gate, to the Lightwell and to the parkour cubes
        Vector2 end = mouth + dir * 3.2f;
        BlockCapsule(g, end, new Vector2(15.9f, 17.3f), 0.7f);
        BlockCapsule(g, new Vector2(15.9f, 17.3f), new Vector2(16.05f, 21.2f), 0.7f);
        BlockCapsule(g, end, new Vector2(12.0f, 12.4f), 0.7f);
        BlockCapsule(g, new Vector2(19.6f, 11.5f), new Vector2(21.5f, 13.2f), 0.7f);
        // pickups and monster lairs
        BlockCircle(g, 11.59f, 12.15f, 0.5f); BlockCircle(g, 24.6f, 23.2f, 0.6f); BlockCircle(g, 22.0f, 13.0f, 0.6f);
        BlockCircle(g, 11.2f, 22.25f, 0.7f); BlockCircle(g, 24.1f, 20.5f, 0.7f); BlockCircle(g, 25.8f, 10.8f, 0.6f);
        // oxygen zone rings (the blue circles players look for)
        foreach (var z in Object.FindObjectsByType<OxygenZone>(FindObjectsSortMode.None))
            BlockCircle(g, z.transform.position.x, z.transform.position.z, z.radius + 0.12f);
    }

    // ---- where the clumps go ----

    static List<Clump> PlaceClumps(Grid g, GroundInfo gi, System.Random rng, float nearDensity, float edgeDensity, float rockReach, float openDensity, float patchiness)
    {
        var list = new List<Clump>();
        float cellArea = CellSize * CellSize;
        for (int iz = 0; iz < g.nz; iz++)
            for (int ix = 0; ix < g.nx; ix++)
            {
                int i = g.Idx(ix, iz);
                if (g.rock[i] || g.blocked[i]) continue;
                float x = g.ox + (ix + 0.5f) * CellSize, z = g.oz + (iz + 0.5f) * CellSize;
                if (x < gi.x0 + 0.05f || x > gi.x1 - 0.05f || z < gi.z0 + 0.05f || z > gi.z1 - 0.05f) continue;
                float d = g.dist[i];
                float e = Mathf.Min(Mathf.Min(x - gi.x0, gi.x1 - x), Mathf.Min(z - gi.z0, gi.z1 - z));
                float nearW = d < rockReach ? 1f - Smooth01(0.02f, rockReach, d) : 0f;
                float edgeW = e < 0.6f ? 1f - Smooth01(0.05f, 0.6f, e) : 0f;
                float patch = Mathf.PerlinNoise(x * 0.9f + 11.3f, z * 0.9f + 4.7f);
                float mod = Mathf.Lerp(1f, Smooth01(0.30f, 0.62f, patch), patchiness);
                float dens = openDensity * (0.4f + 1.2f * Mathf.PerlinNoise(x * 0.5f + 3.1f, z * 0.5f + 9.9f)) + (nearW * nearDensity + edgeW * edgeDensity) * mod;
                if (rng.NextDouble() < dens * cellArea)
                {
                    float jx = (float)rng.NextDouble() * CellSize, jz = (float)rng.NextDouble() * CellSize;
                    list.Add(new Clump { x = g.ox + ix * CellSize + jx, z = g.oz + iz * CellSize + jz, w = nearW });
                }
            }
        return list;
    }

    static float Smooth01(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

    // ---- grass ----

    static void AddTuft(MeshAcc m, System.Random rng, float x, float z, float gy, float h, float variant)
    {
        int blades = 11 + rng.Next(0, 5);
        float baseR = 0.004f + h * 0.16f;
        float u = (variant + 0.5f) / 8f;
        for (int b = 0; b < blades; b++)
        {
            float ang = (float)(rng.NextDouble() * Mathf.PI * 2.0);
            float r0 = baseR * (float)rng.NextDouble();
            var bp = new Vector3(x + Mathf.Cos(ang) * r0, gy - 0.0015f, z + Mathf.Sin(ang) * r0);
            float la = ang + ((float)rng.NextDouble() - 0.5f) * 0.9f;
            var ld = new Vector3(Mathf.Cos(la), 0f, Mathf.Sin(la));
            float hb = h * (b == 0 ? 1f : 0.4f + 0.6f * (float)rng.NextDouble());
            float lean = 0.10f + 0.55f * (float)rng.NextDouble();
            float w = 0.0032f + 0.0018f * (float)rng.NextDouble();
            float ja = ((float)rng.NextDouble() - 0.5f) * 1.2f;
            var wd = new Vector3(-ld.z * Mathf.Cos(ja) + ld.x * Mathf.Sin(ja), 0f, ld.x * Mathf.Cos(ja) + ld.z * Mathf.Sin(ja));
            // each blade is one pointed triangle; the tip bends sideways a little so they don't all look alike
            var side = new Vector3(-ld.z, 0f, ld.x) * (((float)rng.NextDouble() - 0.5f) * 0.25f * hb);
            var tip = bp + ld * (lean * hb) + side + Vector3.up * (hb * (1f - 0.4f * lean));
            var v0 = bp - wd * (w * 0.5f); var v1 = bp + wd * (w * 0.5f);
            var n = Vector3.Cross(v1 - v0, tip - bp).normalized;
            n = (n + Vector3.up * 0.4f).normalized;
            int s = m.v.Count;
            m.v.Add(v0); m.v.Add(v1); m.v.Add(tip);
            m.n.Add(n); m.n.Add(n); m.n.Add(n);
            m.uv.Add(new Vector2(u, 0f)); m.uv.Add(new Vector2(u, 0f)); m.uv.Add(new Vector2(u, 1f));
            m.idx.Add(s); m.idx.Add(s + 2); m.idx.Add(s + 1);
        }
    }

    // ---- gravel ----

    static readonly Vector3[] OctaV = { new Vector3(1, 0, 0), new Vector3(-1, 0, 0), new Vector3(0, 1, 0), new Vector3(0, -1, 0), new Vector3(0, 0, 1), new Vector3(0, 0, -1) };
    static readonly int[] OctaF = { 0, 2, 4, 4, 2, 1, 1, 2, 5, 5, 2, 0, 4, 3, 0, 1, 3, 4, 5, 3, 1, 0, 3, 5 };
    static Vector3[] bipyV; static int[] bipyF; static Vector3[] icoV; static int[] icoF;

    static void BuildStoneTemplates()
    {
        if (bipyV != null) return;
        var bv = new List<Vector3> { new Vector3(0, 1, 0), new Vector3(0, -1, 0) };
        for (int i = 0; i < 5; i++) { float a = i * Mathf.PI * 2f / 5f; bv.Add(new Vector3(Mathf.Cos(a), 0.05f, Mathf.Sin(a))); }
        var bf = new List<int>();
        for (int i = 0; i < 5; i++) { int a = 2 + i, b = 2 + (i + 1) % 5; bf.Add(0); bf.Add(b); bf.Add(a); bf.Add(1); bf.Add(a); bf.Add(b); }
        bipyV = bv.ToArray(); bipyF = bf.ToArray();
        float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
        icoV = new[] { new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0), new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t), new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1) };
        for (int i = 0; i < icoV.Length; i++) icoV[i].Normalize();
        icoF = new[] { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
    }

    static void AddStone(MeshAcc m, System.Random rng, float x, float z, float gy, float size, int variant)
    {
        BuildStoneTemplates();
        Vector3[] tv; int[] tf;
        double pick = rng.NextDouble();
        if (pick < 0.40) { tv = OctaV; tf = OctaF; } else if (pick < 0.75) { tv = bipyV; tf = bipyF; } else { tv = icoV; tf = icoF; }
        var sc = new Vector3(size * (0.8f + 0.5f * (float)rng.NextDouble()), size * (0.35f + 0.35f * (float)rng.NextDouble()), size * (0.8f + 0.5f * (float)rng.NextDouble()));
        var rot = Quaternion.Euler(((float)rng.NextDouble() - 0.5f) * 40f, (float)rng.NextDouble() * 360f, ((float)rng.NextDouble() - 0.5f) * 40f);
        var pos = new Vector3(x, gy + sc.y * 0.2f, z);
        var wv = new Vector3[tv.Length];
        for (int i = 0; i < tv.Length; i++)
        {
            var p = tv[i] * (0.82f + 0.36f * (float)rng.NextDouble());
            wv[i] = pos + rot * new Vector3(p.x * sc.x, p.y * sc.y, p.z * sc.z);
        }
        float u = (variant + 0.5f) / 8f;
        for (int f = 0; f < tf.Length; f += 3)
        {
            Vector3 a = wv[tf[f]], b = wv[tf[f + 1]], c = wv[tf[f + 2]];
            if (a.y < gy && b.y < gy && c.y < gy) continue;
            var n = Vector3.Cross(b - a, c - a).normalized;
            Vector3 centre = pos;
            if (Vector3.Dot(n, (a + b + c) / 3f - centre) < 0f) { var t = b; b = c; c = t; n = -n; }
            int s = m.v.Count;
            m.v.Add(a); m.v.Add(b); m.v.Add(c); m.n.Add(n); m.n.Add(n); m.n.Add(n);
            m.uv.Add(new Vector2(u, 0.5f)); m.uv.Add(new Vector2(u, 0.5f)); m.uv.Add(new Vector2(u, 0.5f));
            m.idx.Add(s); m.idx.Add(s + 1); m.idx.Add(s + 2);
        }
    }

    // ---- chunk meshes and renderers ----

    static int EmitChunks(Dictionary<long, MeshAcc> chunks, string prefix, Transform parent, Material mat)
    {
        int tris = 0;
        foreach (var kv in chunks)
        {
            var a = kv.Value; if (a.idx.Count == 0) continue;
            int cx = (int)(kv.Key >> 16) - 100, cz = (int)(kv.Key & 0xFFFF) - 100;
            var mesh = LoadOrCreateMesh(GenDir + "/" + prefix + "_" + cx + "_" + cz + ".asset");
            mesh.Clear();
            mesh.indexFormat = a.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(a.v); mesh.SetNormals(a.n); mesh.SetUVs(0, a.uv); mesh.SetTriangles(a.idx, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            tris += a.idx.Count / 3;
            var go = new GameObject(prefix + " Chunk " + cx + "_" + cz);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccludeeStatic);
        }
        return tris;
    }

    // Reuses the asset in place: filling the same mesh object keeps scene references and refreshes what is drawn.
    static UnityEngine.Mesh LoadOrCreateMesh(string path)
    {
        var existing = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
        if (existing != null) return existing;
        var m = new UnityEngine.Mesh { name = Path.GetFileNameWithoutExtension(path) };
        AssetDatabase.CreateAsset(m, path);
        Label(m);
        return m;
    }

    // ---- detail materials and palettes ----

    static Material BuildDetailMaterial(string matName, string paletteName, bool grass)
    {
        string texPath = TexDir + "/" + paletteName + ".png";
        WritePalette(texPath, grass);
        AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);
        var ti = (TextureImporter)AssetImporter.GetAtPath(texPath);
        ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.mipmapEnabled = false;
        ti.wrapMode = TextureWrapMode.Clamp; ti.filterMode = FilterMode.Bilinear;
        ti.textureCompression = TextureImporterCompression.Uncompressed; ti.maxTextureSize = 64;
        ti.SaveAndReimport();
        Label(AssetDatabase.LoadAssetAtPath<Object>(texPath));

        string path = MatDir + "/" + matName + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }
        mat.shader = Shader.Find("Universal Render Pipeline/Lit");
        mat.SetColor("_BaseColor", Color.white);
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", grass ? 0.10f : 0.2f);
        mat.SetFloat("_Cull", grass ? 0f : 2f);
        mat.SetFloat("_ReceiveShadows", 0f);
        mat.EnableKeyword("_RECEIVE_SHADOWS_OFF");
        // the flashlight sits at the camera, so facets facing the player would flash with specular; keep these matte
        mat.SetFloat("_SpecularHighlights", 0f);
        mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        mat.SetFloat("_EnvironmentReflections", 0f);
        mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        EditorUtility.SetDirty(mat);
        Label(mat);
        return mat;
    }

    static void WritePalette(string path, bool grass)
    {
        const int cols = 8; int rows = grass ? 32 : 2;
        var tex = new Texture2D(cols, rows, TextureFormat.RGBA32, false);
        // base, middle and tip colours (sRGB) for each variant
        Color32[] bases, mids, tips;
        if (grass)
        {
            bases = new[] { C(5, 12, 15), C(4, 10, 16), C(7, 14, 14), C(4, 11, 12), C(6, 11, 17), C(5, 13, 13), C(4, 9, 14), C(8, 13, 16) };
            mids = new[] { C(8, 18, 22), C(7, 15, 24), C(10, 20, 22), C(5, 16, 19), C(8, 15, 25), C(7, 19, 19), C(7, 14, 20), C(11, 18, 23) };
            tips = new[] { C(20, 32, 39), C(17, 26, 40), C(25, 36, 35), C(15, 30, 36), C(19, 28, 42), C(23, 35, 33), C(17, 26, 35), C(28, 35, 40) };
        }
        else
        {
            bases = mids = tips = new[] { C(20, 20, 24), C(26, 25, 29), C(32, 31, 33), C(23, 25, 30), C(38, 37, 38), C(16, 16, 18), C(29, 28, 31), C(42, 40, 40) };
        }
        for (int x = 0; x < cols; x++)
            for (int y = 0; y < rows; y++)
            {
                float t = rows > 2 ? y / (float)(rows - 1) : 0.5f;
                Color c = Color.Lerp(bases[x], mids[x], Smooth01(0f, 0.6f, t));
                c = Color.Lerp(c, tips[x], Smooth01(0.5f, 1f, t));
                tex.SetPixel(x, y, c);
            }
        tex.Apply(false);
        File.WriteAllBytes(Path.GetFullPath(path), tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    static Color32 C(int r, int g, int b) { return new Color32((byte)r, (byte)g, (byte)b, 255); }
}
