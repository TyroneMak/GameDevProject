using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class MazeLayout
{
    public const float WallWidth = 0.8f;
    public const float HubWallWidth = 0.9f;
    public const float HubRadius = 14.2f;
    public const float PassageWidth = 2.4f;
    public const float WallHeight = 1f;
    public const float HubWallHeight = 1.15f;
    public const int ZoneCount = 15;
    public const int InnerZones = 5;
    public const float StubWidth = 0.7f;
    public const float StubHeight = 0.85f;
    public const float HubPassageWidth = 3f;
    public const float SectorBlend = 5f;
    public const float RingRadius = HubRadius + HubWallWidth * 0.5f;

    public static readonly Rect Plaza = Rect.MinMaxRect(5.05f, 1.69f, 27.14f, 24.33f);

    public static Vector2 HubCentre { get { return MapSize.Centre; } }

    public static readonly string[] SectorNames = { "Sector 1", "Sector 2", "Sector 3", "Sector 4" };
    public static readonly CornerStyle[] SectorStyle = { CornerStyle.MetalBasalt, CornerStyle.Obsidian, CornerStyle.Basalt, CornerStyle.Monolith };

    public class Wall
    {
        public List<Vector2> pts = new List<Vector2>();
        public float width = WallWidth;
        public float height = WallHeight;
        public string kind = "zone";
        public int zoneA = -1, zoneB = -1;
    }

    public class Passage
    {
        public Vector2 pos;
        public Vector2 across;
        public float width = PassageWidth;
        public float depth = WallWidth;
        public int zoneA, zoneB;
        public bool locked;
    }

    public class Zone
    {
        public int number;
        public int sector;
        public CornerStyle style;
        public Vector2 centre;
        public float clearRadius;
        public float area;
        public List<Vector2> outline = new List<Vector2>();
        public bool Inner { get { return number <= InnerZones; } }
    }

    public class Layout
    {
        public List<Wall> walls = new List<Wall>();
        public List<Passage> passages = new List<Passage>();
        public List<Zone> zones = new List<Zone>();
        public List<Vector2> stubTips = new List<Vector2>();
        public string log = "";

        internal const float Cell = 0.25f;
        internal const float Margin = 4f;
        internal float gx0, gz0;
        internal int nx, nz;
        internal byte[] label;
        internal byte[] sector;
        internal ushort[] near;
        internal float[] weights;
        internal Vector2[][] cellPoly;

        public int ZoneAt(Vector2 p)
        {
            if ((p - HubCentre).sqrMagnitude < RingRadius * RingRadius) return 0;
            if (!MapSize.NewRect.Contains(p)) return -1;
            return Territory(p);
        }

        public int SectorAt(Vector2 p)
        {
            if ((p - HubCentre).sqrMagnitude < RingRadius * RingRadius) return HubSector(p);
            int z = Territory(p);
            return z <= 0 ? 0 : ZoneSector[z - 1];
        }

        public Vector4 SectorWeights(Vector2 p)
        {
            float fx = (p.x - gx0) / Cell - 0.5f, fz = (p.y - gz0) / Cell - 0.5f;
            fx = Mathf.Clamp(fx, 0f, nx - 1.001f);
            fz = Mathf.Clamp(fz, 0f, nz - 1.001f);
            int ix = (int)fx, iz = (int)fz;
            float tx = fx - ix, tz = fz - iz;
            int i00 = (iz * nx + ix) * 4, i10 = i00 + 4, i01 = i00 + nx * 4, i11 = i01 + 4;
            float w00 = (1f - tx) * (1f - tz), w10 = tx * (1f - tz), w01 = (1f - tx) * tz, w11 = tx * tz;
            float a = weights[i00] * w00 + weights[i10] * w10 + weights[i01] * w01 + weights[i11] * w11;
            float b = weights[i00 + 1] * w00 + weights[i10 + 1] * w10 + weights[i01 + 1] * w01 + weights[i11 + 1] * w11;
            float c = weights[i00 + 2] * w00 + weights[i10 + 2] * w10 + weights[i01 + 2] * w01 + weights[i11 + 2] * w11;
            float d = weights[i00 + 3] * w00 + weights[i10 + 3] * w10 + weights[i01 + 3] * w01 + weights[i11 + 3] * w11;
            float s = a + b + c + d;
            if (s < 1e-6f) return new Vector4(1f, 0f, 0f, 0f);
            return new Vector4(a / s, b / s, c / s, d / s);
        }

        internal int Territory(Vector2 p)
        {
            int ix = Mathf.Clamp(Mathf.FloorToInt((p.x - gx0) / Cell), 0, nx - 1);
            int iz = Mathf.Clamp(Mathf.FloorToInt((p.y - gz0) / Cell), 0, nz - 1);
            int i = iz * nx + ix;
            int m = near[i];
            if (m == 0) return label[i];
            for (int z = 1; z <= ZoneCount; z++)
                if ((m & (1 << z)) != 0 && Inside(cellPoly[z], p)) return z;
            return label[i];
        }

        internal static bool Inside(Vector2[] poly, Vector2 p)
        {
            bool c = false;
            int n = poly.Length;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                Vector2 a = poly[i], b = poly[j];
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) c = !c;
            }
            return c;
        }

        internal int HubSector(Vector2 p)
        {
            Vector2 d = p - HubCentre;
            float a = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            int k = HubEdges.Length - 1;
            for (int i = 0; i < HubEdges.Length; i++) if (a >= HubEdges[i]) k = i;
            return HubSectors[k];
        }

        internal void BuildGrid()
        {
            Rect r = MapSize.NewRect;
            gx0 = r.xMin - Margin; gz0 = r.yMin - Margin;
            nx = Mathf.CeilToInt((r.width + 2f * Margin) / Cell);
            nz = Mathf.CeilToInt((r.height + 2f * Margin) / Cell);
            int n = nx * nz;
            label = new byte[n];
            for (int i = 0; i < n; i++) label[i] = 255;
            cellPoly = new Vector2[ZoneCount + 1][];
            for (int z = 1; z <= ZoneCount; z++)
            {
                var poly = Pts(Cells[z - 1]);
                cellPoly[z] = poly;
                Fill(poly, (byte)z);
            }
            float rr = RingRadius * RingRadius;
            for (int iz = 0; iz < nz; iz++)
                for (int ix = 0; ix < nx; ix++)
                {
                    float x = gx0 + (ix + 0.5f) * Cell - HubCentre.x, y = gz0 + (iz + 0.5f) * Cell - HubCentre.y;
                    if (x * x + y * y < rr) label[iz * nx + ix] = 0;
                }
            Spread();
            near = new ushort[n];
            for (int iz = 0; iz < nz; iz++)
                for (int ix = 0; ix < nx; ix++)
                {
                    int l = label[iz * nx + ix];
                    int m = 1 << l;
                    for (int dz = -1; dz <= 1; dz++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int jx = ix + dx, jz = iz + dz;
                            if (jx < 0 || jz < 0 || jx >= nx || jz >= nz) continue;
                            m |= 1 << label[jz * nx + jx];
                        }
                    near[iz * nx + ix] = (ushort)((m & (m - 1)) == 0 ? 0 : m);
                }
            sector = new byte[n];
            for (int iz = 0; iz < nz; iz++)
                for (int ix = 0; ix < nx; ix++)
                {
                    int l = label[iz * nx + ix];
                    if (l == 0) sector[iz * nx + ix] = (byte)HubSector(new Vector2(gx0 + (ix + 0.5f) * Cell, gz0 + (iz + 0.5f) * Cell));
                    else sector[iz * nx + ix] = ZoneSector[l - 1];
                }
            BuildWeights();
        }

        void Fill(Vector2[] poly, byte value)
        {
            int n = poly.Length;
            float zmin = float.MaxValue, zmax = float.MinValue;
            for (int i = 0; i < n; i++) { zmin = Mathf.Min(zmin, poly[i].y); zmax = Mathf.Max(zmax, poly[i].y); }
            int j0 = Mathf.Max(0, Mathf.FloorToInt((zmin - gz0) / Cell) - 1), j1 = Mathf.Min(nz - 1, Mathf.CeilToInt((zmax - gz0) / Cell) + 1);
            var xs = new List<float>();
            for (int j = j0; j <= j1; j++)
            {
                float zc = gz0 + (j + 0.5f) * Cell;
                xs.Clear();
                for (int i = 0; i < n; i++)
                {
                    Vector2 a = poly[i], b = poly[(i + 1) % n];
                    if ((a.y <= zc && zc < b.y) || (b.y <= zc && zc < a.y)) xs.Add(a.x + (zc - a.y) * (b.x - a.x) / (b.y - a.y));
                }
                xs.Sort();
                for (int k = 0; k + 1 < xs.Count; k += 2)
                {
                    int i0 = Mathf.Max(0, Mathf.CeilToInt((xs[k] - gx0) / Cell - 0.5f)), i1 = Mathf.Min(nx - 1, Mathf.FloorToInt((xs[k + 1] - gx0) / Cell - 0.5f));
                    for (int i = i0; i <= i1; i++) label[j * nx + i] = value;
                }
            }
        }

        void Spread()
        {
            var queue = new Queue<int>();
            for (int i = 0; i < label.Length; i++) if (label[i] != 255) queue.Enqueue(i);
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                int ix = i % nx, iz = i / nx;
                if (ix > 0 && label[i - 1] == 255) { label[i - 1] = label[i]; queue.Enqueue(i - 1); }
                if (ix < nx - 1 && label[i + 1] == 255) { label[i + 1] = label[i]; queue.Enqueue(i + 1); }
                if (iz > 0 && label[i - nx] == 255) { label[i - nx] = label[i]; queue.Enqueue(i - nx); }
                if (iz < nz - 1 && label[i + nx] == 255) { label[i + nx] = label[i]; queue.Enqueue(i + nx); }
            }
        }

        void BuildWeights()
        {
            int n = nx * nz;
            weights = new float[n * 4];
            var inside = new float[n];
            var outside = new float[n];
            var tmp = new float[Mathf.Max(nx, nz) + 1];
            var v = new int[Mathf.Max(nx, nz) + 1];
            var zz = new float[Mathf.Max(nx, nz) + 2];
            var dd = new float[Mathf.Max(nx, nz) + 1];
            float half = SectorBlend * 0.5f;
            for (int s = 0; s < 4; s++)
            {
                for (int i = 0; i < n; i++)
                {
                    bool mine = sector[i] == s;
                    inside[i] = mine ? 0f : 1e10f;
                    outside[i] = mine ? 1e10f : 0f;
                }
                Edt(inside, tmp, v, zz, dd);
                Edt(outside, tmp, v, zz, dd);
                for (int i = 0; i < n; i++)
                {
                    float sd = inside[i] > 0f ? (Mathf.Sqrt(inside[i]) - 0.5f) * Cell : -(Mathf.Sqrt(outside[i]) - 0.5f) * Cell;
                    float t = Mathf.Clamp01((sd + half) / SectorBlend);
                    weights[i * 4 + s] = 1f - t * t * (3f - 2f * t);
                }
            }
            for (int i = 0; i < n; i++)
            {
                float sum = weights[i * 4] + weights[i * 4 + 1] + weights[i * 4 + 2] + weights[i * 4 + 3];
                if (sum < 1e-6f) { weights[i * 4 + sector[i]] = 1f; sum = 1f; }
                for (int s = 0; s < 4; s++) weights[i * 4 + s] /= sum;
            }
        }

        void Edt(float[] f, float[] tmp, int[] v, float[] z, float[] d)
        {
            for (int ix = 0; ix < nx; ix++)
            {
                for (int iz = 0; iz < nz; iz++) tmp[iz] = f[iz * nx + ix];
                Edt1(tmp, nz, v, z, d);
                for (int iz = 0; iz < nz; iz++) f[iz * nx + ix] = tmp[iz];
            }
            for (int iz = 0; iz < nz; iz++)
            {
                for (int ix = 0; ix < nx; ix++) tmp[ix] = f[iz * nx + ix];
                Edt1(tmp, nx, v, z, d);
                for (int ix = 0; ix < nx; ix++) f[iz * nx + ix] = tmp[ix];
            }
        }

        static float Cross(float[] f, int q, int p)
        {
            return ((f[q] + (float)q * q) - (f[p] + (float)p * p)) / (2f * q - 2f * p);
        }

        static void Edt1(float[] f, int n, int[] v, float[] z, float[] d)
        {
            int k = 0;
            v[0] = 0; z[0] = -1e20f; z[1] = 1e20f;
            for (int q = 1; q < n; q++)
            {
                float s = Cross(f, q, v[k]);
                while (s <= z[k]) { k--; s = Cross(f, q, v[k]); }
                k++;
                v[k] = q; z[k] = s; z[k + 1] = 1e20f;
            }
            k = 0;
            for (int q = 0; q < n; q++)
            {
                while (z[k + 1] < q) k++;
                float dq = q - v[k];
                d[q] = dq * dq + f[v[k]];
            }
            for (int q = 0; q < n; q++) f[q] = d[q];
        }
    }

    static Layout cached;

    public static Layout Get()
    {
        if (cached == null) cached = Compute();
        return cached;
    }

    public static void Invalidate() { cached = null; }

    public static List<GameObject> SceneRocks()
    {
        var list = new List<GameObject>();
        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (!root.activeInHierarchy) continue;
            if (root.name.StartsWith("Mountain_LowTex")) list.Add(root);
            else if (root.name == "Rocks") foreach (Transform t in root.transform) if (t.gameObject.activeInHierarchy) list.Add(t.gameObject);
        }
        return list;
    }

    public static bool InPlaza(Bounds b) { return Plaza.Contains(new Vector2(b.center.x, b.center.z)); }

    public static bool IsEdgeRock(Bounds b)
    {
        if (InPlaza(b)) return false;
        Rect map = MapSize.NewRect;
        float gap = Mathf.Min(Mathf.Min(map.xMax - b.min.x, b.max.x - map.xMin), Mathf.Min(map.yMax - b.min.z, b.max.z - map.yMin));
        return gap < 4f;
    }

    public static List<GameObject> RocksInsideMaze()
    {
        var layout = Get();
        var list = new List<GameObject>();
        foreach (var go in SceneRocks())
            foreach (var mr in go.GetComponentsInChildren<Renderer>())
                if (RockHidden(layout, mr.bounds)) { list.Add(go); break; }
        return list;
    }

    public static bool RockHidden(Layout l, Bounds b)
    {
        if (IsEdgeRock(b)) return false;
        Vector2 c = new Vector2(b.center.x, b.center.z);
        if ((c - HubCentre).magnitude < HubRadius - 0.5f) return false;
        Rect r = Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z);
        foreach (var w in l.walls)
        {
            float grow = w.width * 0.5f + 0.3f;
            for (int i = 0; i + 1 < w.pts.Count; i++) if (RectSegmentDistance(r, w.pts[i], w.pts[i + 1]) <= grow) return true;
        }
        foreach (var ps in l.passages)
        {
            Vector2 t = new Vector2(-ps.across.y, ps.across.x) * (ps.width * 0.5f);
            if (RectSegmentDistance(r, ps.pos - t, ps.pos + t) <= ps.depth * 0.5f + 0.3f) return true;
        }
        foreach (var z in l.zones)
        {
            float dx = Mathf.Max(Mathf.Max(r.xMin - z.centre.x, 0f), z.centre.x - r.xMax), dz = Mathf.Max(Mathf.Max(r.yMin - z.centre.y, 0f), z.centre.y - r.yMax);
            if (Mathf.Sqrt(dx * dx + dz * dz) < z.clearRadius) return true;
        }
        return false;
    }

    static float RectSegmentDistance(Rect r, Vector2 a, Vector2 b)
    {
        if (r.Contains(a) || r.Contains(b)) return 0f;
        Vector2[] k = { new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax) };
        float best = float.MaxValue;
        for (int i = 0; i < 4; i++)
        {
            Vector2 c = k[i], d = k[(i + 1) % 4];
            float den = (b.x - a.x) * (d.y - c.y) - (b.y - a.y) * (d.x - c.x);
            if (Mathf.Abs(den) > 1e-9f)
            {
                float t = ((c.x - a.x) * (d.y - c.y) - (c.y - a.y) * (d.x - c.x)) / den;
                float u = ((c.x - a.x) * (b.y - a.y) - (c.y - a.y) * (b.x - a.x)) / den;
                if (t >= 0f && t <= 1f && u >= 0f && u <= 1f) return 0f;
            }
            best = Mathf.Min(best, PointSegment(c, a, b));
        }
        best = Mathf.Min(best, PointRect(r, a));
        best = Mathf.Min(best, PointRect(r, b));
        return best;
    }

    static float PointSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 e = b - a;
        float l2 = e.sqrMagnitude;
        float t = l2 < 1e-9f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, e) / l2);
        return (p - (a + e * t)).magnitude;
    }

    static float PointRect(Rect r, Vector2 p)
    {
        float dx = Mathf.Max(Mathf.Max(r.xMin - p.x, 0f), p.x - r.xMax), dz = Mathf.Max(Mathf.Max(r.yMin - p.y, 0f), p.y - r.yMax);
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    static Vector2[] Pts(int[] a)
    {
        var r = new Vector2[a.Length / 2];
        for (int i = 0; i < r.Length; i++) r[i] = new Vector2(a[2 * i] * 0.01f, a[2 * i + 1] * 0.01f);
        return r;
    }

    static Layout Compute()
    {
        var l = new Layout();
        for (int i = 0; i < ZoneCount; i++)
        {
            var z = new Zone { number = i + 1, sector = ZoneSector[i], centre = new Vector2(ZoneData[i * 4], ZoneData[i * 4 + 1]), clearRadius = ZoneData[i * 4 + 2], area = ZoneData[i * 4 + 3] };
            z.style = SectorStyle[z.sector];
            z.outline.AddRange(Pts(Outlines[i]));
            l.zones.Add(z);
        }
        foreach (var d in WallDefs)
        {
            var w = new Wall { kind = d.kind == 0 ? "hub" : d.kind == 1 ? "zone" : "stub", zoneA = d.a, zoneB = d.b };
            w.width = d.kind == 0 ? HubWallWidth : d.kind == 1 ? WallWidth : StubWidth;
            w.height = d.kind == 0 ? HubWallHeight : d.kind == 1 ? WallHeight : StubHeight;
            w.pts.AddRange(Pts(d.pts));
            l.walls.Add(w);
            if (d.kind == 2) l.stubTips.Add(w.pts[w.pts.Count - 1]);
        }
        for (int i = 0; i < PassageData.Length; i += 9)
        {
            var p = new Passage { pos = new Vector2(PassageData[i], PassageData[i + 1]), across = new Vector2(PassageData[i + 2], PassageData[i + 3]), width = PassageData[i + 4], depth = PassageData[i + 5], zoneA = (int)PassageData[i + 6], zoneB = (int)PassageData[i + 7], locked = PassageData[i + 8] > 0.5f };
            l.passages.Add(p);
        }
        l.BuildGrid();
        CutPassages(l);
        float len = 0f;
        foreach (var w in l.walls) for (int i = 0; i + 1 < w.pts.Count; i++) len += (w.pts[i + 1] - w.pts[i]).magnitude;
        int locked = 0;
        foreach (var p in l.passages) if (p.locked) locked++;
        l.log = "Maze layout: " + l.zones.Count + " zones, " + l.walls.Count + " walls (" + len.ToString("0") + " long), " + l.stubTips.Count + " stubs, " + l.passages.Count + " passages (" + locked + " locked)";
        return l;
    }

    static void CutPassages(Layout l)
    {
        var result = new List<Wall>();
        foreach (var w in l.walls)
        {
            int n = w.pts.Count;
            if (w.kind == "stub" || n < 2) { result.Add(w); continue; }
            var cum = new float[n];
            for (int i = 1; i < n; i++) cum[i] = cum[i - 1] + (w.pts[i] - w.pts[i - 1]).magnitude;
            float total = cum[n - 1];
            bool closed = (w.pts[0] - w.pts[n - 1]).sqrMagnitude < 1e-4f;
            var cuts = new List<Vector2>();
            foreach (var p in l.passages)
            {
                float best = float.MaxValue, at = 0f;
                for (int i = 0; i + 1 < n; i++)
                {
                    Vector2 a = w.pts[i], e = w.pts[i + 1] - a;
                    float l2 = e.sqrMagnitude;
                    if (l2 < 1e-9f) continue;
                    float t = Mathf.Clamp01(Vector2.Dot(p.pos - a, e) / l2);
                    float d = (p.pos - (a + e * t)).sqrMagnitude;
                    if (d < best) { best = d; at = cum[i] + t * Mathf.Sqrt(l2); }
                }
                if (best > 0.25f) continue;
                float half = p.width * 0.5f + w.width * 0.5f;
                cuts.Add(new Vector2(at - half, at + half));
            }
            if (cuts.Count == 0) { result.Add(w); continue; }
            cuts.Sort((a, b) => a.x.CompareTo(b.x));
            var merged = new List<Vector2>();
            foreach (var c in cuts)
            {
                if (merged.Count > 0 && c.x <= merged[merged.Count - 1].y) merged[merged.Count - 1] = new Vector2(merged[merged.Count - 1].x, Mathf.Max(merged[merged.Count - 1].y, c.y));
                else merged.Add(c);
            }
            var keep = new List<Vector2>();
            if (closed)
            {
                for (int i = 0; i < merged.Count; i++)
                {
                    float s0 = merged[i].y, s1 = i + 1 < merged.Count ? merged[i + 1].x : merged[0].x + total;
                    keep.Add(new Vector2(s0, s1));
                }
            }
            else
            {
                float s = 0f;
                foreach (var c in merged) { keep.Add(new Vector2(s, c.x)); s = c.y; }
                keep.Add(new Vector2(s, total));
            }
            foreach (var k in keep)
            {
                float s0 = closed ? k.x : Mathf.Max(0f, k.x), s1 = closed ? k.y : Mathf.Min(total, k.y);
                if (s1 - s0 < 0.25f) continue;
                var piece = new Wall { kind = w.kind, width = w.width, height = w.height, zoneA = w.zoneA, zoneB = w.zoneB };
                piece.pts.Add(PointAt(w.pts, cum, total, closed, s0));
                float wrap = 0f;
                for (int lap = 0; lap < 2; lap++)
                {
                    for (int i = 0; i < n; i++)
                    {
                        float si = cum[i] + wrap;
                        if (si > s0 + 1e-4f && si < s1 - 1e-4f && (!closed || i < n - 1)) piece.pts.Add(w.pts[i]);
                    }
                    if (!closed) break;
                    wrap += total;
                }
                piece.pts.Add(PointAt(w.pts, cum, total, closed, s1));
                result.Add(piece);
            }
        }
        l.walls = result;
    }

    static Vector2 PointAt(List<Vector2> pts, float[] cum, float total, bool closed, float s)
    {
        if (closed) s = Mathf.Repeat(s, total);
        s = Mathf.Clamp(s, 0f, total);
        for (int i = 0; i + 1 < pts.Count; i++)
        {
            if (s <= cum[i + 1])
            {
                float seg = cum[i + 1] - cum[i];
                return seg < 1e-6f ? pts[i] : Vector2.Lerp(pts[i], pts[i + 1], (s - cum[i]) / seg);
            }
        }
        return pts[pts.Count - 1];
    }

    struct WallDef
    {
        public int kind, a, b;
        public int[] pts;
        public WallDef(int kind, int a, int b, int[] pts) { this.kind = kind; this.a = a; this.b = b; this.pts = pts; }
    }

    static readonly byte[] ZoneSector = { 0, 1, 2, 3, 3, 0, 0, 1, 1, 2, 2, 2, 3, 3, 0 };
    static readonly float[] HubEdges = { -92.01f, -16.54f, 54.12f, 126.89f };
    static readonly int[] HubSectors = { 2, 1, 0, 3 };
    static readonly float[] ZoneData = { 9.95f, 31.63f, 3.95f, 319.1f, 33.48f, 20.51f, 3.8f, 261.9f, 20.68f, -5.27f, 3.65f, 220.7f, 0.91f, 0.06f, 4f, 246.1f, -2.88f, 13.15f, 3.75f, 283.8f, 1.76f, 46.21f, 4f, 259.2f, 30.13f, 45.6f, 4f, 258.4f, 37.98f, 40.78f, 4f, 405.2f, 48.63f, 20.94f, 4.1f, 240.4f, 40.03f, -12.01f, 4.4f, 443.2f, 22.6f, -17.29f, 4.05f, 228.1f, 4.47f, -19.83f, 4f, 222.5f, -9.77f, -14.79f, 4.8f, 437.7f, -17.86f, 10.82f, 3.5f, 305.2f, -7.31f, 37.88f, 3.95f, 380f };
    static readonly float[] PassageData =
    {
        15.7f, 27.65f, -0.027f, 1f, 3f, 0.9f, 0f, 1f, 0f,
        24.7f, 1.15f, 0.587f, -0.81f, 3f, 0.9f, 0f, 3f, 0f,
        2.56f, 18.61f, -0.924f, 0.382f, 3f, 0.9f, 0f, 5f, 0f,
        29.58f, 27.69f, 0.374f, -0.927f, 2.4f, 0.8f, 1f, 2f, 0f,
        5.07f, 40.36f, -0.203f, 0.979f, 2.4f, 0.8f, 1f, 6f, 1f,
        23.49f, 38.43f, 0.017f, 1f, 2.4f, 0.8f, 1f, 7f, 1f,
        37.31f, 25.82f, 0.936f, 0.351f, 2.4f, 0.8f, 2f, 8f, 1f,
        44.32f, 14.21f, 0.996f, -0.084f, 2.4f, 0.8f, 2f, 9f, 1f,
        35.93f, -3.64f, 0.917f, -0.4f, 2.4f, 0.8f, 3f, 10f, 1f,
        24.09f, -10.68f, 0.266f, -0.964f, 2.4f, 0.8f, 3f, 11f, 1f,
        -2.68f, 5.8f, -0.747f, 0.664f, 2.4f, 0.8f, 4f, 5f, 0f,
        8.15f, -10.69f, -0.151f, -0.989f, 2.4f, 0.8f, 4f, 12f, 1f,
        -4.57f, -3.85f, -0.707f, -0.707f, 2.4f, 0.8f, 4f, 13f, 1f,
        -9.34f, 12.62f, -0.914f, -0.406f, 2.4f, 0.8f, 5f, 14f, 1f,
        -4.77f, 31.2f, -0.806f, 0.592f, 2.4f, 0.8f, 5f, 15f, 1f,
        16.03f, 45.62f, 0.891f, 0.454f, 2.4f, 0.8f, 6f, 7f, 0f,
        45.36f, 30.21f, 0.998f, -0.067f, 2.4f, 0.8f, 8f, 9f, 0f,
        48.28f, 4.84f, -0.629f, -0.778f, 2.4f, 0.8f, 9f, 10f, 0f,
        15.81f, -17.14f, -0.857f, -0.514f, 2.4f, 0.8f, 11f, 12f, 0f,
        -12.93f, 1.28f, 0.034f, 0.999f, 2.4f, 0.8f, 13f, 14f, 0f,
        -15.3f, 32.1f, 0.44f, 0.898f, 2.4f, 0.8f, 14f, 15f, 0f
    };
    static readonly int[][] Cells =
    {
        new[] { -24, 3801, -35, 3743, -43, 3685, -43, 3626, -32, 3568, -12, 3513, 11, 3459, 32, 3404, 91, 3397, 150, 3389, 208, 3381, 266, 3367, 322, 3348, 375, 3322, 423, 3288, 466, 3247, 502, 3201, 532, 3149, 556, 3095, 574, 3039, 588, 2981, 598, 2923, 607, 2865, 616, 2806, 626, 2748, 638, 2690, 654, 2633, 676, 2578, 702, 2525, 730, 2473, 771, 2502, 813, 2530, 856, 2557, 899, 2582, 943, 2606, 989, 2628, 1034, 2648, 1081, 2667, 1128, 2685, 1176, 2700, 1224, 2714, 1273, 2727, 1322, 2738, 1371, 2747, 1421, 2754, 1471, 2759, 1521, 2763, 1571, 2766, 1622, 2766, 1672, 2765, 1722, 2762, 1772, 2757, 1822, 2751, 1872, 2742, 1921, 2733, 1970, 2721, 2018, 2708, 2066, 2693, 2114, 2676, 2161, 2658, 2207, 2639, 2252, 2617, 2297, 2595, 2341, 2570, 2384, 2544, 2427, 2517, 2468, 2488, 2507, 2535, 2549, 2578, 2596, 2617, 2647, 2649, 2703, 2673, 2762, 2689, 2818, 2712, 2874, 2735, 2930, 2758, 2987, 2781, 3043, 2805, 3099, 2828, 3154, 2855, 3191, 2900, 3208, 2959, 3225, 3017, 3232, 3077, 3228, 3138, 3215, 3197, 3197, 3255, 3180, 3314, 3165, 3373, 3130, 3428, 3097, 3485, 3061, 3540, 3018, 3590, 2959, 3601, 2903, 3621, 2853, 3652, 2807, 3690, 2761, 3728, 2713, 3764, 2668, 3803, 2617, 3832, 2558, 3838, 2499, 3840, 2439, 3841, 2379, 3842, 2320, 3843, 2260, 3844, 2200, 3845, 2140, 3846, 2081, 3845, 2021, 3843, 1962, 3849, 1903, 3862, 1846, 3878, 1789, 3897, 1734, 3919, 1680, 3945, 1627, 3973, 1570, 3989, 1512, 4005, 1455, 4021, 1397, 4035, 1339, 4047, 1280, 4057, 1221, 4064, 1161, 4070, 1102, 4074, 1042, 4076, 983, 4077, 923, 4076, 863, 4077, 805, 4087, 746, 4086, 687, 4074, 629, 4062, 571, 4049, 512, 4037, 454, 4025, 396, 4012, 337, 4000, 279, 3987, 224, 3966, 177, 3930, 127, 3898, 76, 3866, 26, 3833 },
        new[] { 2508, 2458, 2547, 2427, 2585, 2394, 2622, 2360, 2658, 2325, 2692, 2288, 2725, 2250, 2757, 2212, 2788, 2172, 2817, 2131, 2845, 2089, 2871, 2046, 2896, 2003, 2919, 1958, 2941, 1913, 2961, 1867, 2979, 1820, 2996, 1773, 3012, 1725, 3025, 1677, 3038, 1628, 3048, 1579, 3057, 1530, 3064, 1480, 3069, 1430, 3072, 1380, 3074, 1330, 3074, 1279, 3073, 1229, 3069, 1179, 3064, 1129, 3058, 1080, 3049, 1030, 3039, 981, 3027, 932, 3014, 884, 3074, 888, 3134, 887, 3194, 880, 3250, 861, 3303, 831, 3350, 794, 3392, 751, 3431, 705, 3469, 659, 3507, 612, 3549, 569, 3596, 531, 3648, 502, 3705, 484, 3764, 471, 3823, 461, 3876, 484, 3928, 509, 3979, 536, 4028, 567, 4075, 601, 4121, 636, 4167, 671, 4213, 706, 4236, 760, 4263, 813, 4292, 865, 4321, 916, 4347, 969, 4368, 1025, 4383, 1082, 4401, 1139, 4411, 1197, 4417, 1256, 4422, 1315, 4428, 1374, 4433, 1433, 4439, 1492, 4444, 1551, 4450, 1610, 4454, 1669, 4444, 1727, 4421, 1781, 4404, 1838, 4384, 1894, 4359, 1947, 4327, 1997, 4292, 2045, 4255, 2091, 4219, 2138, 4159, 2139, 4100, 2142, 4041, 2151, 3986, 2174, 3937, 2208, 3894, 2249, 3852, 2291, 3821, 2342, 3799, 2397, 3779, 2453, 3758, 2509, 3737, 2565, 3716, 2621, 3695, 2676, 3674, 2732, 3653, 2788, 3633, 2844, 3615, 2901, 3591, 2956, 3564, 3009, 3537, 3062, 3514, 3117, 3493, 3173, 3471, 3228, 3439, 3278, 3394, 3317, 3341, 3343, 3283, 3359, 3225, 3368, 3165, 3373, 3180, 3314, 3197, 3255, 3215, 3197, 3228, 3138, 3232, 3077, 3225, 3017, 3208, 2959, 3191, 2900, 3154, 2855, 3099, 2828, 3043, 2805, 2987, 2781, 2930, 2758, 2874, 2735, 2818, 2712, 2762, 2689, 2703, 2673, 2647, 2649, 2596, 2617, 2549, 2578, 2507, 2535, 2468, 2488 },
        new[] { 1558, -163, 1539, -221, 1523, -280, 1518, -340, 1529, -400, 1552, -456, 1582, -509, 1614, -560, 1647, -612, 1675, -666, 1698, -722, 1712, -781, 1715, -842, 1709, -902, 1694, -961, 1671, -1018, 1643, -1072, 1611, -1124, 1671, -1136, 1731, -1147, 1791, -1154, 1852, -1156, 1913, -1153, 1974, -1147, 2034, -1140, 2095, -1141, 2155, -1137, 2214, -1121, 2273, -1105, 2332, -1089, 2391, -1073, 2449, -1057, 2508, -1041, 2567, -1024, 2626, -1008, 2684, -991, 2742, -972, 2793, -939, 2837, -897, 2878, -852, 2918, -806, 2959, -761, 3001, -717, 3046, -676, 3093, -637, 3147, -611, 3204, -592, 3263, -581, 3322, -583, 3381, -598, 3438, -615, 3488, -588, 3516, -536, 3541, -481, 3565, -426, 3590, -371, 3614, -316, 3639, -262, 3663, -207, 3687, -152, 3690, -93, 3669, -37, 3655, 21, 3659, 81, 3667, 140, 3680, 199, 3700, 255, 3725, 310, 3755, 362, 3788, 412, 3823, 461, 3764, 471, 3705, 484, 3648, 502, 3596, 531, 3549, 569, 3507, 612, 3469, 659, 3431, 705, 3392, 751, 3350, 794, 3303, 831, 3250, 861, 3194, 880, 3134, 887, 3074, 888, 3014, 884, 2999, 835, 2982, 787, 2963, 740, 2943, 694, 2921, 648, 2897, 603, 2872, 559, 2846, 515, 2818, 473, 2789, 432, 2758, 391, 2726, 352, 2692, 314, 2657, 277, 2621, 241, 2584, 207, 2545, 174, 2506, 142, 2465, 112, 2423, 83, 2380, 55, 2337, 29, 2292, 5, 2247, -18, 2201, -39, 2154, -59, 2107, -77, 2059, -93, 2010, -108, 1961, -121, 1911, -133, 1862, -142, 1811, -150, 1761, -156, 1710, -161, 1660, -163, 1609, -164 },
        new[] { -849, 324, -838, 265, -830, 205, -824, 144, -814, 84, -798, 26, -775, -30, -745, -83, -709, -132, -668, -177, -625, -219, -582, -262, -538, -305, -495, -347, -452, -390, -408, -432, -365, -475, -322, -517, -278, -560, -233, -599, -178, -625, -121, -644, -63, -662, -6, -683, 47, -712, 96, -748, 142, -788, 195, -816, 247, -845, 299, -874, 354, -898, 409, -921, 463, -946, 508, -986, 556, -1020, 613, -1035, 672, -1045, 731, -1055, 790, -1065, 849, -1074, 908, -1084, 966, -1094, 1025, -1104, 1085, -1107, 1142, -1092, 1200, -1079, 1260, -1075, 1319, -1072, 1379, -1072, 1438, -1079, 1496, -1092, 1554, -1107, 1611, -1124, 1643, -1072, 1671, -1018, 1694, -961, 1709, -902, 1715, -842, 1712, -781, 1698, -722, 1675, -666, 1647, -612, 1614, -560, 1582, -509, 1552, -456, 1529, -400, 1518, -340, 1523, -280, 1539, -221, 1558, -163, 1507, -160, 1456, -156, 1405, -150, 1354, -142, 1304, -132, 1254, -120, 1204, -107, 1155, -92, 1106, -75, 1059, -56, 1011, -36, 965, -15, 919, 9, 874, 34, 830, 60, 787, 88, 745, 118, 704, 149, 665, 182, 626, 215, 588, 250, 552, 287, 517, 325, 484, 363, 452, 403, 421, 445, 392, 487, 364, 530, 338, 574, 313, 619, 290, 665, 268, 712, 248, 759, 230, 807, 214, 856, 199, 905, 139, 912, 80, 914, 20, 906, -34, 881, -80, 843, -107, 790, -133, 736, -170, 690, -210, 645, -250, 600, -290, 555, -330, 510, -369, 465, -413, 424, -471, 418, -529, 433, -587, 448, -643, 470, -696, 497, -748, 528, -775, 478, -801, 427, -825, 376 },
        new[] { -932, 2108, -947, 2051, -964, 1994, -985, 1938, -1004, 1882, -1021, 1825, -1033, 1767, -1040, 1709, -1042, 1649, -1044, 1590, -1046, 1531, -1029, 1474, -1005, 1420, -981, 1366, -956, 1312, -932, 1258, -908, 1204, -884, 1150, -859, 1095, -835, 1041, -806, 989, -779, 937, -760, 881, -747, 823, -739, 764, -735, 705, -737, 646, -742, 587, -748, 528, -696, 497, -643, 470, -587, 448, -529, 433, -471, 418, -413, 424, -369, 465, -330, 510, -290, 555, -250, 600, -210, 645, -170, 690, -133, 736, -107, 790, -80, 843, -34, 881, 20, 906, 80, 914, 139, 912, 199, 905, 186, 954, 175, 1003, 166, 1052, 158, 1102, 152, 1152, 148, 1202, 145, 1252, 145, 1302, 145, 1352, 148, 1403, 152, 1453, 158, 1503, 166, 1552, 176, 1602, 187, 1651, 200, 1699, 214, 1747, 230, 1795, 248, 1842, 267, 1888, 288, 1934, 311, 1979, 335, 2023, 360, 2066, 387, 2109, 416, 2150, 446, 2191, 477, 2230, 509, 2268, 543, 2306, 578, 2342, 615, 2376, 652, 2410, 691, 2442, 730, 2473, 702, 2525, 676, 2578, 654, 2633, 638, 2690, 626, 2748, 616, 2806, 607, 2865, 598, 2923, 588, 2981, 574, 3039, 556, 3095, 532, 3149, 502, 3201, 466, 3247, 423, 3288, 375, 3322, 322, 3348, 266, 3367, 208, 3381, 150, 3389, 91, 3397, 32, 3404, -23, 3379, -80, 3356, -138, 3337, -197, 3329, -258, 3337, -317, 3330, -358, 3285, -394, 3235, -429, 3186, -465, 3136, -501, 3087, -536, 3037, -572, 2988, -607, 2938, -629, 2882, -623, 2822, -625, 2762, -641, 2703, -657, 2644, -675, 2586, -694, 2528, -715, 2471, -737, 2414, -762, 2358, -788, 2303, -817, 2250, -850, 2198, -888, 2151 },
        new[] { -993, 5191, -989, 5131, -980, 5073, -968, 5015, -951, 4958, -929, 4903, -899, 4851, -862, 4805, -820, 4763, -772, 4728, -720, 4698, -667, 4673, -611, 4651, -555, 4631, -500, 4610, -445, 4588, -391, 4562, -342, 4529, -303, 4485, -279, 4431, -272, 4372, -280, 4313, -293, 4255, -304, 4197, -307, 4137, -303, 4078, -288, 4021, -262, 3968, -226, 3921, -182, 3880, -132, 3849, -79, 3823, -24, 3801, 26, 3833, 76, 3866, 127, 3898, 177, 3930, 224, 3966, 279, 3987, 337, 4000, 396, 4012, 454, 4025, 512, 4037, 571, 4049, 629, 4062, 687, 4074, 746, 4086, 805, 4087, 863, 4077, 923, 4076, 983, 4077, 1042, 4076, 1102, 4074, 1161, 4070, 1221, 4064, 1280, 4057, 1339, 4047, 1397, 4035, 1455, 4021, 1512, 4005, 1570, 3989, 1627, 3973, 1666, 4018, 1704, 4065, 1738, 4114, 1760, 4169, 1768, 4228, 1760, 4287, 1731, 4339, 1696, 4388, 1667, 4440, 1639, 4493, 1611, 4546, 1584, 4599, 1556, 4652, 1528, 4704, 1503, 4759, 1508, 4818, 1524, 4875, 1537, 4934, 1557, 4990, 1583, 5044, 1613, 5096, 1644, 5147, 1672, 5200, 1697, 5254, 1637, 5257, 1578, 5259, 1518, 5260, 1458, 5260, 1398, 5260, 1338, 5260, 1279, 5260, 1219, 5260, 1159, 5260, 1099, 5260, 1039, 5260, 980, 5260, 920, 5260, 860, 5260, 800, 5260, 741, 5260, 681, 5260, 621, 5260, 561, 5260, 501, 5260, 442, 5260, 382, 5260, 322, 5260, 262, 5260, 202, 5260, 143, 5260, 83, 5260, 23, 5260, -37, 5260, -97, 5260, -156, 5260, -216, 5260, -276, 5260, -336, 5260, -395, 5260, -455, 5260, -515, 5260, -575, 5260, -635, 5260, -694, 5260, -754, 5260, -814, 5260, -874, 5259, -933, 5256, -993, 5250 },
        new[] { 1680, 3945, 1734, 3919, 1789, 3897, 1846, 3878, 1903, 3862, 1962, 3849, 2021, 3843, 2081, 3845, 2140, 3846, 2200, 3845, 2260, 3844, 2320, 3843, 2379, 3842, 2439, 3841, 2499, 3840, 2558, 3838, 2617, 3832, 2668, 3803, 2713, 3764, 2761, 3728, 2807, 3690, 2853, 3652, 2903, 3621, 2959, 3601, 3018, 3590, 3041, 3645, 3061, 3703, 3075, 3761, 3086, 3821, 3099, 3880, 3118, 3937, 3142, 3992, 3171, 4045, 3204, 4096, 3239, 4145, 3277, 4192, 3318, 4237, 3360, 4281, 3403, 4323, 3447, 4364, 3493, 4404, 3538, 4443, 3584, 4483, 3629, 4524, 3674, 4564, 3721, 4601, 3769, 4638, 3818, 4673, 3867, 4709, 3914, 4747, 3960, 4786, 4004, 4827, 4046, 4871, 4084, 4918, 4118, 4968, 4145, 5022, 4166, 5079, 4179, 5138, 4186, 5198, 4190, 5258, 4131, 5246, 4074, 5227, 4018, 5204, 3962, 5182, 3904, 5164, 3847, 5147, 3788, 5132, 3729, 5121, 3669, 5117, 3609, 5122, 3549, 5130, 3490, 5139, 3430, 5149, 3371, 5159, 3311, 5168, 3252, 5180, 3194, 5196, 3137, 5215, 3080, 5235, 3022, 5250, 2962, 5258, 2902, 5260, 2842, 5260, 2781, 5260, 2721, 5260, 2661, 5260, 2601, 5260, 2540, 5260, 2480, 5260, 2420, 5260, 2360, 5260, 2299, 5260, 2239, 5260, 2179, 5260, 2119, 5260, 2058, 5260, 1998, 5260, 1938, 5260, 1878, 5260, 1817, 5259, 1757, 5257, 1697, 5254, 1672, 5200, 1644, 5147, 1613, 5096, 1583, 5044, 1557, 4990, 1537, 4934, 1524, 4875, 1508, 4818, 1503, 4759, 1528, 4704, 1556, 4652, 1584, 4599, 1611, 4546, 1639, 4493, 1667, 4440, 1696, 4388, 1731, 4339, 1760, 4287, 1768, 4228, 1760, 4169, 1738, 4114, 1704, 4065, 1666, 4018, 1627, 3973 },
        new[] { 3018, 3590, 3061, 3540, 3097, 3485, 3130, 3428, 3165, 3373, 3225, 3368, 3283, 3359, 3341, 3343, 3394, 3317, 3439, 3278, 3471, 3228, 3493, 3173, 3514, 3117, 3537, 3062, 3564, 3009, 3591, 2956, 3615, 2901, 3633, 2844, 3653, 2788, 3674, 2732, 3695, 2676, 3716, 2621, 3737, 2565, 3758, 2509, 3779, 2453, 3799, 2397, 3821, 2342, 3852, 2291, 3894, 2249, 3937, 2208, 3986, 2174, 4041, 2151, 4100, 2142, 4159, 2139, 4219, 2138, 4269, 2170, 4321, 2201, 4373, 2231, 4420, 2267, 4461, 2311, 4492, 2362, 4514, 2417, 4528, 2476, 4537, 2535, 4541, 2594, 4542, 2654, 4541, 2714, 4528, 2773, 4523, 2832, 4527, 2892, 4531, 2951, 4535, 3011, 4539, 3071, 4544, 3131, 4548, 3190, 4557, 3249, 4592, 3298, 4629, 3344, 4666, 3392, 4709, 3433, 4758, 3467, 4813, 3492, 4871, 3505, 4931, 3508, 4990, 3501, 5048, 3485, 5102, 3461, 5154, 3431, 5203, 3397, 5255, 3366, 5309, 3340, 5312, 3400, 5314, 3459, 5315, 3519, 5315, 3578, 5315, 3638, 5315, 3697, 5315, 3757, 5314, 3816, 5314, 3876, 5314, 3935, 5314, 3995, 5313, 4054, 5313, 4113, 5313, 4173, 5312, 4232, 5312, 4292, 5312, 4351, 5312, 4411, 5312, 4470, 5311, 4530, 5311, 4589, 5311, 4649, 5310, 4708, 5310, 4768, 5309, 4827, 5309, 4887, 5309, 4946, 5308, 5006, 5307, 5065, 5301, 5124, 5288, 5182, 5254, 5230, 5200, 5253, 5141, 5260, 5082, 5261, 5022, 5261, 4963, 5261, 4903, 5261, 4844, 5261, 4784, 5261, 4725, 5261, 4665, 5261, 4606, 5261, 4547, 5261, 4487, 5261, 4428, 5261, 4368, 5260, 4309, 5260, 4249, 5259, 4190, 5258, 4186, 5198, 4179, 5138, 4166, 5079, 4145, 5022, 4118, 4968, 4084, 4918, 4046, 4871, 4004, 4827, 3960, 4786, 3914, 4747, 3867, 4709, 3818, 4673, 3769, 4638, 3721, 4601, 3674, 4564, 3629, 4524, 3584, 4483, 3538, 4443, 3493, 4404, 3447, 4364, 3403, 4323, 3360, 4281, 3318, 4237, 3277, 4192, 3239, 4145, 3204, 4096, 3171, 4045, 3142, 3992, 3118, 3937, 3099, 3880, 3086, 3821, 3075, 3761, 3061, 3703, 3041, 3645 },
        new[] { 4273, 702, 4334, 700, 4394, 700, 4454, 694, 4514, 681, 4571, 661, 4626, 636, 4676, 602, 4724, 565, 4772, 528, 4820, 491, 4867, 453, 4915, 416, 4963, 379, 5012, 343, 5064, 312, 5120, 290, 5178, 274, 5238, 265, 5299, 264, 5359, 267, 5420, 272, 5420, 332, 5420, 392, 5420, 453, 5420, 513, 5421, 574, 5421, 634, 5421, 695, 5421, 755, 5421, 815, 5418, 876, 5411, 936, 5395, 994, 5373, 1050, 5352, 1107, 5338, 1166, 5333, 1226, 5332, 1286, 5331, 1347, 5331, 1407, 5331, 1468, 5331, 1528, 5331, 1588, 5331, 1649, 5331, 1709, 5331, 1770, 5331, 1830, 5331, 1890, 5331, 1951, 5331, 2011, 5330, 2072, 5330, 2132, 5330, 2193, 5330, 2253, 5330, 2313, 5330, 2374, 5330, 2434, 5329, 2495, 5329, 2555, 5329, 2616, 5329, 2676, 5328, 2736, 5327, 2797, 5325, 2857, 5324, 2918, 5322, 2978, 5321, 3038, 5319, 3099, 5318, 3159, 5316, 3220, 5313, 3280, 5309, 3340, 5255, 3366, 5203, 3397, 5154, 3431, 5102, 3461, 5048, 3485, 4990, 3501, 4931, 3508, 4871, 3505, 4813, 3492, 4758, 3467, 4709, 3433, 4666, 3392, 4629, 3344, 4592, 3298, 4557, 3249, 4548, 3190, 4544, 3131, 4539, 3071, 4535, 3011, 4531, 2951, 4527, 2892, 4523, 2832, 4528, 2773, 4541, 2714, 4542, 2654, 4541, 2594, 4537, 2535, 4528, 2476, 4514, 2417, 4492, 2362, 4461, 2311, 4420, 2267, 4373, 2231, 4321, 2201, 4269, 2170, 4219, 2138, 4255, 2091, 4292, 2045, 4327, 1997, 4359, 1947, 4384, 1894, 4404, 1838, 4421, 1781, 4444, 1727, 4454, 1669, 4450, 1610, 4444, 1551, 4439, 1492, 4433, 1433, 4428, 1374, 4422, 1315, 4417, 1256, 4411, 1197, 4401, 1139, 4383, 1082, 4368, 1025, 4347, 969, 4321, 916, 4292, 865, 4263, 813, 4236, 760, 4213, 706 },
        new[] { 3101, -695, 3110, -754, 3119, -813, 3131, -871, 3146, -928, 3165, -985, 3188, -1039, 3216, -1092, 3246, -1143, 3280, -1192, 3317, -1238, 3357, -1282, 3400, -1323, 3444, -1363, 3489, -1401, 3535, -1439, 3582, -1476, 3628, -1513, 3674, -1551, 3717, -1591, 3758, -1634, 3796, -1680, 3830, -1729, 3858, -1781, 3881, -1836, 3898, -1893, 3909, -1951, 3916, -2010, 3918, -2069, 3918, -2129, 3917, -2188, 3917, -2248, 3975, -2230, 4033, -2213, 4091, -2196, 4149, -2178, 4207, -2162, 4266, -2149, 4326, -2145, 4386, -2148, 4446, -2157, 4506, -2167, 4565, -2177, 4625, -2187, 4684, -2198, 4743, -2211, 4801, -2228, 4856, -2253, 4909, -2282, 4960, -2314, 5011, -2346, 5064, -2376, 5119, -2401, 5177, -2417, 5236, -2412, 5265, -2364, 5272, -2304, 5275, -2243, 5278, -2183, 5280, -2122, 5281, -2062, 5283, -2002, 5284, -1941, 5286, -1881, 5288, -1821, 5289, -1760, 5290, -1700, 5290, -1639, 5288, -1579, 5285, -1519, 5283, -1458, 5280, -1398, 5278, -1338, 5275, -1277, 5273, -1217, 5270, -1156, 5267, -1096, 5265, -1036, 5262, -975, 5260, -915, 5259, -855, 5260, -794, 5263, -734, 5267, -674, 5271, -613, 5275, -553, 5280, -493, 5284, -433, 5289, -372, 5295, -312, 5305, -253, 5322, -195, 5344, -139, 5369, -83, 5391, -27, 5408, 31, 5416, 90, 5419, 151, 5420, 211, 5420, 272, 5359, 267, 5299, 264, 5238, 265, 5178, 274, 5120, 290, 5064, 312, 5012, 343, 4963, 379, 4915, 416, 4867, 453, 4820, 491, 4772, 528, 4724, 565, 4676, 602, 4626, 636, 4571, 661, 4514, 681, 4454, 694, 4394, 700, 4334, 700, 4273, 702, 4213, 706, 4167, 671, 4121, 636, 4075, 601, 4028, 567, 3979, 536, 3928, 509, 3876, 484, 3823, 461, 3788, 412, 3755, 362, 3725, 310, 3700, 255, 3680, 199, 3667, 140, 3659, 81, 3655, 21, 3669, -37, 3690, -93, 3687, -152, 3663, -207, 3639, -262, 3614, -316, 3590, -371, 3565, -426, 3541, -481, 3516, -536, 3488, -588, 3438, -615, 3381, -598, 3322, -583, 3263, -581, 3204, -592, 3147, -611, 3093, -637 },
        new[] { 1611, -1124, 1578, -1172, 1547, -1222, 1521, -1275, 1501, -1330, 1488, -1387, 1477, -1445, 1471, -1503, 1492, -1558, 1521, -1609, 1550, -1660, 1579, -1711, 1609, -1761, 1638, -1812, 1668, -1863, 1700, -1912, 1736, -1959, 1758, -2012, 1766, -2071, 1763, -2129, 1751, -2186, 1730, -2241, 1704, -2294, 1677, -2346, 1651, -2399, 1711, -2391, 1771, -2382, 1830, -2372, 1889, -2359, 1947, -2343, 2004, -2322, 2058, -2296, 2113, -2270, 2168, -2246, 2225, -2227, 2284, -2215, 2344, -2207, 2404, -2202, 2464, -2196, 2524, -2191, 2584, -2185, 2644, -2180, 2704, -2176, 2765, -2176, 2825, -2180, 2885, -2188, 2944, -2198, 3004, -2208, 3063, -2218, 3122, -2228, 3181, -2242, 3238, -2262, 3292, -2289, 3343, -2321, 3395, -2351, 3453, -2368, 3513, -2368, 3572, -2356, 3630, -2338, 3687, -2320, 3744, -2302, 3802, -2284, 3860, -2266, 3917, -2248, 3917, -2188, 3918, -2129, 3918, -2069, 3916, -2010, 3909, -1951, 3898, -1893, 3881, -1836, 3858, -1781, 3830, -1729, 3796, -1680, 3758, -1634, 3717, -1591, 3674, -1551, 3628, -1513, 3582, -1476, 3535, -1439, 3489, -1401, 3444, -1363, 3400, -1323, 3357, -1282, 3317, -1238, 3280, -1192, 3246, -1143, 3216, -1092, 3188, -1039, 3165, -985, 3146, -928, 3131, -871, 3119, -813, 3110, -754, 3101, -695, 3093, -637, 3046, -676, 3001, -717, 2959, -761, 2918, -806, 2878, -852, 2837, -897, 2793, -939, 2742, -972, 2684, -991, 2626, -1008, 2567, -1024, 2508, -1041, 2449, -1057, 2391, -1073, 2332, -1089, 2273, -1105, 2214, -1121, 2155, -1137, 2095, -1141, 2034, -1140, 1974, -1147, 1913, -1153, 1852, -1156, 1791, -1154, 1731, -1147, 1671, -1136 },
        new[] { -564, -2192, -504, -2198, -445, -2204, -386, -2210, -326, -2216, -267, -2223, -208, -2232, -150, -2244, -93, -2263, -39, -2288, 15, -2314, 68, -2341, 122, -2366, 177, -2390, 233, -2409, 291, -2422, 350, -2434, 409, -2445, 467, -2455, 526, -2465, 585, -2476, 644, -2485, 703, -2491, 763, -2493, 822, -2491, 882, -2487, 941, -2483, 1001, -2478, 1060, -2474, 1120, -2470, 1179, -2466, 1239, -2461, 1298, -2457, 1358, -2451, 1417, -2444, 1476, -2435, 1535, -2425, 1593, -2412, 1651, -2399, 1677, -2346, 1704, -2294, 1730, -2241, 1751, -2186, 1763, -2129, 1766, -2071, 1758, -2012, 1736, -1959, 1700, -1912, 1668, -1863, 1638, -1812, 1609, -1761, 1579, -1711, 1550, -1660, 1521, -1609, 1492, -1558, 1471, -1503, 1477, -1445, 1488, -1387, 1501, -1330, 1521, -1275, 1547, -1222, 1578, -1172, 1611, -1124, 1554, -1107, 1496, -1092, 1438, -1079, 1379, -1072, 1319, -1072, 1260, -1075, 1200, -1079, 1142, -1092, 1085, -1107, 1025, -1104, 966, -1094, 908, -1084, 849, -1074, 790, -1065, 731, -1055, 672, -1045, 613, -1035, 556, -1020, 508, -986, 463, -946, 409, -921, 354, -898, 299, -874, 247, -845, 195, -816, 142, -788, 129, -848, 124, -908, 124, -969, 124, -1030, 122, -1091, 119, -1151, 113, -1212, 105, -1272, 93, -1332, 78, -1391, 60, -1449, 36, -1504, 7, -1558, -28, -1608, -67, -1654, -111, -1696, -159, -1734, -209, -1768, -261, -1800, -313, -1831, -365, -1862, -416, -1896, -464, -1933, -509, -1974, -549, -2020, -581, -2072, -605, -2127, -623, -2185 },
        new[] { -2196, 222, -2197, 163, -2197, 103, -2197, 43, -2194, -16, -2189, -76, -2184, -135, -2178, -195, -2172, -254, -2167, -313, -2161, -373, -2156, -432, -2151, -492, -2147, -551, -2142, -611, -2138, -670, -2133, -730, -2129, -789, -2124, -849, -2120, -908, -2115, -968, -2111, -1027, -2106, -1087, -2102, -1146, -2099, -1206, -2097, -1266, -2098, -1325, -2101, -1385, -2105, -1444, -2108, -1504, -2111, -1564, -2115, -1623, -2118, -1683, -2121, -1742, -2124, -1802, -2128, -1861, -2131, -1921, -2133, -1981, -2135, -2040, -2135, -2100, -2133, -2160, -2128, -2219, -2122, -2278, -2115, -2338, -2103, -2396, -2074, -2447, -2020, -2469, -1960, -2465, -1902, -2456, -1843, -2445, -1785, -2432, -1727, -2418, -1669, -2401, -1612, -2383, -1556, -2365, -1499, -2347, -1442, -2329, -1385, -2311, -1328, -2294, -1270, -2279, -1212, -2266, -1153, -2254, -1095, -2243, -1036, -2231, -978, -2220, -919, -2208, -860, -2197, -802, -2188, -742, -2182, -683, -2182, -623, -2185, -605, -2127, -581, -2072, -549, -2020, -509, -1974, -464, -1933, -416, -1896, -365, -1862, -313, -1831, -261, -1800, -209, -1768, -159, -1734, -111, -1696, -67, -1654, -28, -1608, 7, -1558, 36, -1504, 60, -1449, 78, -1391, 93, -1332, 105, -1272, 113, -1212, 119, -1151, 122, -1091, 124, -1030, 124, -969, 124, -908, 129, -848, 142, -788, 96, -748, 47, -712, -6, -683, -63, -662, -121, -644, -178, -625, -233, -599, -278, -560, -322, -517, -365, -475, -408, -432, -452, -390, -495, -347, -538, -305, -582, -262, -625, -219, -668, -177, -709, -132, -745, -83, -775, -30, -798, 26, -814, 84, -824, 144, -830, 205, -838, 265, -849, 324, -899, 293, -947, 258, -993, 221, -1027, 173, -1070, 134, -1126, 122, -1185, 124, -1244, 126, -1303, 128, -1362, 130, -1421, 132, -1480, 135, -1534, 156, -1578, 195, -1627, 226, -1682, 248, -1738, 268, -1794, 284, -1853, 293, -1911, 296, -1970, 291, -2028, 279, -2084, 260, -2140, 241 },
        new[] { -2141, 3120, -2144, 3059, -2146, 2999, -2149, 2939, -2152, 2878, -2155, 2818, -2157, 2758, -2160, 2697, -2163, 2637, -2165, 2577, -2168, 2516, -2169, 2456, -2171, 2396, -2172, 2335, -2173, 2275, -2173, 2215, -2174, 2154, -2175, 2094, -2176, 2033, -2177, 1973, -2178, 1913, -2179, 1852, -2179, 1792, -2180, 1732, -2181, 1671, -2182, 1611, -2183, 1550, -2183, 1490, -2184, 1430, -2185, 1369, -2186, 1309, -2186, 1249, -2187, 1188, -2188, 1128, -2188, 1067, -2189, 1007, -2190, 947, -2191, 886, -2191, 826, -2192, 766, -2192, 705, -2193, 645, -2194, 584, -2194, 524, -2195, 464, -2195, 403, -2196, 343, -2196, 283, -2196, 222, -2140, 241, -2084, 260, -2028, 279, -1970, 291, -1911, 296, -1853, 293, -1794, 284, -1738, 268, -1682, 248, -1627, 226, -1578, 195, -1534, 156, -1480, 135, -1421, 132, -1362, 130, -1303, 128, -1244, 126, -1185, 124, -1126, 122, -1070, 134, -1027, 173, -993, 221, -947, 258, -899, 293, -849, 324, -825, 376, -801, 427, -775, 478, -748, 528, -742, 587, -737, 646, -735, 705, -739, 764, -747, 823, -760, 881, -779, 937, -806, 989, -835, 1041, -859, 1095, -884, 1150, -908, 1204, -932, 1258, -956, 1312, -981, 1366, -1005, 1420, -1029, 1474, -1046, 1531, -1044, 1590, -1042, 1649, -1040, 1709, -1033, 1767, -1021, 1825, -1004, 1882, -985, 1938, -964, 1994, -947, 2051, -932, 2108, -991, 2108, -1051, 2110, -1110, 2115, -1167, 2129, -1221, 2153, -1268, 2189, -1304, 2236, -1328, 2289, -1343, 2347, -1349, 2406, -1349, 2465, -1344, 2524, -1335, 2582, -1322, 2640, -1311, 2698, -1305, 2757, -1307, 2817, -1314, 2875, -1325, 2934, -1332, 2992, -1328, 3051, -1338, 3108, -1388, 3140, -1441, 3166, -1494, 3192, -1547, 3218, -1601, 3244, -1654, 3270, -1708, 3292, -1763, 3284, -1812, 3251, -1863, 3221, -1919, 3203, -1975, 3182, -2029, 3159, -2085, 3138 },
        new[] { -2085, 3138, -2029, 3159, -1975, 3182, -1919, 3203, -1863, 3221, -1812, 3251, -1763, 3284, -1708, 3292, -1654, 3270, -1601, 3244, -1547, 3218, -1494, 3192, -1441, 3166, -1388, 3140, -1338, 3108, -1328, 3051, -1332, 2992, -1325, 2934, -1314, 2875, -1307, 2817, -1305, 2757, -1311, 2698, -1322, 2640, -1335, 2582, -1344, 2524, -1349, 2465, -1349, 2406, -1343, 2347, -1328, 2289, -1304, 2236, -1268, 2189, -1221, 2153, -1167, 2129, -1110, 2115, -1051, 2110, -991, 2108, -932, 2108, -888, 2151, -850, 2198, -817, 2250, -788, 2303, -762, 2358, -737, 2414, -715, 2471, -694, 2528, -675, 2586, -657, 2644, -641, 2703, -625, 2762, -623, 2822, -629, 2882, -607, 2938, -572, 2988, -536, 3037, -501, 3087, -465, 3136, -429, 3186, -394, 3235, -358, 3285, -317, 3330, -258, 3337, -197, 3329, -138, 3337, -80, 3356, -23, 3379, 32, 3404, 11, 3459, -12, 3513, -32, 3568, -43, 3626, -43, 3685, -35, 3743, -24, 3801, -79, 3823, -132, 3849, -182, 3880, -226, 3921, -262, 3968, -288, 4021, -303, 4078, -307, 4137, -304, 4197, -293, 4255, -280, 4313, -272, 4372, -279, 4431, -303, 4485, -342, 4529, -391, 4562, -445, 4588, -500, 4610, -555, 4631, -611, 4651, -667, 4673, -720, 4698, -772, 4728, -820, 4763, -862, 4805, -899, 4851, -929, 4903, -951, 4958, -968, 5015, -980, 5073, -989, 5131, -993, 5191, -993, 5250, -1053, 5256, -1113, 5259, -1173, 5260, -1233, 5260, -1293, 5260, -1353, 5257, -1413, 5249, -1471, 5236, -1529, 5220, -1587, 5205, -1646, 5192, -1705, 5180, -1764, 5170, -1823, 5159, -1883, 5152, -1943, 5155, -2000, 5173, -2055, 5196, -2093, 5158, -2103, 5099, -2113, 5039, -2123, 4980, -2131, 4921, -2135, 4861, -2134, 4801, -2131, 4741, -2128, 4681, -2125, 4621, -2121, 4561, -2118, 4501, -2115, 4441, -2111, 4380, -2108, 4320, -2105, 4260, -2101, 4200, -2099, 4140, -2097, 4080, -2097, 4020, -2099, 3960, -2101, 3900, -2105, 3840, -2108, 3780, -2111, 3720, -2114, 3660, -2117, 3600, -2120, 3540, -2123, 3480, -2126, 3420, -2129, 3360, -2132, 3300, -2135, 3240, -2138, 3180, -2141, 3120 }
    };
    static readonly int[][] Outlines =
    {
        new[] { 1650, 2810, 1826, 2796, 2031, 2751, 2263, 2663, 2434, 2565, 2465, 2559, 2634, 2686, 3043, 2847, 3116, 2884, 3143, 2907, 3183, 3017, 3190, 3100, 3180, 3170, 3128, 3348, 3048, 3488, 3002, 3542, 2848, 3608, 2608, 3788, 2549, 3799, 2250, 3800, 2140, 3810, 2040, 3801, 1943, 3813, 1772, 3862, 1583, 3943, 1268, 4018, 1039, 4039, 780, 4048, 621, 4019, 262, 3938, 44, 3796, 15, 3765, 1, 3709, 3, 3603, 32, 3512, 59, 3459, 98, 3438, 276, 3406, 376, 3366, 447, 3317, 546, 3206, 583, 3133, 613, 3043, 680, 2690, 707, 2607, 739, 2554, 766, 2555, 977, 2673, 1204, 2756, 1412, 2798 },
        new[] { 3218, 2872, 3181, 2829, 3096, 2784, 2661, 2609, 2563, 2537, 2542, 2512, 2542, 2496, 2727, 2317, 2826, 2196, 2956, 1986, 3034, 1804, 3089, 1599, 3119, 1369, 3119, 1221, 3082, 943, 3103, 931, 3222, 912, 3330, 860, 3391, 811, 3563, 613, 3642, 552, 3754, 514, 3831, 510, 3972, 578, 4162, 718, 4300, 960, 4350, 1110, 4377, 1253, 4409, 1591, 4404, 1714, 4325, 1925, 4210, 2080, 4177, 2097, 4050, 2110, 3990, 2130, 3903, 2183, 3815, 2275, 3764, 2374, 3566, 2916, 3433, 3213, 3359, 3289, 3254, 3321, 3231, 3318, 3227, 3302, 3267, 3147, 3269, 3041, 3243, 2937 },
        new[] { 3671, 289, 3735, 404, 3735, 430, 3628, 468, 3553, 513, 3468, 598, 3367, 717, 3266, 806, 3211, 831, 3146, 846, 3091, 849, 3060, 840, 3042, 818, 3000, 710, 2923, 557, 2811, 389, 2652, 208, 2476, 64, 2379, 1, 2233, -73, 2044, -144, 1867, -187, 1612, -212, 1581, -231, 1561, -311, 1573, -397, 1716, -664, 1748, -772, 1745, -915, 1692, -1070, 1693, -1091, 1733, -1107, 1841, -1117, 2147, -1097, 2696, -946, 2772, -902, 3023, -643, 3100, -590, 3179, -559, 3262, -542, 3317, -543, 3414, -565, 3450, -559, 3486, -506, 3644, -144, 3646, -103, 3621, 1, 3621, 99, 3642, 208 },
        new[] { -39, -629, 32, -658, 178, -762, 307, -833, 473, -907, 578, -982, 993, -1057, 1078, -1066, 1192, -1042, 1350, -1030, 1586, -1064, 1608, -1048, 1633, -1003, 1667, -897, 1669, -791, 1655, -725, 1603, -617, 1520, -480, 1492, -408, 1481, -339, 1493, -228, 1487, -211, 1286, -174, 1114, -126, 854, -6, 709, 89, 522, 252, 394, 404, 264, 614, 167, 847, 128, 868, 36, 864, -31, 831, -123, 683, -338, 438, -386, 396, -431, 382, -495, 385, -599, 411, -728, 460, -757, 427, -802, 318, -771, 79, -736, -16, -681, -101, -251, -531, -180, -580 },
        new[] { -699, 555, -670, 530, -573, 487, -477, 464, -430, 470, -353, 543, -203, 713, -115, 855, -77, 897, 8, 942, 108, 952, 131, 965, 101, 1211, 101, 1389, 139, 1641, 186, 1804, 263, 1987, 360, 2150, 478, 2302, 647, 2463, 663, 2492, 604, 2664, 546, 2986, 506, 3106, 460, 3190, 407, 3247, 349, 3289, 273, 3323, 167, 3347, 42, 3358, -146, 3296, -274, 3292, -322, 3262, -572, 2912, -585, 2868, -588, 2748, -674, 2464, -771, 2251, -899, 2069, -991, 1771, -1004, 1534, -980, 1460, -729, 911, -701, 779 },
        new[] { 1703, 4137, 1725, 4214, 1717, 4277, 1500, 4670, 1465, 4761, 1475, 4845, 1514, 4986, 1633, 5216, 1638, 5234, 1630, 5245, -880, 5250, -926, 5246, -946, 5226, -948, 5132, -921, 4999, -873, 4887, -817, 4813, -742, 4758, -670, 4720, -447, 4633, -361, 4589, -308, 4552, -265, 4495, -245, 4445, -233, 4379, -268, 4149, -251, 4039, -220, 3980, -167, 3923, -59, 3861, -30, 3855, -3, 3863, 202, 3998, 251, 4019, 744, 4126, 1029, 4119, 1278, 4098, 1600, 4026, 1635, 4045 },
        new[] { 4082, 4988, 4135, 5125, 4147, 5219, 4131, 5241, 4085, 5225, 4005, 5165, 3736, 5084, 3671, 5073, 3198, 5148, 2989, 5239, 2949, 5249, 1810, 5250, 1748, 5242, 1724, 5216, 1597, 4983, 1562, 4868, 1547, 4778, 1587, 4677, 1697, 4467, 1784, 4324, 1800, 4280, 1807, 4221, 1791, 4139, 1704, 3985, 1740, 3960, 1841, 3921, 2013, 3883, 2140, 3890, 2250, 3880, 2540, 3880, 2627, 3867, 2681, 3841, 2894, 3674, 2948, 3648, 2985, 3647, 3001, 3659, 3016, 3694, 3057, 3873, 3105, 4005, 3184, 4136, 3249, 4221, 3423, 4397, 3603, 4557, 3907, 4793, 4032, 4918 },
        new[] { 4381, 2289, 4453, 2377, 4489, 2491, 4499, 2561, 4500, 2680, 4483, 2839, 4512, 3218, 4531, 3279, 4599, 3371, 4658, 3442, 4732, 3498, 4809, 3531, 4892, 3548, 4947, 3547, 5039, 3529, 5150, 3480, 5253, 3415, 5268, 3413, 5277, 3426, 5279, 5079, 5258, 5208, 5241, 5231, 5214, 5244, 4310, 5250, 4247, 5243, 4231, 5219, 4207, 5083, 4183, 5007, 4140, 4930, 4071, 4839, 3931, 4709, 3703, 4537, 3458, 4322, 3348, 4212, 3274, 4126, 3194, 4006, 3137, 3863, 3078, 3624, 3082, 3581, 3185, 3425, 3380, 3370, 3451, 3321, 3479, 3289, 3636, 2956, 3846, 2386, 3889, 2309, 3997, 2217, 4053, 2193, 4121, 2181, 4221, 2189 },
        new[] { 5380, 450, 5378, 948, 5363, 993, 5301, 1111, 5290, 1170, 5290, 2920, 5277, 3287, 5253, 3323, 5050, 3440, 4946, 3466, 4884, 3466, 4813, 3447, 4749, 3411, 4673, 3337, 4601, 3239, 4582, 3118, 4563, 2839, 4579, 2709, 4579, 2561, 4556, 2424, 4526, 2344, 4482, 2278, 4421, 2219, 4292, 2127, 4301, 2100, 4379, 1989, 4426, 1896, 4482, 1732, 4490, 1630, 4458, 1252, 4437, 1123, 4393, 977, 4283, 752, 4303, 742, 4419, 739, 4496, 726, 4635, 675, 5036, 376, 5152, 322, 5271, 301, 5363, 317, 5379, 351 },
        new[] { 5283, -173, 5376, 34, 5380, 180, 5368, 218, 5349, 227, 5271, 221, 5175, 235, 5047, 277, 4979, 319, 4621, 591, 4568, 618, 4418, 658, 4225, 655, 4036, 524, 3860, 430, 3812, 378, 3744, 256, 3704, 116, 3701, 11, 3728, -92, 3723, -163, 3536, -586, 3497, -627, 3448, -647, 3289, -622, 3197, -637, 3152, -662, 3143, -699, 3166, -844, 3199, -961, 3257, -1083, 3304, -1156, 3353, -1217, 3468, -1332, 3747, -1563, 3863, -1707, 3913, -1807, 3934, -1876, 3958, -2022, 3962, -2158, 3975, -2181, 4018, -2178, 4257, -2107, 4314, -2106, 4771, -2189, 5076, -2374, 5196, -2404, 5218, -2404, 5233, -2392, 5250, -2240, 5260, -1590, 5220, -800, 5252, -332, 5264, -224 },
        new[] { 1716, -1864, 1783, -1967, 1805, -2071, 1786, -2206, 1733, -2328, 1744, -2345, 1955, -2305, 2204, -2184, 2722, -2132, 2776, -2134, 3209, -2211, 3413, -2346, 3439, -2354, 3841, -2231, 3866, -2216, 3878, -2188, 3879, -2041, 3865, -1935, 3838, -1842, 3793, -1747, 3742, -1678, 3637, -1573, 3333, -1317, 3234, -1196, 3187, -1123, 3132, -1008, 3057, -732, 3023, -753, 2860, -930, 2807, -977, 2691, -1031, 2148, -1178, 1849, -1197, 1657, -1175, 1623, -1183, 1594, -1224, 1546, -1326, 1515, -1497, 1557, -1593 },
        new[] { -520, -2160, -123, -2203, 229, -2371, 712, -2458, 1408, -2408, 1607, -2367, 1636, -2336, 1696, -2216, 1717, -2147, 1724, -2072, 1703, -1987, 1634, -1886, 1481, -1619, 1435, -1515, 1434, -1464, 1462, -1322, 1530, -1154, 1517, -1142, 1472, -1128, 1340, -1110, 1053, -1147, 606, -1074, 531, -1049, 426, -974, 182, -863, 162, -922, 159, -1159, 135, -1325, 98, -1458, 43, -1573, -29, -1671, -73, -1717, -170, -1790, -386, -1924, -492, -2018, -536, -2074, -560, -2128, -556, -2150 },
        new[] { -1128, -2222, -744, -2146, -658, -2138, -602, -2028, -531, -1939, -420, -1850, -174, -1696, -68, -1592, 5, -1475, 61, -1291, 79, -1149, 88, -799, 66, -774, -14, -724, -206, -656, -276, -616, -687, -217, -760, -130, -813, -43, -844, 46, -873, 217, -886, 239, -907, 236, -941, 211, -1045, 105, -1151, 81, -1483, 97, -1549, 121, -1670, 200, -1822, 248, -1901, 255, -1968, 248, -2123, 203, -2148, 188, -2157, 167, -2160, 20, -2121, -381, -2061, -1221, -2110, -2020, -2108, -2108, -2072, -2422, -2057, -2446, -2023, -2454, -1773, -2407, -1276, -2254 },
        new[] { -1580, 3190, -1682, 3238, -1736, 3245, -1847, 3187, -2078, 3098, -2106, 3066, -2129, 2589, -2130, 2220, -2140, 2120, -2140, 1420, -2150, 1300, -2158, 312, -2150, 293, -2133, 288, -1978, 328, -1901, 335, -1813, 327, -1637, 273, -1509, 191, -1465, 175, -1133, 163, -1074, 184, -997, 267, -871, 371, -785, 565, -783, 797, -817, 923, -1050, 1420, -1084, 1524, -1079, 1719, -1069, 1789, -992, 2058, -1013, 2068, -1147, 2083, -1213, 2107, -1292, 2158, -1346, 2234, -1374, 2306, -1390, 2410, -1387, 2497, -1350, 2730, -1351, 2849, -1375, 3065, -1407, 3103 },
        new[] { -2065, 5171, -2065, 5114, -2110, 4850, -2060, 4030, -2099, 3279, -2096, 3205, -2085, 3190, -2060, 3191, -1880, 3260, -1778, 3318, -1711, 3328, -1607, 3293, -1374, 3176, -1320, 3140, -1293, 3077, -1271, 2839, -1272, 2692, -1310, 2460, -1307, 2383, -1286, 2294, -1240, 2220, -1159, 2171, -1079, 2151, -947, 2157, -913, 2183, -862, 2252, -787, 2397, -721, 2571, -672, 2742, -658, 2918, -628, 2978, -516, 3136, -376, 3326, -340, 3360, -276, 3375, -148, 3378, -52, 3412, -30, 3432, -77, 3593, -81, 3772, -185, 3835, -246, 3884, -298, 3952, -331, 4029, -348, 4149, -314, 4362, -325, 4435, -348, 4472, -401, 4519, -756, 4674, -836, 4724, -892, 4778, -943, 4847, -984, 4936, -1019, 5061, -1032, 5218, -1054, 5246, -1307, 5247, -1586, 5166, -1993, 5096, -2023, 5108, -2052, 5166 }
    };
    static readonly WallDef[] WallDefs =
    {
        new WallDef(0, 0, -1, new[] { 3074, 1301, 3073, 1373, 3067, 1445, 3059, 1516, 3046, 1587, 3031, 1657, 3011, 1726, 2989, 1795, 2963, 1862, 2934, 1927, 2902, 1992, 2866, 2054, 2828, 2115, 2786, 2174, 2742, 2230, 2695, 2285, 2645, 2337, 2593, 2386, 2539, 2433, 2482, 2478, 2423, 2519, 2363, 2558, 2300, 2593, 2236, 2625, 2170, 2654, 2103, 2680, 2035, 2703, 1965, 2722, 1895, 2738, 1824, 2750, 1753, 2759, 1681, 2764, 1609, 2766, 1538, 2764, 1466, 2759, 1395, 2750, 1324, 2738, 1254, 2722, 1184, 2703, 1116, 2680, 1049, 2654, 983, 2625, 919, 2593, 856, 2558, 796, 2519, 737, 2478, 680, 2433, 626, 2386, 574, 2337, 524, 2285, 477, 2230, 433, 2174, 391, 2115, 353, 2054, 317, 1992, 285, 1927, 256, 1862, 230, 1795, 208, 1726, 188, 1657, 173, 1587, 160, 1516, 152, 1445, 146, 1373, 145, 1301, 146, 1229, 152, 1157, 160, 1086, 173, 1015, 188, 945, 208, 876, 230, 807, 256, 740, 285, 675, 317, 610, 353, 548, 391, 487, 433, 428, 477, 372, 524, 317, 574, 265, 626, 216, 680, 169, 737, 124, 796, 83, 856, 44, 919, 9, 983, -23, 1049, -52, 1116, -78, 1184, -101, 1254, -120, 1324, -136, 1395, -148, 1466, -157, 1538, -162, 1609, -164, 1681, -162, 1753, -157, 1824, -148, 1895, -136, 1965, -120, 2035, -101, 2103, -78, 2170, -52, 2236, -23, 2300, 9, 2363, 44, 2423, 83, 2482, 124, 2539, 169, 2593, 216, 2645, 265, 2695, 317, 2742, 372, 2786, 428, 2828, 487, 2866, 548, 2902, 610, 2934, 675, 2963, 740, 2989, 807, 3011, 876, 3031, 945, 3046, 1015, 3059, 1086, 3067, 1157, 3073, 1229, 3074, 1301 }),
        new WallDef(1, 1, 2, new[] { 2468, 2488, 2507, 2535, 2549, 2578, 2596, 2617, 2647, 2649, 2703, 2673, 2762, 2689, 2818, 2712, 2874, 2735, 2930, 2758, 2987, 2781, 3043, 2805, 3099, 2828, 3154, 2855, 3191, 2900, 3208, 2959, 3225, 3017, 3232, 3077, 3228, 3138, 3215, 3197, 3197, 3255, 3180, 3314, 3165, 3373 }),
        new WallDef(1, 1, 5, new[] { 32, 3404, 91, 3397, 150, 3389, 208, 3381, 266, 3367, 322, 3348, 375, 3322, 423, 3288, 466, 3247, 502, 3201, 532, 3149, 556, 3095, 574, 3039, 588, 2981, 598, 2923, 607, 2865, 616, 2806, 626, 2748, 638, 2690, 654, 2633, 676, 2578, 702, 2525, 730, 2473 }),
        new WallDef(1, 1, 6, new[] { -24, 3801, 26, 3833, 76, 3866, 127, 3898, 177, 3930, 224, 3966, 279, 3987, 337, 4000, 396, 4012, 454, 4025, 512, 4037, 571, 4049, 629, 4062, 687, 4074, 746, 4086, 805, 4087, 863, 4077, 923, 4076, 983, 4077, 1042, 4076, 1102, 4074, 1161, 4070, 1221, 4064, 1280, 4057, 1339, 4047, 1397, 4035, 1455, 4021, 1512, 4005, 1570, 3989, 1627, 3973 }),
        new WallDef(1, 1, 7, new[] { 1627, 3973, 1680, 3945, 1734, 3919, 1789, 3897, 1846, 3878, 1903, 3862, 1962, 3849, 2021, 3843, 2081, 3845, 2140, 3846, 2200, 3845, 2260, 3844, 2320, 3843, 2379, 3842, 2439, 3841, 2499, 3840, 2558, 3838, 2617, 3832, 2668, 3803, 2713, 3764, 2761, 3728, 2807, 3690, 2853, 3652, 2903, 3621, 2959, 3601, 3018, 3590 }),
        new WallDef(1, 1, 8, new[] { 3018, 3590, 3061, 3540, 3097, 3485, 3130, 3428, 3165, 3373 }),
        new WallDef(1, 1, 15, new[] { -24, 3801, -35, 3743, -43, 3685, -43, 3626, -32, 3568, -12, 3513, 11, 3459, 32, 3404 }),
        new WallDef(1, 2, 3, new[] { 3014, 884, 3074, 888, 3134, 887, 3194, 880, 3250, 861, 3303, 831, 3350, 794, 3392, 751, 3431, 705, 3469, 659, 3507, 612, 3549, 569, 3596, 531, 3648, 502, 3705, 484, 3764, 471, 3823, 461 }),
        new WallDef(1, 2, 8, new[] { 3165, 3373, 3225, 3368, 3283, 3359, 3341, 3343, 3394, 3317, 3439, 3278, 3471, 3228, 3493, 3173, 3514, 3117, 3537, 3062, 3564, 3009, 3591, 2956, 3615, 2901, 3633, 2844, 3653, 2788, 3674, 2732, 3695, 2676, 3716, 2621, 3737, 2565, 3758, 2509, 3779, 2453, 3799, 2397, 3821, 2342, 3852, 2291, 3894, 2249, 3937, 2208, 3986, 2174, 4041, 2151, 4100, 2142, 4159, 2139, 4219, 2138 }),
        new WallDef(1, 2, 9, new[] { 4213, 706, 4236, 760, 4263, 813, 4292, 865, 4321, 916, 4347, 969, 4368, 1025, 4383, 1082, 4401, 1139, 4411, 1197, 4417, 1256, 4422, 1315, 4428, 1374, 4433, 1433, 4439, 1492, 4444, 1551, 4450, 1610, 4454, 1669, 4444, 1727, 4421, 1781, 4404, 1838, 4384, 1894, 4359, 1947, 4327, 1997, 4292, 2045, 4255, 2091, 4219, 2138 }),
        new WallDef(1, 2, 10, new[] { 3823, 461, 3876, 484, 3928, 509, 3979, 536, 4028, 567, 4075, 601, 4121, 636, 4167, 671, 4213, 706 }),
        new WallDef(1, 3, 4, new[] { 1558, -163, 1539, -221, 1523, -280, 1518, -340, 1529, -400, 1552, -456, 1582, -509, 1614, -560, 1647, -612, 1675, -666, 1698, -722, 1712, -781, 1715, -842, 1709, -902, 1694, -961, 1671, -1018, 1643, -1072, 1611, -1124 }),
        new WallDef(1, 3, 10, new[] { 3093, -637, 3147, -611, 3204, -592, 3263, -581, 3322, -583, 3381, -598, 3438, -615, 3488, -588, 3516, -536, 3541, -481, 3565, -426, 3590, -371, 3614, -316, 3639, -262, 3663, -207, 3687, -152, 3690, -93, 3669, -37, 3655, 21, 3659, 81, 3667, 140, 3680, 199, 3700, 255, 3725, 310, 3755, 362, 3788, 412, 3823, 461 }),
        new WallDef(1, 3, 11, new[] { 1611, -1124, 1671, -1136, 1731, -1147, 1791, -1154, 1852, -1156, 1913, -1153, 1974, -1147, 2034, -1140, 2095, -1141, 2155, -1137, 2214, -1121, 2273, -1105, 2332, -1089, 2391, -1073, 2449, -1057, 2508, -1041, 2567, -1024, 2626, -1008, 2684, -991, 2742, -972, 2793, -939, 2837, -897, 2878, -852, 2918, -806, 2959, -761, 3001, -717, 3046, -676, 3093, -637 }),
        new WallDef(1, 4, 5, new[] { -748, 528, -696, 497, -643, 470, -587, 448, -529, 433, -471, 418, -413, 424, -369, 465, -330, 510, -290, 555, -250, 600, -210, 645, -170, 690, -133, 736, -107, 790, -80, 843, -34, 881, 20, 906, 80, 914, 139, 912, 199, 905 }),
        new WallDef(1, 4, 12, new[] { 142, -788, 195, -816, 247, -845, 299, -874, 354, -898, 409, -921, 463, -946, 508, -986, 556, -1020, 613, -1035, 672, -1045, 731, -1055, 790, -1065, 849, -1074, 908, -1084, 966, -1094, 1025, -1104, 1085, -1107, 1142, -1092, 1200, -1079, 1260, -1075, 1319, -1072, 1379, -1072, 1438, -1079, 1496, -1092, 1554, -1107, 1611, -1124 }),
        new WallDef(1, 4, 13, new[] { -849, 324, -838, 265, -830, 205, -824, 144, -814, 84, -798, 26, -775, -30, -745, -83, -709, -132, -668, -177, -625, -219, -582, -262, -538, -305, -495, -347, -452, -390, -408, -432, -365, -475, -322, -517, -278, -560, -233, -599, -178, -625, -121, -644, -63, -662, -6, -683, 47, -712, 96, -748, 142, -788 }),
        new WallDef(1, 4, 14, new[] { -849, 324, -825, 376, -801, 427, -775, 478, -748, 528 }),
        new WallDef(1, 5, 14, new[] { -932, 2108, -947, 2051, -964, 1994, -985, 1938, -1004, 1882, -1021, 1825, -1033, 1767, -1040, 1709, -1042, 1649, -1044, 1590, -1046, 1531, -1029, 1474, -1005, 1420, -981, 1366, -956, 1312, -932, 1258, -908, 1204, -884, 1150, -859, 1095, -835, 1041, -806, 989, -779, 937, -760, 881, -747, 823, -739, 764, -735, 705, -737, 646, -742, 587, -748, 528 }),
        new WallDef(1, 5, 15, new[] { -932, 2108, -888, 2151, -850, 2198, -817, 2250, -788, 2303, -762, 2358, -737, 2414, -715, 2471, -694, 2528, -675, 2586, -657, 2644, -641, 2703, -625, 2762, -623, 2822, -629, 2882, -607, 2938, -572, 2988, -536, 3037, -501, 3087, -465, 3136, -429, 3186, -394, 3235, -358, 3285, -317, 3330, -258, 3337, -197, 3329, -138, 3337, -80, 3356, -23, 3379, 32, 3404 }),
        new WallDef(1, 6, 7, new[] { 1627, 3973, 1666, 4018, 1704, 4065, 1738, 4114, 1760, 4169, 1768, 4228, 1760, 4287, 1731, 4339, 1696, 4388, 1667, 4440, 1639, 4493, 1611, 4546, 1584, 4599, 1556, 4652, 1528, 4704, 1503, 4759, 1508, 4818, 1524, 4875, 1537, 4934, 1557, 4990, 1583, 5044, 1613, 5096, 1644, 5147, 1672, 5200, 1697, 5254 }),
        new WallDef(1, 6, 15, new[] { -993, 5250, -993, 5191, -989, 5131, -980, 5073, -968, 5015, -951, 4958, -929, 4903, -899, 4851, -862, 4805, -820, 4763, -772, 4728, -720, 4698, -667, 4673, -611, 4651, -555, 4631, -500, 4610, -445, 4588, -391, 4562, -342, 4529, -303, 4485, -279, 4431, -272, 4372, -280, 4313, -293, 4255, -304, 4197, -307, 4137, -303, 4078, -288, 4021, -262, 3968, -226, 3921, -182, 3880, -132, 3849, -79, 3823, -24, 3801 }),
        new WallDef(1, 7, 8, new[] { 3018, 3590, 3041, 3645, 3061, 3703, 3075, 3761, 3086, 3821, 3099, 3880, 3118, 3937, 3142, 3992, 3171, 4045, 3204, 4096, 3239, 4145, 3277, 4192, 3318, 4237, 3360, 4281, 3403, 4323, 3447, 4364, 3493, 4404, 3538, 4443, 3584, 4483, 3629, 4524, 3674, 4564, 3721, 4601, 3769, 4638, 3818, 4673, 3867, 4709, 3914, 4747, 3960, 4786, 4004, 4827, 4046, 4871, 4084, 4918, 4118, 4968, 4145, 5022, 4166, 5079, 4179, 5138, 4186, 5198, 4190, 5258 }),
        new WallDef(1, 8, 9, new[] { 4219, 2138, 4269, 2170, 4321, 2201, 4373, 2231, 4420, 2267, 4461, 2311, 4492, 2362, 4514, 2417, 4528, 2476, 4537, 2535, 4541, 2594, 4542, 2654, 4541, 2714, 4528, 2773, 4523, 2832, 4527, 2892, 4531, 2951, 4535, 3011, 4539, 3071, 4544, 3131, 4548, 3190, 4557, 3249, 4592, 3298, 4629, 3344, 4666, 3392, 4709, 3433, 4758, 3467, 4813, 3492, 4871, 3505, 4931, 3508, 4990, 3501, 5048, 3485, 5102, 3461, 5154, 3431, 5203, 3397, 5255, 3366, 5309, 3340 }),
        new WallDef(1, 9, 10, new[] { 4213, 706, 4273, 702, 4334, 700, 4394, 700, 4454, 694, 4514, 681, 4571, 661, 4626, 636, 4676, 602, 4724, 565, 4772, 528, 4820, 491, 4867, 453, 4915, 416, 4963, 379, 5012, 343, 5064, 312, 5120, 290, 5178, 274, 5238, 265, 5299, 264, 5359, 267, 5420, 272 }),
        new WallDef(1, 10, 11, new[] { 3093, -637, 3101, -695, 3110, -754, 3119, -813, 3131, -871, 3146, -928, 3165, -985, 3188, -1039, 3216, -1092, 3246, -1143, 3280, -1192, 3317, -1238, 3357, -1282, 3400, -1323, 3444, -1363, 3489, -1401, 3535, -1439, 3582, -1476, 3628, -1513, 3674, -1551, 3717, -1591, 3758, -1634, 3796, -1680, 3830, -1729, 3858, -1781, 3881, -1836, 3898, -1893, 3909, -1951, 3916, -2010, 3918, -2069, 3918, -2129, 3917, -2188, 3917, -2248 }),
        new WallDef(1, 11, 12, new[] { 1611, -1124, 1578, -1172, 1547, -1222, 1521, -1275, 1501, -1330, 1488, -1387, 1477, -1445, 1471, -1503, 1492, -1558, 1521, -1609, 1550, -1660, 1579, -1711, 1609, -1761, 1638, -1812, 1668, -1863, 1700, -1912, 1736, -1959, 1758, -2012, 1766, -2071, 1763, -2129, 1751, -2186, 1730, -2241, 1704, -2294, 1677, -2346, 1651, -2399 }),
        new WallDef(1, 12, 13, new[] { -623, -2185, -605, -2127, -581, -2072, -549, -2020, -509, -1974, -464, -1933, -416, -1896, -365, -1862, -313, -1831, -261, -1800, -209, -1768, -159, -1734, -111, -1696, -67, -1654, -28, -1608, 7, -1558, 36, -1504, 60, -1449, 78, -1391, 93, -1332, 105, -1272, 113, -1212, 119, -1151, 122, -1091, 124, -1030, 124, -969, 124, -908, 129, -848, 142, -788 }),
        new WallDef(1, 13, 14, new[] { -2196, 222, -2140, 241, -2084, 260, -2028, 279, -1970, 291, -1911, 296, -1853, 293, -1794, 284, -1738, 268, -1682, 248, -1627, 226, -1578, 195, -1534, 156, -1480, 135, -1421, 132, -1362, 130, -1303, 128, -1244, 126, -1185, 124, -1126, 122, -1070, 134, -1027, 173, -993, 221, -947, 258, -899, 293, -849, 324 }),
        new WallDef(1, 14, 15, new[] { -2141, 3120, -2085, 3138, -2029, 3159, -1975, 3182, -1919, 3203, -1863, 3221, -1812, 3251, -1763, 3284, -1708, 3292, -1654, 3270, -1601, 3244, -1547, 3218, -1494, 3192, -1441, 3166, -1388, 3140, -1338, 3108, -1328, 3051, -1332, 2992, -1325, 2934, -1314, 2875, -1307, 2817, -1305, 2757, -1311, 2698, -1322, 2640, -1335, 2582, -1344, 2524, -1349, 2465, -1349, 2406, -1343, 2347, -1328, 2289, -1304, 2236, -1268, 2189, -1221, 2153, -1167, 2129, -1110, 2115, -1051, 2110, -991, 2108, -932, 2108 }),
        new WallDef(2, -1, -1, new[] { -1057, 5256, -1074, 5202, -1092, 5147, -1116, 5092, -1147, 5040, -1181, 4990, -1213, 4940, -1243, 4888, -1275, 4837, -1309, 4788, -1347, 4741, -1388, 4697, -1434, 4659, -1491, 4642, -1548, 4627, -1573, 4576, -1587, 4517, -1604, 4460, -1623, 4403, -1644, 4346, -1664, 4290, -1684, 4233, -1701, 4176, -1713, 4117, -1720, 4057, -1723, 3997, -1722, 3937, -1718, 3877, -1712, 3818, -1706, 3758, -1699, 3698 }),
        new WallDef(2, -1, -1, new[] { 5312, 4244, 5273, 4288, 5229, 4329, 5180, 4362, 5124, 4384, 5066, 4398, 5006, 4406, 4947, 4412, 4887, 4414, 4827, 4414, 4768, 4407, 4709, 4394, 4653, 4375, 4599, 4348, 4549, 4316, 4501, 4280, 4457, 4239, 4415, 4197, 4374, 4153, 4336, 4107, 4300, 4059, 4266, 4010, 4234, 3959, 4203, 3908, 4174, 3855, 4148, 3802, 4124, 3747, 4102, 3691, 4084, 3634, 4068, 3577, 4050, 3519, 4027, 3464, 3993, 3415, 3943, 3383, 3885, 3371, 3826, 3373 }),
        new WallDef(2, -1, -1, new[] { 5289, -1601, 5231, -1603, 5174, -1604, 5115, -1602, 5056, -1596, 4998, -1588, 4940, -1576, 4884, -1561, 4827, -1544, 4772, -1523, 4719, -1497, 4669, -1467, 4622, -1432, 4580, -1391, 4542, -1346, 4512, -1296, 4491, -1241, 4479, -1183, 4474, -1125 }),
        new WallDef(2, -1, -1, new[] { 2442, -2198, 2483, -2156, 2521, -2111, 2557, -2063, 2593, -2017, 2633, -1973, 2678, -1935, 2728, -1904, 2780, -1876, 2833, -1850, 2885, -1821, 2933, -1787, 2977, -1747, 3009, -1698, 3020, -1641, 3007, -1584, 2976, -1534, 2939, -1488, 2898, -1445, 2853, -1407, 2805, -1373, 2755, -1341 }),
        new WallDef(2, -1, -1, new[] { 132, -832, 181, -867, 228, -904, 276, -939, 326, -974, 374, -1010, 419, -1049, 461, -1092, 500, -1137, 538, -1184, 575, -1231, 614, -1278, 653, -1323, 694, -1367, 733, -1412, 771, -1459, 806, -1508, 836, -1560, 862, -1614, 883, -1670, 898, -1728, 908, -1788, 912, -1848, 910, -1908, 902, -1967, 889, -2026, 871, -2083 }),
        new WallDef(2, -1, -1, new[] { -2098, -1222, -2038, -1234, -1979, -1249, -1923, -1269, -1868, -1291, -1813, -1313, -1757, -1334, -1700, -1350, -1642, -1359, -1583, -1356, -1527, -1337, -1481, -1300, -1447, -1252, -1421, -1199, -1404, -1142, -1390, -1085, -1379, -1026, -1369, -968, -1357, -910, -1342, -853, -1321, -797, -1292, -746, -1254, -700, -1207, -666, -1150, -648, -1092, -645, -1034, -657, -979, -681, -929, -712, -882, -748, -839, -789, -799, -833, -762, -879, -730, -929, -699, -979, -662, -1025, -614, -1059, -560, -1083, -505, -1105, -449, -1126 }),
        new WallDef(2, -1, -1, new[] { 3924, 507, 3973, 474, 4019, 436, 4054, 389, 4075, 333, 4086, 275, 4095, 217, 4101, 158, 4105, 99, 4107, 39, 4107, -20, 4106, -79, 4106, -139, 4107, -198, 4111, -257, 4117, -316, 4125, -375, 4137, -433, 4154, -490, 4178, -544, 4211, -593, 4255, -633, 4306, -662, 4363, -679, 4422, -683, 4481, -680, 4539, -669, 4595, -650, 4649, -624, 4698, -591, 4742, -551, 4781, -507, 4815, -458, 4844, -407, 4868, -353, 4888, -297, 4905, -240 }),
        new WallDef(2, -1, -1, new[] { 2905, 617, 2910, 556, 2914, 494, 2912, 433, 2910, 372, 2915, 311, 2929, 251, 2947, 192, 2969, 135, 2993, 78, 3017, 22, 3039, -35, 3059, -94, 3075, -153, 3080, -214, 3066, -273, 3044, -331, 3023, -388 }),
        new WallDef(2, -1, -1, new[] { -2183, 1506, -2138, 1544, -2090, 1579, -2038, 1607, -1982, 1627, -1924, 1640, -1865, 1647, -1806, 1645, -1748, 1636, -1691, 1620, -1637, 1595, -1587, 1562, -1543, 1523, -1505, 1478, -1473, 1428, -1447, 1375, -1427, 1319, -1413, 1261, -1403, 1203, -1398, 1144, -1397, 1085, -1400, 1025, -1406, 966, -1415, 908, -1426, 849 }),
        new WallDef(2, -1, -1, new[] { 1669, 3951, 1617, 3924, 1565, 3896, 1514, 3866, 1466, 3831, 1421, 3794, 1377, 3754, 1336, 3712, 1297, 3667, 1266, 3617, 1251, 3561, 1268, 3506, 1309, 3464, 1362, 3438, 1418, 3420, 1475, 3405, 1533, 3393, 1591, 3383, 1649, 3375, 1708, 3370, 1767, 3366, 1826, 3365, 1885, 3365, 1944, 3367, 2003, 3372, 2061, 3380, 2119, 3390, 2177, 3404, 2234, 3419, 2290, 3436 }),
        new WallDef(2, -1, -1, new[] { 2972, 3599, 2945, 3650, 2915, 3701, 2882, 3751, 2845, 3797, 2806, 3841, 2765, 3884, 2724, 3927, 2684, 3971, 2646, 4016, 2606, 4060, 2564, 4102, 2520, 4142, 2477, 4183, 2436, 4225, 2397, 4270, 2364, 4319, 2337, 4372, 2319, 4429, 2311, 4487, 2313, 4546, 2326, 4604, 2349, 4658, 2384, 4706, 2425, 4749, 2472, 4785, 2523, 4815, 2576, 4841, 2630, 4866 }),
        new WallDef(2, -1, -1, new[] { 4078, 2145, 4041, 2095, 4000, 2048, 3955, 2006, 3912, 1962, 3871, 1916, 3833, 1868, 3795, 1819, 3756, 1771, 3716, 1724, 3672, 1681, 3624, 1642, 3570, 1614, 3510, 1597, 3449, 1593, 3388, 1602, 3329, 1619, 3271, 1640 }),
        new WallDef(2, -1, -1, new[] { 518, 5260, 525, 5199, 534, 5138, 549, 5079, 572, 5023, 602, 4969, 637, 4920, 678, 4874, 723, 4833, 771, 4796, 820, 4759, 868, 4722, 914, 4681, 952, 4634, 983, 4581, 1009, 4526 }),
        new WallDef(2, -1, -1, new[] { -1312, 2695, -1272, 2741, -1238, 2791, -1218, 2848, -1207, 2908, -1199, 2968, -1191, 3028, -1185, 3089, -1182, 3149, -1180, 3210, -1179, 3271, -1180, 3331, -1181, 3392, -1184, 3452, -1187, 3513, -1189, 3574, -1188, 3634, -1184, 3695, -1177, 3755, -1168, 3815, -1157, 3875, -1145, 3934, -1131, 3993, -1117, 4052, -1101, 4111, -1059, 4149, -999, 4156, -940, 4171 }),
        new WallDef(2, -1, -1, new[] { -945, 2059, -886, 2068, -827, 2077, -768, 2086, -709, 2097, -651, 2109, -594, 2127, -539, 2149, -484, 2172, -429, 2195, -372, 2213, -313, 2219, -256, 2207, -211, 2168, -182, 2117, -165, 2060, -156, 2001, -151, 1941, -148, 1882, -147, 1822, -147, 1763, -147, 1703 }),
        new WallDef(2, -1, -1, new[] { 1461, -1084, 1416, -1045, 1370, -1008, 1319, -978, 1268, -947, 1220, -914, 1174, -876, 1131, -835, 1091, -792, 1054, -746, 1018, -699, 983, -651, 949, -603, 913, -555, 876, -509, 836, -465, 794, -424, 746, -389, 695, -359, 642, -334, 586, -314, 528, -301, 470, -294, 410, -291 }),
        new WallDef(2, -1, -1, new[] { 5331, 1596, 5274, 1604, 5216, 1610, 5157, 1611, 5100, 1598, 5049, 1569, 5006, 1530, 4971, 1483, 4943, 1431, 4923, 1376, 4907, 1320, 4898, 1262, 4895, 1204, 4900, 1145, 4914, 1088 }),
        new WallDef(2, -1, -1, new[] { 412, 3296, 461, 3332, 508, 3370, 553, 3410, 598, 3451, 644, 3490, 691, 3528, 741, 3561, 794, 3591, 849, 3615, 906, 3635, 965, 3650, 1024, 3663 }),
        new WallDef(2, -1, -1, new[] { 4349, 973, 4286, 970, 4225, 959, 4166, 939, 4109, 914, 4053, 887, 3996, 861, 3937, 839, 3877, 824, 3815, 818, 3752, 822, 3691, 832, 3630, 847 }),
        new WallDef(2, -1, -1, new[] { 2851, -882, 2808, -840, 2769, -794, 2734, -746, 2704, -694, 2677, -640, 2656, -584, 2640, -526, 2628, -468, 2621, -408, 2620, -348, 2624, -288, 2633, -229, 2647, -171, 2667, -114, 2690, -59 }),
        new WallDef(2, -1, -1, new[] { 1600, -538, 1545, -552, 1488, -560, 1430, -562, 1373, -558, 1317, -547, 1262, -531, 1209, -508, 1159, -480, 1112, -447, 1069, -409 }),
        new WallDef(2, -1, -1, new[] { -660, 2635, -607, 2604, -551, 2577, -494, 2554, -436, 2534, -377, 2514, -320, 2493, -263, 2469, -208, 2440, -157, 2406, -108, 2368, -64, 2326, -22, 2280, 18, 2234, 58, 2187, 100, 2141 }),
        new WallDef(2, -1, -1, new[] { 1307, 5260, 1288, 5201, 1272, 5142, 1257, 5082, 1245, 5021, 1235, 4960, 1228, 4899, 1225, 4837, 1224, 4775, 1228, 4714, 1236, 4653, 1249, 4592, 1267, 4533, 1291, 4476, 1321, 4423, 1358, 4373, 1401, 4329, 1450, 4291 }),
        new WallDef(2, -1, -1, new[] { 2997, 5253, 3018, 5199, 3045, 5147, 3076, 5097, 3113, 5051, 3154, 5009, 3200, 4971, 3248, 4938, 3300, 4911, 3355, 4889, 3411, 4872, 3469, 4861, 3528, 4857, 3587, 4858, 3645, 4865 }),
        new WallDef(2, -1, -1, new[] { 4490, 5261, 4478, 5201, 4469, 5141, 4461, 5081, 4452, 5021, 4440, 4961, 4423, 4903, 4401, 4847, 4373, 4792, 4341, 4741, 4307, 4691, 4271, 4642, 4235, 4593, 4202, 4542, 4173, 4489 }),
        new WallDef(2, -1, -1, new[] { 5270, 5207, 5223, 5175, 5171, 5149, 5115, 5128, 5058, 5111, 5001, 5096, 4944, 5080, 4888, 5061, 4834, 5037, 4783, 5006, 4737, 4968, 4697, 4924, 4662, 4877, 4632, 4826, 4604, 4773, 4577, 4720, 4547, 4669 }),
        new WallDef(2, -1, -1, new[] { 4712, 3435, 4754, 3394, 4793, 3350, 4828, 3303, 4859, 3253, 4885, 3200, 4907, 3145, 4924, 3089, 4936, 3031, 4942, 2973, 4944, 2914, 4941, 2855, 4932, 2797, 4918, 2740, 4900, 2684 }),
        new WallDef(2, -1, -1, new[] { 5389, -33, 5330, -14, 5271, 3, 5212, 18, 5151, 32, 5091, 43, 5030, 52, 4968, 57, 4907, 59, 4845, 56, 4784, 49, 4724, 34, 4666, 14, 4611, -14, 4561, -50, 4518, -93 }),
        new WallDef(2, -1, -1, new[] { 3387, -2347, 3408, -2290, 3424, -2233, 3436, -2174, 3442, -2115, 3442, -2056, 3438, -1996, 3429, -1937, 3414, -1880, 3395, -1823, 3371, -1769, 3342, -1717, 3309, -1667, 3272, -1620 }),
        new WallDef(2, -1, -1, new[] { 1130, -2469, 1131, -2410, 1132, -2350, 1133, -2290, 1135, -2231, 1138, -2171, 1142, -2112, 1148, -2053, 1157, -1994, 1169, -1935, 1185, -1878, 1205, -1822, 1231, -1768, 1263, -1718 }),
        new WallDef(2, -1, -1, new[] { -1094, -2243, -1116, -2188, -1144, -2135, -1178, -2087, -1219, -2044, -1266, -2008, -1317, -1978, -1371, -1954, -1427, -1932, -1483, -1912, -1538, -1890, -1591, -1863, -1641, -1831, -1686, -1793, -1724, -1748, -1756, -1698, -1782, -1644 }),
        new WallDef(2, -1, -1, new[] { -1807, 286, -1797, 227, -1779, 170, -1754, 116, -1723, 65, -1688, 16, -1651, -31, -1614, -79, -1579, -127, -1548, -178, -1523, -233, -1505, -290, -1495, -349, -1494, -409, -1500, -469, -1511, -528 }),
        new WallDef(2, -1, -1, new[] { -2159, 2720, -2105, 2694, -2051, 2667, -1998, 2640, -1945, 2612, -1893, 2582, -1842, 2551, -1792, 2517, -1744, 2482, -1697, 2444, -1654, 2402, -1614, 2357, -1579, 2309, -1550, 2256, -1528, 2200, -1514, 2142 }),
        new WallDef(2, -1, -1, new[] { -279, 4321, -332, 4352, -387, 4379, -446, 4398, -507, 4406, -568, 4407, -629, 4401, -690, 4391, -751, 4382, -813, 4377, -874, 4380, -935, 4392, -993, 4413, -1047, 4441, -1099, 4474, -1151, 4508 })
    };
}
