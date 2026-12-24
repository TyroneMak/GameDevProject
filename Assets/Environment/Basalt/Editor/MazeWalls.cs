using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

public static partial class BasaltBuilder
{
    public const string MazeColliderName = "Maze Colliders";
    const float MazeColliderHeight = 1.0f;
    const int MazeRunBudget = 700;

    public static List<Vector2[]> BorderFronts()
    {
        var jobs = new List<Job>();
        int seed = 100;
        AddWallJobs(jobs, ref seed);
        var fronts = new List<Vector2[]>();
        foreach (var j in jobs) fronts.Add(j.field.Edge());
        return fronts;
    }

    static void AddMazeJob(List<Job> jobs, int seed)
    {
        var layout = MazeLayout.Get();
        var st = new Style
        {
            rFront = 0.16f, rBack = 0.2f, hFront = 0.45f, hBack = 1.0f, rise = 0.2f,
            pFlat = 0.25f, pSlant = 0.4f, maxTilt = 20f, pLean = 0.2f, leanMax = 6f,
            pSnap = 0.04f, pSpire = 0.08f, pBig = 0f, bigScale = 1f,
            rubblePerUnit = 0.4f, blocksPerUnit = 0f, colliders = false, props = true, minH = 0.26f
        };
        jobs.Add(new Job { name = "Maze", kind = "maze", seed = seed, st = st, field = new MazeField(layout.walls, layout.stubTips), tile = 8f });
    }

