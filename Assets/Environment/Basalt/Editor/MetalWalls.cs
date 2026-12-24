using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public static partial class BasaltBuilder
{
    static readonly CornerStyle[] MetalStyles = { CornerStyle.MetalBasalt, CornerStyle.Monolith, CornerStyle.Obsidian };
    static readonly HashSet<string> madeMeshes = new HashSet<string>();
    const float Y0 = -0.06f;
    const float MonolithVTile = 1.35f;

    static CornerStyle StyleFor(Job job, Vector2 p) { return job.field is Blob ? job.style : MapCorners.At(p); }

    static float MetalTint(float t) { return Mathf.Lerp(0.8f, 1f, Mathf.InverseLerp(0.5f, 1f, t)); }

    static Rng StyleRng(int a, int b, CornerStyle st) { unchecked { return new Rng(a * 7919 + b * 104729 + (int)st * 31 + 12345); } }

    static string MetalName(CornerStyle st) { return st == CornerStyle.MetalBasalt ? "MetalBasalt" : (st == CornerStyle.Monolith ? "Monolith" : "Obsidian"); }

    static Vector3 P3(Vector2 p, float y) { return new Vector3(p.x, y, p.y); }

    static Vector3 OutHint(Vector2 a, Vector2 b, Vector2 cen)
    {
        Vector2 d = b - a; Vector2 n = new Vector2(d.y, -d.x).normalized;
        if (Vector2.Dot(n, (a + b) * 0.5f - cen) < 0f) n = -n;
        return new Vector3(n.x, 0f, n.y);
    }

    static float InRadius(List<Vector2> poly)
    {
        float best = float.MaxValue; Vector2 q;
        for (int i = 0; i < poly.Count; i++) best = Mathf.Min(best, BasaltMath.DistSeg(Vector2.zero, poly[i], poly[(i + 1) % poly.Count], out q));
        return best;
    }

    static Vector2 RayHit(List<Vector2> poly, Vector2 dir)
    {
        float best = float.MaxValue;
        for (int i = 0; i < poly.Count; i++)
        {
            Vector2 a = poly[i], e = poly[(i + 1) % poly.Count] - a;
            float den = dir.x * e.y - dir.y * e.x;
            if (Mathf.Abs(den) < 1e-9f) continue;
            float t = (a.x * e.y - a.y * e.x) / den, s = (a.x * dir.y - a.y * dir.x) / den;
            if (t > 0f && s >= -1e-4f && s <= 1f + 1e-4f && t < best) best = t;
        }
        if (best == float.MaxValue) best = InRadius(poly);
        return dir * best;
    }

    static Vector2[] InscribedQuad(List<Vector2> poly, float ang, float scale)
    {
        var q = new Vector2[4];
        for (int i = 0; i < 4; i++) { float a = ang + i * 1.5708f; q[i] = RayHit(poly, new Vector2(Mathf.Cos(a), Mathf.Sin(a))) * scale; }
        return q;
    }

    static Vector2[] Taper(Vector2[] q, Vector2 cen, float k, Vector2 shift)
    {
        var t = new Vector2[q.Length];
        for (int i = 0; i < q.Length; i++) t[i] = cen + (q[i] - cen) * k + shift;
        return t;
    }

    static void QuadFace(List<Face> faces, Vector3 b0, Vector3 b1, Vector3 t1, Vector3 t0, Vector3 hint, Rng r, float vOff)
    {
        bool flip = r.C(0.5f);
        float ua = flip ? 0.975f : 0.025f, ub = flip ? 0.025f : 0.975f;
        faces.Add(new Face
        {
            p = new[] { b0, b1, t1, t0 },
            uv = new[] { new Vector2(ua, b0.y / VTile + vOff), new Vector2(ub, b1.y / VTile + vOff), new Vector2(ub, t1.y / VTile + vOff), new Vector2(ua, t0.y / VTile + vOff) },
            hint = hint, kind = 0
        });
    }

    static void TriFace(List<Face> faces, Vector3 b0, Vector3 b1, Vector3 apex, Vector3 hint, Rng r, float vOff)
    {
        bool flip = r.C(0.5f);
        float ua = flip ? 0.975f : 0.025f, ub = flip ? 0.025f : 0.975f;
        faces.Add(new Face
        {
            p = new[] { b0, b1, apex },
            uv = new[] { new Vector2(ua, b0.y / VTile + vOff), new Vector2(ub, b1.y / VTile + vOff), new Vector2(0.5f, apex.y / VTile + vOff) },
            hint = hint, kind = 0
        });
    }

    static void Ring4(List<Face> faces, Vector2[] lo, float ylo, Vector2[] hi, float yhi, Vector2 cen, Rng r, float vOff)
    {
        for (int i = 0; i < 4; i++)
        {
            int j = (i + 1) % 4;
            QuadFace(faces, P3(lo[i], ylo), P3(lo[j], ylo), P3(hi[j], yhi), P3(hi[i], yhi), OutHint(lo[i], lo[j], cen), r, vOff);
        }
    }

    static void Cone4(List<Face> faces, Vector2[] lo, float ylo, Vector2 apex, float yapex, Vector2 cen, Rng r, float vOff)
    {
        for (int i = 0; i < 4; i++)
        {
            int j = (i + 1) % 4;
            TriFace(faces, P3(lo[i], ylo), P3(lo[j], ylo), P3(apex, yapex), OutHint(lo[i], lo[j], cen) + Vector3.up * 0.5f, r, vOff);
        }
    }

    static List<Face> ScaleV(List<Face> faces, float k)
    {
        foreach (var f in faces)
            if (f.kind == 0)
                for (int i = 0; i < f.uv.Length; i++) f.uv[i].y *= k;
        return faces;
    }

    static TopPlane[] BevelTops(List<Vector2> poly, float h, Rng r, float floor)
    {
        Vector2 cen = Vector2.zero;
        foreach (var q in poly) cen += q;
        cen /= poly.Count;
        var list = new List<TopPlane>();
        if (r.C(0.25f))
        {
            float s0 = Mathf.Tan(r.R(5f, 14f) * Mathf.Deg2Rad), az = r.R(0f, 6.2832f);
            float bx = s0 * Mathf.Cos(az), bz = s0 * Mathf.Sin(az);
            list.Add(new TopPlane(h - bx * cen.x - bz * cen.y, bx, bz));
        }
        else list.Add(new TopPlane(h, 0f, 0f));
        float s = Mathf.Tan(r.R(40f, 56f) * Mathf.Deg2Rad), ins = r.R(0.18f, 0.38f);
        for (int i = 0; i < poly.Count; i++)
        {
            Vector2 P = poly[i], Q = poly[(i + 1) % poly.Count], d = Q - P;
            if (d.sqrMagnitude < 1e-8f || !r.C(0.85f)) continue;
            Vector2 n = new Vector2(d.y, -d.x).normalized;
            float dist = Vector2.Dot(P - cen, n);
            if (dist < 0f) { n = -n; dist = -dist; }
            if (dist < 1e-4f) continue;
            float d0 = dist * (1f - ins);
            list.Add(new TopPlane(h + s * (d0 + Vector2.Dot(cen, n)), -s * n.x, -s * n.y));
        }
        float minTop = float.MaxValue;
        foreach (var q in poly) { float m = float.MaxValue; foreach (var pl in list) m = Mathf.Min(m, pl.At(q.x, q.y)); minTop = Mathf.Min(minTop, m); }
        float need = Mathf.Max(floor + 0.03f, 0.03f);
        if (minTop < need)
            for (int i = 0; i < list.Count; i++) { var pl = list[i]; pl.a += need - minTop; list[i] = pl; }
        return list.ToArray();
    }

    static List<Face> MetalBasaltFaces(List<Vector2> poly, float h, Rng r)
    {
        var tops = r.C(0.45f) ? BevelTops(poly, h, r, Y0) : MakeTops(poly, h, r, 0.25f, 0.35f, 20f);
        return Prism(poly, tops, new TopPlane(Y0, 0f, 0f), false, r, r.F());
    }

    static List<Face> ShardFaces(List<Vector2> poly, float h, Rng r, bool simple)
    {
        var faces = new List<Face>();
        var q = InscribedQuad(poly, r.R(0f, 6.2832f), r.R(0.9f, 0.98f));
        Vector2 cen = (q[0] + q[1] + q[2] + q[3]) * 0.25f;
        float rad = ((q[0] - cen).magnitude + (q[1] - cen).magnitude) * 0.5f;
        float vOff = r.F(), roll = simple ? 0f : r.F();
        float tip = Mathf.Max(h * r.R(1f, 1.15f), 0.08f);
        if (roll < 0.5f)
        {
            float k = r.R(0.4f, 0.66f), yb = Mathf.Lerp(Y0, tip, r.R(0.55f, 0.82f));
            Vector2 sh = new Vector2(r.R(-1f, 1f), r.R(-1f, 1f)) * rad * 0.18f;
            var t = Taper(q, cen, k, sh);
            Ring4(faces, q, Y0, t, yb, cen, r, vOff);
            Cone4(faces, t, yb, cen + sh + new Vector2(r.R(-1f, 1f), r.R(-1f, 1f)) * rad * 0.12f, tip, cen, r, vOff);
        }
        else if (roll < 0.78f)
        {
            float kc = r.R(0.28f, 0.5f), hv = tip * 1.35f + 0.15f;
            var tt = Taper(q, cen, kc, Vector2.zero);
            float az = r.R(0f, 6.2832f), s = r.R(0.5f, 1f);
            float sx = s * Mathf.Cos(az), sz = s * Mathf.Sin(az), yc = tip * 0.92f;
            var c = new Vector2[4]; var yy = new float[4];
            for (int i = 0; i < 4; i++)
            {
                Vector2 b = q[i]; float dx = tt[i].x - b.x, dz = tt[i].y - b.y;
                float den = (hv - Y0) - sx * dx - sz * dz;
                float t = Mathf.Clamp((yc + sx * b.x + sz * b.y - Y0) / (Mathf.Abs(den) < 1e-5f ? 1e-5f : den), 0.25f, 0.97f);
                c[i] = b + (tt[i] - b) * t; yy[i] = Y0 + t * (hv - Y0);
            }
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                QuadFace(faces, P3(q[i], Y0), P3(q[j], Y0), P3(c[j], yy[j]), P3(c[i], yy[i]), OutHint(q[i], q[j], cen), r, vOff);
            }
            faces.Add(PlanarFace(new List<Vector2>(c), new TopPlane(yc, sx, sz), r, 1, Vector3.up));
        }
        else
        {
            float k1 = r.R(0.55f, 0.72f), k2 = r.R(0.2f, 0.32f);
            float y1 = Mathf.Lerp(Y0, tip, r.R(0.35f, 0.5f)), y2 = Mathf.Lerp(Y0, tip, r.R(0.72f, 0.86f));
            Vector2 sh = new Vector2(r.R(-1f, 1f), r.R(-1f, 1f)) * rad * 0.1f;
            var t1 = Taper(q, cen, k1, Vector2.zero);
            var t2 = Taper(q, cen, k2, sh);
            Ring4(faces, q, Y0, t1, y1, cen, r, vOff);
            Ring4(faces, t1, y1, t2, y2, cen, r, vOff);
            Cone4(faces, t2, y2, cen + sh * 1.5f, tip, cen, r, vOff);
        }
        return faces;
    }

    static List<Face> ShardBlock(List<Vector2> poly, float L, Rng r)
    {
        var faces = new List<Face>();
        var q = InscribedQuad(poly, r.R(0f, 6.2832f), 0.95f);
        Vector2 cen = (q[0] + q[1] + q[2] + q[3]) * 0.25f;
        float vOff = r.F();
        var t = Taper(q, cen, 0.45f, Vector2.zero);
        float yb = L * 0.78f;
        Ring4(faces, q, 0f, t, yb, cen, r, vOff);
        Cone4(faces, t, yb, cen, L, cen, r, vOff);
        faces.Add(PlanarFace(new List<Vector2>(q), new TopPlane(0f, 0f, 0f), r, 2, Vector3.down));
        return faces;
    }

    static bool CornersInside(List<Vector2> poly, Vector2 e1, float a, Vector2 e2, float b)
    {
        for (int c = 0; c < 4; c++)
        {
            Vector2 p = e1 * ((c & 1) == 0 ? -a : a) + e2 * ((c & 2) == 0 ? -b : b);
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 pa = poly[i], pb = poly[(i + 1) % poly.Count];
                if ((pb.x - pa.x) * (p.y - pa.y) - (pb.y - pa.y) * (p.x - pa.x) < 0f) return false;
            }
        }
        return true;
    }

    static void BoxFaces(List<Face> faces, Vector2 c, Vector2 e1, float a, Vector2 e2, float b, float ylo, float yhi, Rng r, float vOff, bool top, bool bottom)
    {
        var cn = new[] { c - e1 * a - e2 * b, c + e1 * a - e2 * b, c + e1 * a + e2 * b, c - e1 * a + e2 * b };
        for (int i = 0; i < 4; i++)
        {
            int j = (i + 1) % 4;
            QuadFace(faces, P3(cn[i], ylo), P3(cn[j], ylo), P3(cn[j], yhi), P3(cn[i], yhi), OutHint(cn[i], cn[j], c), r, vOff);
        }
        if (top) faces.Add(PlanarFace(new List<Vector2>(cn), new TopPlane(yhi, 0f, 0f), r, 1, Vector3.up));
        if (bottom) faces.Add(PlanarFace(new List<Vector2>(cn), new TopPlane(ylo, 0f, 0f), r, 2, Vector3.down));
    }

    static void FitRect(List<Vector2> poly, Vector2 e1, Vector2 e2, out float a, out float b)
    {
        a = 0f; b = 0f;
        foreach (var v in poly) { a = Mathf.Max(a, Mathf.Abs(Vector2.Dot(v, e1))); b = Mathf.Max(b, Mathf.Abs(Vector2.Dot(v, e2))); }
        for (int it = 0; it < 30 && !CornersInside(poly, e1, a, e2, b); it++) { a *= 0.94f; b *= 0.94f; }
        a *= 0.96f; b *= 0.96f;
    }

    static Vector2 LongestEdgeDir(List<Vector2> poly)
    {
        int bi = 0; float bl = 0f;
        for (int i = 0; i < poly.Count; i++) { float l = (poly[(i + 1) % poly.Count] - poly[i]).magnitude; if (l > bl) { bl = l; bi = i; } }
        return (poly[(bi + 1) % poly.Count] - poly[bi]).normalized;
    }

    static List<Vector2> RectPoly(Vector2 c, Vector2 e1, float a, Vector2 e2, float b)
    {
        var l = new List<Vector2> { c - e1 * a - e2 * b, c + e1 * a - e2 * b, c + e1 * a + e2 * b, c - e1 * a + e2 * b };
        if (PolyArea(l) < 0f) l.Reverse();
        return l;
    }

    static List<Face> MonolithFaces(List<Vector2> poly, float h, Rng r, bool simple)
    {
        var faces = new List<Face>();
        Vector2 e1 = LongestEdgeDir(poly);
        float ang = r.R(-0.1f, 0.1f);
        e1 = new Vector2(e1.x * Mathf.Cos(ang) - e1.y * Mathf.Sin(ang), e1.x * Mathf.Sin(ang) + e1.y * Mathf.Cos(ang));
        Vector2 e2 = new Vector2(-e1.y, e1.x);
        float a, b; FitRect(poly, e1, e2, out a, out b);
        float vOff = r.F(), total = h - Y0, yb = Y0;
        Vector2 c = Vector2.zero;
        if (!simple && total > 0.3f && r.C(0.45f))
        {
            float cut = Y0 + total * r.R(0.4f, 0.68f);
            BoxFaces(faces, c, e1, a, e2, b, Y0, cut, r, vOff, true, false);
            float na = a * r.R(0.72f, 0.9f), nb = b * r.R(0.72f, 0.9f);
            c += e1 * (r.R(-1f, 1f) * (a - na)) + e2 * (r.R(-1f, 1f) * (b - nb));
            a = na; b = nb; yb = cut;
        }
        var rect = RectPoly(c, e1, a, e2, b);
        faces.AddRange(Prism(rect, BevelTops(rect, h, r, yb), new TopPlane(yb, 0f, 0f), false, r, vOff));
        return ScaleV(faces, VTile / MonolithVTile);
    }

    static List<Face> MonolithBlock(List<Vector2> poly, float L, Rng r)
    {
        var faces = new List<Face>();
        Vector2 e1 = LongestEdgeDir(poly), e2 = new Vector2(-e1.y, e1.x);
        float a, b; FitRect(poly, e1, e2, out a, out b);
        BoxFaces(faces, Vector2.zero, e1, a, e2, b, 0f, L, r, r.F(), true, true);
        return ScaleV(faces, VTile / MonolithVTile);
    }

    static List<Face> MetalColumn(CornerStyle style, List<Vector2> poly, float h, Job job, int idx)
    {
        var r = StyleRng(job.seed, idx, style);
        bool simple = job.kind == "backdrop";
        switch (style)
        {
            case CornerStyle.MetalBasalt: return MetalBasaltFaces(poly, h, r);
            case CornerStyle.Monolith: return MonolithFaces(poly, h, r, simple);
            default: return ShardFaces(poly, h, r, simple);
        }
    }

    static List<Face> MetalBlock(CornerStyle style, List<Vector2> poly, float rad, float L, Vector2 foot)
    {
        var r = StyleRng(Mathf.RoundToInt(foot.x * 1000f), Mathf.RoundToInt(foot.y * 1000f), style);
        switch (style)
        {
            case CornerStyle.MetalBasalt: return Prism(poly, MakeTops(poly, L, r, 0.3f, 0.4f, 30f), new TopPlane(0f, 0f, 0f), true, r, r.F());
            case CornerStyle.Monolith: return MonolithBlock(poly, L, r);
            default: return ShardBlock(poly, L, r);
        }
    }

    static List<Face> MetalRubble(CornerStyle style, float rr, float h, Vector2 p)
    {
        var r = StyleRng(Mathf.RoundToInt(p.x * 1000f), Mathf.RoundToInt(p.y * 1000f), style);
        var faces = new List<Face>();
        float y0 = -rr * 0.6f, vOff = r.F();
        if (style == CornerStyle.Obsidian)
        {
            var poly = new List<Vector2>();
            float a0 = r.R(0f, 6.2832f);
            for (int i = 0; i < 4; i++) { float a = a0 + i * 1.5708f; poly.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr * r.R(0.8f, 1f)); }
            Vector2 apex = new Vector2(r.R(-0.3f, 0.3f), r.R(-0.3f, 0.3f)) * rr;
            Vector3 tip = P3(apex, y0 + (h - y0) * r.R(1.2f, 1.9f));
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                TriFace(faces, P3(poly[i], y0), P3(poly[j], y0), tip, OutHint(poly[i], poly[j], Vector2.zero) + Vector3.up * 0.5f, r, vOff);
            }
        }
        else if (style == CornerStyle.MetalBasalt)
        {
            var poly = RegularPoly(4 + r.I(3), rr, r, 0.3f);
            if (PolyArea(poly) < 0f) poly.Reverse();
            faces = Prism(poly, MakeTops(poly, h, r, 0.2f, 0.6f, 35f), new TopPlane(y0, 0f, 0f), false, r, vOff);
        }
        else
        {
            float ang = r.R(0f, 6.2832f);
            Vector2 e1 = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)), e2 = new Vector2(-e1.y, e1.x);
            BoxFaces(faces, Vector2.zero, e1, rr * r.R(0.7f, 1.1f), e2, rr * r.R(0.6f, 1f), y0, h, r, vOff, true, false);
            ScaleV(faces, VTile / MonolithVTile);
        }
        return faces;
    }

    static void RemoveStaleMeshes(StringBuilder log)
    {
        int removed = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Mesh", new[] { Dir + "/Generated" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (!madeMeshes.Contains(p) && AssetDatabase.DeleteAsset(p)) removed++;
        }
        if (removed > 0) log.AppendLine("removed stale meshes " + removed);
    }

    static bool NeedsSpecMap(CornerStyle st) { return st != CornerStyle.Obsidian; }
    static bool NeedsEmissionMap(CornerStyle st) { return st == CornerStyle.Monolith; }

    static bool MetalTexturesExist(CornerStyle st)
    {
        string t = Dir + "/Textures/" + MetalName(st);
        if (!File.Exists(t + "_Albedo.png") || !File.Exists(t + "_Normal.png")) return false;
        if (NeedsSpecMap(st) && !File.Exists(t + "_Spec.png")) return false;
        if (NeedsEmissionMap(st) && !File.Exists(t + "_Emission.png")) return false;
        return true;
    }

    static void BakeMetalTextures(CornerStyle st)
    {
        EnsureFolders();
        string t = Dir + "/Textures/" + MetalName(st);
        switch (st)
        {
            case CornerStyle.MetalBasalt: BakeMetalBasalt(t); break;
            case CornerStyle.Monolith: BakeMonolith(t); break;
            default: BakeObsidian(t); break;
        }
    }

    static byte G(float lin) { return B(Mathf.LinearToGammaSpace(Mathf.Clamp01(lin))); }

    static float Quantile(float[] a, float q)
    {
        var s = (float[])a.Clone();
        Array.Sort(s);
        return s[Mathf.Clamp((int)(q * s.Length), 0, s.Length - 1)];
    }

    static float[] BlurUV(float[] src, int w, int h)
    {
        var tmp = new float[src.Length]; var dst = new float[src.Length];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int xa = Mathf.Max(x - 1, 0), xb = Mathf.Min(x + 1, w - 1);
                tmp[y * w + x] = (src[y * w + xa] + 2f * src[y * w + x] + src[y * w + xb]) * 0.25f;
            }
        for (int y = 0; y < h; y++)
        {
            int ya = BasaltMath.Mod(y - 1, h), yb = BasaltMath.Mod(y + 1, h);
            for (int x = 0; x < w; x++) dst[y * w + x] = (tmp[ya * w + x] + 2f * tmp[y * w + x] + tmp[yb * w + x]) * 0.25f;
        }
        return dst;
    }

    static Color32[] SlopeNormals(float[] hgt, int w, int h, float pu, float pv, float lim)
    {
        var nrm = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            int ya = BasaltMath.Mod(y - 1, h), yb = BasaltMath.Mod(y + 1, h);
            for (int x = 0; x < w; x++)
            {
                int xa = Mathf.Max(x - 1, 0), xb = Mathf.Min(x + 1, w - 1);
                float gx = Mathf.Clamp((hgt[y * w + xb] - hgt[y * w + xa]) / ((xb - xa) * pu), -lim, lim);
                float gy = Mathf.Clamp((hgt[yb * w + x] - hgt[ya * w + x]) / (2f * pv), -lim, lim);
                Vector3 n = new Vector3(-gx, -gy, 1f).normalized;
                nrm[y * w + x] = new Color32(B(n.x * 0.5f + 0.5f), B(n.y * 0.5f + 0.5f), B(n.z * 0.5f + 0.5f), 255);
            }
        }
        return nrm;
    }

    static void WriteLookTexture(string path, Color32[] px, int w, int h, bool normal, int maxSize)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
        tex.SetPixels32(px);
        tex.Apply(false);
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        imp.sRGBTexture = !normal;
        imp.alphaSource = normal ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
        imp.alphaIsTransparency = false;
        imp.mipmapEnabled = true;
        imp.wrapMode = TextureWrapMode.Repeat;
        imp.filterMode = FilterMode.Trilinear;
        imp.anisoLevel = 8;
        imp.maxTextureSize = maxSize;
        imp.textureCompression = TextureImporterCompression.Compressed;
        imp.crunchedCompression = false;
        imp.SaveAndReimport();
        var obj = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (obj != null) AssetDatabase.SetLabels(obj, new[] { Label });
    }

    static void BakeMetalBasalt(string t)
    {
        const int w = 1024, h = 1024;
        const float W = 0.15f, VT = 0.45f;
        var rng = new Rng(9101);
        var patch = new Fbm(1, 2, 3, 0.45f, rng);
        var jagN = new Fbm(6, 18, 2, 0.5f, rng);
        var grain = new Fbm(110, 330, 2, 0.5f, rng);
        var pitN = new Fbm(140, 420, 2, 0.5f, rng);
        var mottle = new Fbm(4, 12, 3, 0.5f, rng);
        var brush = new Fbm(260, 2, 3, 0.6f, rng);
        var brushB = new Fbm(70, 1, 2, 0.5f, rng);
        var chipN = new Fbm(14, 42, 3, 0.55f, rng);
        int n = w * h;
        var raw = new float[n];
        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h;
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w, e = Mathf.Min(u, 1f - u);
                raw[y * w + x] = patch.At(u, v + 0.8f * u) + 0.06f * (jagN.At(u, v) - 0.5f) - 0.25f * (1f - Smooth(0.04f, 0.22f, e));
            }
        }
        float thr = Quantile(raw, 0.58f);
        var hgt = new float[n]; var alb = new Color32[n]; var spc = new Color32[n];
        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h;
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                float u = (x + 0.5f) / w, e = Mathf.Min(u, 1f - u);
                float d = raw[i] - thr;
                float metal = Smooth(-0.003f, 0.003f, d);
                float deep = Smooth(0f, 0.02f, -d);
                float g = grain.At(u, v), pit = Smooth(0.6f, 0.68f, pitN.At(u, v)), mo = mottle.At(u, v), cn = chipN.At(u, v);
                float b1 = brush.At(u, v), b2 = brushB.At(u, v);
                float crustH = 0.0014f + 0.0008f * deep + 0.001f * (g - 0.5f) + 0.0006f * (mo - 0.5f) - 0.0004f * pit;
                float metalH = 0.00006f * (b1 - 0.5f) + 0.00004f * (b2 - 0.5f);
                float hh = Mathf.Lerp(crustH, metalH, metal);
                hh -= 0.0025f * (1f - Smooth(0f, 0.035f + 0.05f * cn, e));
                hh -= 0.0015f * Smooth(0.6f, 0.74f, cn) * (1f - Smooth(0f, 0.16f, e));
                hgt[i] = hh;
                float rim = (1f - metal) * (1f - Smooth(0f, 0.012f, -d));
                float crustLum = 0.15f * (1f + 0.5f * (g - 0.5f) + 0.6f * (mo - 0.5f)) * (1f - 0.25f * pit) + 0.08f * rim + 0.05f * (1f - Smooth(0f, 0.07f, e)) * (0.4f + cn);
                float metalLum = 0.06f + 0.03f * (b1 - 0.5f);
                float lum = Mathf.Lerp(crustLum, metalLum, metal);
                float warm = (mo - 0.5f) * 0.12f * (1f - metal), cool = 0.05f * metal;
                float sm = Mathf.Lerp(0.2f + 0.12f * (g - 0.5f), Mathf.Clamp(0.78f + 0.36f * (b1 - 0.5f) + 0.12f * (b2 - 0.5f), 0.5f, 0.93f), metal);
                alb[i] = new Color32(B(lum * (1f + warm - cool)), B(lum), B(lum * (1f - warm + 0.02f + cool)), B(sm));
                float sp = Mathf.Lerp(0.04f, 0.72f + 0.2f * (b1 - 0.5f), metal);
                spc[i] = new Color32(G(sp * 0.94f), G(sp * 0.97f), G(sp), 255);
            }
        }
        hgt = BlurUV(hgt, w, h);
        WriteLookTexture(t + "_Albedo.png", alb, w, h, false, 1024);
        WriteLookTexture(t + "_Normal.png", SlopeNormals(hgt, w, h, W / w, VT / h, 2f), w, h, true, 1024);
        WriteLookTexture(t + "_Spec.png", spc, w, h, false, 512);
    }

    static float SegD(float u, float v, float u0, float v0, float u1, float v1, float W, float VT)
    {
        Vector2 q;
        return BasaltMath.DistSeg(new Vector2(u * W, v * VT), new Vector2(u0 * W, v0 * VT), new Vector2(u1 * W, v1 * VT), out q);
    }

    static float SeamDist(float u, float v, float W, float VT)
    {
        float best = float.MaxValue;
        for (int k = -1; k <= 1; k++)
        {
            float vv = v + k;
            best = Mathf.Min(best, SegD(u, vv, 0.16f, 0f, 0.16f, 0.5f, W, VT));
            best = Mathf.Min(best, SegD(u, vv, 0.16f, 0.5f, 0.84f, 0.5f, W, VT));
            best = Mathf.Min(best, SegD(u, vv, 0.84f, 0.5f, 0.84f, 1f, W, VT));
            best = Mathf.Min(best, SegD(u, vv, 0.84f, 1f, 0.16f, 1f, W, VT));
        }
        return best;
    }

    static void BakeMonolith(string t)
    {
        const int w = 512, h = 2048;
        const float W = 0.2f, VT = MonolithVTile;
        var rng = new Rng(9202);
        var fine = new Fbm(120, 160, 2, 0.5f, rng);
        var brushV = new Fbm(200, 4, 2, 0.55f, rng);
        var mottle = new Fbm(3, 10, 3, 0.5f, rng);
        var wear = new Fbm(10, 40, 3, 0.55f, rng);
        var patina = new Fbm(30, 120, 2, 0.5f, rng);
        var micro = new Fbm(380, 3, 2, 0.6f, rng);
        int n = w * h;
        var hgt = new float[n]; var alb = new Color32[n]; var spc = new Color32[n]; var emi = new Color32[n];
        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h;
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                float u = (x + 0.5f) / w, e = Mathf.Min(u, 1f - u);
                float sd = SeamDist(u, v, W, VT);
                float groove = 1f - Smooth(0.0034f, 0.0058f, sd);
                float core = 1f - Smooth(0.0024f, 0.0034f, sd);
                float dx = Mathf.Abs(u - 0.42f) * W, dy = Mathf.Abs(v - 0.75f) * VT;
                float r1 = Mathf.Abs(dx + dy - 0.05f) * 0.7071f, r2 = Mathf.Abs(dx + dy - 0.031f) * 0.7071f;
                float glyph = 1f - Smooth(0f, 0.0026f, Mathf.Min(r1, r2));
                float te = Mathf.Min(Mathf.Abs(u - 0.05f), Mathf.Abs(u - 0.95f)) * W;
                float trim = 1f - Smooth(0f, 0.0014f, te);
                float edge = 1f - Smooth(0f, 0.035f, e);
                float fi = fine.At(u, v), bv = brushV.At(u, v), mo = mottle.At(u, v), wr = wear.At(u, v), pa = patina.At(u, v), mi = micro.At(u, v);
                hgt[i] = 0.00015f * (bv - 0.5f) + 0.00008f * (mi - 0.5f) + 0.00003f * (fi - 0.5f) - 0.0016f * groove + 0.0009f * core - 0.0011f * glyph - 0.0005f * trim - 0.003f * edge;
                float lum = 0.13f * (1f + 0.3f * (mo - 0.5f) + 0.25f * (bv - 0.5f) + 0.2f * (mi - 0.5f) + 0.1f * (fi - 0.5f)) + 0.06f * edge * (0.35f + wr);
                lum *= (1f - 0.6f * groove * (1f - core)) * (1f - 0.55f * glyph) * (1f - 0.4f * trim);
                float k = 0.85f + 0.3f * pa;
                float cr = Mathf.Lerp(lum * 0.93f, 0.42f * k, core), cg = Mathf.Lerp(lum * 0.97f, 0.26f * k, core), cb = Mathf.Lerp(lum * 1.05f, 0.11f * k, core);
                float sm = Mathf.Lerp(Mathf.Clamp(0.56f + 0.25f * (bv - 0.5f) + 0.15f * (mi - 0.5f) - 0.12f * (wr - 0.5f) - 0.18f * edge * wr - 0.2f * groove - 0.15f * glyph, 0.2f, 0.8f), 0.68f + 0.1f * (pa - 0.5f), core);
                alb[i] = new Color32(B(cr), B(cg), B(cb), B(sm));
                float ps = (0.3f + 0.08f * (bv - 0.5f)) * (1f - 0.7f * groove * (1f - core)) * (1f - 0.6f * glyph);
                spc[i] = new Color32(G(Mathf.Lerp(ps, 0.78f, core)), G(Mathf.Lerp(ps * 1.05f, 0.5f, core)), G(Mathf.Lerp(ps * 1.15f, 0.25f, core)), 255);
                byte ev = G(core * (0.7f + 0.3f * pa));
                emi[i] = new Color32(ev, ev, ev, 255);
            }
        }
        hgt = BlurUV(hgt, w, h);
        WriteLookTexture(t + "_Albedo.png", alb, w, h, false, 2048);
        WriteLookTexture(t + "_Normal.png", SlopeNormals(hgt, w, h, W / w, VT / h, 2f), w, h, true, 2048);
        WriteLookTexture(t + "_Spec.png", spc, w, h, false, 1024);
        WriteLookTexture(t + "_Emission.png", emi, w, h, false, 1024);
    }

    class FacetCells
    {
        readonly int nx, ny; readonly Vector2[] pts; readonly float[] ids;
        public FacetCells(int nx, int ny, Rng r)
        {
            this.nx = nx; this.ny = ny; pts = new Vector2[nx * ny]; ids = new float[nx * ny];
            for (int i = 0; i < pts.Length; i++) { pts[i] = new Vector2(r.F(), r.F()); ids[i] = r.F(); }
        }
        public void At(float u, float v, out float f1, out float f2, out float id, out Vector2 off)
        {
            float x = u * nx, y = v * ny;
            int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
            f1 = 9f; f2 = 9f; id = 0f; off = Vector2.zero;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int gx = cx + dx, gy = cy + dy, k = BasaltMath.Mod(gy, ny) * nx + BasaltMath.Mod(gx, nx);
                    float ex = gx + pts[k].x - x, ey = gy + pts[k].y - y;
                    float d = Mathf.Sqrt(ex * ex + ey * ey);
                    if (d < f1) { f2 = f1; f1 = d; id = ids[k]; off = new Vector2(-ex, -ey); }
                    else if (d < f2) f2 = d;
                }
        }
    }

    static int IdKey(float id) { return Mathf.RoundToInt(id * 1000000f); }

    static void BakeObsidian(string t)
    {
        const int w = 1024, h = 1024;
        const float W = 0.15f, VT = 0.45f;
        var rng = new Rng(9303);
        var cells = new FacetCells(2, 6, rng);
        var chips = new FacetCells(10, 30, rng);
        var und = new Fbm(3, 9, 3, 0.5f, rng);
        var mott = new Fbm(5, 15, 3, 0.5f, rng);
        int n = w * h;
        var hgt = new float[n]; var alb = new Color32[n];
        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h;
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                float u = (x + 0.5f) / w, e = Mathf.Min(u, 1f - u);
                float f1, f2, id; Vector2 off;
                cells.At(u, v, out f1, out f2, out id, out off);
                int key = IdKey(id);
                Vector2 ow = new Vector2(off.x / 2f * W, off.y / 6f * VT);
                float th = Mathf.Lerp(3f, 12f, Hash(key, 11)) * Mathf.Deg2Rad, az = Hash(key, 23) * 6.2832f;
                Vector2 tilt = new Vector2(Mathf.Cos(az), Mathf.Sin(az)) * Mathf.Tan(th);
                float rad = ow.magnitude;
                float hh = Vector2.Dot(tilt, ow) + 0.00002f * Mathf.Sin(rad / 0.006f * 6.2832f + id * 40f) * Smooth(0.004f, 0.02f, rad);
                float g1, g2, gid; Vector2 goff;
                chips.At(u, v, out g1, out g2, out gid, out goff);
                int gk = IdKey(gid);
                if (Hash(gk, 5) > 0.86f)
                {
                    float ga = Hash(gk, 7) * 6.2832f, gt = Mathf.Tan(Mathf.Lerp(10f, 30f, Hash(gk, 9)) * Mathf.Deg2Rad);
                    hh += Vector2.Dot(new Vector2(Mathf.Cos(ga), Mathf.Sin(ga)) * gt, new Vector2(goff.x / 10f * W, goff.y / 30f * VT)) * 0.3f;
                }
                hh += 0.002f * (und.At(u, v) - 0.5f) - 0.0008f * (1f - Smooth(0f, 0.012f, e));
                hgt[i] = hh;
                float border = 1f - Smooth(0f, 0.04f, f2 - f1), rim = 1f - Smooth(0f, 0.014f, e);
                                float k = 0.9f + 0.2f * Hash(key, 51) + 0.25f * (mott.At(u, v) - 0.5f);
                float cr = 0.032f * k + 0.015f * border + 0.12f * rim;
                float cg = 0.025f * k + 0.012f * border + 0.1f * rim;
                float cb = 0.04f * k + 0.02f * border + 0.16f * rim;
                float sm = Mathf.Clamp(0.93f + 0.04f * (Hash(key, 61) - 0.5f) - 0.06f * border - 0.15f * rim, 0.6f, 0.96f);
                alb[i] = new Color32(B(cr), B(cg), B(cb), B(sm));
            }
        }
        hgt = BlurUV(hgt, w, h);
        WriteLookTexture(t + "_Albedo.png", alb, w, h, false, 1024);
        WriteLookTexture(t + "_Normal.png", SlopeNormals(hgt, w, h, W / w, VT / h, 1.6f), w, h, true, 1024);
    }

    class MetalLook
    {
        public Color baseColor = Color.white, spec, sheen, dust, emission = Color.black;
        public float smooth = 1f, shoulder, bump = 1f, dustAmount;
        public Vector4 sheenParams = new Vector4(0.3f, 1f, 5f, 0.3f);
    }

    static MetalLook LookOf(CornerStyle st)
    {
        switch (st)
        {
            case CornerStyle.MetalBasalt:
                return new MetalLook { spec = new Color(0.04f, 0.04f, 0.04f, 1f), sheen = new Color(0.55f, 0.62f, 0.8f, 1f) * 0.06f, dust = new Color(2f, 1.9f, 1.8f, 1f), shoulder = 7f, dustAmount = 0.45f };
            case CornerStyle.Monolith:
                return new MetalLook { spec = new Color(0.2f, 0.21f, 0.23f, 1f), sheen = new Color(0.85f, 0.6f, 0.4f, 1f) * 0.03f, dust = new Color(1.5f, 1.45f, 1.4f, 1f), emission = new Color(1f, 0.45f, 0.15f, 1f) * 0.8f, shoulder = 9f, dustAmount = 0.3f };
            default:
                return new MetalLook { spec = new Color(0.075f, 0.06f, 0.1f, 1f), sheen = new Color(0.5f, 0.22f, 1f, 1f) * 0.025f, dust = new Color(1.3f, 1.2f, 1.4f, 1f), shoulder = 6f, dustAmount = 0.12f };
        }
    }

    public static Material MakeMetalMaterial(CornerStyle st)
    {
        var shader = Shader.Find("Environment/MetalWall");
        if (shader == null) throw new Exception("Shader Environment/MetalWall not found; import Assets/Environment/Basalt/Shaders first.");
        string name = MetalName(st), t = Dir + "/Textures/" + name;
        string path = Dir + "/Materials/Wall_" + name + ".mat";
        var look = LookOf(st);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
        mat.shader = shader;
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(t + "_Albedo.png"));
        mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(t + "_Normal.png"));
        mat.SetColor("_BaseColor", look.baseColor);
        mat.SetFloat("_BumpScale", look.bump);
        mat.SetFloat("_Smoothness", look.smooth);
        mat.SetFloat("_SmoothnessTextureChannel", 1f);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_WorkflowMode", 0f);
        mat.SetColor("_SpecColor", look.spec);
        mat.EnableKeyword("_SPECULAR_SETUP");
        var specTex = NeedsSpecMap(st) ? AssetDatabase.LoadAssetAtPath<Texture2D>(t + "_Spec.png") : null;
        mat.SetTexture("_SpecGlossMap", specTex);
        if (specTex != null) mat.EnableKeyword("_METALLICSPECGLOSSMAP"); else mat.DisableKeyword("_METALLICSPECGLOSSMAP");
        var emiTex = NeedsEmissionMap(st) ? AssetDatabase.LoadAssetAtPath<Texture2D>(t + "_Emission.png") : null;
        mat.SetTexture("_EmissionMap", emiTex);
        mat.SetColor("_EmissionColor", emiTex != null ? look.emission : Color.black);
        if (emiTex != null) { mat.EnableKeyword("_EMISSION"); mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
        else mat.DisableKeyword("_EMISSION");
        mat.SetColor("_DustColor", look.dust);
        mat.SetFloat("_DustAmount", look.dustAmount);
        mat.SetFloat("_Shoulder", look.shoulder);
        mat.SetColor("_GlowColor", new Color(0f, 0f, 0f, 1f));
        mat.SetFloat("_GlowHeight", 0.12f);
        mat.SetFloat("_GroundY", GroundY);
        mat.SetColor("_SheenColor", look.sheen);
        mat.SetVector("_SheenParams", look.sheenParams);
        mat.EnableKeyword("_NORMALMAP");
        mat.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
        EditorUtility.SetDirty(mat);
        AssetDatabase.SetLabels(mat, new[] { Label });
        foreach (var sp in new[] { "MetalWall.shader", "MetalWallInput.hlsl", "MetalWallForwardPass.hlsl" })
        {
            var o = AssetDatabase.LoadMainAssetAtPath(Dir + "/Shaders/" + sp);
            if (o != null) AssetDatabase.SetLabels(o, new[] { Label });
        }
        AssetDatabase.SaveAssets();
        return mat;
    }
}
