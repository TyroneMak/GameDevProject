using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Gives the big Meshy rocks and the crystals a band of grey sand at the bottom, so they run into the
// ground without a hard line. The sand is done in the RockSandBase shader; this swaps the materials.
public static class RockSandBuilder
{
    const string Dir = "Assets/Environment/RockBase";
    const string TexPath = Dir + "/Textures/GreySand.png";
    const string MatDir = Dir + "/Materials";
    const string SourcesPath = Dir + "/sand_sources.json";
    const string ShaderName = "Environment/RockSandBase";
    const string Label = "AIGenerated";
    const float FallbackGroundY = 0.937f;

    // Meshes that get the sand: the big rocks / mountains, every crystal model and the crystal trees.
    static readonly string[] MeshFolders = { "Assets/Big rocks/", "Assets/lowres mountains/", "Assets/Crystal/", "Assets/lowres crystal/", TreeFolder };
    const string OptimisedCrystal = "Crystal (optimised).asset";
    const string TreeFolder = "Assets/Meshy_AI_RemeshedVolumetricCrystalTree";
    // Where the crystal tree's trunk forks into branches, as a share of the mesh height from the bottom.
    const float TreeTrunkTop = 0.32f;

    [System.Serializable] class Source { public string sand, path, name; }
    [System.Serializable] class SourceList { public List<Source> items = new List<Source>(); }

    static bool IsTarget(Mesh mesh)
    {
        if (mesh == null) return false;
        string p = AssetDatabase.GetAssetPath(mesh);
        if (string.IsNullOrEmpty(p)) return false;
        if (p.EndsWith(OptimisedCrystal)) return true;
        foreach (var f in MeshFolders) if (p.StartsWith(f)) return true;
        return false;
    }

    static bool IsTree(string path) => path.StartsWith(TreeFolder);

