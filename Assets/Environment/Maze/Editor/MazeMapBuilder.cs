using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class MazeMapBuilder
{
    const string Folder = "Assets/Environment/Maze/Resources";
    const string Label = "AIGenerated";
    const int ArtSize = 1024;
    const int Grid = 384;
    const float Margin = 1.2f;
    const float GroundY = 0.937f;
    const float WallBand = 0.15f;

    static readonly Color Background = Hex(0x080C15);
    static readonly Color Rock = Hex(0x0F141E);
    static readonly Color[] SectorFill = { Hex(0x1A3157), Hex(0x33224F), Hex(0x4A2533), Hex(0x173D33) };
    static readonly Color[] SectorBright = { Hex(0x5C93F0), Hex(0xA77BF2), Hex(0xF06A78), Hex(0x4FD69A) };
    static readonly Color HubInner = Hex(0x125766);
    static readonly Color HubOuter = Hex(0x0A2733);
    static readonly Color WallLight = Hex(0xB8C9DA);
    static readonly Color WallDark = Hex(0x7F91A6);
    static readonly Color RingColor = Hex(0x48E3E8);
    static readonly Color PassageColor = Hex(0xFFB047);

    struct Line
    {
        public Vector2[] pts;
        public float width;
    }

    class Sides
    {
        public float x0, z0, step;
        public float[] south, north, west, east;

        public bool Outside(Vector2 p)
        {
            int ix = Mathf.Clamp(Mathf.RoundToInt((p.x - x0) / step), 0, south.Length - 1);
            int iz = Mathf.Clamp(Mathf.RoundToInt((p.y - z0) / step), 0, west.Length - 1);
            return p.y < south[ix] || p.y > north[ix] || p.x < west[iz] || p.x > east[iz];
        }
    }

    [MenuItem("Tools/Environment/Bake Maze Map")]
    public static void BakeMenu()
    {
        Debug.Log(Bake());
    }

    public static string Bake()
    {
        var started = DateTime.Now;
        var layout = MazeLayout.Get();
        var rect = MapSize.NewRect;
        float size = Mathf.Max(rect.width, rect.height) + Margin * 2f;
        float x0 = rect.center.x - size * 0.5f, z0 = rect.center.y - size * 0.5f;
        Vector2 hub = MazeLayout.HubCentre;

        var walls = new List<Line>();
        var ring = new List<Line>();
        foreach (var w in layout.walls)
        {
            if (w.pts.Count < 2) continue;
            var line = new Line { pts = w.pts.ToArray(), width = w.width };
            if (w.kind == "hub") ring.Add(line);
            else walls.Add(line);
        }
        var fronts = BasaltBuilder.BorderFronts();
        var cliffs = new List<Line>();
        foreach (var f in fronts)
            if (f != null && f.Length > 1) cliffs.Add(new Line { pts = f, width = 0f });
        walls.Add(new Line { pts = Frame(rect, 0.4f, 2.6f), width = 0.8f });
        var sides = MakeSides(fronts, rect, hub);

        var solid = Distances(walls, ArtSize, x0, z0, size, 0.8f);
        var ringD = Distances(ring, ArtSize, x0, z0, size, 1.2f);
        var cliffD = Distances(cliffs, ArtSize, x0, z0, size, 0.8f);
        var art = Paint(layout, rect, sides, solid, ringD, cliffD, x0, z0, size, hub);
        DrawPassages(art, layout, x0, z0, size);

        Directory.CreateDirectory(Folder);
        string artPath = Folder + "/" + ExplorationMap.ArtResource + ".png";
        var tex = new Texture2D(ArtSize, ArtSize, TextureFormat.RGBA32, false);
        tex.SetPixels32(art);
        tex.Apply(false);
        File.WriteAllBytes(artPath, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(artPath, ImportAssetOptions.ForceUpdate);
        var ti = AssetImporter.GetAtPath(artPath) as TextureImporter;
        if (ti != null)
        {
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.alphaSource = TextureImporterAlphaSource.None;
            ti.mipmapEnabled = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Trilinear;
            ti.maxTextureSize = ArtSize;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
        }

        var gridSolid = new List<Line>(walls);
        gridSolid.AddRange(ring);
        var near = Distances(gridSolid, Grid, x0, z0, size, WallBand + 0.1f);
        var cells = new byte[Grid * Grid];
        var counts = new int[ExplorationMap.Outside + 1];
        float gp = size / Grid;
        for (int y = 0; y < Grid; y++)
        {
            for (int x = 0; x < Grid; x++)
            {
                var p = new Vector2(x0 + (x + 0.5f) * gp, z0 + (y + 0.5f) * gp);
                int id = ExplorationMap.Outside;
                if (rect.Contains(p) && !sides.Outside(p))
                {
                    int z = layout.ZoneAt(p);
                    id = z == 0 ? ExplorationMap.Hub : z < 0 ? ExplorationMap.Outside : z;
                }
                int i = y * Grid + x;
                bool wall = near[i] < WallBand;
                cells[i] = (byte)(id | (wall ? ExplorationMap.WallFlag : 0));
                if (!wall) counts[id]++;
            }
        }

        var data = new ExplorationMap.Data
        {
            x0 = x0, z0 = z0, size = size, grid = Grid, groundY = GroundY,
            hubX = hub.x, hubZ = hub.y, hubRadius = MazeLayout.RingRadius,
            sectorNames = (string[])MazeLayout.SectorNames.Clone(),
            sectorColors = (Color[])SectorBright.Clone(),
            cells = Convert.ToBase64String(cells)
        };
        var zones = new List<ExplorationMap.ZoneInfo>();
        foreach (var z in layout.zones)
            zones.Add(new ExplorationMap.ZoneInfo { number = z.number, sector = z.sector, x = z.centre.x, z = z.centre.y });
        data.zones = zones.ToArray();
        var gates = new List<ExplorationMap.GateInfo>();
        int locked = 0;
        foreach (var p in layout.passages)
        {
            var a = p.across.sqrMagnitude > 1e-6f ? p.across.normalized : Vector2.up;
            gates.Add(new ExplorationMap.GateInfo { x = p.pos.x, z = p.pos.y, ax = a.x, az = a.y, width = p.width, zoneA = p.zoneA, zoneB = p.zoneB, locked = p.locked });
            if (p.locked) locked++;
        }
        data.gates = gates.ToArray();
        string dataPath = Folder + "/" + ExplorationMap.DataResource + ".json";
        File.WriteAllText(dataPath, JsonUtility.ToJson(data));
        AssetDatabase.ImportAsset(dataPath, ImportAssetOptions.ForceUpdate);

        foreach (var path in new[] { artPath, dataPath })
        {
            var asset = AssetDatabase.LoadMainAssetAtPath(path);
            if (asset != null) AssetDatabase.SetLabels(asset, new[] { Label });
        }

        var log = new StringBuilder();
        log.Append("Maze map: ").Append(ArtSize).Append("px art, ").Append(Grid).Append(" grid over ").Append(size.ToString("F1"))
           .Append(" units, ").Append(zones.Count).Append(" zones, ").Append(locked).Append(" sealed passages, ")
           .Append(fronts.Count).Append(" border fronts. Cells: hub ").Append(counts[ExplorationMap.Hub]);
        for (int z = 1; z <= 15; z++) log.Append(z == 1 ? ", zones " : " ").Append(counts[z]);
        log.Append(", outside ").Append(counts[ExplorationMap.Outside]).Append(". ")
           .Append((DateTime.Now - started).TotalSeconds.ToString("F1")).Append(" s");
        return log.ToString();
    }

    static Sides MakeSides(List<Vector2[]> fronts, Rect rect, Vector2 hub)
    {
        const float step = 0.05f;
        var s = new Sides { x0 = rect.xMin, z0 = rect.yMin, step = step };
        int nx = Mathf.CeilToInt(rect.width / step) + 1, nz = Mathf.CeilToInt(rect.height / step) + 1;
        s.south = Fill(nx, float.NegativeInfinity);
        s.north = Fill(nx, float.PositiveInfinity);
        s.west = Fill(nz, float.NegativeInfinity);
        s.east = Fill(nz, float.PositiveInfinity);
        foreach (var f in fronts)
        {
            if (f == null || f.Length < 2) continue;
            Vector2 mn = f[0], mx = f[0], mean = Vector2.zero;
            foreach (var p in f)
            {
                mn = Vector2.Min(mn, p);
                mx = Vector2.Max(mx, p);
                mean += p;
            }
            mean /= f.Length;
            bool horizontal = mx.x - mn.x >= mx.y - mn.y;
            for (int k = 0; k + 1 < f.Length; k++)
            {
                Vector2 a = f[k], b = f[k + 1];
                if (horizontal)
                {
                    int i0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, b.x) - s.x0) / step));
                    int i1 = Mathf.Min(nx - 1, Mathf.CeilToInt((Mathf.Max(a.x, b.x) - s.x0) / step));
                    for (int i = i0; i <= i1; i++)
                    {
                        float x = s.x0 + i * step;
                        float t = Mathf.Abs(b.x - a.x) > 1e-5f ? Mathf.Clamp01((x - a.x) / (b.x - a.x)) : 0.5f;
                        float z = Mathf.Lerp(a.y, b.y, t);
                        if (mean.y < hub.y) s.south[i] = Mathf.Max(s.south[i], z);
                        else s.north[i] = Mathf.Min(s.north[i], z);
                    }
                }
                else
                {
                    int i0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.y, b.y) - s.z0) / step));
                    int i1 = Mathf.Min(nz - 1, Mathf.CeilToInt((Mathf.Max(a.y, b.y) - s.z0) / step));
                    for (int i = i0; i <= i1; i++)
                    {
                        float z = s.z0 + i * step;
                        float t = Mathf.Abs(b.y - a.y) > 1e-5f ? Mathf.Clamp01((z - a.y) / (b.y - a.y)) : 0.5f;
                        float x = Mathf.Lerp(a.x, b.x, t);
                        if (mean.x < hub.x) s.west[i] = Mathf.Max(s.west[i], x);
                        else s.east[i] = Mathf.Min(s.east[i], x);
                    }
                }
            }
        }
        return s;
    }

    static Vector2[] Frame(Rect rect, float inset, float radius)
    {
        var pts = new List<Vector2>();
        float x0 = rect.xMin + inset, x1 = rect.xMax - inset, z0 = rect.yMin + inset, z1 = rect.yMax - inset;
        var corners = new[] { new Vector2(x1 - radius, z1 - radius), new Vector2(x0 + radius, z1 - radius), new Vector2(x0 + radius, z0 + radius), new Vector2(x1 - radius, z0 + radius) };
        for (int c = 0; c < 4; c++)
        {
            for (int k = 0; k <= 8; k++)
            {
                float a = (c * 90f + k * 90f / 8f) * Mathf.Deg2Rad;
                pts.Add(corners[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
            }
        }
        pts.Add(pts[0]);
        return pts.ToArray();
    }

    static float[] Fill(int n, float v)
    {
        var a = new float[n];
        for (int i = 0; i < n; i++) a[i] = v;
        return a;
    }

    static float[] Distances(List<Line> lines, int n, float x0, float z0, float size, float margin)
    {
        var buf = Fill(n * n, 1e9f);
        float px = size / n;
        foreach (var l in lines)
        {
            float hw = l.width * 0.5f, m = hw + margin;
            for (int k = 0; k + 1 < l.pts.Length; k++)
            {
                Vector2 a = l.pts[k], b = l.pts[k + 1];
                int ix0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, b.x) - m - x0) / px));
                int ix1 = Mathf.Min(n - 1, Mathf.CeilToInt((Mathf.Max(a.x, b.x) + m - x0) / px));
                int iy0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.y, b.y) - m - z0) / px));
                int iy1 = Mathf.Min(n - 1, Mathf.CeilToInt((Mathf.Max(a.y, b.y) + m - z0) / px));
                Vector2 ab = b - a;
                float len2 = Mathf.Max(ab.sqrMagnitude, 1e-8f);
                for (int y = iy0; y <= iy1; y++)
                {
                    float pz = z0 + (y + 0.5f) * px;
                    for (int x = ix0; x <= ix1; x++)
                    {
                        float pxw = x0 + (x + 0.5f) * px;
                        float t = Mathf.Clamp01(((pxw - a.x) * ab.x + (pz - a.y) * ab.y) / len2);
                        float dx = pxw - (a.x + ab.x * t), dz = pz - (a.y + ab.y * t);
                        float d = Mathf.Sqrt(dx * dx + dz * dz) - hw;
                        int i = y * n + x;
                        if (d < buf[i]) buf[i] = d;
                    }
                }
            }
        }
        return buf;
    }

    static Color32[] Paint(MazeLayout.Layout layout, Rect rect, Sides sides, float[] solid, float[] ringD, float[] cliffD, float x0, float z0, float size, Vector2 hub)
    {
        var px = new Color32[ArtSize * ArtSize];
        float ap = size / ArtSize;
        float cell = size / 40f;
        float ringR = MazeLayout.RingRadius;
        float dotR = ringR * 0.74f;
        const int shadow = 3;
        for (int y = 0; y < ArtSize; y++)
        {
            for (int x = 0; x < ArtSize; x++)
            {
                var p = new Vector2(x0 + (x + 0.5f) * ap, z0 + (y + 0.5f) * ap);
                int i = y * ArtSize + x;
                Color c;
                bool inRect = rect.Contains(p);
                if (!inRect || sides.Outside(p))
                {
                    float n = Noise(p.x * 0.9f, p.y * 0.9f) * 0.6f + Noise(p.x * 3.1f, p.y * 3.1f) * 0.4f;
                    c = inRect ? Rock * (0.8f + 0.45f * n) : Background;
                    float hatch = Mathf.Repeat((p.x + p.y) / 0.9f, 1f);
                    if (inRect && hatch < 0.12f) c = Color.Lerp(c, Color.white, 0.025f);
                    float cd = cliffD[i];
                    if (inRect && cd < 0.18f) c = Color.Lerp(c, WallDark, 0.55f * Mathf.Clamp01(1f - cd / 0.18f));
                }
                else
                {
                    float dh = Vector2.Distance(p, hub);
                    if (dh < ringR)
                    {
                        float t = dh / ringR;
                        c = Color.Lerp(HubInner, HubOuter, t * t);
                        float arc = Mathf.Atan2(p.y - hub.y, p.x - hub.x) * dotR;
                        float along = Mathf.Repeat(arc, 0.9f) - 0.45f;
                        float dd = Mathf.Sqrt((dh - dotR) * (dh - dotR) + along * along);
                        c = Color.Lerp(c, RingColor, Mathf.Clamp01((0.075f - dd) / ap + 0.5f) * 0.55f);
                    }
                    else
                    {
                        var w = layout.SectorWeights(p);
                        c = SectorFill[0] * w.x + SectorFill[1] * w.y + SectorFill[2] * w.z + SectorFill[3] * w.w;
                    }
                    float gx = Mathf.Repeat(p.x - x0, cell), gz = Mathf.Repeat(p.y - z0, cell);
                    if (gx < ap || gz < ap) c = Color.Lerp(c, Color.white, 0.055f);
                    c *= 0.96f + 0.06f * Noise(p.x * 0.35f, p.y * 0.35f);
                    float cd = cliffD[i];
                    if (cd < 0.7f)
                    {
                        float k = 1f - cd / 0.7f;
                        c = Color.Lerp(c, Color.black, k * k * 0.5f);
                    }
                }

                int sx = Mathf.Clamp(x - shadow, 0, ArtSize - 1), sy = Mathf.Clamp(y + shadow, 0, ArtSize - 1);
                int si = sy * ArtSize + sx;
                float sd = Mathf.Min(solid[si], ringD[si]);
                if (sd < 0.35f) c = Color.Lerp(c, Color.black, Mathf.Clamp01(1f - Mathf.Max(sd, 0f) / 0.35f) * 0.5f);

                float rd = ringD[i];
                if (rd > 0f && rd < 1.2f) c += RingColor * (Mathf.Exp(-rd * 3.2f) * 0.38f);

                float wd = solid[i];
                float cov = Mathf.Clamp01(0.5f - wd / ap);
                if (cov > 0f) c = Color.Lerp(c, Color.Lerp(WallDark, WallLight, Mathf.Clamp01(-wd / 0.2f)), cov);

                float rc = Mathf.Clamp01(0.5f - rd / ap);
                if (rc > 0f) c = Color.Lerp(c, Color.Lerp(RingColor * 0.8f, RingColor, Mathf.Clamp01(-rd / 0.2f)), rc);

                c.a = 1f;
                px[i] = c;
            }
        }
        return px;
    }

    static void DrawPassages(Color32[] px, MazeLayout.Layout layout, float x0, float z0, float size)
    {
        float ap = size / ArtSize;
        foreach (var g in layout.passages)
        {
            var across = g.across.sqrMagnitude > 1e-6f ? g.across.normalized : Vector2.up;
            var along = new Vector2(-across.y, across.x);
            float half = g.width * 0.5f;
            var dots = new List<Vector3>();
            int steps = Mathf.Max(2, Mathf.RoundToInt(g.width / 0.4f));
            for (int k = 0; k <= steps; k++)
            {
                float t = -half + g.width * k / steps;
                bool end = k == 0 || k == steps;
                var c = g.pos + along * t;
                dots.Add(new Vector3(c.x, c.y, end ? 0.26f : 0.11f));
            }
            float m = half + 0.4f;
            int ix0 = Mathf.Max(0, Mathf.FloorToInt((g.pos.x - m - x0) / ap)), ix1 = Mathf.Min(ArtSize - 1, Mathf.CeilToInt((g.pos.x + m - x0) / ap));
            int iy0 = Mathf.Max(0, Mathf.FloorToInt((g.pos.y - m - z0) / ap)), iy1 = Mathf.Min(ArtSize - 1, Mathf.CeilToInt((g.pos.y + m - z0) / ap));
            for (int y = iy0; y <= iy1; y++)
            {
                for (int x = ix0; x <= ix1; x++)
                {
                    var p = new Vector2(x0 + (x + 0.5f) * ap, z0 + (y + 0.5f) * ap);
                    float best = 1e9f;
                    foreach (var d in dots) best = Mathf.Min(best, Vector2.Distance(p, new Vector2(d.x, d.y)) - d.z);
                    float cov = Mathf.Clamp01(0.5f - best / ap);
                    if (cov <= 0f) continue;
                    int i = y * ArtSize + x;
                    Color c = px[i];
                    px[i] = Color.Lerp(c, PassageColor, cov);
                }
            }
        }
    }

    static Color Hex(int v)
    {
        return new Color(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f, 1f);
    }

    static float Noise(float x, float y)
    {
        int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
        float fx = x - ix, fy = y - iy;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        return Mathf.Lerp(Mathf.Lerp(Hash(ix, iy), Hash(ix + 1, iy), fx), Mathf.Lerp(Hash(ix, iy + 1), Hash(ix + 1, iy + 1), fx), fy);
    }

    static float Hash(int a, int b)
    {
        unchecked
        {
            uint h = (uint)a * 374761393u + (uint)b * 668265263u;
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777216f;
        }
    }
}
