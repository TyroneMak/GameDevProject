using UnityEngine;

// Paints one right-foot print into a pair of textures: albedo with alpha, and a tangent-space normal map.
// The picture is the foot pressed into soft soil: a sunken sole and heel with a lighter shallow arch,
// steep crumbly walls and a thin pushed-up rim around the edge. The left foot is the mirror image.
public static class FootprintBaker
{
    public const int Width = 128;
    public const int Height = 256;

    // The shapes below are drawn for a quad of RefQuad (world units) with a foot about 0.0145 long.
    // A bigger quad just scales the whole picture, so the slopes stay the same.
    public static readonly Vector2 RefQuad = new Vector2(0.0125f, 0.025f);
    const float EdgeWidth = 0.0014f;    // how wide the sloping wall of the print is
    const float Depth = 0.0016f;        // how deep the sole is pressed in
    const float RimHeight = 0.00022f;    // the pushed-up soil around the print
    const float RimCentre = 0.0009f;    // distance of the rim crest outside the print edge
    const float RimWidth = 0.0009f;
    const float NormalStrength = 1f;

    public static void Bake(Color soil, Vector2 quad, out Texture2D albedo, out Texture2D normal)
    {
        int w = Width, h = Height;
        float k = quad.y / RefQuad.y;
        float dx = quad.x / k / w, dz = quad.y / k / h;

        var height = new float[w * h];
        var cover = new float[w * h];
        var press = new float[w * h];
        var rim = new float[w * h];
        var wall = new float[w * h];

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float px = (x + 0.5f) * dx - RefQuad.x * 0.5f;
                float pz = (y + 0.5f) * dz - RefQuad.y * 0.5f;

                // A slightly ragged outline, so the print isn't a clean vector shape.
                float wobble = (VNoise(px * 3000f, pz * 3000f, 3) - 0.5f) * 0.00022f
                             + (VNoise(px * 900f, pz * 900f, 5) - 0.5f) * 0.0004f;
                float d = FootDistance(px, pz) + wobble;

                float t = Mathf.Clamp01(0.5f - d / EdgeWidth);
                t = t * t * (3f - 2f * t);

                float p = Pressure(px, pz);
                float sunk = t * p;

                float rimShape = Mathf.Exp(-((d - RimCentre) / RimWidth) * ((d - RimCentre) / RimWidth)) * (1f - t);
                rimShape *= 0.75f + 0.5f * VNoise(px * 2500f, pz * 2500f, 11);

                float crumbs = (VNoise(px * 5200f, pz * 5200f, 7) - 0.5f) * 0.00004f * (0.35f + t);

                int i = y * w + x;
                height[i] = -Depth * sunk + RimHeight * rimShape + crumbs;
                press[i] = sunk;
                rim[i] = rimShape;
                wall[i] = t * (1f - Mathf.Clamp01(-d / 0.0014f)); // the soil just inside the edge sits in the print's own shadow

                float edge = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                float edgeFade = Mathf.SmoothStep(0f, 6f, edge);
                cover[i] = Mathf.Max(t * 0.94f, rimShape * 0.16f) * edgeFade;
            }
        }

        var alb = new Color32[w * h];
        var nrm = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                float px = (x + 0.5f) * dx, pz = (y + 0.5f) * dz; // only seeds the grain noise

                // Compressed soil is darker where it is pressed hardest (sole pad and heel); the rim is lighter.
                float grain = 1f + (VNoise(px * 4200f, pz * 4200f, 13) - 0.5f) * 0.14f
                                 + (VNoise(px * 1300f, pz * 1300f, 17) - 0.5f) * 0.10f;
                float shade = (1f - 0.75f * press[i]) * (1f - 0.30f * wall[i]) - 0.04f * rim[i];
                // pressed soil is a touch warmer and softer than the grey plates around it
                float warm = Mathf.Clamp01(press[i]);
                Color c = new Color(soil.r * shade * grain * (1f + 0.05f * warm), soil.g * shade * grain, soil.b * shade * grain * (1f - 0.06f * warm), cover[i]);
                alb[i] = ToSrgb32(c);

                int xl = Mathf.Max(0, x - 1), xr = Mathf.Min(w - 1, x + 1);
                int yd = Mathf.Max(0, y - 1), yu = Mathf.Min(h - 1, y + 1);
                float dhdx = (height[y * w + xr] - height[y * w + xl]) / ((xr - xl) * dx);
                float dhdz = (height[yu * w + x] - height[yd * w + x]) / ((yu - yd) * dz);
                var n = new Vector3(-dhdx * NormalStrength, -dhdz * NormalStrength, 1f).normalized;
                nrm[i] = new Color32((byte)Mathf.RoundToInt((n.x * 0.5f + 0.5f) * 255f),
                                     (byte)Mathf.RoundToInt((n.y * 0.5f + 0.5f) * 255f),
                                     (byte)Mathf.RoundToInt((n.z * 0.5f + 0.5f) * 255f), 255);
            }
        }

        albedo = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
        albedo.SetPixels32(alb);
        albedo.Apply();
        normal = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
        normal.SetPixels32(nrm);
        normal.Apply();
    }

    // Colours are given as the sRGB values you would see in a picture, and stored as they are.
    static Color32 ToSrgb32(Color c)
    {
        return new Color32((byte)Mathf.RoundToInt(Mathf.Clamp01(c.r) * 255f), (byte)Mathf.RoundToInt(Mathf.Clamp01(c.g) * 255f),
                           (byte)Mathf.RoundToInt(Mathf.Clamp01(c.b) * 255f), (byte)Mathf.RoundToInt(Mathf.Clamp01(c.a) * 255f));
    }

    // Right foot, toes along +Z, big toe on the -X side. Negative inside.
    static float FootDistance(float x, float z)
    {
        float fore = Ellipse(x + 0.0003f, z - 0.0028f, 0.0031f, 0.0047f);
        float waist = Ellipse(x - 0.0004f, z + 0.0011f, 0.0018f, 0.0030f);
        float heel = Ellipse(x - 0.0001f, z + 0.0050f, 0.0022f, 0.0023f);
        return SmoothMin(SmoothMin(fore, waist, 0.0007f), heel, 0.0007f);
    }

    static float Ellipse(float x, float z, float a, float b)
    {
        float e = Mathf.Sqrt((x * x) / (a * a) + (z * z) / (b * b));
        return (e - 1f) * Mathf.Min(a, b);
    }

    static float SmoothMin(float a, float b, float k)
    {
        float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
        return Mathf.Lerp(b, a, h) - k * h * (1f - h);
    }

    // How hard the foot pressed: the heel most, the ball of the foot next, the arch hardly at all.
    // The sole carries a few cross ridges like a boot tread.
    static float Pressure(float x, float z)
    {
        float heelW = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.0036f, -0.0024f, z));
        float foreW = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.0012f, 0f, z));
        float p = Mathf.Lerp(0.5f, 1f, foreW);
        p = Mathf.Lerp(p, 1.12f, heelW);
        float groove = 0.5f + 0.5f * Mathf.Sin(z * Mathf.PI * 2f / 0.0012f);
        float tread = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.65f, groove));
        return p * (1f - 0.03f * tread * Mathf.Max(foreW, heelW));
    }

    static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            int n = x * 374761393 + y * 668265263 + seed * 1442695041;
            n = (n ^ (n >> 13)) * 1274126177;
            return ((n ^ (n >> 16)) & 0xffff) / 65535f;
        }
    }

    static float VNoise(float x, float y, int seed)
    {
        int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
        float fx = x - xi, fy = y - yi;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        float a = Hash(xi, yi, seed), b = Hash(xi + 1, yi, seed);
        float c = Hash(xi, yi + 1, seed), d = Hash(xi + 1, yi + 1, seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }
}
