using UnityEngine;

/// <summary>
/// Builds a grenade out of simple shapes: egg-shaped body with a glowing band, fuse cap, spoon lever and pin ring.
/// Used for the one in your hand, the thrown one and the ones in the pickup crate.
/// </summary>
public static class GrenadeModel
{
    static Material _body, _metal, _glow;

    public static Material DefaultBody { get { EnsureMaterials(); return _body; } }
    public static Material DefaultMetal { get { EnsureMaterials(); return _metal; } }
    public static Material DefaultGlow { get { EnsureMaterials(); return _glow; } }

    /// <summary>
    /// Creates the model under parent, standing upright (+Y). size = body width in the parent's units.
    /// Materials left null use built-in defaults. pinRing is the part that comes off when the pin is pulled.
    /// </summary>
    public static Transform Create(Transform parent, float size, out Transform pinRing,
                                   Material body = null, Material metal = null, Material glow = null)
    {
        if (body == null) body = DefaultBody;
        if (metal == null) metal = DefaultMetal;
        if (glow == null) glow = DefaultGlow;

        var root = new GameObject("Grenade Model").transform;
        root.SetParent(parent, false);
        float s = size;
        Part(root, PrimitiveType.Sphere, "Body", new Vector3(0f, 0f, 0f), Vector3.zero, new Vector3(s, s * 1.15f, s), body);
        Part(root, PrimitiveType.Cylinder, "Glow Band", new Vector3(0f, 0.02f * s, 0f), Vector3.zero, new Vector3(s * 1.03f, s * 0.07f, s * 1.03f), glow);
        Part(root, PrimitiveType.Cylinder, "Fuse Cap", new Vector3(0f, 0.6f * s, 0f), Vector3.zero, new Vector3(s * 0.42f, s * 0.12f, s * 0.42f), metal);
        Part(root, PrimitiveType.Cube, "Lever", new Vector3(0.5f * s, 0.22f * s, 0f), new Vector3(0f, 0f, -10f), new Vector3(s * 0.1f, s * 0.72f, s * 0.22f), metal);
        Part(root, PrimitiveType.Cube, "Lever Top", new Vector3(0.3f * s, 0.66f * s, 0f), Vector3.zero, new Vector3(s * 0.42f, s * 0.07f, s * 0.22f), metal);
        pinRing = Part(root, PrimitiveType.Cylinder, "Pin Ring", new Vector3(-0.34f * s, 0.6f * s, 0f), new Vector3(0f, 0f, 90f), new Vector3(s * 0.32f, s * 0.02f, s * 0.32f), metal);
        return root;
    }

    public static Transform Create(Transform parent, float size, Material body = null, Material metal = null, Material glow = null)
        => Create(parent, size, out _, body, metal, glow);

    static Transform Part(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 euler, Vector3 scale, Material m)
    {
        var p = GameObject.CreatePrimitive(type);
        p.name = name;
        Object.DestroyImmediate(p.GetComponent<Collider>());
        p.transform.SetParent(parent, false);
        p.transform.localPosition = pos;
        p.transform.localRotation = Quaternion.Euler(euler);
        p.transform.localScale = scale;
        var r = p.GetComponent<Renderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return p.transform;
    }

    static void EnsureMaterials()
    {
        if (_body != null) return;
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        _body = new Material(lit) { name = "Grenade Body" };
        _body.SetColor("_BaseColor", new Color(0.3f, 0.36f, 0.22f)); _body.SetFloat("_Metallic", 0.3f); _body.SetFloat("_Smoothness", 0.45f);
        _metal = new Material(lit) { name = "Grenade Metal" };
        _metal.SetColor("_BaseColor", new Color(0.55f, 0.56f, 0.58f)); _metal.SetFloat("_Metallic", 0.85f); _metal.SetFloat("_Smoothness", 0.6f);
        _glow = new Material(lit) { name = "Grenade Glow" };
        _glow.SetColor("_BaseColor", new Color(1f, 0.5f, 0.12f));
        _glow.EnableKeyword("_EMISSION");
        _glow.SetColor("_EmissionColor", new Color(1f, 0.45f, 0.1f) * 2f);
    }
}
