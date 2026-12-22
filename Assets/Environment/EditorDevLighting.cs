using UnityEngine;
using UnityEngine.Rendering;

[DefaultExecutionOrder(1000)]
public class EditorDevLighting : MonoBehaviour
{
    [Tooltip("Brighten the outdoors while playing in the Unity Editor. Builds are never affected.")]
    public bool brighterInEditor = true;
    [Tooltip("Lowest ambient light (linear) while playing in the Editor. Daylight is about 0.26 / 0.3 / 0.34.")]
    public Color minAmbient = new Color(0.14f, 0.15f, 0.19f);
    [Tooltip("Lowest sky brightness (the sky material's Exposure) while playing in the Editor.")]
    public float minSkyExposure = 0.7f;
    [Tooltip("The fog density is multiplied by this while playing in the Editor (lower = you see further).")]
    [Range(0f, 1f)] public float fogMultiplier = 0.35f;

    float _lastFog = -1f;

    void Awake()
    {
        if (!Application.isEditor) enabled = false;
    }

    void LateUpdate()
    {
        if (!brighterInEditor) return;

        // Ambient: NightProgression sets both the flat colour and the probe every frame; keep the brighter of the two.
        Color amb = RenderSettings.ambientLight.linear;
        Color lifted = new Color(Mathf.Max(amb.r, minAmbient.r), Mathf.Max(amb.g, minAmbient.g), Mathf.Max(amb.b, minAmbient.b));
        if (lifted != amb)
        {
            RenderSettings.ambientLight = lifted.gamma;
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(lifted);
            RenderSettings.ambientProbe = sh;
        }

        var sky = RenderSettings.skybox;
        if (sky != null && sky.HasProperty("_Exposure") && sky.GetFloat("_Exposure") < minSkyExposure)
            sky.SetFloat("_Exposure", minSkyExposure);

        // Fog: thin out the value NightProgression wrote this frame. If nothing rewrote it since last frame it is
        // still our own value, so leave it (otherwise it would keep shrinking).
        if (RenderSettings.fog)
        {
            float fog = RenderSettings.fogDensity;
            if (!Mathf.Approximately(fog, _lastFog))
            {
                _lastFog = fog * fogMultiplier;
                RenderSettings.fogDensity = _lastFog;
            }
        }
    }
}
