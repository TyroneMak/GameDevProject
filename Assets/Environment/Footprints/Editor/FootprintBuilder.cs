using System.IO;
using StarterAssets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class FootprintBuilder
{
    const string Dir = "Assets/Environment/Footprints";
    const string AlbedoPath = Dir + "/Footprint_Albedo.png";
    const string NormalPath = Dir + "/Footprint_Normal.png";
    const string MaterialPath = Dir + "/Footprint.mat";
    const string ClipFolder = Dir + "/Audio/";
    const int WalkClips = 6, RunClips = 7;

    // The dry grey soil as it renders under the flashlight (sRGB). The sole is baked far darker than this so it still
    // shows where the beam makes the ground glare.
    static readonly Color Soil = new Color(0.30f, 0.30f, 0.32f);
    // Size of the print quad; keep in step with Footprints.printSize.
    static readonly Vector2 Quad = new Vector2(0.0275f, 0.055f);

    [MenuItem("Tools/Environment/Build Footprint Assets")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }

        Directory.CreateDirectory(Dir);
        Texture2D albedo, normal;
        FootprintBaker.Bake(Soil, Quad, out albedo, out normal);
        File.WriteAllBytes(AlbedoPath, albedo.EncodeToPNG());
        File.WriteAllBytes(NormalPath, normal.EncodeToPNG());
        Object.DestroyImmediate(albedo);
        Object.DestroyImmediate(normal);
        AssetDatabase.ImportAsset(AlbedoPath, ImportAssetOptions.ForceUpdate);
        AssetDatabase.ImportAsset(NormalPath, ImportAssetOptions.ForceUpdate);

        var ai = (TextureImporter)AssetImporter.GetAtPath(AlbedoPath);
        ai.textureType = TextureImporterType.Default;
        ai.sRGBTexture = true;
        ai.alphaSource = TextureImporterAlphaSource.FromInput;
        ai.alphaIsTransparency = true;
        ai.mipmapEnabled = true;
        ai.wrapMode = TextureWrapMode.Clamp;
        ai.filterMode = FilterMode.Bilinear;
        ai.anisoLevel = 8;
        ai.maxTextureSize = 256;
        ai.textureCompression = TextureImporterCompression.Compressed;
        ai.SaveAndReimport();

        var ni = (TextureImporter)AssetImporter.GetAtPath(NormalPath);
        ni.textureType = TextureImporterType.NormalMap;
        ni.mipmapEnabled = true;
        ni.wrapMode = TextureWrapMode.Clamp;
        ni.filterMode = FilterMode.Bilinear;
        ni.anisoLevel = 8;
        ni.maxTextureSize = 256;
        ni.textureCompression = TextureImporterCompression.Compressed;
        ni.SaveAndReimport();

        var albedoTex = AssetDatabase.LoadAssetAtPath<Texture2D>(AlbedoPath);
        var normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(NormalPath);

        var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, MaterialPath);
        }
        SetupMaterial(mat, albedoTex, normalTex);

        AssetDatabase.SetLabels(albedoTex, new[] { "AIGenerated" });
        AssetDatabase.SetLabels(normalTex, new[] { "AIGenerated" });
        AssetDatabase.SetLabels(mat, new[] { "AIGenerated" });
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        Debug.Log("[Footprints] Built " + AlbedoPath + ", " + NormalPath + " and " + MaterialPath);
    }

    // A lit, alpha-blended quad material: it takes the flashlight and the other lights like the ground does.
    static void SetupMaterial(Material m, Texture2D albedo, Texture2D normal)
    {
        m.shader = Shader.Find("Universal Render Pipeline/Lit");
        m.SetTexture("_BaseMap", albedo);
        m.SetTexture("_BumpMap", normal);
        m.SetFloat("_BumpScale", 1f);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Metallic", 0f);
        m.SetFloat("_Smoothness", 0.06f);
        m.SetFloat("_SpecularHighlights", 0f);
        m.SetFloat("_EnvironmentReflections", 0f);
        m.SetFloat("_Cull", 2f);

        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_AlphaClip", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_BlendModePreserveSpecular", 0f);
        m.SetFloat("_ZWrite", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = 2990;

        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.EnableKeyword("_NORMALMAP");
        m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        m.DisableKeyword("_ALPHATEST_ON");
        m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        m.DisableKeyword("_ALPHAMODULATE_ON");
        m.SetShaderPassEnabled("ShadowCaster", false);
        m.SetShaderPassEnabled("DepthOnly", false);
    }

    [MenuItem("Tools/Environment/Add Footprints To Player")]
    public static void WirePlayer()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        var tpc = Object.FindFirstObjectByType<ThirdPersonController>();
        if (tpc == null) { Debug.LogWarning("[Footprints] No ThirdPersonController in the open scene."); return; }
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat == null) { Debug.LogWarning("[Footprints] Run Tools > Environment > Build Footprint Assets first."); return; }

        var go = tpc.gameObject;
        var prints = go.GetComponent<Footprints>();
        if (prints == null) prints = Undo.AddComponent<Footprints>(go);
        var audio = go.GetComponent<FootstepAudio>();
        if (audio == null) audio = Undo.AddComponent<FootstepAudio>(go);

        var so = new SerializedObject(prints);
        so.FindProperty("printMaterial").objectReferenceValue = mat;
        so.ApplyModifiedProperties();

        var so2 = new SerializedObject(audio);
        SetClips(so2.FindProperty("clips"), "SoilWalk_", WalkClips);
        SetClips(so2.FindProperty("sprintClips"), "SoilRun_", RunClips);
        // The soil recording is already soft, so it needs far less muffling than the old Starter Assets clips.
        so2.FindProperty("volume").floatValue = 0.2f;
        so2.FindProperty("sprintVolume").floatValue = 1.8f;
        so2.FindProperty("pitch").floatValue = 1f;
        so2.FindProperty("pitchVariation").floatValue = 0.05f;
        so2.FindProperty("cutoff").floatValue = 10000f;
        so2.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(go.scene);
        Debug.Log("[Footprints] Footprints and FootstepAudio set up on " + go.name + ".");
    }

    static void SetClips(SerializedProperty arr, string prefix, int count)
    {
        arr.arraySize = count;
        for (int i = 0; i < count; i++)
            arr.GetArrayElementAtIndex(i).objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<AudioClip>(ClipFolder + prefix + (i + 1).ToString("00") + ".wav");
    }
}
