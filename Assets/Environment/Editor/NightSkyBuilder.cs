using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class NightSkyBuilder
{
    const string Folder = "Assets/Environment/Sky";
    const string TexPath = Folder + "/AlienNightSky_Nebula.png";
    const string DayTexPath = Folder + "/AlienNightSky_Day.png";
    const string MatPath = Folder + "/AlienNightSky.mat";
    const int Width = 4096, Height = 2048;
    const string Label = "AIGenerated";

    // Layout, in degrees: azimuth is measured from the player's starting view (+ = to the right), elevation from
    // the horizon.
    static readonly Vector2 Planet = new Vector2(-24f, 24f);
    const float PlanetRadius = 8f;
    const float RingOpening = 14f, RingRoll = 12f;      // how far we see onto the rings, and their tilt on screen
    const float StormAzimuth = 45f, StormHalfWidth = 30f;   // where the lightning strikes
    const float AuroraAzimuth = 64f, AuroraHalfWidth = 26f;
    static readonly Vector2 PurpleSide = new Vector2(55f, 20f);
    const float ReflectionStrength = 0.35f;              // how much shiny surfaces reflect the sky
    const float Exposure = 0.56f;                        // 0.7 made 20% darker on 21 December 2026
    static readonly Vector2 NoonSun = new Vector2(180f, 50f);   // NightProgression's sun at midday (world azimuth)

    [MenuItem("Tools/Environment/Build Night Sky")]
    public static void Build()
    {
        var bakeShader = Shader.Find("Hidden/AlienNightSkyBake");
        var skyShader = Shader.Find("Skybox/Alien Night Sky");
        if (bakeShader == null || skyShader == null)
        {
            Debug.LogError("[NightSky] Shaders not found - are AlienNightSky.shader and AlienNightSkyBake.shader in Environment/Sky?");
            return;
        }
        Directory.CreateDirectory(Folder);

        var player = GameObject.Find("PlayerCapsule");
        float yaw = player != null ? player.transform.eulerAngles.y : 0f;
        Vector3 Dir(Vector2 azEl)
        {
            float a = (azEl.x + yaw) * Mathf.Deg2Rad, e = azEl.y * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Cos(a) * Mathf.Cos(e));
        }

        Vector3 planet = Dir(Planet);
        Vector3 right = Vector3.Cross(Vector3.up, planet).normalized;   // screen axes around the planet
        Vector3 up = Vector3.Cross(planet, right);
        float roll = RingRoll * Mathf.Deg2Rad, open = RingOpening * Mathf.Deg2Rad;
        Vector3 ringAxis = (Mathf.Cos(open) * (Mathf.Cos(roll) * up - Mathf.Sin(roll) * right) - Mathf.Sin(open) * planet).normalized;
        Vector3 sun = (-planet * 0.7f - right * 0.6f + up * 0.4f).normalized;       // lit from the front left
        Vector3 breakSide = (right * 0.85f - up * 0.4f - planet * 0.2f).normalized;   // the lower right edge
        Vector3 aurora = Dir(new Vector2(AuroraAzimuth, 0f));
        Vector3 storm = Dir(new Vector2(StormAzimuth, 0f));

        // 1. Bake the storm clouds, by night and (the same clouds) by day.
        var nebula = Bake(bakeShader, TexPath, Dir(PurpleSide), sun,
            sky: new Color(0.03f, 0.045f, 0.06f), haze: new Color(0.13f, 0.2f, 0.2f),
            ground: new Color(0.03f, 0.04f, 0.08f),                               // same as NightProgression's fog
            cloudDark: new Color(0.11f, 0.16f, 0.17f), cloudLit: new Color(0.46f, 0.63f, 0.59f),
            cloudPurple: new Color(0.5f, 0.38f, 0.7f));
        float noonAz = NoonSun.x * Mathf.Deg2Rad, noonEl = NoonSun.y * Mathf.Deg2Rad;
        var noon = new Vector3(Mathf.Sin(noonAz) * Mathf.Cos(noonEl), Mathf.Sin(noonEl), Mathf.Cos(noonAz) * Mathf.Cos(noonEl));
        var daySky = Bake(bakeShader, DayTexPath, Dir(PurpleSide), noon,
            sky: new Color(0.1f, 0.27f, 0.38f), haze: new Color(0.5f, 0.58f, 0.56f),
            ground: new Color(0.25f, 0.3f, 0.33f),
            cloudDark: new Color(0.36f, 0.42f, 0.45f), cloudLit: new Color(0.82f, 0.86f, 0.82f),
            cloudPurple: new Color(0.74f, 0.66f, 0.86f));

        // 2. The sky material.
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (mat == null)
        {
            mat = new Material(skyShader) { name = "AlienNightSky" };
            AssetDatabase.CreateAsset(mat, MatPath);
        }
        mat.shader = skyShader;
        mat.SetTexture("_NebulaTex", nebula);
        mat.SetFloat("_Exposure", Exposure);   // darker than the colours above; NightProgression dims it further over the night
        mat.SetTexture("_DayTex", daySky);
        mat.SetFloat("_Day", 0f);              // NightProgression raises it by day, on its own copy of the material
        mat.SetColor("_DayGroundColor", new Color(0.25f, 0.3f, 0.33f));
        mat.SetVector("_SunDir", noon);
        mat.SetColor("_SunColor", new Color(1f, 0.95f, 0.85f));
        mat.SetFloat("_SunSize", 1.4f);
        mat.SetColor("_DawnColor", new Color(1f, 0.5f, 0.32f));
        // Every colour is set here (not left to the shader defaults) so re-running always gives the same sky.
        mat.SetFloat("_StarBrightness", 1.1f);
        mat.SetFloat("_StarDensity", 0.6f);
        mat.SetFloat("_ClearSky", 0.03f);
        mat.SetColor("_BoltColor", new Color(0.85f, 0.8f, 1f));
        mat.SetColor("_BoltGlow", new Color(0.6f, 0.4f, 1f));
        mat.SetFloat("_BoltRate", 1f);
        mat.SetFloat("_ForceBolt", 0f);
        mat.SetColor("_AuroraColorA", new Color(0.3f, 0.95f, 0.6f));
        mat.SetColor("_AuroraColorB", new Color(0.5f, 0.3f, 0.9f));
        mat.SetFloat("_AuroraStrength", 0.5f);
        mat.SetFloat("_AuroraSpeed", 1f);
        mat.SetColor("_PlanetColorA", new Color(0.62f, 0.63f, 0.62f));
        mat.SetColor("_PlanetColorB", new Color(0.36f, 0.37f, 0.38f));
        mat.SetColor("_CoreGlow", new Color(0.35f, 0.9f, 0.8f));
        mat.SetColor("_RingColor", new Color(0.62f, 0.62f, 0.6f));
        mat.SetFloat("_RingInner", 1.35f);
        mat.SetFloat("_RingOuter", 2.3f);
        mat.SetFloat("_Veil", 0.3f);
        mat.SetColor("_GroundColor", new Color(0.03f, 0.04f, 0.08f));
        mat.SetVector("_BoltDir", storm);
        mat.SetFloat("_BoltWidth", StormHalfWidth);
        mat.SetVector("_AuroraDir", aurora);
        mat.SetFloat("_AuroraWidth", AuroraHalfWidth);
        mat.SetVector("_LightDir", sun);
        mat.SetVector("_PlanetDir", planet);
        mat.SetFloat("_PlanetRadius", PlanetRadius);
        mat.SetVector("_RingNormal", ringAxis);
        mat.SetVector("_BreakDir", breakSide);
        EditorUtility.SetDirty(mat);

        foreach (var path in new[] { TexPath, DayTexPath, MatPath, Folder + "/AlienNightSky.shader", Folder + "/AlienNightSkyBake.shader", Folder + "/AlienSkyCommon.cginc" })
        {
            var asset = AssetDatabase.LoadMainAssetAtPath(path);
            if (asset != null) AssetDatabase.SetLabels(asset, new[] { Label });
        }
        AssetDatabase.SaveAssets();

        // 3. Put it on the scene. The old sky lit nothing (its sun was below the horizon), so ambient stays black.
        RenderSettings.skybox = mat;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Color.black;
        RenderSettings.reflectionIntensity = ReflectionStrength;
        DynamicGI.UpdateEnvironment();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[NightSky] Built: " + MatPath + " is now the skybox. Save the scene to keep it.");
    }

    static Texture2D Bake(Shader bakeShader, string path, Vector3 purpleDir, Vector3 lightDir, Color sky, Color haze,
        Color ground, Color cloudDark, Color cloudLit, Color cloudPurple)
    {
        var bake = new Material(bakeShader);
        bake.SetColor("_SkyColor", sky);
        bake.SetColor("_HazeColor", haze);
        bake.SetColor("_GroundColor", ground);
        bake.SetColor("_CloudDark", cloudDark);
        bake.SetColor("_CloudLit", cloudLit);
        bake.SetColor("_CloudPurple", cloudPurple);
        bake.SetVector("_PurpleDir", purpleDir);
        bake.SetVector("_LightDir", lightDir);
        bake.SetFloat("_Coverage", 0.31f);   // the same for both bakes, so the clouds keep their shapes from night to day
        bake.SetFloat("_Swirl", 2.6f);

        var rt = RenderTexture.GetTemporary(Width, Height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        Graphics.Blit(null, rt, bake);
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false, true);
        tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(bake);
        RenderTexture.ReleaseTemporary(rt);

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Default;
        imp.sRGBTexture = true;
        imp.alphaSource = TextureImporterAlphaSource.None;
        imp.mipmapEnabled = false;           // always shown larger than its pixels, and no seam at the wrap
        imp.wrapModeU = TextureWrapMode.Repeat;
        imp.wrapModeV = TextureWrapMode.Clamp;
        imp.filterMode = FilterMode.Bilinear;
        imp.npotScale = TextureImporterNPOTScale.None;
        imp.maxTextureSize = 4096;
        imp.textureCompression = TextureImporterCompression.Compressed;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
