using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The bang of a grenade: fireball, flash of light, sparks, smoke/dust and a synthesized boom.
/// Purely visual (damage is done by Grenade). Removes itself when it's over.
/// </summary>
public class GrenadeExplosion : MonoBehaviour
{
    const float Life = 1.6f;
    const int SparkCount = 12, SmokeCount = 9;
    static Material _fire, _fade;
    static AudioClip _boom;
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    float _radius, _t;
    Transform _fireball, _core;
    Renderer _fireR, _coreR;
    Light _light;
    MaterialPropertyBlock _mpb;
    Transform[] _sparks, _smoke;
    Renderer[] _sparkR, _smokeR;
    Vector3[] _sparkVel, _smokeVel;
    float[] _smokeSize;

    public static GrenadeExplosion Spawn(Vector3 position, float radius)
    {
        var go = new GameObject("Grenade Explosion");
        go.transform.position = position;
        var e = go.AddComponent<GrenadeExplosion>();
        e.Init(radius);
        return e;
    }

    void Init(float radius)
    {
        _radius = radius;
        _mpb = new MaterialPropertyBlock();
        EnsureMaterials();

        _fireball = Part(PrimitiveType.Sphere, "Fireball", _fire, out _fireR);
        _core = Part(PrimitiveType.Sphere, "Core", _fire, out _coreR);

        var lg = new GameObject("Flash", typeof(Light));
        lg.transform.SetParent(transform, false);
        lg.transform.localPosition = Vector3.up * radius * 0.2f;
        _light = lg.GetComponent<Light>();
        _light.type = LightType.Point; _light.range = radius * 3f; _light.color = new Color(1f, 0.6f, 0.25f);
        _light.shadows = LightShadows.None;

        _sparks = new Transform[SparkCount]; _sparkR = new Renderer[SparkCount]; _sparkVel = new Vector3[SparkCount];
        for (int i = 0; i < SparkCount; i++)
        {
            _sparks[i] = Part(PrimitiveType.Cube, "Spark", _fire, out _sparkR[i]);
            Vector3 d = Random.onUnitSphere; d.y = Mathf.Abs(d.y) * 0.8f + 0.2f;
            _sparkVel[i] = d.normalized * radius * Random.Range(3f, 5.5f);
            _sparks[i].localRotation = Random.rotation;
            SetColor(_sparkR[i], new Color(4f, 2.2f, 0.6f));
        }

        _smoke = new Transform[SmokeCount]; _smokeR = new Renderer[SmokeCount]; _smokeVel = new Vector3[SmokeCount]; _smokeSize = new float[SmokeCount];
        for (int i = 0; i < SmokeCount; i++)
        {
            _smoke[i] = Part(PrimitiveType.Sphere, "Smoke", _fade, out _smokeR[i]);
            bool dust = i % 2 == 0; // half rolls out along the ground, half rises
            Vector2 flat = Random.insideUnitCircle.normalized;
            _smokeVel[i] = dust
                ? new Vector3(flat.x, 0.08f, flat.y) * radius * Random.Range(0.9f, 1.3f)
                : new Vector3(flat.x * 0.25f, 1f, flat.y * 0.25f) * radius * Random.Range(0.45f, 0.7f);
            _smokeSize[i] = radius * (dust ? Random.Range(0.45f, 0.65f) : Random.Range(0.6f, 0.85f));
            _smoke[i].localScale = Vector3.zero;
        }

        var src = gameObject.AddComponent<AudioSource>();
        src.clip = Boom();
        src.spatialBlend = 1f;
        src.rolloffMode = AudioRolloffMode.Linear;
        src.minDistance = 0.6f;
        src.maxDistance = 12f;
        src.dopplerLevel = 0f;
        src.Play();

        Animate(0f);
    }

    void Update()
    {
        _t += Time.deltaTime;
        if (_t >= Life) { Destroy(gameObject); return; }
        Animate(Time.deltaTime);
    }

