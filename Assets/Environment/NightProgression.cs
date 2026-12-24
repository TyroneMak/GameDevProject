using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class NightProgression : MonoBehaviour
{
    public enum Phase { Night, Dawn, Day, Dusk }

    [Header("Timing")]
    [Tooltip("Seconds from the starting night to full darkness.")]
    public float duration = 600f;
    [Tooltip("Shape of the progression over time (0..1 -> 0..1). Ease-in makes the end feel sudden.")]
    public AnimationCurve curve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [Tooltip("Speed multiplier for testing (e.g. 20 to see the whole night in 30 s).")]
    public float debugTimeScale = 1f;

    [Header("Sun / moonlight")]
    public Light sun;
    [Range(0f, 1f)] public float endSunIntensity = 0.25f;
    public Color endSunTint = new Color(0.55f, 0.65f, 1f);
    [Tooltip("Degrees the sun sinks further below the horizon, fading the last glow from the sky.")]
    public float sunSinkDegrees = 25f;

    [Header("Darkness")]
    [Tooltip("Replace the sky's ambient light and reflections with very dark night values, so everything the flashlight " +
             "doesn't reach stays dark. Only affects Play mode; the Scene view keeps its normal lighting.")]
    public bool darkNight = true;
    [Tooltip("Ambient light at the start of the night (linear). Shapes are only just visible.")]
    public Color startNightAmbient = new Color(0.025f, 0.028f, 0.045f);
    [Tooltip("Ambient light at full darkness (linear). Close to black.")]
    public Color endNightAmbient = new Color(0.006f, 0.007f, 0.011f);
    [Tooltip("What shiny surfaces reflect (linear). The scene's own sky reflection is a bright dusk sky.")]
    public Color nightReflection = new Color(0.006f, 0.008f, 0.014f);

    [Header("Sky & ambient (multipliers of the starting values; ambient is ignored with Dark Night)")]
    [Range(0f, 1f)] public float endSkyExposure = 0.3f;
    [Range(0f, 1f)] public float endAmbient = 0.3f;
    [Range(0f, 1f)] public float endReflections = 0.3f;

    [Header("Day (after each night; short on purpose)")]
    [Tooltip("Off = the night holds at full darkness forever, as before.")]
    public bool dayCycle = true;
    [Tooltip("Seconds the night holds at full darkness before dawn.")]
    public float fullDarkSeconds = 30f;
    public float dawnSeconds = 20f;
    [Tooltip("Seconds of full daylight between dawn and dusk.")]
    public float daySeconds = 60f;
    public float duskSeconds = 20f;
    public float daySunIntensity = 1.1f;
    public Color daySunColor = new Color(1f, 0.95f, 0.86f);
    [Tooltip("Sun colour when it's low in the sky, at dawn and dusk.")]
    public Color lowSunColor = new Color(1f, 0.58f, 0.36f);
    [Tooltip("Highest the sun gets, in degrees above the horizon.")]
    public float sunMaxElevation = 50f;
    [Tooltip("Compass directions in degrees (0 = +Z, 90 = +X) where the sun rises and sets.")]
    public float sunriseAzimuth = 100f, sunsetAzimuth = 260f;
    [Tooltip("Ambient light by day (linear), used with Dark Night.")]
    public Color dayAmbient = new Color(0.26f, 0.3f, 0.34f);
    [Tooltip("What shiny surfaces reflect by day (linear), used with Dark Night.")]
    public Color dayReflection = new Color(0.4f, 0.5f, 0.55f);
    public Color dayFogColor = new Color(0.68f, 0.76f, 0.76f);
    public float dayFogDensity = 0.02f;
    [Tooltip("Sky brightness by day (the sky material's Exposure).")]
    public float daySkyExposure = 1f;

    [Header("Fog (visibility)")]
    public bool useFog = true;
    [Tooltip("Haze colour at the start of the night: dark maroon, so far rock stays a dark shape. The red glow comes from the Red Glow lights and haze.")]
    public Color fogColor = new Color(0.08f, 0.014f, 0.022f);
    [Tooltip("Haze colour at full darkness. The red burns down so the end of the night is darker.")]
    public Color endFogColor = new Color(0.04f, 0.007f, 0.012f);
    public float startFogDensity = 0.02f;
    [Tooltip("Higher = shorter view distance at the end. Roughly 1 / density units of visibility.")]
    public float endFogDensity = 0.3f;

    [Header("Post-processing")]
    public Volume volume;
    public float endVignette = 0.5f;
    [Tooltip("Exposure change at full darkness (negative = darker).")]
    public float endPostExposure = -0.75f;
    [Range(0f, 1f)] public float endSaturation = 0.6f;

    [Header("Events")]
    public UnityEvent onFullDarkness;
    public UnityEvent onDawn;
    public UnityEvent onNightfall;

    public float Progress { get; private set; }
    public static float FogScale = 1f;
    public static float Daylight { get; private set; }
    public float Elapsed { get; private set; }
    public Phase CurrentPhase { get; private set; } = Phase.Night;

    // Starting values captured at Start.
    float _sunIntensity, _ambient, _reflections, _skyExposure, _vignette, _postExposure, _saturation;
    Color _sunColor;
    Quaternion _sunRotation;
    Material _sky;
    Vignette _vig;
    ColorAdjustments _color;
    bool _fired;
    float _envTimer;
    float _phaseTime;          // seconds into the current phase (for Night: since full darkness)
    Cubemap _nightCube, _dayCube;
    bool _dayReflectionOn;

    void Start()
    {
        Daylight = 0f;
        if (sun == null) sun = RenderSettings.sun;
        if (volume == null) volume = FindFirstObjectByType<Volume>();

        if (sun != null)
        {
            _sunIntensity = sun.intensity;
            _sunColor = sun.color;
            _sunRotation = sun.transform.rotation;
        }
        _ambient = RenderSettings.ambientIntensity;
        _reflections = RenderSettings.reflectionIntensity;

        // Work on a copy of the skybox so the material asset isn't modified.
        if (RenderSettings.skybox != null)
        {
            _sky = new Material(RenderSettings.skybox);
            RenderSettings.skybox = _sky;
            if (_sky.HasProperty("_Exposure")) _skyExposure = _sky.GetFloat("_Exposure");
        }

        if (darkNight)
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            _nightCube = SolidCubemap(nightReflection, "Night Reflection");
            _dayCube = SolidCubemap(dayReflection, "Day Reflection");
            RenderSettings.customReflectionTexture = _nightCube;
            DynamicGI.UpdateEnvironment(); // picks up the new reflection
        }

        if (useFog)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = startFogDensity;
        }

        if (volume != null)
        {
            var profile = volume.profile; // runtime instance; the asset stays untouched
            if (!profile.TryGet(out _vig)) _vig = profile.Add<Vignette>();
            if (!profile.TryGet(out _color)) _color = profile.Add<ColorAdjustments>();
            _vig.active = _color.active = true;
            _vignette = _vig.intensity.value;
            _postExposure = _color.postExposure.value;
            _saturation = _color.saturation.value;
            _vig.intensity.overrideState = true;
            _color.postExposure.overrideState = true;
            _color.saturation.overrideState = true;
        }

        Apply(0f, 0f);
    }

    void OnDestroy() => Daylight = 0f;

    void Update()
    {
        float dt = Time.deltaTime * debugTimeScale;
        switch (CurrentPhase)
        {
            case Phase.Night:
                if (Progress < 1f)
                {
                    Elapsed += dt;
                    float linear = duration > 0f ? Mathf.Clamp01(Elapsed / duration) : 1f;
                    // Never allow the curve to make things brighter again.
                    Progress = Mathf.Max(Progress, Mathf.Clamp01(curve.Evaluate(linear)));
                    if (linear >= 1f) Progress = 1f;
                    if (Progress >= 1f && !_fired)
                    {
                        _fired = true;
                        onFullDarkness?.Invoke();
                    }
                }
                else if (dayCycle && (_phaseTime += dt) >= fullDarkSeconds)
                {
                    StartPhase(Phase.Dawn);
                    onDawn?.Invoke();
                }
                break;
            case Phase.Dawn:
                if ((_phaseTime += dt) >= dawnSeconds) StartPhase(Phase.Day);
                break;
            case Phase.Day:
                if ((_phaseTime += dt) >= daySeconds) StartPhase(Phase.Dusk);
                break;
            case Phase.Dusk:
                if ((_phaseTime += dt) >= duskSeconds) StartNight();
                break;
        }

        Daylight = CurrentPhase switch
        {
            Phase.Dawn => Mathf.SmoothStep(0f, 1f, _phaseTime / Mathf.Max(0.01f, dawnSeconds)),
            Phase.Day => 1f,
            Phase.Dusk => Mathf.SmoothStep(1f, 0f, _phaseTime / Mathf.Max(0.01f, duskSeconds)),
            _ => 0f,
        };
        Apply(Progress, Daylight);
    }

    void StartPhase(Phase phase)
    {
        CurrentPhase = phase;
        _phaseTime = 0f;
    }

    void StartNight()
    {
        StartPhase(Phase.Night);
        Progress = 0f;
        Elapsed = 0f;
        _fired = false;
        onNightfall?.Invoke();
    }

    Vector3 SunDirection(out float elevation)
    {
        float dayLength = Mathf.Max(0.01f, dawnSeconds + daySeconds + duskSeconds);
        float since = CurrentPhase switch
        {
            Phase.Dawn => _phaseTime,
            Phase.Day => dawnSeconds + _phaseTime,
            Phase.Dusk => dawnSeconds + daySeconds + _phaseTime,
            _ => 0f,
        };
        float s = Mathf.Clamp01(since / dayLength);
        // Just below the horizon at the very start and end, highest at midday.
        elevation = (sunMaxElevation + 4f) * Mathf.Sin(Mathf.PI * s) - 4f;
        float az = Mathf.Lerp(sunriseAzimuth, sunsetAzimuth, s) * Mathf.Deg2Rad, el = elevation * Mathf.Deg2Rad;
        return new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el));
    }

    void Apply(float t, float day)
    {
        Vector3 toSun = SunDirection(out float elevation);
        if (sun != null)
        {
            float intensity = Mathf.Lerp(_sunIntensity, _sunIntensity * endSunIntensity, t);
            Color color = Color.Lerp(_sunColor, _sunColor * endSunTint, t);
            // Pitch the light further upward (= sun further below the horizon) around its own right axis.
            Quaternion rotation = Quaternion.AngleAxis(-sunSinkDegrees * t, _sunRotation * Vector3.right) * _sunRotation;
            if (day > 0f)
            {
                float low = 1f - Mathf.Clamp01(elevation / 20f);           // warmer near the horizon
                float up = Mathf.Clamp01((elevation + 4f) / 10f);          // fades out as it touches the horizon
                intensity = Mathf.Lerp(intensity, daySunIntensity * up, day);
                color = Color.Lerp(color, Color.Lerp(daySunColor, lowSunColor, low), day);
                // The night light points up from below the horizon, so blending towards it would leave the low dawn
                // sun lighting nothing; the light is dim at the switch, so it just follows the sun.
                rotation = Quaternion.LookRotation(-toSun);
            }
            sun.intensity = intensity;
            sun.color = color;
            sun.transform.rotation = rotation;
        }

        float reflections = Mathf.Lerp(_reflections, _reflections * endReflections, t);
        if (darkNight)
        {
            Color amb = Color.Lerp(Color.Lerp(startNightAmbient, endNightAmbient, t), dayAmbient, day);
            RenderSettings.ambientLight = amb.gamma;
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(amb);
            RenderSettings.ambientProbe = sh;

            // Two one-colour reflections; by day the bright one is used, scaled so the switch can't be seen.
            bool dayRefl = day > 0.001f;
            if (dayRefl != _dayReflectionOn && _dayCube != null)
            {
                _dayReflectionOn = dayRefl;
                RenderSettings.customReflectionTexture = dayRefl ? _dayCube : _nightCube;
                DynamicGI.UpdateEnvironment();
            }
            if (dayRefl)
            {
                float match = nightReflection.maxColorComponent / Mathf.Max(0.001f, dayReflection.maxColorComponent);
                reflections = Mathf.Lerp(reflections * match, _reflections, day);
            }
        }
        else
            RenderSettings.ambientIntensity = Mathf.Lerp(Mathf.Lerp(_ambient, _ambient * endAmbient, t), _ambient, day);
        RenderSettings.reflectionIntensity = reflections;

        if (_sky != null)
        {
            if (_sky.HasProperty("_Exposure"))
                _sky.SetFloat("_Exposure", Mathf.Lerp(Mathf.Lerp(_skyExposure, _skyExposure * endSkyExposure, t), daySkyExposure, day));
            if (_sky.HasProperty("_Day"))
            {
                _sky.SetFloat("_Day", day);
                _sky.SetVector("_SunDir", toSun);
            }
        }

        if (useFog)
        {
            RenderSettings.fogDensity = Mathf.Lerp(Mathf.Lerp(startFogDensity, endFogDensity, t * t), dayFogDensity, day) * FogScale;
            RenderSettings.fogColor = Color.Lerp(Color.Lerp(fogColor, endFogColor, t), dayFogColor, day);
        }

        if (_vig != null)
            _vig.intensity.value = Mathf.Lerp(Mathf.Lerp(_vignette, Mathf.Max(_vignette, endVignette), t), _vignette, day);
        if (_color != null)
        {
            _color.postExposure.value = Mathf.Lerp(Mathf.Lerp(_postExposure, _postExposure + Mathf.Min(0f, endPostExposure), t), _postExposure, day);
            // Saturation is -100..100 in URP; 0 = unchanged.
            _color.saturation.value = Mathf.Lerp(Mathf.Lerp(_saturation, Mathf.Min(_saturation, (endSaturation - 1f) * 100f), t), _saturation, day);
        }

        // Skybox-based ambient lighting has to be recalculated to pick up sky changes; once a second is plenty.
        // With Dark Night it's only needed while the reflection brightens or fades, at dawn and dusk.
        _envTimer -= Time.deltaTime;
        if (_envTimer <= 0f && (!darkNight || (day > 0f && day < 1f)))
        {
            _envTimer = darkNight ? 0.25f : 1f;
            DynamicGI.UpdateEnvironment();
        }
    }

    static Cubemap SolidCubemap(Color linear, string name)
    {
        const int size = 4;
        var cube = new Cubemap(size, GraphicsFormat.R8G8B8A8_SRGB, TextureCreationFlags.None) { name = name };
        var px = new Color[size * size];
        Color c = linear.gamma; // stored as sRGB, read back as linear
        for (int i = 0; i < px.Length; i++) px[i] = c;
        for (int f = 0; f < 6; f++) cube.SetPixels(px, (CubemapFace)f);
        cube.Apply(false, true);
        return cube;
    }

    public void SetProgress(float t)
    {
        t = Mathf.Clamp01(t);
        if (CurrentPhase != Phase.Night || t <= Progress) return;
        Progress = t;
        Elapsed = Mathf.Max(Elapsed, t * duration);
        Apply(Progress, 0f);
    }

    public void SkipToDawn()
    {
        if (CurrentPhase != Phase.Night) return;
        Progress = 1f;
        Elapsed = Mathf.Max(Elapsed, duration);
        if (!_fired) { _fired = true; onFullDarkness?.Invoke(); }
        StartPhase(Phase.Dawn);
        onDawn?.Invoke();
    }
}
