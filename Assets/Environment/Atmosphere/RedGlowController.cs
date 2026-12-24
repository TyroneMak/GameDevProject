using UnityEngine;

public class RedGlowController : MonoBehaviour
{
    [Tooltip("Slow, small waver of the glow, as a fraction of its brightness. 0 = steady.")]
    [Range(0f, 0.3f)] public float waver = 0.07f;
    public float waverSpeed = 0.35f;

    Light[] _lights;
    float[] _baseIntensity, _phase;
    Renderer[] _haze;
    Material[] _hazeMats;
    float[] _hazeBase;

    static readonly int FadeId = Shader.PropertyToID("_Fade");

    void Start()
    {
        _lights = GetComponentsInChildren<Light>(true);
        _baseIntensity = new float[_lights.Length];
        _phase = new float[_lights.Length];
        for (int i = 0; i < _lights.Length; i++)
        {
            _baseIntensity[i] = _lights[i].intensity;
            _phase[i] = i * 1.7f;
        }

        _haze = GetComponentsInChildren<MeshRenderer>(true);
        _hazeMats = new Material[_haze.Length];
        _hazeBase = new float[_haze.Length];
        for (int i = 0; i < _haze.Length; i++)
        {
            _hazeMats[i] = _haze[i].material; // own copy, so the asset isn't changed
            _hazeBase[i] = _hazeMats[i].HasProperty(FadeId) ? _hazeMats[i].GetFloat(FadeId) : 1f;
        }
    }

    void OnDestroy()
    {
        if (_hazeMats == null) return;
        foreach (var m in _hazeMats) if (m != null) Destroy(m);
    }

    void Update()
    {
        // The glow belongs to the night; by day the sun drowns it out.
        float night = 1f - NightProgression.Daylight;
        bool on = night > 0.01f;
        float t = Time.time * waverSpeed;

        for (int i = 0; i < _lights.Length; i++)
        {
            var l = _lights[i];
            if (l.enabled != on) l.enabled = on;
            if (!on) continue;
            float w = 1f + waver * (0.6f * Mathf.Sin(t + _phase[i]) + 0.4f * Mathf.Sin(t * 2.7f + _phase[i] * 1.9f));
            l.intensity = _baseIntensity[i] * night * w;
        }
        for (int i = 0; i < _haze.Length; i++)
        {
            if (_haze[i].enabled != on) _haze[i].enabled = on;
            if (on) _hazeMats[i].SetFloat(FadeId, _hazeBase[i] * night);
        }
    }
}
