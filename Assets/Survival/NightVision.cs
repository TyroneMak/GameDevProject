using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class NightVision : MonoBehaviour
{
    [Header("Battery")]
    [Tooltip("Batteries you start with, counting the one in the goggles. Each battery is one full (100%) charge.")]
    [Min(1)] public int startBatteries = 1;
    [Tooltip("Seconds of use on a full battery.")]
    public float batterySeconds = 45f;
    [Tooltip("Off (the default): a battery never charges back up, so once your last one is flat you need a spare " +
             "battery to use night vision again. On: it recharges while switched off.")]
    public bool rechargeWhenOff = false;
    [Tooltip("Only with Recharge When Off: seconds to recharge from empty while switched off.")]
    public float rechargeSeconds = 40f;
    [Tooltip("Only with Recharge When Off: after running flat it can't switch on again until the battery is back to this level (0-1).")]
    [Range(0f, 1f)] public float restartCharge = 0.25f;

    [Header("Look")]
    public float exposure = 2.2f;
    public Color tint = new Color(0.5f, 1f, 0.55f);
    [Tooltip("Fog is multiplied by this while it's on, so you can see further.")]
    [Range(0f, 1f)] public float fogScale = 0.45f;
    [Tooltip("Strength of the short-range infrared light that comes with it.")]
    public float illuminatorIntensity = 0.05f;
    public float illuminatorRange = 1.6f;
    [Tooltip("Seconds to fade in/out.")]
    public float fadeTime = 0.25f;

    [Header("Sound")]
    [Tooltip("Plays when night vision switches on. Fades out quickly if it's switched off before the end.")]
    public AudioClip switchOnSound;
    [Range(0f, 1f)] public float switchOnVolume = 0.56f;

    public bool IsOn { get; private set; }
    public float Battery { get; private set; } = 1f;
    public int Batteries { get; private set; } = 1;
    public bool IsFlat { get; private set; }
    public bool IsRecharging => IsFlat && rechargeWhenOff;
    public float Level { get; private set; }

    Volume _volume;
    ColorAdjustments _color;
    Light _ir;
    AudioSource _sfx;
    bool _wasOn;
    // The game camera normally renders without post-processing; it is switched on only while night vision is.
    UniversalAdditionalCameraData _camData;
    bool _camPost, _postForced;
    LayerMask _camMask;
    TMPro.TextMeshProUGUI _hudValue, _hudLabel;
    Inventory _inv;
    PlayerHealth _health;
    OxygenSystem _oxygen;

    void Awake()
    {
        _inv = GetComponent<Inventory>();
        _health = GetComponent<PlayerHealth>();
        _oxygen = GetComponent<OxygenSystem>();
        Batteries = Mathf.Max(1, startBatteries);
        Build();
    }

    void Build()
    {
        var go = new GameObject("Night Vision Volume");
        go.transform.SetParent(transform, false);
        go.layer = 2; // its own volume layer, so the camera can use it without the scene's other volumes
        _volume = go.AddComponent<Volume>();
        _volume.isGlobal = true;
        _volume.priority = 50f;
        _volume.weight = 0f;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.name = "Night Vision (runtime)";
        _volume.sharedProfile = profile;

        var color = _color = profile.Add<ColorAdjustments>();
        color.postExposure.Override(exposure);
        color.colorFilter.Override(tint);
        color.saturation.Override(-75f);
        color.contrast.Override(18f);
        var bloom = profile.Add<Bloom>();
        bloom.intensity.Override(1.1f);
        bloom.threshold.Override(0.85f);
        bloom.tint.Override(new Color(0.6f, 1f, 0.6f));
        var vig = profile.Add<Vignette>();
        vig.intensity.Override(0.48f);
        vig.smoothness.Override(0.55f);
        vig.color.Override(new Color(0f, 0.06f, 0.01f));
        var grain = profile.Add<FilmGrain>();
        grain.type.Override(FilmGrainLookup.Medium3);
        grain.intensity.Override(0.5f);
        grain.response.Override(0.6f);

        var cam = GetComponentInChildren<Camera>();
        if (cam != null) _camData = cam.GetUniversalAdditionalCameraData();
        var irGo = new GameObject("Night Vision IR Light", typeof(Light));
        irGo.transform.SetParent(cam != null ? cam.transform : transform, false);
        _ir = irGo.GetComponent<Light>();
        _ir.type = LightType.Point;
        _ir.range = illuminatorRange;
        _ir.color = new Color(0.75f, 1f, 0.8f);
        _ir.shadows = LightShadows.None;
        _ir.intensity = 0f;
        _ir.enabled = false;

        var sfxGo = new GameObject("Night Vision Audio");
        sfxGo.transform.SetParent(transform, false);
        _sfx = sfxGo.AddComponent<AudioSource>();
        _sfx.playOnAwake = false;
        _sfx.spatialBlend = 0f;

        _hudValue = VitalsGauge.Row(3, "NIGHT VISION", UIKit.NightVision, out _hudLabel);
    }

    void OnDestroy()
    {
        NightProgression.FogScale = 1f;
        UsePostProcessing(false);
    }

    void UsePostProcessing(bool on)
    {
        if (_camData == null || on == _postForced) return;
        _postForced = on;
        int nvLayer = 1 << _volume.gameObject.layer;
        if (on)
        {
            _camPost = _camData.renderPostProcessing;
            _camMask = _camData.volumeLayerMask;
            _camData.renderPostProcessing = true;
            // If the camera had post-processing off, show only the night-vision look (not the scene's
            // unused volume, which would change the colours too).
            _camData.volumeLayerMask = _camPost ? (_camMask | nvLayer) : nvLayer;
        }
        else
        {
            _camData.renderPostProcessing = _camPost;
            _camData.volumeLayerMask = _camMask;
        }
    }

    bool Blocked => PauseMenu.IsPaused || (_health != null && _health.IsDead) || (_oxygen != null && _oxygen.IsDepleted)
                    || (_inv != null && _inv.IsOpen);

    void Update()
    {
        if (!Blocked && KeyBindings.Pressed(Bind.NightVision)) Toggle();

        float dt = Time.deltaTime;
        if (IsOn)
        {
            Battery = Mathf.Max(0f, Battery - dt / Mathf.Max(1f, batterySeconds));
            if (Battery <= 0f)
            {
                if (Batteries > 1) SwapBattery(); // a spare goes in and it keeps running
                else
                {
                    IsOn = false;
                    IsFlat = true;
                    if (_inv != null) _inv.Notify(FlatMessage());
                }
            }
        }
        else if (rechargeWhenOff)
        {
            Battery = Mathf.Min(1f, Battery + dt / Mathf.Max(1f, rechargeSeconds));
            if (IsFlat && Battery >= restartCharge) IsFlat = false;
        }
        if ((_health != null && _health.IsDead) || (_oxygen != null && _oxygen.IsDepleted)) IsOn = false;

        if (IsOn && !_wasOn && switchOnSound != null)
        {
            _sfx.clip = switchOnSound;
            _sfx.volume = switchOnVolume;
            _sfx.Play();
        }
        _wasOn = IsOn;
        if (!IsOn && _sfx.isPlaying)
        {
            _sfx.volume = Mathf.MoveTowards(_sfx.volume, 0f, dt * switchOnVolume / 0.12f);
            if (_sfx.volume <= 0f) _sfx.Stop();
        }

        Level = Mathf.MoveTowards(Level, IsOn ? 1f : 0f, dt / Mathf.Max(0.01f, fadeTime));
        _volume.weight = Level;
        // By day there's light enough already: brighten far less, or everything turns white.
        _color.postExposure.value = exposure * (1f - 0.9f * NightProgression.Daylight);
        _ir.enabled = Level > 0.01f;
        _ir.intensity = illuminatorIntensity * Level;
        NightProgression.FogScale = Mathf.Lerp(1f, fogScale, Level);
        UsePostProcessing(Level > 0.001f);

        int pct = Mathf.RoundToInt(Battery * 100f);
        _hudValue.text = IsOn ? pct.ToString() : IsRecharging ? $"CHARGING {pct}" : IsFlat ? "EMPTY" : pct.ToString();
        _hudValue.color = IsOn ? UIKit.NightVision : IsFlat ? UIKit.Danger : UIKit.InkDim;
        _hudLabel.color = IsOn ? UIKit.NightVision : UIKit.InkDim;
    }

    public void AddBattery()
    {
        if (IsFlat)
        {
            // The goggles are flat: the new battery goes straight in.
            Battery = 1f;
            IsFlat = false;
            if (_inv != null) _inv.Notify("Night vision battery in - 100%");
            return;
        }
        Batteries++;
        if (_inv != null) _inv.Notify($"Night vision battery +100% - you have {Batteries}");
    }

    void SwapBattery()
    {
        Batteries = Mathf.Max(1, Batteries - 1);
        Battery = 1f;
        IsFlat = false;
        if (_inv != null) _inv.Notify(Batteries == 1 ? "New night vision battery in - your last one" : $"New night vision battery in - {Batteries} left");
    }

    public void Toggle()
    {
        if (!IsOn && IsFlat)
        {
            if (Batteries > 1) { SwapBattery(); IsOn = true; return; }
            if (_inv != null)
                _inv.Notify(rechargeWhenOff ? $"Night vision recharging ({Mathf.RoundToInt(Battery * 100f)}%)" : FlatMessage());
            return;
        }
        IsOn = !IsOn;
    }

    string FlatMessage()
    {
        if (rechargeWhenOff) return "Night vision battery flat - it recharges while switched off";
        foreach (var b in FindObjectsByType<NightVisionBattery>(FindObjectsSortMode.None))
            if (!b.Taken) return "Night vision battery flat - spare batteries are in the ship's entrance";
        return "Night vision battery flat - no spare batteries left";
    }
}