    static int AddMazeColliders(Transform root, MazeField field, StringBuilder log)
    {
        var go = new GameObject(MazeColliderName);
        go.transform.SetParent(root, false);
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccluderStatic);
        float tol = 0.05f;
        var runs = field.Runs(tol, 4f);
        for (int attempt = 0; attempt < 3 && runs.Count > MazeRunBudget; attempt++)
        {
            tol *= 1.5f;
            runs = field.Runs(tol, 4f);
        }
        int n = 0;
        foreach (var r in runs)
        {
            Vector2 d = r.b - r.a;
            float run = d.magnitude;
            d /= run;
            Vector2 mid = (r.a + r.b) * 0.5f + d * ((r.e1 - r.e0) * 0.5f);
            var c = new GameObject("Run " + n.ToString("000"));
            c.transform.SetParent(go.transform, false);
            c.transform.SetPositionAndRotation(new Vector3(mid.x, GroundY + r.h * 0.5f, mid.y), Quaternion.LookRotation(new Vector3(d.x, 0f, d.y)));
            var bc = c.AddComponent<BoxCollider>();
            bc.size = new Vector3(r.thick, r.h + 0.1f, run + r.e0 + r.e1);
            GameObjectUtility.SetStaticEditorFlags(c, StaticEditorFlags.OccluderStatic);
            n++;
        }
        log.AppendLine("Maze: " + n + " wall colliders");
        if (tol > 0.051f) log.AppendLine("Maze: collider chord tolerance raised to " + tol.ToString("0.###"));
        return n;
    }

    class MazeField : Field
    {
        struct Seg
        {
            public Vector2 a, b, dir;
            public float len, hw, h, t0, t1;
        }

        public struct Run
        {
            public Vector2 a, b;
            public float e0, e1, thick, h;
        }

        public readonly List<MazeLayout.Wall> walls;
        readonly List<List<Vector2>> lines = new List<List<Vector2>>();
        readonly List<int> lineWall = new List<int>();
        readonly Seg[] segs;
        readonly int[][] cells;
        readonly Vector2[] tips;
        const float Cell = 2f, Reach = 1f, TaperLen = 1f, TaperScale = 0.7f;
        readonly int gw, gh;
        readonly Vector2 o;
        readonly float centreLen;
        float[] cum;
        float cumMargin = -1f, total;
        Vector2[] edge;

        public MazeField(List<MazeLayout.Wall> list, List<Vector2> stubTips)
        {
            walls = list;
            var all = new List<Seg>();
            float maxHw = 0f;
            min = new Vector2(float.MaxValue, float.MaxValue); max = new Vector2(float.MinValue, float.MinValue);
            for (int wi = 0; wi < list.Count; wi++)
            {
                var w = list[wi];
                var pts = new List<Vector2>();
                foreach (var q in w.pts) if (pts.Count == 0 || (q - pts[pts.Count - 1]).sqrMagnitude > 1e-6f) pts.Add(q);
                if (pts.Count < 2) continue;
                lines.Add(pts); lineWall.Add(wi);
                int n = pts.Count;
                float hw = w.width * 0.5f;
                maxHw = Mathf.Max(maxHw, hw);
                bool closed = n > 2 && (pts[0] - pts[n - 1]).sqrMagnitude < 1e-4f;
                var dirs = new Vector2[n - 1];
                for (int k = 0; k < n - 1; k++) dirs[k] = (pts[k + 1] - pts[k]).normalized;
                float wrap = closed ? TanHalf(dirs[n - 2], dirs[0]) : 1f;
                for (int k = 0; k < n - 1; k++)
                {
                    all.Add(new Seg
                    {
                        a = pts[k], b = pts[k + 1], dir = dirs[k], len = (pts[k + 1] - pts[k]).magnitude, hw = hw, h = w.height,
                        t0 = k > 0 ? TanHalf(dirs[k - 1], dirs[k]) : wrap,
                        t1 = k < n - 2 ? TanHalf(dirs[k], dirs[k + 1]) : wrap
                    });
                }
                foreach (var q in pts) { min = Vector2.Min(min, q); max = Vector2.Max(max, q); }
            }
            if (all.Count == 0) { min = Vector2.zero; max = Vector2.zero; }
            min -= new Vector2(maxHw, maxHw); max += new Vector2(maxHw, maxHw);
            segs = all.ToArray();
            foreach (var s in segs) centreLen += s.len;

            var tl = new List<Vector2>();
            if (stubTips != null) tl.AddRange(stubTips);
            foreach (var w in list)
            {
                if (w.kind != "stub" || w.pts.Count == 0) continue;
                Vector2 e = w.pts[w.pts.Count - 1];
                bool known = false;
                foreach (var t in tl) if ((t - e).sqrMagnitude < 0.09f) { known = true; break; }
                if (!known) tl.Add(e);
            }
            tips = tl.ToArray();

            float pad = Reach + 1f;
            o = min - new Vector2(pad, pad);
            gw = Mathf.CeilToInt((max.x - min.x + 2f * pad) / Cell) + 1;
            gh = Mathf.CeilToInt((max.y - min.y + 2f * pad) / Cell) + 1;
            var tmp = new List<int>[gw * gh];
            for (int i = 0; i < segs.Length; i++)
            {
                var s = segs[i];
                float reach = s.hw + Reach + Cell * 0.7072f;
                int x0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(s.a.x, s.b.x) - reach - o.x) / Cell)), x1 = Mathf.Min(gw - 1, Mathf.FloorToInt((Mathf.Max(s.a.x, s.b.x) + reach - o.x) / Cell));
                int z0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(s.a.y, s.b.y) - reach - o.y) / Cell)), z1 = Mathf.Min(gh - 1, Mathf.FloorToInt((Mathf.Max(s.a.y, s.b.y) + reach - o.y) / Cell));
                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                    {
                        Vector2 c = new Vector2(o.x + (x + 0.5f) * Cell, o.y + (z + 0.5f) * Cell);
                        if (Dist(s, c) > reach) continue;
                        if (tmp[z * gw + x] == null) tmp[z * gw + x] = new List<int>();
                        tmp[z * gw + x].Add(i);
                    }
            }
            cells = new int[tmp.Length][];
            for (int i = 0; i < tmp.Length; i++) cells[i] = tmp[i] == null ? null : tmp[i].ToArray();
        }

        static float TanHalf(Vector2 d0, Vector2 d1)
        {
            float dot = Vector2.Dot(d0, d1), cross = Mathf.Abs(d0.x * d1.y - d0.y * d1.x);
            if (1f + dot < 1e-4f) return 1f;
            return Mathf.Min(1f, cross / (1f + dot));
        }

        static float Dist(Seg s, Vector2 p)
        {
            float vx = p.x - s.a.x, vy = p.y - s.a.y;
            float t = Mathf.Clamp(vx * s.dir.x + vy * s.dir.y, 0f, s.len);
            float dx = vx - s.dir.x * t, dy = vy - s.dir.y * t;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        static float DistTo(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float l2 = ab.sqrMagnitude;
            float t = l2 < 1e-12f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2);
            return (p - (a + ab * t)).magnitude;
        }

        int[] Near(Vector2 p)
        {
            int x = Mathf.FloorToInt((p.x - o.x) / Cell), z = Mathf.FloorToInt((p.y - o.y) / Cell);
            if (x < 0 || z < 0 || x >= gw || z >= gh) return null;
            return cells[z * gw + x];
        }

        public override bool Inside(Vector2 p)
        {
            var l = Near(p);
            if (l == null) return false;
            foreach (int i in l) if (Dist(segs[i], p) < segs[i].hw) return true;
            return false;
        }

        public override float SignedDist(Vector2 p)
        {
            var l = Near(p);
            float best = 5f;
            if (l == null) return best;
            foreach (int i in l) best = Mathf.Min(best, Dist(segs[i], p) - segs[i].hw);
            return best;
        }

        public override float EdgeDist(Vector2 p)
        {
            var l = Near(p);
            float best = 0f;
            if (l == null) return best;
            foreach (int i in l) best = Mathf.Max(best, segs[i].hw - Dist(segs[i], p));
            return best;
        }

        public override Vector2 Outward(Vector2 p)
        {
            var l = Near(p);
            if (l == null) return Vector2.up;
            float best = float.MaxValue; int bi = -1;
            foreach (int i in l) { float d = Dist(segs[i], p); if (d < best) { best = d; bi = i; } }
            if (bi < 0) return Vector2.up;
            var s = segs[bi];
            if (best < 1e-4f) return new Vector2(-s.dir.y, s.dir.x);
            float t = Mathf.Clamp(Vector2.Dot(p - s.a, s.dir), 0f, s.len);
            return (p - (s.a + s.dir * t)) / best;
        }

        public override Vector2[] Edge()
        {
            if (edge != null) return edge;
            var l = new List<Vector2>();
            for (int li = 0; li < lines.Count; li++)
            {
                var pts = lines[li];
                int n = pts.Count;
                float off = walls[lineWall[li]].width * 0.5f + 0.05f;
                var left = new Vector2[n];
                var right = new Vector2[n];
                for (int k = 0; k < n; k++)
                {
                    Vector2 d0 = (pts[k] - pts[Mathf.Max(0, k - 1)]).normalized, d1 = (pts[Mathf.Min(n - 1, k + 1)] - pts[k]).normalized;
                    Vector2 d = d0 + d1;
                    if (d.sqrMagnitude < 1e-6f) d = d1;
                    d.Normalize();
                    Vector2 nrm = new Vector2(-d.y, d.x);
                    left[k] = pts[k] + nrm * off; right[k] = pts[k] - nrm * off;
                }
                l.AddRange(left);
                for (int k = n - 1; k >= 0; k--) l.Add(right[k]);
            }
            edge = l.ToArray();
            return edge;
        }

        public override float EdgeLength() { return 2f * centreLen; }

        void Prepare(float margin)
        {
            if (cum != null && Mathf.Abs(margin - cumMargin) < 1e-5f) return;
            cum = new float[segs.Length];
            total = 0f;
            for (int i = 0; i < segs.Length; i++)
            {
                float rad = segs[i].hw + margin;
                total += (segs[i].len + rad * (segs[i].t0 + segs[i].t1)) * 2f * rad;
                cum[i] = total;
            }
            cumMargin = margin;
        }

        public override Vector2 Sample(Rng rng, float margin)
        {
            Prepare(margin);
            if (segs.Length == 0) return min;
            float t = rng.F() * total;
            int lo = 0, hi = cum.Length - 1;
            while (lo < hi) { int mid = (lo + hi) / 2; if (cum[mid] < t) lo = mid + 1; else hi = mid; }
            var s = segs[lo];
            float rad = s.hw + margin;
            float along = rng.R(-rad * s.t0, s.len + rad * s.t1), side = rng.R(-rad, rad);
            return s.a + s.dir * along + new Vector2(-s.dir.y, s.dir.x) * side;
        }

        public override int Attempts(Style st, float margin, int maxAttempts)
        {
            Prepare(margin);
            return Mathf.Min(600000, Mathf.CeilToInt(total / (3.14159f * st.rFront * st.rFront) * 6f));
        }

        public override float HeightScale(Vector2 p)
        {
            float scale = 1f;
            var l = Near(p);
            if (l != null)
            {
                float sum = 0f, wsum = 0f;
                foreach (int i in l)
                {
                    float depth = segs[i].hw - Dist(segs[i], p);
                    if (depth <= 0f) continue;
                    sum += depth * segs[i].h; wsum += depth;
                }
                if (wsum > 0f) scale = sum / wsum;
            }
            float taper = 1f;
            foreach (var t in tips)
            {
                float d = (p - t).magnitude;
                if (d >= TaperLen) continue;
                float u = d / TaperLen;
                taper = Mathf.Min(taper, Mathf.Lerp(TaperScale, 1f, u * u * (3f - 2f * u)));
            }
            return scale * taper;
        }

        static bool Within(List<Vector2> pts, int i, int k, float tol)
        {
            for (int m = i + 1; m < k; m++) if (DistTo(pts[m], pts[i], pts[k]) > tol) return false;
            return true;
        }

        static float JoinExt(bool has, Vector2 d0, Vector2 d1, float half)
        {
            return has ? 0.04f + Mathf.Min(0.35f, half * TanHalf(d0, d1)) : 0.22f;
        }

        public List<Run> Runs(float tol, float maxLen)
        {
            var result = new List<Run>();
            for (int li = 0; li < lines.Count; li++)
            {
                var pts = lines[li];
                var w = walls[lineWall[li]];
                int n = pts.Count;
                bool closed = n > 2 && (pts[0] - pts[n - 1]).sqrMagnitude < 1e-4f;
                var breaks = new List<int> { 0 };
                int i = 0;
                while (i < n - 1)
                {
                    int j = i + 1;
                    while (j + 1 < n && (pts[j + 1] - pts[i]).magnitude <= maxLen && Within(pts, i, j + 1, tol)) j++;
                    breaks.Add(j);
                    i = j;
                }
                int m = breaks.Count - 1;
                var dirs = new Vector2[m];
                for (int k = 0; k < m; k++) dirs[k] = (pts[breaks[k + 1]] - pts[breaks[k]]).normalized;
                float thick = 0.85f * w.width, half = thick * 0.5f, h = MazeColliderHeight * w.height;
                for (int k = 0; k < m; k++)
                {
                    bool hasPrev = k > 0 || closed, hasNext = k < m - 1 || closed;
                    Vector2 prev = k > 0 ? dirs[k - 1] : dirs[m - 1], next = k < m - 1 ? dirs[k + 1] : dirs[0];
                    result.Add(new Run
                    {
                        a = pts[breaks[k]], b = pts[breaks[k + 1]], thick = thick, h = h,
                        e0 = JoinExt(hasPrev, prev, dirs[k], half), e1 = JoinExt(hasNext, dirs[k], next, half)
                    });
                }
            }
            return result;
        }
    }
}