    static List<MeshRenderer> Targets()
    {
        var list = new List<MeshRenderer>();
        foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!IsTarget(mf.sharedMesh)) continue;
            var mr = mf.GetComponent<MeshRenderer>();
            if (mr != null) list.Add(mr);
        }
        return list;
    }

    [MenuItem("Tools/Environment/Add Sand To Rock Bases")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[RockSand] Leave Play mode first."); return; }
        var shader = Shader.Find(ShaderName);
        if (shader == null) { Debug.LogError("[RockSand] Shader " + ShaderName + " not found."); return; }

        Directory.CreateDirectory(Dir + "/Textures");
        Directory.CreateDirectory(MatDir);
        var sandTex = BakeSandTexture();

        var targets = Targets();
        float groundY = MeasureGround(targets, out string groundNote);

        var sources = LoadSources();
        var made = new Dictionary<Material, Material>();
        int swapped = 0;
        foreach (var mr in targets)
        {
            var mats = mr.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                var src = mats[i];
                if (src == null || src.shader == shader) continue;
                if (!made.TryGetValue(src, out var sand))
                {
                    sand = SandMaterial(src, shader, sandTex, groundY, sources);
                    made[src] = sand;
                }
                mats[i] = sand;
                changed = true;
            }
            if (!changed) continue;
            Undo.RecordObject(mr, "Add Sand To Rock Bases");
            mr.sharedMaterials = mats;
            swapped++;
        }

        // Materials made on an earlier run get the current settings too.
        foreach (var s in sources.items)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(s.sand);
            if (m != null) Configure(m, sandTex, groundY, s.path);
        }

        SaveSources(sources);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log($"[RockSand] {targets.Count} rock/crystal renderers, {swapped} switched to sand-base materials ({made.Count} new). Ground Y {groundY:F3} ({groundNote}).");
    }

    [MenuItem("Tools/Environment/Remove Sand From Rock Bases")]
    public static void Remove()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[RockSand] Leave Play mode first."); return; }
        var sources = LoadSources();
        var back = new Dictionary<Material, Material>();
        foreach (var s in sources.items)
        {
            var sand = AssetDatabase.LoadAssetAtPath<Material>(s.sand);
            var orig = FindMaterial(s.path, s.name);
            if (sand != null && orig != null) back[sand] = orig;
        }
        int n = 0;
        foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var mats = mr.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] != null && back.TryGetValue(mats[i], out var orig)) { mats[i] = orig; changed = true; }
            if (!changed) continue;
            Undo.RecordObject(mr, "Remove Sand From Rock Bases");
            mr.sharedMaterials = mats;
            n++;
        }
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log($"[RockSand] {n} renderers back on their original materials.");
    }

    // ------------------------------------------------------------------ materials
    static Material SandMaterial(Material src, Shader shader, Texture2D sandTex, float groundY, SourceList sources)
    {
        string srcPath = AssetDatabase.GetAssetPath(src);
        string path = MatDir + "/" + NiceName(src, srcPath) + "_SandBase.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool fresh = mat == null;
        if (fresh)
        {
            mat = new Material(src) { shader = shader };   // keeps the rock's own texture, colour and smoothness
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.name = Path.GetFileNameWithoutExtension(path);
        Configure(mat, sandTex, groundY, srcPath);
        AssetDatabase.SetLabels(mat, new[] { Label });

        sources.items.RemoveAll(s => s.sand == path);
        sources.items.Add(new Source { sand = path, path = srcPath, name = src.name });
        return mat;
    }

    static void Configure(Material mat, Texture2D sandTex, float groundY, string srcPath)
    {
        bool tree = IsTree(srcPath);
        bool crystal = srcPath.Contains("rystal");
        mat.SetTexture("_SandMap", sandTex);
        mat.SetFloat("_GroundY", groundY);
        mat.SetFloat("_SandHeight", crystal ? 0.12f : 0.18f);
        // Trees get a level line halfway up the trunk rather than the rocks' ragged band.
        mat.SetFloat("_SandTrunk", tree ? 1f : 0f);
        mat.SetFloat("_SandTrunkTop", tree ? TrunkTopY(srcPath) : 0f);
        mat.SetFloat("_SandTrunkFrac", 0.5f);
        mat.SetFloat("_SandWave", tree ? 0.15f : 0.45f);
        mat.SetFloat("_SandContrast", tree ? 2.5f : 1.7f);
        mat.SetFloat("_SandCrevice", tree ? 0.4f : 1.2f);
        mat.SetFloat("_SandCreviceRef", AverageLuminance(mat));
        EditorUtility.SetDirty(mat);
    }

    static float TrunkTopY(string meshPath)
    {
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(meshPath))
            if (o is Mesh mesh) return mesh.bounds.min.y + TreeTrunkTop * mesh.bounds.size.y;
        return 0f;
    }

    // Average linear brightness of the rock's own texture, so "darker than usual" works on pale crystals too.
    static float AverageLuminance(Material mat)
    {
        var c = mat.GetColor("_BaseColor").linear;
        var tex = mat.GetTexture("_BaseMap");
        float tint = 0.3f * c.r + 0.59f * c.g + 0.11f * c.b;
        if (tex == null) return Mathf.Max(0.02f, tint);
        var big = RenderTexture.GetTemporary(256, 256, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
        var small = RenderTexture.GetTemporary(32, 32, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
        Graphics.Blit(tex, big);
        Graphics.Blit(big, small);
        var prev = RenderTexture.active;
        RenderTexture.active = small;
        var read = new Texture2D(32, 32, TextureFormat.RGBAFloat, false, true);
        read.ReadPixels(new Rect(0, 0, 32, 32), 0, 0);
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(big);
        RenderTexture.ReleaseTemporary(small);
        double sum = 0;
        foreach (var p in read.GetPixels()) sum += 0.3 * p.r + 0.59 * p.g + 0.11 * p.b;
        Object.DestroyImmediate(read);
        return Mathf.Max(0.02f, (float)(sum / 1024.0) * tint);
    }

    static string NiceName(Material src, string srcPath)
    {
        if (srcPath.StartsWith("Assets/Big rocks/")) return "BigRock";
        if (IsTree(srcPath)) return "CrystalTree";
        if (srcPath.Contains("rystal")) return "Crystal";
        string n = src.name;
        foreach (char c in Path.GetInvalidFileNameChars()) n = n.Replace(c, '_');
        return n;
    }

    static Material FindMaterial(string path, string name)
    {
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
            if (o is Material m && m.name == name) return m;
        return null;
    }

    static SourceList LoadSources()
    {
        if (!File.Exists(SourcesPath)) return new SourceList();
        return JsonUtility.FromJson<SourceList>(File.ReadAllText(SourcesPath)) ?? new SourceList();
    }

    static void SaveSources(SourceList list)
    {
        File.WriteAllText(SourcesPath, JsonUtility.ToJson(list, true));
        AssetDatabase.ImportAsset(SourcesPath);
    }

    // ------------------------------------------------------------------ ground
    // The ground blocks' top, measured around each rock (other rocks and the basalt walls are ignored).
    static float MeasureGround(List<MeshRenderer> targets, out string note)
    {
        var hs = new List<float>();
        foreach (var mr in targets)
        {
            if (!mr.gameObject.activeInHierarchy) continue;
            var b = mr.bounds;
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                var o = new Vector3(b.center.x + Mathf.Cos(a) * (b.extents.x + 0.1f), b.max.y + 5f, b.center.z + Mathf.Sin(a) * (b.extents.z + 0.1f));
                foreach (var h in Physics.RaycastAll(o, Vector3.down, 20f, ~0, QueryTriggerInteraction.Ignore))
                    if (IsGroundBlock(h.collider.transform)) hs.Add(h.point.y);
            }
        }
        if (hs.Count == 0) { note = "no ground found, using the default"; return FallbackGroundY; }
        hs.Sort();
        float med = hs[hs.Count / 2];
        note = $"{hs.Count} samples, {hs[0]:F3} to {hs[hs.Count - 1]:F3}";
        return med;
    }

    static bool IsGroundBlock(Transform t)
    {
        for (; t != null; t = t.parent)
            if (t.name.StartsWith("Alien Ground Block")) return true;
        return false;
    }

    // ------------------------------------------------------------------ texture
    // Tileable grey sand: fine grains, soft clumps and a few pebbles, about the ground's colour.
    // The alpha is slow noise the shader uses for the wavy top edge of the sand.
    static Texture2D BakeSandTexture()
    {
        const int size = 512;
        var px = new Color32[size * size];
        var clump = Lattice(24, 11);
        var clump2 = Lattice(64, 12);
        var tint = Lattice(6, 13);
        var edge = Lattice(4, 14);
        var edge2 = Lattice(8, 15);
        var edge3 = Lattice(16, 16);
        var rng = new System.Random(4711);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = (float)x / size, v = (float)y / size;
            float c = Noise(u, v, 24, clump) * 0.6f + Noise(u, v, 64, clump2) * 0.4f;   // 0..1
            float grain = (float)rng.NextDouble();
            float lum = 50f + (c - 0.5f) * 12f + (grain - 0.5f) * 16f;
            double s = rng.NextDouble();
            if (s < 0.0035) lum = 26f + 8f * grain;          // dark pebble
            else if (s < 0.0055) lum = 74f + 10f * grain;    // pale grain
            float warm = (Noise(u, v, 6, tint) - 0.5f) * 4f;
            byte r = (byte)Mathf.Clamp(Mathf.RoundToInt(lum + warm), 0, 255);
            byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(lum + warm * 0.4f), 0, 255);
            byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(lum + 2f - warm * 0.5f), 0, 255);
            float e = Noise(u, v, 4, edge) * 0.55f + Noise(u, v, 8, edge2) * 0.3f + Noise(u, v, 16, edge3) * 0.15f;
            byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(e * 255f), 0, 255);
            px[y * size + x] = new Color32(r, g, b, a);
        }
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.SetPixels32(px);
        tex.Apply();
        File.WriteAllBytes(TexPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(TexPath, ImportAssetOptions.ForceUpdate);
        var ti = (TextureImporter)AssetImporter.GetAtPath(TexPath);
        ti.textureType = TextureImporterType.Default;
        ti.sRGBTexture = true;
        ti.alphaSource = TextureImporterAlphaSource.FromInput;
        ti.alphaIsTransparency = false;
        ti.mipmapEnabled = true;
        ti.wrapMode = TextureWrapMode.Repeat;
        ti.filterMode = FilterMode.Trilinear;
        ti.anisoLevel = 4;
        ti.maxTextureSize = 512;
        ti.textureCompression = TextureImporterCompression.Compressed;
        ti.SaveAndReimport();
        var asset = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);
        AssetDatabase.SetLabels(asset, new[] { Label });
        return asset;
    }

    static float[] Lattice(int cells, int seed)
    {
        var r = new System.Random(seed);
        var l = new float[cells * cells];
        for (int i = 0; i < l.Length; i++) l[i] = (float)r.NextDouble();
        return l;
    }

    // Value noise that wraps every 'cells' cells, so the texture tiles.
    static float Noise(float u, float v, int cells, float[] lat)
    {
        float x = u * cells, y = v * cells;
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        int xa = ((x0 % cells) + cells) % cells, xb = (xa + 1) % cells;
        int ya = ((y0 % cells) + cells) % cells, yb = (ya + 1) % cells;
        float a = Mathf.Lerp(lat[ya * cells + xa], lat[ya * cells + xb], fx);
        float b = Mathf.Lerp(lat[yb * cells + xa], lat[yb * cells + xb], fx);
        return Mathf.Lerp(a, b, fy);
    }
}
