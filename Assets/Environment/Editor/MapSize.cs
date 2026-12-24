using UnityEngine;

public static class MapSize
{
    public const float Scale = 3.5f;
    public const float EdgeBand = 2.5f;
    public static readonly Vector2 OldMin = new Vector2(5.05f, 1.69f);
    public static readonly Vector2 OldMax = new Vector2(27.14f, 24.33f);

    public static Vector2 Centre { get { return (OldMin + OldMax) * 0.5f; } }
    public static Vector2 NewMin { get { return Centre + (OldMin - Centre) * Scale; } }
    public static Vector2 NewMax { get { return Centre + (OldMax - Centre) * Scale; } }
    public static Rect NewRect { get { return Rect.MinMaxRect(NewMin.x, NewMin.y, NewMax.x, NewMax.y); } }

    public static float Across(float t, int axis)
    {
        return t < Centre[axis] ? t + (NewMin[axis] - OldMin[axis]) : t + (NewMax[axis] - OldMax[axis]);
    }

    public static float Along(float t, int axis)
    {
        float o0 = OldMin[axis] + EdgeBand, o1 = OldMax[axis] - EdgeBand;
        float n0 = NewMin[axis] + EdgeBand, n1 = NewMax[axis] - EdgeBand;
        if (t <= o0) return t + (NewMin[axis] - OldMin[axis]);
        if (t >= o1) return t + (NewMax[axis] - OldMax[axis]);
        return n0 + (t - o0) * (n1 - n0) / (o1 - o0);
    }

    public static Vector2 Border(Vector2 p)
    {
        return new Vector2(Along(p.x, 0), Along(p.y, 1));
    }

    public static bool NearEdge(Vector2 p)
    {
        return p.x - OldMin.x < EdgeBand || OldMax.x - p.x < EdgeBand || p.y - OldMin.y < EdgeBand || OldMax.y - p.y < EdgeBand;
    }

    public static Vector2[] Edge(int axis, Vector2[] pts)
    {
        var r = new Vector2[pts.Length];
        for (int i = 0; i < pts.Length; i++)
            r[i] = axis == 0 ? new Vector2(Along(pts[i].x, 0), Across(pts[i].y, 1)) : new Vector2(Across(pts[i].x, 0), Along(pts[i].y, 1));
        return r;
    }
}