    void Animate(float dt)
    {
        float t = _t;

        // Fireball: pops out fast, then shrinks while cooling from white-yellow to dark red.
        float grow = Mathf.Clamp01(t / 0.07f);
        float shrink = Mathf.Clamp01((t - 0.07f) / 0.45f);
        float size = _radius * 1.1f * (1f - (1f - grow) * (1f - grow)) * (1f - shrink * shrink);
        _fireball.localScale = Vector3.one * size;
        _fireball.localPosition = Vector3.up * (_radius * 0.15f + t * _radius * 0.4f);
        Color hot = new Color(5f, 3.6f, 1.8f), warm = new Color(3.5f, 1.1f, 0.25f), cold = new Color(0.45f, 0.08f, 0.02f);
        SetColor(_fireR, shrink < 0.5f ? Color.Lerp(Color.Lerp(hot, warm, grow), warm, shrink * 2f) : Color.Lerp(warm, cold, shrink * 2f - 1f));
        _fireR.enabled = size > 1e-4f;

        float coreK = 1f - Mathf.Clamp01(t / 0.18f);
        _core.localScale = Vector3.one * _radius * 0.55f * coreK * grow;
        _core.localPosition = _fireball.localPosition;
        SetColor(_coreR, new Color(8f, 7f, 5f));
        _coreR.enabled = coreK > 0f;

        _light.intensity = 0.6f * Mathf.Clamp01(t / 0.02f) * Mathf.Exp(-t * 9f);

        // Sparks fly out and fall.
        float sparkK = 1f - Mathf.Clamp01(t / 0.55f);
        for (int i = 0; i < SparkCount; i++)
        {
            _sparkVel[i] += Physics.gravity * dt;
            _sparks[i].localPosition += _sparkVel[i] * dt;
            _sparks[i].localScale = Vector3.one * _radius * 0.035f * sparkK;
            _sparkR[i].enabled = sparkK > 0f;
        }

        // Smoke and dust swell, drift and fade.
        float smokeIn = Mathf.Clamp01((t - 0.04f) / 0.15f);
        float smokeK = Mathf.Clamp01((t - 0.04f) / (Life - 0.1f));
        for (int i = 0; i < SmokeCount; i++)
        {
            _smokeVel[i] *= 1f - Mathf.Clamp01(dt * 1.8f);
            _smoke[i].localPosition += _smokeVel[i] * dt;
            _smoke[i].localScale = Vector3.one * _smokeSize[i] * smokeIn * Mathf.Lerp(0.5f, 1.3f, smokeK);
            var c = new Color(0.16f, 0.14f, 0.13f, 0.75f * smokeIn * (1f - smokeK));
            SetColor(_smokeR[i], c);
            _smokeR[i].enabled = smokeIn > 0f && c.a > 0.01f;
        }
    }

    Transform Part(PrimitiveType type, string name, Material m, out Renderer r)
    {
        var p = GameObject.CreatePrimitive(type);
        p.name = name;
        DestroyImmediate(p.GetComponent<Collider>());
        p.transform.SetParent(transform, false);
        r = p.GetComponent<Renderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return p.transform;
    }

    void SetColor(Renderer r, Color c)
    {
        r.GetPropertyBlock(_mpb);
        _mpb.SetColor(BaseColor, c);
        r.SetPropertyBlock(_mpb);
    }

    static void EnsureMaterials()
    {
        if (_fire != null) return;
        // Saved materials (Assets/Grenades/Resources) keep the shader variants in player builds.
        _fire = Resources.Load<Material>("GrenadeExplosionFire");
        _fade = Resources.Load<Material>("GrenadeExplosionSmoke");
        if (_fire != null && _fade != null) return;
        var unlit = Shader.Find("Universal Render Pipeline/Unlit");
        _fire = new Material(unlit) { name = "Explosion Fire" };
        _fade = new Material(unlit) { name = "Explosion Smoke" };
        MakeFade(_fade);
    }

    /// <summary>Turns a URP Unlit material into an alpha-blended one.</summary>
    public static void MakeFade(Material m)
    {
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
    }

    // A short, deep boom made from filtered noise plus a falling low thump (no audio files needed).
    static AudioClip Boom()
    {
        if (_boom != null) return _boom;
        const int rate = 44100;
        int n = (int)(rate * 1.5f);
        var data = new float[n];
        var rng = new System.Random(1234);
        float lp1 = 0f, lp2 = 0f, phase = 0f, peak = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp1 += (white - lp1) * 0.06f;
            lp2 += (lp1 - lp2) * 0.12f;
            float attack = Mathf.Clamp01(t / 0.003f);
            float rumble = lp2 * 7f * Mathf.Exp(-t * 3.5f);
            float crack = white * 0.6f * Mathf.Exp(-t * 45f);
            phase += 2f * Mathf.PI * Mathf.Lerp(70f, 30f, Mathf.Clamp01(t / 0.6f)) / rate;
            float thump = Mathf.Sin(phase) * 0.8f * Mathf.Exp(-t * 5f);
            float v = (rumble + crack + thump) * attack;
            data[i] = v;
            peak = Mathf.Max(peak, Mathf.Abs(v));
        }
        float norm = peak > 0f ? 0.95f / peak : 1f;
        for (int i = 0; i < n; i++) data[i] *= norm;
        _boom = AudioClip.Create("Grenade Boom", n, 1, rate, false);
        _boom.SetData(data, 0);
        return _boom;
    }
}
