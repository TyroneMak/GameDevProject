using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class MazeBuilder
{
    const string RootName = "Maze Zones";
    const string Folder = "Assets/Environment/Maze";
    const string Label = "AIGenerated";
    const float GroundY = 0.937f;
    const float MarkerHeight = 1.45f;
    const float CubeSize = 0.46f;
    const float BarrierHeight = 1.1f;
    const float BarrierOverlap = 0.25f;
    const float BarrierFaceInset = 0.02f;
    const float BarrierLightHeight = 0.4f;
    const float BarrierLightRange = 1.2f;
    const float BarrierLightIntensity = 0.1f;
    const bool BarrierLights = true;
    // White and faint, so a locked passage is only just visible.
    static readonly Color BarrierColor = Color.white;
    const float BarrierIntensity = 0.03f;
    static readonly Color BarrierLightColor = Color.white;

    [MenuItem("Tools/Environment/Build Maze (walls, ground detail, glow, zones)")]
    public static void BuildAllMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Maze: stop Play mode first."); return; }
        Debug.Log(BuildAll());
    }

    [MenuItem("Tools/Environment/Build Maze Zone Markers")]
    public static void BuildZonesMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Maze: stop Play mode first."); return; }
        Debug.Log(BuildZones());
    }

    public static string BuildAll()
    {
        var log = new StringBuilder();
        log.AppendLine(HideRocksInsideMaze());
        log.AppendLine(BasaltBuilder.Build(false));
        Physics.SyncTransforms();
        GroundLookBuilder.BuildDetail();
        RedGlowBuilder.Build();
        log.AppendLine(BuildZones());
        log.AppendLine(MazeMapBuilder.Bake());
        return log.ToString();
    }

    public static string HideRocksInsideMaze()
    {
        var names = new List<string>();
        foreach (var go in MazeLayout.RocksInsideMaze())
        {
            go.SetActive(false);
            names.Add(go.transform.parent != null ? go.transform.parent.name + "/" + go.name : go.name);
        }
        if (names.Count > 0) EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        return "Maze: hid " + names.Count + " old rocks inside the maze" + (names.Count > 0 ? ": " + string.Join(", ", names.ToArray()) : "");
    }

    public static string StyleName(CornerStyle s)
    {
        switch (s)
        {
            case CornerStyle.MetalBasalt: return "Metal Basalt";
            case CornerStyle.Monolith: return "Monolith";
            case CornerStyle.Obsidian: return "Obsidian";
            default: return "Basalt";
        }
    }

    static string SectorName(int sector)
    {
        return sector >= 0 && sector < MazeLayout.SectorNames.Length ? MazeLayout.SectorNames[sector] : "Sector " + (sector + 1);
    }

    public static string BuildZones()
    {
        var layout = MazeLayout.Get();
        var old = GameObject.Find(RootName);
        if (old != null) Object.DestroyImmediate(old);
        var root = new GameObject(RootName);

        EnsureFolder(Folder + "/Materials");
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        var textMat = TextMaterial(font);
        var barrierMat = BarrierMaterial();
        var mats = new Dictionary<CornerStyle, Material>();
        foreach (var s in MazeLayout.SectorStyle) mats[s] = CubeMaterial(s);

        var progress = root.AddComponent<ZoneProgress>();
        progress.requiredZones = MazeLayout.InnerZones;

        var zones = new List<MazeLayout.Zone>(layout.zones);
        zones.Sort((a, b) => a.number.CompareTo(b.number));
        var built = new List<PuzzleZone>();
        foreach (var z in zones)
        {
            if (!mats.ContainsKey(z.style)) mats[z.style] = CubeMaterial(z.style);
            built.Add(BuildZone(root.transform, z, mats[z.style], font, textMat));
        }

        var holder = new GameObject("Barriers");
        holder.transform.SetParent(root.transform, false);
        var pairCount = new Dictionary<string, int>();
        var barriers = new List<ZoneBarrier>();
        foreach (var p in layout.passages)
        {
            if (!p.locked) continue;
            string key = Mathf.Min(p.zoneA, p.zoneB).ToString("00") + "-" + Mathf.Max(p.zoneA, p.zoneB).ToString("00");
            pairCount.TryGetValue(key, out int seen);
            pairCount[key] = seen + 1;
            barriers.Add(BuildBarrier(holder.transform, p, "Barrier " + key + (seen > 0 ? " (" + (seen + 1) + ")" : ""), barrierMat));
        }

        progress.zones = built.ToArray();
        progress.barriers = barriers.ToArray();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        return "Maze: " + built.Count + " zones with markers, " + barriers.Count + " locked barriers (zones " + (MazeLayout.InnerZones + 1) + "-" + MazeLayout.ZoneCount + " open after zones 1-" + MazeLayout.InnerZones + " are complete)";
    }

    static PuzzleZone BuildZone(Transform parent, MazeLayout.Zone z, Material cubeMat, TMP_FontAsset font, Material textMat)
    {
        string sectorName = SectorName(z.sector);
        var zone = new GameObject("Zone " + z.number.ToString("00") + " " + sectorName);
        zone.transform.SetParent(parent, false);
        zone.transform.position = new Vector3(z.centre.x, GroundY, z.centre.y);

        var marker = new GameObject("Marker");
        marker.transform.SetParent(zone.transform, false);
        marker.transform.localPosition = new Vector3(0f, MarkerHeight, 0f);

        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = "Cube";
        Object.DestroyImmediate(cube.GetComponent<Collider>());
        cube.transform.SetParent(marker.transform, false);
        cube.transform.localScale = Vector3.one * CubeSize;
        var mr = cube.GetComponent<MeshRenderer>();
        mr.sharedMaterial = cubeMat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.lightProbeUsage = LightProbeUsage.Off;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

        var labels = new List<TMP_Text>();
        var faces = new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right, Vector3.down };
        foreach (var n in faces)
        {
            var lb = new GameObject("Label");
            lb.transform.SetParent(marker.transform, false);
            lb.transform.localPosition = n * (CubeSize * 0.5f + 0.003f);
            lb.transform.localRotation = Quaternion.LookRotation(-n, n == Vector3.down ? Vector3.forward : Vector3.up);
            var tmp = lb.AddComponent<TextMeshPro>();
            tmp.font = font;
            tmp.fontSharedMaterial = textMat;
            tmp.text = PuzzleZone.LabelFor(z.number, sectorName, false, false);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.2f;
            tmp.fontSizeMax = 4f;
            tmp.lineSpacing = -18f;
            tmp.color = Color.white;
            tmp.rectTransform.sizeDelta = new Vector2(CubeSize * 0.86f, CubeSize * 0.86f);
            var tr = lb.GetComponent<MeshRenderer>();
            tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.lightProbeUsage = LightProbeUsage.Off;
            tr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            labels.Add(tmp);
        }

        var pz = zone.AddComponent<PuzzleZone>();
        pz.number = z.number;
        pz.sector = z.sector;
        pz.sectorName = sectorName;
        pz.styleName = StyleName(z.style);
        pz.clearRadius = z.clearRadius;
        pz.marker = marker.transform;
        pz.cube = mr;
        pz.labels = labels.ToArray();
        pz.SetLocked(z.number > MazeLayout.InnerZones);
        return pz;
    }

    static ZoneBarrier BuildBarrier(Transform parent, MazeLayout.Passage p, string name, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var across = new Vector3(p.across.x, 0f, p.across.y);
        if (across.sqrMagnitude < 0.0001f) across = Vector3.forward;
        go.transform.position = new Vector3(p.pos.x, GroundY, p.pos.y);
        go.transform.rotation = Quaternion.LookRotation(across.normalized, Vector3.up);

        float width = p.width + 2f * BarrierOverlap;
        float depth = Mathf.Max(p.depth, 0.2f);

        var box = go.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, BarrierHeight * 0.5f, 0f);
        box.size = new Vector3(width, BarrierHeight, depth);

        var faces = new List<Renderer>();
        for (int side = 0; side < 2; side++)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = side == 0 ? "Face A" : "Face B";
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(go.transform, false);
            float z = (depth * 0.5f - BarrierFaceInset) * (side == 0 ? -1f : 1f);
            quad.transform.localPosition = new Vector3(0f, BarrierHeight * 0.5f, z);
            quad.transform.localScale = new Vector3(width, BarrierHeight, 1f);
            var r = quad.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            faces.Add(r);
        }

        Light light = null;
        if (BarrierLights)
        {
            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(go.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, BarrierLightHeight, 0f);
            light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = BarrierLightColor;
            light.intensity = BarrierLightIntensity;
            light.range = BarrierLightRange;
            light.shadows = LightShadows.None;
            light.bounceIntensity = 0f;
            light.lightmapBakeType = LightmapBakeType.Realtime;
        }

        var zb = go.AddComponent<ZoneBarrier>();
        zb.zoneA = p.zoneA;
        zb.zoneB = p.zoneB;
        zb.blocker = box;
        zb.fields = faces.ToArray();
        zb.glowLight = light;
        return zb;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int cut = path.LastIndexOf('/');
        EnsureFolder(path.Substring(0, cut));
        AssetDatabase.CreateFolder(path.Substring(0, cut), path.Substring(cut + 1));
    }

    static Material CubeMaterial(CornerStyle t)
    {
        string path = Folder + "/Materials/ZoneCube_" + StyleName(t).Replace(" ", "") + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
            AssetDatabase.SetLabels(mat, new[] { Label });
        }
        Color c = MapCorners.HazeColor(t);
        mat.SetColor("_BaseColor", c * 0.22f + new Color(0.02f, 0.02f, 0.02f, 1f));
        mat.SetFloat("_Metallic", 0.5f);
        mat.SetFloat("_Smoothness", 0.6f);
        mat.SetColor("_EmissionColor", c * 0.9f);
        mat.EnableKeyword("_EMISSION");
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material BarrierMaterial()
    {
        string path = Folder + "/Materials/ZoneBarrier.mat";
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(Folder + "/ZoneBarrier.shader");
        if (shader == null) shader = Shader.Find("Environment/Zone Barrier");
        if (shader == null)
        {
            Debug.LogWarning("Maze: ZoneBarrier.shader not found, the barriers use the red haze shader instead.");
            shader = Shader.Find("Environment/Red Haze Glow");
        }
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
            AssetDatabase.SetLabels(mat, new[] { Label });
        }
        else if (mat.shader != shader) mat.shader = shader;
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", BarrierColor);
        if (mat.HasProperty("_Intensity")) mat.SetFloat("_Intensity", BarrierIntensity);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material TextMaterial(TMP_FontAsset font)
    {
        string path = Folder + "/Materials/ZoneNumber.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/TextMesh Pro/Shaders/TMP_SDF-URP Unlit.shadergraph");
        if (mat == null)
        {
            mat = new Material(font.material);
            AssetDatabase.CreateAsset(mat, path);
            AssetDatabase.SetLabels(mat, new[] { Label });
        }
        else mat.CopyPropertiesFromMaterial(font.material);
        if (shader != null) mat.shader = shader;
        mat.SetColor("_FaceColor", Color.white);
        mat.SetColor("_OutlineColor", new Color(0f, 0f, 0f, 1f));
        mat.SetFloat("_OutlineWidth", 0.18f);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
