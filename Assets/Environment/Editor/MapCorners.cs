using UnityEngine;

public enum CornerStyle { Basalt, MetalBasalt, Monolith, Obsidian }

public static class MapCorners
{
    const float DitherCell = 0.3f;

    public static CornerStyle At(Vector2 p)
    {
        Vector4 w = MazeLayout.Get().SectorWeights(p);
        var styles = MazeLayout.SectorStyle;
        for (int i = 0; i < 4; i++) if (w[i] > 0.9995f) return styles[i];
        float t = Hash01(Mathf.FloorToInt(p.x / DitherCell), Mathf.FloorToInt(p.y / DitherCell)) * (w.x + w.y + w.z + w.w);
        float acc = 0f;
        int last = 0;
        for (int i = 0; i < 4; i++)
        {
            if (w[i] <= 0f) continue;
            last = i;
            acc += w[i];
            if (t < acc) return styles[i];
        }
        return styles[last];
    }

    public static CornerStyle At(Vector3 p) { return At(new Vector2(p.x, p.z)); }

    public static Vector4 Weights(Vector2 p)
    {
        Vector4 w = MazeLayout.Get().SectorWeights(p);
        var styles = MazeLayout.SectorStyle;
        var r = Vector4.zero;
        for (int i = 0; i < 4; i++) r[(int)styles[i]] += w[i];
        return r;
    }

    public static Color HazeColorAt(Vector2 p)
    {
        Vector4 w = Weights(p);
        Color c = Color.black;
        for (int i = 0; i < 4; i++) if (w[i] > 0f) c += HazeColor((CornerStyle)i) * w[i];
        c.a = 1f;
        return c;
    }

    public static Color LightColorAt(Vector2 p)
    {
        Vector4 w = Weights(p);
        Color c = Color.black;
        for (int i = 0; i < 4; i++) if (w[i] > 0f) c += LightColor((CornerStyle)i) * w[i];
        c.a = 1f;
        return c;
    }

    static float Hash01(int x, int y)
    {
        unchecked
        {
            uint h = (uint)x * 0x8da6b343u ^ (uint)y * 0xd8163841u ^ 0x1b873593u;
            h ^= h >> 16; h *= 0x7feb352du; h ^= h >> 15; h *= 0x846ca68bu; h ^= h >> 16;
            return (h & 0xFFFFFFu) / 16777216f;
        }
    }

    public static Color HazeColor(CornerStyle s)
    {
        switch (s)
        {
            case CornerStyle.MetalBasalt: return new Color(0.1f, 0.32f, 1f);
            case CornerStyle.Monolith: return new Color(0.12f, 0.9f, 0.32f);
            case CornerStyle.Obsidian: return new Color(0.55f, 0.1f, 1f);
            default: return new Color(0.9f, 0.06f, 0.12f);
        }
    }

    public static Color LightColor(CornerStyle s)
    {
        switch (s)
        {
            case CornerStyle.MetalBasalt: return new Color(0.3f, 0.5f, 1f);
            case CornerStyle.Monolith: return new Color(0.3f, 1f, 0.45f);
            case CornerStyle.Obsidian: return new Color(0.62f, 0.28f, 1f);
            default: return new Color(1f, 0.12f, 0.16f);
        }
    }
}
