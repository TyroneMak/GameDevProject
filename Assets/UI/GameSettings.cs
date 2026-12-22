using System;
using StarterAssets;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class GameSettings
{
    const string FovKey = "settings.fov", SensKey = "settings.sensitivity", QualityKey = "settings.quality", FpsKey = "settings.fps";
    public const float DefaultFov = 65f, MinFov = 40f, MaxFov = 95f;
    public static readonly string[] QualityNames = { "PERFORMANCE", "BALANCED", "HIGH" };

    public static event Action Changed;

    public static float Fov
    {
        get => Mathf.Clamp(PlayerPrefs.GetFloat(FovKey, DefaultFov), MinFov, MaxFov);
        set { PlayerPrefs.SetFloat(FovKey, Mathf.Clamp(value, MinFov, MaxFov)); Changed?.Invoke(); }
    }

    public static float Sensitivity
    {
        get => Mathf.Clamp(PlayerPrefs.GetFloat(SensKey, 1f), 0.2f, 3f);
        set
        {
            PlayerPrefs.SetFloat(SensKey, Mathf.Clamp(value, 0.2f, 3f));
            StarterAssetsInputs.LookSensitivity = Sensitivity;
            Changed?.Invoke();
        }
    }

    public static int Quality
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(QualityKey, DefaultQuality), 0, QualityNames.Length - 1);
        set { PlayerPrefs.SetInt(QualityKey, Mathf.Clamp(value, 0, QualityNames.Length - 1)); ApplyQuality(); Changed?.Invoke(); }
    }

    public static bool ShowFps
    {
        get => PlayerPrefs.GetInt(FpsKey, 0) == 1;
        set { PlayerPrefs.SetInt(FpsKey, value ? 1 : 0); FpsCounter.SetVisible(value); Changed?.Invoke(); }
    }

    static int DefaultQuality => Application.platform == RuntimePlatform.WebGLPlayer ? 0 : 2;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        StarterAssetsInputs.LookSensitivity = Sensitivity;
        ApplyQuality();
        FpsCounter.SetVisible(ShowFps);
    }

    // ------------------------------------------------------------------ graphics quality
    static RenderPipelineAsset _original;
    static UniversalRenderPipelineAsset _copy;

    public static void ApplyQuality()
    {
        if (_copy == null)
        {
            _original = QualitySettings.renderPipeline;
            var src = (_original != null ? _original : GraphicsSettings.defaultRenderPipeline) as UniversalRenderPipelineAsset;
            if (src == null) return;
            _copy = UnityEngine.Object.Instantiate(src);
            _copy.name = src.name + " (runtime)";
            QualitySettings.renderPipeline = _copy;
#if UNITY_EDITOR
            // Put the project's own asset back when Play mode ends.
            UnityEditor.EditorApplication.playModeStateChanged += RestoreOnExit;
#endif
        }

        // Distances are in world units; the player is 0.1 units tall, so 6-16 covers everything you can make out.
        switch (Quality)
        {
            case 0: // Performance
                _copy.renderScale = 0.8f;
                _copy.shadowDistance = 6f;
                _copy.shadowCascadeCount = 1;
                _copy.mainLightShadowmapResolution = 1024;
                _copy.msaaSampleCount = 1;
                _copy.maxAdditionalLightsCount = 2;
                break;
            case 1: // Balanced
                _copy.renderScale = 0.9f;
                _copy.shadowDistance = 10f;
                _copy.shadowCascadeCount = 2;
                _copy.mainLightShadowmapResolution = 2048;
                _copy.msaaSampleCount = 1;
                _copy.maxAdditionalLightsCount = 4;
                break;
            default: // High
                _copy.renderScale = 1f;
                _copy.shadowDistance = 16f;
                _copy.shadowCascadeCount = 4;
                _copy.mainLightShadowmapResolution = 2048;
                _copy.msaaSampleCount = 4;
                _copy.maxAdditionalLightsCount = 4;
                break;
        }
    }

#if UNITY_EDITOR
    static void RestoreOnExit(UnityEditor.PlayModeStateChange s)
    {
        if (s != UnityEditor.PlayModeStateChange.ExitingPlayMode) return;
        UnityEditor.EditorApplication.playModeStateChanged -= RestoreOnExit;
        QualitySettings.renderPipeline = _original;
        if (_copy != null) UnityEngine.Object.DestroyImmediate(_copy);
        _copy = null;
    }
#endif
}

public class FpsCounter : MonoBehaviour
{
    static FpsCounter _instance;
    TextMeshProUGUI _text;
    float _acc, _frames, _next;

    public static void SetVisible(bool on)
    {
        if (on && _instance == null)
        {
            var go = new GameObject("FPS Counter");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<FpsCounter>();
        }
        else if (!on && _instance != null)
        {
            Destroy(_instance.gameObject);
            _instance = null;
        }
    }

    void Start()
    {
        var canvas = UIKit.Canvas("FPS Canvas", 900, transform);
        _text = UIKit.Text(canvas, "FPS", "", 22f, UIKit.InkDim, new Vector2(1f, 1f), new Vector2(-24f, -18f), new Vector2(260f, 30f), TextAlignmentOptions.Right, true);
    }

    void Update()
    {
        _acc += Time.unscaledDeltaTime;
        _frames++;
        if (Time.unscaledTime < _next || _text == null) return;
        float fps = _frames / Mathf.Max(0.0001f, _acc);
        _text.text = $"{fps:0} FPS   {1000f / Mathf.Max(1f, fps):0.0} ms";
        _text.color = fps >= 50f ? UIKit.Good : fps >= 30f ? UIKit.Accent : UIKit.Danger;
        _acc = _frames = 0f;
        _next = Time.unscaledTime + 0.5f;
    }
}
