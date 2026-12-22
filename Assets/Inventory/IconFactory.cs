using System.Collections.Generic;
using UnityEngine;

public static class IconFactory
{
    const int Size = 256;
    const float K = Size / 64f;       // pixels per grid unit
    const float Aa = 1f / K;          // edge softness in grid units (one pixel)
    static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

    public static Sprite For(InventoryItem item) => item == null ? null : Get(item.iconStyle.ToString(), item.iconColor);
    public static Sprite Lock() => Get("Lock", new Color(0.7f, 0.72f, 0.78f));
    public static Sprite Canister() => Get("OxygenTank", Color.white);
    public static Sprite Battery() => Get("Battery", Color.white);

    static Sprite Get(string style, Color color)
    {
        string key = style + ColorUtility.ToHtmlStringRGBA(color);
        if (Cache.TryGetValue(key, out var s) && s != null) return s;
        var px = new Color32[Size * Size];
        for (int py = 0; py < Size; py++)
            for (int pxl = 0; pxl < Size; pxl++)
            {
                float x = (pxl + 0.5f) / K, y = (py + 0.5f) / K;
                float a = style == "Gear" ? Gear(x, y)
                        : style == "Blaster" ? Blaster(x, y)
                        : style == "Torch" ? Torch(x, y)
                        : style == "OxygenTank" ? OxygenTank(x, y)
                        : style == "Grenade" ? Grenade(x, y)
                        : style == "Battery" ? BatteryShape(x, y)
                        : LockShape(x, y);
                // Soft shading: lighter towards the top.
                Color c = Color.Lerp(color * 0.72f, color, y / 64f);
                c.a = Mathf.Clamp01(a) * color.a;
                px[py * Size + pxl] = c;
            }
        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, true)
        {
            filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, anisoLevel = 2
        };
        tex.SetPixels32(px);
        tex.Apply(true, true);
        s = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size);
        s.name = "Icon " + style;
        Cache[key] = s;
        return s;
    }

    static float E(float d) => Mathf.Clamp01(d / Aa + 0.5f);

    static float Box(float x, float y, float x0, float y0, float x1, float y1)
    {
        float dx = Mathf.Min(x - x0, x1 - x), dy = Mathf.Min(y - y0, y1 - y);
        return E(Mathf.Min(dx, dy));
    }

    static float Disc(float x, float y, float cx, float cy, float r) => E(r - Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)));

    static float Gear(float x, float y)
    {
        // Matches the 3D Power Gear: 18 tapered teeth, grooves where the rim and hub step down to the thinner web
        // (drawn a little darker), six lightening holes and a keyed bore.
        float cx = x - 32f, cy = y - 32f;
        float r = Mathf.Sqrt(cx * cx + cy * cy);
        float ang = Mathf.Atan2(cy, cx);
        const int teeth = 18;
        const float root = 25.5f, tip = 29.5f;
        float d = Mathf.Abs(Mathf.Repeat(ang / (Mathf.PI * 2f) * teeth, 1f) - 0.5f);   // 0 at a tooth's centre
        float half = Mathf.Lerp(0.31f, 0.15f, Mathf.Clamp01((r - root) / (tip - root))); // tooth half-width (pitch fractions)
        float tooth = Mathf.Min(tip - r, (half - d) * (Mathf.PI * 2f * r / teeth));
        float a = E(Mathf.Max(root - r, tooth));
        a *= E(Mathf.Abs(r - 19.5f) - 0.6f) * E(Mathf.Abs(r - 12f) - 0.6f);           // grooves
        if (r > 12f && r < 19.5f) a *= 0.82f;                                            // recessed web
        float hole = Mathf.Round(ang / (Mathf.PI / 3f)) * (Mathf.PI / 3f);
        a *= 1f - Disc(x, y, 32f + Mathf.Cos(hole) * 15.75f, 32f + Mathf.Sin(hole) * 15.75f, 2.6f);
        a *= E(r - 6f) * (1f - Box(x, y, 30.4f, 32f, 33.6f, 39.2f));                    // bore and keyway
        return a;
    }

    static float Blaster(float x, float y)
    {
        float a = 0f;
        a = Mathf.Max(a, Box(x, y, 8, 30, 44, 44));   // body
        a = Mathf.Max(a, Box(x, y, 44, 34, 58, 40));  // barrel
        a = Mathf.Max(a, Box(x, y, 14, 12, 26, 31));  // grip
        a = Mathf.Max(a, Box(x, y, 22, 44, 36, 49));  // top cell
        return Mathf.Max(a, Box(x, y, 28, 22, 31, 30)); // trigger
    }

    static float Torch(float x, float y)
    {
        float body = Box(x, y, 8, 26, 40, 38);    // handle
        float head = Box(x, y, 40, 21, 52, 43);   // head
        float lens = Box(x, y, 52, 23, 56, 41);   // lens
        float button = Box(x, y, 20, 38, 26, 41);
        return Mathf.Max(Mathf.Max(body, head), Mathf.Max(lens, button));
    }

    static float OxygenTank(float x, float y)
    {
        // Rounded canister with a valve on top and a darker band.
        float body = Box(x, y, 20, 8, 44, 46);
        float dome = y >= 46f ? Disc(x, y, 32f, 46f, 12f) : 0f;
        float valve = Box(x, y, 28, 56, 36, 62);
        float band = 1f - Box(x, y, 20, 24, 44, 28) * 0.55f;
        return Mathf.Max(Mathf.Max(body * band, dome), valve);
    }

    static readonly Vector2[] Bolt =
    {
        new Vector2(35f, 45f), new Vector2(25f, 27f), new Vector2(31f, 27f),
        new Vector2(28f, 13f), new Vector2(39f, 32f), new Vector2(33f, 32f),
    };

    static float BatteryShape(float x, float y)
    {
        // An upright cell with a terminal on top and a lightning bolt cut into its face.
        float body = Box(x, y, 19, 6, 45, 52);
        float nub = Box(x, y, 26, 52, 38, 58);
        return Mathf.Max(body * (1f - 0.7f * Poly(x, y, Bolt)), nub);
    }

    static float Poly(float x, float y, Vector2[] p)
    {
        var q = new Vector2(x, y);
        float d = float.MaxValue;
        bool inside = false;
        for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
        {
            Vector2 a = p[j], b = p[i], e = b - a, w = q - a;
            float t = Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
            d = Mathf.Min(d, (w - e * t).magnitude);
            if ((a.y > y) != (b.y > y) && x < a.x + (y - a.y) / (b.y - a.y) * (b.x - a.x)) inside = !inside;
        }
        return E(inside ? d : -d);
    }

    static float Grenade(float x, float y)
    {
        // Egg-shaped body with grooves, fuse cap, spoon lever down the right side and the pin ring on the left.
        float ex = (x - 29f) / 15f, ey = (y - 26f) / 19f;
        float body = E((1f - Mathf.Sqrt(ex * ex + ey * ey)) * 15f);
        float groove = Mathf.Min(E(Mathf.Abs(y - 26f) - 0.9f), E(Mathf.Abs(x - 29f) - 0.9f));
        body *= Mathf.Lerp(0.45f, 1f, groove);
        float cap = Box(x, y, 23, 43, 35, 51);
        float lever = Mathf.Max(Box(x, y, 33, 48, 48, 52), Box(x, y, 45, 22, 49, 52));
        float rx = x - 16f, ry = y - 51f;
        float ring = E(1.4f - Mathf.Abs(Mathf.Sqrt(rx * rx + ry * ry) - 6f));
        return Mathf.Max(Mathf.Max(body, cap), Mathf.Max(lever, ring));
    }

    static float LockShape(float x, float y)
    {
        float body = Box(x, y, 18, 10, 46, 34);
        float cx = x - 32f, cy = y - 34f;
        float r = Mathf.Sqrt(cx * cx + cy * cy);
        float arc = cy >= 0f ? E(2f - Mathf.Abs(r - 10f)) : 0f;
        float legs = Mathf.Max(Box(x, y, 20, 30, 24, 36), Box(x, y, 40, 30, 44, 36));
        float keyhole = Disc(x, y, 32f, 24f, 3f) + Box(x, y, 31f, 15f, 33f, 24f);
        return Mathf.Max(body * (1f - Mathf.Clamp01(keyhole) * 0.7f), Mathf.Max(arc, legs));
    }
}
