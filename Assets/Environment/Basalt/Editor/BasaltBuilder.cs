using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Builds the columnar basalt rock style: baked textures, material, combined chunk meshes and colliders.
public static partial class BasaltBuilder
{
    const string Dir = "Assets/Environment/Basalt";
    const string RootName = "Basalt Rocks";
    const string Label = "AIGenerated";
    const float GroundY = 0.937f;
    const float VTile = 0.45f;
    const float TopTile = 0.9f;
    const int TexSize = 1024;

    // ------------------------------------------------------------------ menu

    [MenuItem("Tools/Environment/Build Basalt Rocks")]
    public static void BuildMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Basalt: not building while in Play mode."); return; }
        Debug.Log(Build(false));
    }

    [MenuItem("Tools/Environment/Rebake Basalt Textures and Build")]
    public static void RebuildAllMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Basalt: not building while in Play mode."); return; }
        Debug.Log(Build(true));
    }

    [MenuItem("Tools/Environment/Remove Basalt Rocks")]
    public static void RemoveMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var old = GameObject.Find(RootName);
        if (old != null) UnityEngine.Object.DestroyImmediate(old);
    }

    // ------------------------------------------------------------------ random

    class Rng
    {
        uint s;
        public Rng(int seed)
        {
            unchecked { s = (uint)seed * 2654435761u + 0x9E3779B9u; }
            if (s == 0) s = 1;
            for (int i = 0; i < 6; i++) F();
        }
        public float F() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s & 0xFFFFFFu) / 16777216f; }
        public float R(float a, float b) { return a + (b - a) * F(); }
        public int I(int n) { return Math.Min(n - 1, (int)(F() * n)); }
        public bool C(float p) { return F() < p; }
    }

    static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }
    static byte B(float f) { return (byte)Mathf.Clamp(Mathf.RoundToInt(f * 255f), 0, 255); }
    static float Hash(int x, int y)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFFFFu) / 16777216f;
        }
    }

    // ------------------------------------------------------------------ texture baking

    class Lattice
    {
        readonly int w, h; readonly float[] v;
        public Lattice(int w, int h, Rng r) { this.w = w; this.h = h; v = new float[w * h]; for (int i = 0; i < v.Length; i++) v[i] = r.F(); }
        public float At(float x, float y)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            int xa = BasaltMath.Mod(x0, w), xb = BasaltMath.Mod(x0 + 1, w), ya = BasaltMath.Mod(y0, h), yb = BasaltMath.Mod(y0 + 1, h);
            float a = Mathf.Lerp(v[ya * w + xa], v[ya * w + xb], fx);
            float b = Mathf.Lerp(v[yb * w + xa], v[yb * w + xb], fx);
            return Mathf.Lerp(a, b, fy);
        }
    }

    class Fbm
    {
        readonly Lattice[] L; readonly float[] amp; readonly int bx, by; readonly float norm;
        public Fbm(int bx, int by, int octaves, float pers, Rng r)
        {
            this.bx = bx; this.by = by;
            L = new Lattice[octaves]; amp = new float[octaves];
            float a = 1f, sum = 0f;
            for (int o = 0; o < octaves; o++) { L[o] = new Lattice(bx << o, by << o, r); amp[o] = a; sum += a; a *= pers; }
            norm = sum;
        }
        public float At(float u, float v)
        {
            float s = 0f;
            for (int o = 0; o < L.Length; o++) s += L[o].At(u * (bx << o), v * (by << o)) * amp[o];
            return s / norm;
        }
    }

    class Worley
    {
        readonly int nx, ny; readonly Vector2[] pts; readonly float[] ids;
        public Worley(int nx, int ny, Rng r)
        {
            this.nx = nx; this.ny = ny; pts = new Vector2[nx * ny]; ids = new float[nx * ny];
            for (int i = 0; i < pts.Length; i++) { pts[i] = new Vector2(r.F(), r.F()); ids[i] = r.F(); }
        }
        public void At(float u, float v, out float f1, out float f2, out float id)
        {
            float x = u * nx, y = v * ny;
            int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
            f1 = 9f; f2 = 9f; id = 0f;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int gx = cx + dx, gy = cy + dy, k = BasaltMath.Mod(gy, ny) * nx + BasaltMath.Mod(gx, nx);
                    float ex = gx + pts[k].x - x, ey = gy + pts[k].y - y;
                    float d = Mathf.Sqrt(ex * ex + ey * ey);
                    if (d < f1) { f2 = f1; f1 = d; id = ids[k]; }
                    else if (d < f2) f2 = d;
                }
        }
    }

    public static void BakeTextures()
    {
        int N = TexSize;
        var rng = new Rng(7001);
        var streakA = new Fbm(16, 3, 4, 0.55f, rng);
        var streakB = new Fbm(10, 2, 3, 0.5f, rng);
        var grain = new Fbm(120, 120, 2, 0.5f, rng);
        var pitN = new Fbm(150, 150, 2, 0.5f, rng);
        var crackMask = new Fbm(10, 5, 2, 0.5f, rng);
        var mottle = new Fbm(5, 5, 3, 0.5f, rng);
        var chipN = new Fbm(14, 14, 3, 0.55f, rng);
        var jag = new Fbm(24, 1, 3, 0.5f, rng);
        var wor = new Worley(9, 3, rng);
        float[] jv = { 0.27f + rng.R(-0.05f, 0.05f), 0.78f + rng.R(-0.05f, 0.05f) };

        var hgt = new float[N * N];
        var alb = new Color32[N * N];
        for (int y = 0; y < N; y++)
        {
            float v = (y + 0.5f) / N;
            for (int x = 0; x < N; x++)
            {
                float u = (x + 0.5f) / N;
                float sa = streakA.At(u, v), sb = streakB.At(u, v), g = grain.At(u, v), mo = mottle.At(u, v), cn = chipN.At(u, v);
                float f1, f2, id;
                wor.At(u, v, out f1, out f2, out id);
                float crack = (1f - Smooth(0f, 0.035f, f2 - f1)) * (id > 0.7f ? 1f : 0f) * Smooth(0.54f, 0.66f, crackMask.At(u, v));
                float joint = 0f;
                for (int k = 0; k < jv.Length; k++)
                {
                    float d = Mathf.Abs(v - jv[k] - (jag.At(u, 0f) - 0.5f) * 0.014f);
                    d = Mathf.Min(d, 1f - d);
                    joint = Mathf.Max(joint, 1f - Smooth(0f, 0.004f, d));
                }
                float e = Mathf.Min(u, 1f - u);
                float bevel = Smooth(0f, 0.03f + 0.07f * cn, e);
                float chip = Smooth(0.6f, 0.74f, cn) * (1f - Smooth(0f, 0.16f, e));

                float pit = Smooth(0.6f, 0.68f, pitN.At(u, v));
                float h = 0.5f + 0.3f * (sa - 0.5f) + 0.15f * (sb - 0.5f) + 0.12f * (g - 0.5f) + 0.04f * (id - 0.5f) - 0.05f * crack - 0.01f * joint - 0.02f * pit;
                h = Mathf.Lerp(h - 0.45f, h, bevel) - 0.35f * chip;
                hgt[y * N + x] = h;

                float lum = 0.2f * (1f + 0.45f * (sa - 0.5f) + 0.3f * (sb - 0.5f) + 0.5f * (g - 0.5f) + 0.6f * (mo - 0.5f));
                lum *= 1f - 0.12f * pit;
                lum *= 1f - 0.08f * crack;
                lum *= 1f - 0.04f * joint;
                lum += 0.09f * (1f - Smooth(0f, 0.07f, e)) * (0.4f + cn);
                if (Hash(x, y) > 0.9985f) lum += 0.1f;
                float warm = (mo - 0.5f) * 0.12f;
                float sm = 0.28f + 0.4f * (1f - bevel) + 0.3f * (sa - 0.5f) - 0.12f * crack;
                alb[y * N + x] = new Color32(B(lum * (1f + warm)), B(lum), B(lum * (1f - warm + 0.025f)), B(sm));
            }
        }

        hgt = Blur(hgt, N); hgt = Blur(hgt, N);
        var nrm = new Color32[N * N];
        const float S = 16f;
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                int xa = Mathf.Max(x - 1, 0), xb = Mathf.Min(x + 1, N - 1), ya = BasaltMath.Mod(y - 1, N), yb = BasaltMath.Mod(y + 1, N);
                float gx = hgt[y * N + xb] - hgt[y * N + xa];
                float gy = hgt[yb * N + x] - hgt[ya * N + x];
                Vector3 n = new Vector3(-gx * S, -gy * S, 1f).normalized;
                nrm[y * N + x] = new Color32(B(n.x * 0.5f + 0.5f), B(n.y * 0.5f + 0.5f), B(n.z * 0.5f + 0.5f), 255);
            }

        EnsureFolders();
        WriteTexture(Dir + "/Textures/Basalt_Albedo.png", alb, false);
        WriteTexture(Dir + "/Textures/Basalt_Normal.png", nrm, true);
    }

    static float[] Blur(float[] src, int N)
    {
        var tmp = new float[src.Length]; var dst = new float[src.Length];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                int xa = Mathf.Max(x - 1, 0), xb = Mathf.Min(x + 1, N - 1);
                tmp[y * N + x] = (src[y * N + xa] + 2f * src[y * N + x] + src[y * N + xb]) * 0.25f;
            }
        for (int y = 0; y < N; y++)
        {
            int ya = BasaltMath.Mod(y - 1, N), yb = BasaltMath.Mod(y + 1, N);
            for (int x = 0; x < N; x++) dst[y * N + x] = (tmp[ya * N + x] + 2f * tmp[y * N + x] + tmp[yb * N + x]) * 0.25f;
        }
        return dst;
    }

    static void WriteTexture(string path, Color32[] px, bool normal)
    {
        var tex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false, true);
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
        imp.maxTextureSize = 1024;
        imp.textureCompression = TextureImporterCompression.Compressed;
        imp.crunchedCompression = false;
        imp.SaveAndReimport();
        var obj = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (obj != null) AssetDatabase.SetLabels(obj, new[] { Label });
    }

    static void EnsureFolders()
    {
        foreach (var sub in new[] { "Generated", "Textures", "Materials", "Shaders", "Editor" })
            if (!Directory.Exists(Dir + "/" + sub)) Directory.CreateDirectory(Dir + "/" + sub);
        AssetDatabase.Refresh();
    }

    // ------------------------------------------------------------------ material

    public const float MatBase = 0.6089f;
    public const float MatShoulder = 24.0f;
    public const float MatSmooth = 0.3f;
    public const float MatSpec = 0.04f;

    public static Material MakeMaterial()
    {
        var shader = Shader.Find("Environment/Basalt");
        if (shader == null) throw new Exception("Shader Environment/Basalt not found; import Assets/Environment/Basalt/Shaders first.");
        string path = Dir + "/Materials/Basalt.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
        mat.shader = shader;
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/Textures/Basalt_Albedo.png"));
        mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/Textures/Basalt_Normal.png"));
        mat.SetColor("_BaseColor", new Color(MatBase, MatBase, MatBase, 1f));
        mat.SetFloat("_BumpScale", 1f);
        mat.SetFloat("_Smoothness", MatSmooth);
        mat.SetFloat("_SmoothnessTextureChannel", 1f);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_WorkflowMode", 0f);
        mat.SetColor("_SpecColor", new Color(MatSpec, MatSpec, MatSpec, 1f));
        mat.EnableKeyword("_SPECULAR_SETUP");
        mat.SetColor("_DustColor", new Color(2.4f, 2.25f, 2.1f, 1f));
        mat.SetFloat("_Shoulder", MatShoulder);
        mat.SetFloat("_DustAmount", 1f);
        mat.SetColor("_GlowColor", new Color(0f, 0f, 0f, 1f));
        mat.SetFloat("_GlowHeight", 0.12f);
        mat.SetFloat("_GroundY", GroundY);
        mat.EnableKeyword("_NORMALMAP");
        mat.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
        EditorUtility.SetDirty(mat);
        AssetDatabase.SetLabels(mat, new[] { Label });
        AssetDatabase.SaveAssets();
        return mat;
    }

    // ------------------------------------------------------------------ prism geometry

    struct TopPlane
    {
        public float a, bx, bz;
        public TopPlane(float a, float bx, float bz) { this.a = a; this.bx = bx; this.bz = bz; }
        public float At(float x, float z) { return a + bx * x + bz * z; }
    }

    class Face
    {
        public Vector3[] p;
        public Vector2[] uv;
        public Vector3 hint;
        public Vector3[] nrm; // per-vertex normals for smooth faces, null = flat
        public int kind; // 0 side, 1 top, 2 bottom
    }

    static List<Vector2> Clip(List<Vector2> poly, float A, float Bc, float C)
    {
        var res = new List<Vector2>(poly.Count + 2);
        int n = poly.Count;
        for (int i = 0; i < n; i++)
        {
            Vector2 a = poly[i], b = poly[(i + 1) % n];
            float da = A * a.x + Bc * a.y + C, db = A * b.x + Bc * b.y + C;
            bool ina = da <= 0f, inb = db <= 0f;
            if (ina) res.Add(a);
            if (ina != inb) { float t = da / (da - db); res.Add(a + (b - a) * t); }
        }
        return res;
    }

    static float PolyArea(List<Vector2> p)
    {
        float s = 0f;
        for (int i = 0; i < p.Count; i++) { Vector2 a = p[i], b = p[(i + 1) % p.Count]; s += a.x * b.y - b.x * a.y; }
        return s * 0.5f;
    }

    static float Area3(List<Vector3> p)
    {
        Vector3 n = Vector3.zero;
        for (int i = 0; i < p.Count; i++)
        {
            Vector3 a = p[i], b = p[(i + 1) % p.Count];
            n.x += (a.y - b.y) * (a.z + b.z); n.y += (a.z - b.z) * (a.x + b.x); n.z += (a.x - b.x) * (a.y + b.y);
        }
        return n.magnitude * 0.5f;
    }

    // lower envelope of the top planes along one base edge; returns (t, y) points
    static List<Vector2> Chain(Vector2 P, Vector2 Q, TopPlane[] tops)
    {
        int K = tops.Length;
        var A = new float[K]; var Bs = new float[K];
        for (int k = 0; k < K; k++) { A[k] = tops[k].At(P.x, P.y); Bs[k] = tops[k].bx * (Q.x - P.x) + tops[k].bz * (Q.y - P.y); }
        var ts = new List<float> { 0f, 1f };
        for (int j = 0; j < K; j++)
            for (int k = j + 1; k < K; k++)
            {
                float den = Bs[j] - Bs[k];
                if (Mathf.Abs(den) < 1e-6f) continue;
                float t = (A[k] - A[j]) / den;
                if (t > 1e-4f && t < 1f - 1e-4f) ts.Add(t);
            }
        ts.Sort();
        var idx = new int[ts.Count - 1];
        for (int i = 0; i < idx.Length; i++)
        {
            float tm = (ts[i] + ts[i + 1]) * 0.5f; int best = 0; float by = float.MaxValue;
            for (int k = 0; k < K; k++) { float y = A[k] + Bs[k] * tm; if (y < by) { by = y; best = k; } }
            idx[i] = best;
        }
        var res = new List<Vector2>();
        for (int i = 0; i < ts.Count; i++)
        {
            if (i > 0 && i < ts.Count - 1 && idx[i - 1] == idx[i]) continue;
            float t = ts[i], y = float.MaxValue;
            for (int k = 0; k < K; k++) y = Mathf.Min(y, A[k] + Bs[k] * t);
            res.Add(new Vector2(t, y));
        }
        return res;
    }

    static List<Face> Prism(List<Vector2> poly, TopPlane[] tops, TopPlane bottom, bool bottomFace, Rng rng, float vOff)
    {
        var faces = new List<Face>();
        int n = poly.Count;
        Vector2 cen = Vector2.zero;
        foreach (var q in poly) cen += q;
        cen /= n;
        for (int i = 0; i < n; i++)
        {
            Vector2 P = poly[i], Q = poly[(i + 1) % n];
            var chain = Chain(P, Q, tops);
            bool flip = rng.C(0.5f);
            float ua = flip ? 0.975f : 0.025f, ub = flip ? 0.025f : 0.975f;
            var pts = new List<Vector3>(); var uvs = new List<Vector2>();
            Vector3 b0 = new Vector3(P.x, bottom.At(P.x, P.y), P.y), b1 = new Vector3(Q.x, bottom.At(Q.x, Q.y), Q.y);
            pts.Add(b0); uvs.Add(new Vector2(ua, b0.y / VTile + vOff));
            pts.Add(b1); uvs.Add(new Vector2(ub, b1.y / VTile + vOff));
            for (int k = chain.Count - 1; k >= 0; k--)
            {
                float t = chain[k].x, y = chain[k].y;
                pts.Add(new Vector3(Mathf.Lerp(P.x, Q.x, t), y, Mathf.Lerp(P.y, Q.y, t)));
                uvs.Add(new Vector2(Mathf.Lerp(ua, ub, t), y / VTile + vOff));
            }
            for (int k = pts.Count - 1; k >= 0; k--)
            {
                int m = (k + 1) % pts.Count;
                if ((pts[k] - pts[m]).sqrMagnitude < 1e-9f) { pts.RemoveAt(k); uvs.RemoveAt(k); }
            }
            if (pts.Count < 3 || Area3(pts) < 1e-6f) continue;
            Vector2 d = Q - P; Vector2 nrm = new Vector2(d.y, -d.x).normalized;
            if (Vector2.Dot(nrm, (P + Q) * 0.5f - cen) < 0f) nrm = -nrm;
            faces.Add(new Face { p = pts.ToArray(), uv = uvs.ToArray(), hint = new Vector3(nrm.x, 0f, nrm.y), kind = 0 });
        }
        for (int k = 0; k < tops.Length; k++)
        {
            var reg = new List<Vector2>(poly);
            for (int j = 0; j < tops.Length && reg.Count >= 3; j++)
            {
                if (j == k) continue;
                reg = Clip(reg, tops[k].bx - tops[j].bx, tops[k].bz - tops[j].bz, tops[k].a - tops[j].a);
            }
            if (reg.Count < 3 || Mathf.Abs(PolyArea(reg)) < 1e-6f) continue;
            var f = PlanarFace(reg, tops[k], rng, 1, Vector3.up);
            faces.Add(f);
        }
        if (bottomFace)
        {
            var f = PlanarFace(poly, bottom, rng, 2, Vector3.down);
            faces.Add(f);
        }
        return faces;
    }

    static Face PlanarFace(List<Vector2> reg, TopPlane pl, Rng rng, int kind, Vector3 hint)
    {
        var pts = new Vector3[reg.Count]; var uvs = new Vector2[reg.Count];
        Vector2 c = Vector2.zero;
        foreach (var q in reg) c += q;
        c /= reg.Count;
        float ang = rng.R(0f, 6.2832f), cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
        Vector2 off = new Vector2(rng.R(-0.08f, 0.08f), rng.R(-0.08f, 0.08f));
        for (int i = 0; i < reg.Count; i++)
        {
            pts[i] = new Vector3(reg[i].x, pl.At(reg[i].x, reg[i].y), reg[i].y);
            float dx = reg[i].x - c.x, dz = reg[i].y - c.y;
            uvs[i] = new Vector2(cs * dx - sn * dz, sn * dx + cs * dz) / TopTile + new Vector2(0.5f, 0.5f) + off;
        }
        return new Face { p = pts, uv = uvs, hint = hint, kind = kind };
    }

    static TopPlane[] MakeTops(List<Vector2> poly, float h, Rng rng, float pFlat, float pSlant, float maxTilt)
    {
        float roll = rng.F();
        var list = new List<TopPlane>();
        if (roll < pFlat) list.Add(new TopPlane(h, 0f, 0f));
        else
        {
            float s = Mathf.Tan(rng.R(5f, maxTilt) * Mathf.Deg2Rad), az = rng.R(0f, 6.2832f);
            var main = new TopPlane(h, s * Mathf.Cos(az), s * Mathf.Sin(az));
            if (roll < pFlat + pSlant) list.Add(main);
            else
            {
                list.Add(rng.C(0.5f) ? new TopPlane(h, 0f, 0f) : main);
                int chips = rng.C(0.35f) ? 2 : 1;
                for (int c = 0; c < chips; c++)
                {
                    Vector2 v = poly[rng.I(poly.Count)];
                    float len = Mathf.Max(0.001f, v.magnitude);
                    Vector2 dir = v / len;
                    float rc = len * rng.R(0.25f, 0.75f);
                    float s2 = Mathf.Tan(rng.R(32f, 62f) * Mathf.Deg2Rad);
                    list.Add(new TopPlane(h + s2 * rc, -s2 * dir.x, -s2 * dir.y));
                }
            }
        }
        float minTop = float.MaxValue;
        foreach (var q in poly) { float m = float.MaxValue; foreach (var pl in list) m = Mathf.Min(m, pl.At(q.x, q.y)); minTop = Mathf.Min(minTop, m); }
        if (minTop < 0.03f)
        {
            float add = 0.03f - minTop;
            for (int i = 0; i < list.Count; i++) { var pl = list[i]; pl.a += add; list[i] = pl; }
        }
        return list.ToArray();
    }

    static List<Vector2> RegularPoly(int n, float r, Rng rng, float jitter)
    {
        var res = new List<Vector2>();
        float a0 = rng.R(0f, 6.2832f);
        for (int i = 0; i < n; i++)
        {
            float a = a0 + (i + rng.R(-jitter, jitter) * 0.5f) * 6.2832f / n;
            float rr = r * (1f + rng.R(-jitter, jitter));
            res.Add(new Vector2(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr));
        }
        return res;
    }

    // ------------------------------------------------------------------ pieces and mesh accumulation

    class ColSpec { public Vector3 center; public Vector3 size; }

    class Piece
    {
        public List<Face> faces;
        public Vector3 origin;
        public Quaternion rot = Quaternion.identity;
        public float tint = 0.8f;
        public float hue;
        public Vector2 pos;
        public float topY;
        public ColSpec col;
        public HeightGrid grid;
        public int kind; // 0 column, 1 block, 2 rubble
        public CornerStyle style;
        public Vector2 dir; public float len, elev;
    }

    class HeightGrid
    {
        readonly Vector2 o; readonly float cs; readonly int w, h; readonly float[] H;
        public HeightGrid(Vector2 min, Vector2 max, float cs)
        {
            o = min - new Vector2(0.3f, 0.3f); this.cs = cs;
            w = Mathf.CeilToInt((max.x - min.x + 0.6f) / cs) + 1; h = Mathf.CeilToInt((max.y - min.y + 0.6f) / cs) + 1;
            H = new float[w * h];
        }
        public void Splat(Vector2 p, float r, float height)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt((p.x - r - o.x) / cs)), x1 = Mathf.Min(w - 1, Mathf.FloorToInt((p.x + r - o.x) / cs));
            int z0 = Mathf.Max(0, Mathf.FloorToInt((p.y - r - o.y) / cs)), z1 = Mathf.Min(h - 1, Mathf.FloorToInt((p.y + r - o.y) / cs));
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    float cx = o.x + (x + 0.5f) * cs - p.x, cz = o.y + (z + 0.5f) * cs - p.y;
                    if (cx * cx + cz * cz <= r * r && H[z * w + x] < height) H[z * w + x] = height;
                }
        }
        public float At(Vector2 p)
        {
            int x = Mathf.FloorToInt((p.x - o.x) / cs), z = Mathf.FloorToInt((p.y - o.y) / cs);
            if (x < 0 || z < 0 || x >= w || z >= h) return 0f;
            return H[z * w + x];
        }
    }

    struct Vtx
    {
        public Vector3 pos;
        public sbyte nx, ny, nz, nw;
        public sbyte tx, ty, tz, tw;
        public Color32 col;
        public Vector2 uv;
    }

    class MeshAcc
    {
        public List<Vtx> v = new List<Vtx>();
        public List<int> tri = new List<int>();
    }

    static sbyte SN(float f) { return (sbyte)Mathf.Clamp(Mathf.RoundToInt(f * 127f), -127, 127); }

    static float Occlusion(HeightGrid grid, Vector3 pw, Vector3 n)
    {
        if (grid == null) return 0f;
        float yl = pw.y - GroundY, occ = 0f; int cnt = 0;
        Vector2 xz = new Vector2(pw.x, pw.z);
        if (n.y > 0.6f)
        {
            for (int k = 0; k < 8; k++)
            {
                float a = k * 0.7854f, r = (k & 1) == 0 ? 0.14f : 0.3f;
                float hh = grid.At(xz + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
                occ += Mathf.Clamp01((hh - yl - 0.04f) / 0.5f); cnt++;
            }
        }
        else
        {
            Vector2 nh = new Vector2(n.x, n.z);
            if (nh.sqrMagnitude < 1e-6f) return 0f;
            nh.Normalize();
            Vector2 tg = new Vector2(-nh.y, nh.x);
            float[] ds = { 0.06f, 0.18f, 0.34f };
            float[] ls = { -0.14f, 0f, 0.14f };
            foreach (float d in ds)
                foreach (float l in ls)
                {
                    float hh = grid.At(xz + nh * d + tg * l);
                    occ += Mathf.Clamp01((hh - yl - 0.03f) / 0.5f); cnt++;
                }
        }
        return occ / cnt;
    }

    static void Emit(MeshAcc m, Piece pc, Vector3 chunkOrigin)
    {
        foreach (var f in pc.faces)
        {
            int cnt = f.p.Length;
            var w = new Vector3[cnt];
            for (int i = 0; i < cnt; i++) w[i] = pc.origin + pc.rot * f.p[i];
            Vector3 hintW = pc.rot * f.hint;
            Vector3 nn = Vector3.zero;
            for (int i = 0; i < cnt; i++)
            {
                Vector3 a = w[i], b = w[(i + 1) % cnt];
                nn.x += (a.y - b.y) * (a.z + b.z); nn.y += (a.z - b.z) * (a.x + b.x); nn.z += (a.x - b.x) * (a.y + b.y);
            }
            if (nn.sqrMagnitude < 1e-14f) continue;
            bool rev = Vector3.Dot(nn, hintW) < 0f;
            Vector3 n = (rev ? -nn : nn).normalized;
            var order = new int[cnt];
            for (int i = 0; i < cnt; i++) order[i] = rev ? cnt - 1 - i : i;

            // tangent from the first triangle with a usable uv area
            Vector3 T = Vector3.zero, Bt = Vector3.zero; bool found = false;
            for (int i = 1; i < cnt - 1 && !found; i++)
            {
                int i0 = order[0], i1 = order[i], i2 = order[i + 1];
                Vector3 dp1 = w[i1] - w[i0], dp2 = w[i2] - w[i0];
                Vector2 du1 = f.uv[i1] - f.uv[i0], du2 = f.uv[i2] - f.uv[i0];
                float det = du1.x * du2.y - du2.x * du1.y;
                if (Mathf.Abs(det) < 1e-9f) continue;
                T = (dp1 * du2.y - dp2 * du1.y) / det;
                Bt = (dp2 * du1.x - dp1 * du2.x) / det;
                found = true;
            }
            if (!found) { T = Vector3.Cross(Vector3.up, n); if (T.sqrMagnitude < 1e-6f) T = Vector3.right; Bt = Vector3.Cross(n, T); }
            Vector3 Traw = T;
            T = (T - n * Vector3.Dot(n, T)).normalized;
            float sgn = Vector3.Dot(Vector3.Cross(n, T), Bt) < 0f ? -1f : 1f;

            float dust = f.kind == 1 ? Smooth(0.5f, 0.9f, n.y) : 0f;
            float faceVar = Mathf.Lerp(0.84f, 1.1f, Hash(Mathf.RoundToInt(w[0].x * 1000f), Mathf.RoundToInt(w[0].z * 1000f + w[0].y * 377f)));
            int baseIndex = m.v.Count;
            for (int i = 0; i < cnt; i++)
            {
                int k = order[i];
                Vector3 pw = w[k];
                float yl = pw.y - GroundY;
                float occ = Occlusion(pc.grid, pw, n);
                float ao = (1f - 0.62f * occ) * Mathf.Lerp(0.5f, 1f, Smooth(0f, 0.25f, yl));
                float t = pc.tint * ao * faceVar;
                float r = t * (1f + 0.07f * pc.hue), g = t, bl = t * (1f - 0.07f * pc.hue);
                Vector3 nk = n, Tk = T;
                if (f.nrm != null)
                {
                    nk = (pc.rot * f.nrm[k]).normalized;
                    Tk = (Traw - nk * Vector3.Dot(nk, Traw)).normalized;
                }
                m.v.Add(new Vtx
                {
                    pos = pw - chunkOrigin,
                    nx = SN(nk.x), ny = SN(nk.y), nz = SN(nk.z), nw = 0,
                    tx = SN(Tk.x), ty = SN(Tk.y), tz = SN(Tk.z), tw = (sbyte)(sgn > 0f ? 127 : -127),
                    col = new Color32(B(r), B(g), B(bl), B(dust)),
                    uv = f.uv[k]
                });
            }
            for (int i = 1; i < cnt - 1; i++) { m.tri.Add(baseIndex); m.tri.Add(baseIndex + i); m.tri.Add(baseIndex + i + 1); }
        }
    }

    // ------------------------------------------------------------------ zones (keep clear)

    class Zone
    {
        public string name;
        public bool rect;
        public Vector2 a, b, mn, mx;
        public float r;
        public float Dist(Vector2 p)
        {
            if (rect)
            {
                float dx = Mathf.Max(Mathf.Max(mn.x - p.x, 0f), p.x - mx.x), dz = Mathf.Max(Mathf.Max(mn.y - p.y, 0f), p.y - mx.y);
                float o = Mathf.Sqrt(dx * dx + dz * dz);
                if (o > 0f) return o;
                return -Mathf.Min(Mathf.Min(p.x - mn.x, mx.x - p.x), Mathf.Min(p.y - mn.y, mx.y - p.y));
            }
            Vector2 ab = b - a; float t = ab.sqrMagnitude < 1e-8f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude - r;
        }
    }

    static Zone Circle(string n, float x, float z, float r) { return new Zone { name = n, a = new Vector2(x, z), b = new Vector2(x, z), r = r }; }
    static Zone Capsule(string n, Vector2 a, Vector2 b, float r) { return new Zone { name = n, a = a, b = b, r = r }; }
    static Zone Rect(string n, float x0, float z0, float x1, float z1, float margin)
    {
        return new Zone { name = n, rect = true, mn = new Vector2(x0 - margin, z0 - margin), mx = new Vector2(x1 + margin, z1 + margin) };
    }

    public static List<ZoneInfo> ZoneList() { var l = new List<ZoneInfo>(); foreach (var z in Zones()) l.Add(new ZoneInfo { name = z.name, rect = z.rect, a = z.a, b = z.b, r = z.r, mn = z.mn, mx = z.mx }); return l; }
    public class ZoneInfo { public string name; public bool rect; public Vector2 a, b, mn, mx; public float r; }

    static List<Zone> Zones()
    {
        var z = new List<Zone>();
        Vector2 mouth = new Vector2(17.47f, 11.32f), dir = new Vector2(-0.72f, 0.69f).normalized;
        z.Add(Circle("Ship", 17.7f, 11.1f, 3.15f));
        z.Add(Capsule("Ship corridor", mouth, mouth + dir * 4.2f, 0.95f));
        z.Add(Rect("Crystals", 13.86f, 11.03f, 18.29f, 14.84f, 0.3f));
        z.Add(Rect("Weighing Gate", 13.3f, 17.5f, 18.8f, 23.5f, 0.45f));
        z.Add(Capsule("Gate approach", new Vector2(16f, 14.2f), new Vector2(16f, 17.6f), 0.8f));
        z.Add(Rect("Lightwell", 5.5f, 10.38f, 11.82f, 15.34f, 0.15f));
        z.Add(Capsule("Lightwell lane", new Vector2(15.5f, 12.8f), new Vector2(11.8f, 12.8f), 0.8f));
        z.Add(Rect("Parkour", 21f, 12.9f, 23.74f, 14.44f, 0.5f));
        z.Add(Rect("East territory", 19.75f, 9.18f, 25.5f, 16.76f, 0.05f));
        z.Add(Rect("Red Pill patch", 25.0f, 9.18f, 26.1f, 12.0f, 0.05f));
        z.Add(Rect("Brute territory", 22.2f, 16.9f, 25.2f, 24.2f, 0.15f));
        z.Add(Rect("Skitter territory", 9.4f, 20.3f, 13f, 24.2f, 0.1f));
        z.Add(Circle("Red Pill spawn", 25.84f, 10.77f, 0.7f));
        z.Add(Circle("Brute spawn", 24.2f, 21f, 0.7f));
        z.Add(Circle("Skitter A", 11.2f, 22.6f, 0.6f));
        z.Add(Circle("Skitter B", 12.2f, 21.4f, 0.6f));
        z.Add(Circle("Oxygen canister", 24.6f, 23.2f, 0.7f));
        z.Add(Circle("Oxygen boost", 11.59f, 12.15f, 0.6f));
        z.Add(Circle("Ball", 16.44f, 13.84f, 0.4f));
        z.Add(Circle("Small rock S3", 13.2f, 4.2f, 0.55f));
        z.Add(Circle("Small rock S1", 16.6f, 6.6f, 0.55f));
        z.Add(Circle("Small rock S2", 20.3f, 7.7f, 0.55f));
        return z;
    }

    static bool Free(List<Zone> zones, Vector2 p, float rad)
    {
        foreach (var z in zones) if (z.Dist(p) < rad) return false;
        return true;
    }

    static bool FreeSeg(List<Zone> zones, Vector2 a, Vector2 b, float rad)
    {
        for (int i = 0; i <= 4; i++) if (!Free(zones, Vector2.Lerp(a, b, i / 4f), rad)) return false;
        return true;
    }

    // ------------------------------------------------------------------ fields (where rocks go)

    abstract class Field
    {
        public Vector2 min, max;
        public abstract bool Inside(Vector2 p);
        public abstract float SignedDist(Vector2 p);
        public abstract float EdgeDist(Vector2 p);
        public abstract Vector2 Outward(Vector2 p);
        public abstract Vector2[] Edge();
        public virtual float EdgeLength()
        {
            Vector2[] edge = Edge();
            float len = 0f;
            for (int i = 0; i < edge.Length - 1; i++) len += (edge[i + 1] - edge[i]).magnitude;
            return len;
        }
        public virtual Vector2 Sample(Rng rng, float margin) { return new Vector2(rng.R(min.x - margin, max.x + margin), rng.R(min.y - margin, max.y + margin)); }
        public virtual int Attempts(Style st, float margin, int maxAttempts)
        {
            float area = (max.x - min.x + 2f * margin) * (max.y - min.y + 2f * margin);
            return Mathf.Min(maxAttempts, Mathf.CeilToInt(area / (3.14159f * st.rFront * st.rFront) * 10f));
        }
        public virtual float HeightScale(Vector2 p) { return 1f; }
    }

    class Strip : Field
    {
        public Vector2[] front, back, poly;
        public Strip(Vector2[] front, Vector2[] back)
        {
            this.front = front; this.back = back;
            var l = new List<Vector2>(front);
            for (int i = back.Length - 1; i >= 0; i--) l.Add(back[i]);
            poly = l.ToArray();
            min = new Vector2(float.MaxValue, float.MaxValue); max = new Vector2(float.MinValue, float.MinValue);
            foreach (var p in poly) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
        }
        public override bool Inside(Vector2 p) { return BasaltMath.InPoly(poly, p); }
        public override float SignedDist(Vector2 p)
        {
            float best = float.MaxValue; Vector2 q;
            for (int i = 0; i < poly.Length; i++) best = Mathf.Min(best, BasaltMath.DistSeg(p, poly[i], poly[(i + 1) % poly.Length], out q));
            return BasaltMath.InPoly(poly, p) ? -best : best;
        }
        public override float EdgeDist(Vector2 p) { Vector2 q; return BasaltMath.DistLine(front, p, out q); }
        public override Vector2 Outward(Vector2 p)
        {
            Vector2 q; BasaltMath.DistLine(front, p, out q);
            Vector2 d = q - p;
            if (!BasaltMath.InPoly(poly, p)) d = -d;
            return d.sqrMagnitude < 1e-8f ? Vector2.up : d.normalized;
        }
        public override Vector2[] Edge() { return front; }
    }

    class Blob : Field
    {
        public Vector2 c; public float rx, rz, rot;
        public Blob(Vector2 c, float rx, float rz, float rotDeg)
        {
            this.c = c; this.rx = rx; this.rz = rz; rot = rotDeg * Mathf.Deg2Rad;
            float m = Mathf.Max(rx, rz);
            min = c - new Vector2(m, m); max = c + new Vector2(m, m);
        }
        float Rho(Vector2 p)
        {
            Vector2 d = p - c; float cs = Mathf.Cos(rot), sn = Mathf.Sin(rot);
            float x = (d.x * cs + d.y * sn) / rx, z = (-d.x * sn + d.y * cs) / rz;
            return Mathf.Sqrt(x * x + z * z);
        }
        public override bool Inside(Vector2 p) { return Rho(p) < 1f; }
        public override float SignedDist(Vector2 p) { return (Rho(p) - 1f) * Mathf.Min(rx, rz); }
        public override float EdgeDist(Vector2 p) { return Mathf.Max(0f, (1f - Rho(p)) * (rx + rz) * 0.5f); }
        public override Vector2 Outward(Vector2 p) { Vector2 d = p - c; return d.sqrMagnitude < 1e-8f ? Vector2.up : d.normalized; }
        public override Vector2[] Edge()
        {
            var l = new Vector2[17];
            for (int i = 0; i <= 16; i++)
            {
                float a = i / 16f * 6.2832f; float x = Mathf.Cos(a) * rx, z = Mathf.Sin(a) * rz;
                l[i] = c + new Vector2(x * Mathf.Cos(rot) - z * Mathf.Sin(rot), x * Mathf.Sin(rot) + z * Mathf.Cos(rot));
            }
            return l;
        }
    }

    class Style
    {
        public float rFront = 0.075f, rBack = 0.15f;
        public float hFront = 0.16f, hBack = 1.85f;
        public float rise = 1.5f;
        public float pFlat = 0.2f, pSlant = 0.4f, maxTilt = 24f;
        public float pLean = 0.45f, leanMax = 13f;
        public float pSnap = 0.2f, pSpire = 0.06f;
        public float pBig = 0.12f, bigScale = 2.0f;
        public float rubblePerUnit = 12f, blocksPerUnit = 1.0f;
        public bool colliders = true;
        public bool props = true;
        public float minH = 0.06f;
    }

    class Job
    {
        public string name, kind;
        public Field field;
        public Style st;
        public int seed;
        public int axis = -1;
        public float chunk = 2.6f;
        public float tile;
        public CornerStyle style;
    }

    static Vector2[] V(params float[] xz)
    {
        var r = new Vector2[xz.Length / 2];
        for (int i = 0; i < r.Length; i++) r[i] = new Vector2(xz[i * 2], xz[i * 2 + 1]);
        return r;
    }

    static Strip WallStrip(int axis, Vector2[] front, Vector2[] back) { return new Strip(MapSize.Edge(axis, front), MapSize.Edge(axis, back)); }

    static void AddWallJobs(List<Job> jobs, ref int seed)
    {
        // inner walls, in front of the existing mountains
        var wall = new Style();
        jobs.Add(new Job
        {
            name = "South Wall", kind = "wall", seed = seed++, axis = 0, st = wall,
            field = WallStrip(0, 
                V(5.2f, 4.0f, 6.6f, 3.6f, 8.2f, 4.3f, 9.3f, 5.8f, 10.6f, 6.9f, 12.0f, 6.3f, 12.8f, 4.6f, 14.0f, 3.7f, 15.6f, 4.2f, 16.9f, 5.2f, 17.5f, 6.5f, 18.8f, 7.0f, 19.9f, 6.2f, 20.4f, 4.7f, 21.3f, 5.9f, 22.4f, 7.3f, 23.6f, 6.4f, 24.3f, 4.5f, 25.6f, 4.0f, 26.9f, 4.0f),
                V(5.2f, 1.8f, 26.9f, 1.8f))
        });
        jobs.Add(new Job
        {
            name = "East Wall", kind = "wall", seed = seed++, axis = 1, st = wall,
            field = WallStrip(1, 
                V(24.8f, 4.0f, 25.0f, 6.0f, 24.6f, 8.0f, 25.0f, 9.4f, 26.2f, 10.0f, 26.2f, 12.2f, 25.3f, 12.6f, 25.3f, 16.4f, 25.2f, 17.4f, 25.2f, 19.5f, 25.2f, 21.0f, 25.2f, 22.5f, 25.0f, 23.8f, 25.0f, 24.2f),
                V(26.95f, 4.0f, 26.95f, 24.2f))
        });
        jobs.Add(new Job
        {
            name = "West Wall", kind = "wall", seed = seed++, axis = 1, st = wall,
            field = WallStrip(1, 
                V(7.0f, 2.8f, 6.5f, 5.0f, 7.0f, 7.0f, 6.4f, 9.0f, 6.0f, 10.0f, 6.3f, 15.8f, 6.6f, 17.5f, 7.0f, 19.5f, 6.5f, 21.5f, 7.0f, 23.0f, 6.8f, 24.2f),
                V(5.15f, 2.8f, 5.15f, 24.2f))
        });
        jobs.Add(new Job
        {
            name = "North Wall West", kind = "wall", seed = seed++, axis = 0, st = wall,
            field = WallStrip(0, V(6.8f, 24.2f, 7.4f, 22.6f, 8.6f, 23.4f, 9.2f, 24.2f), V(6.8f, 24.28f, 9.2f, 24.28f))
        });
        jobs.Add(new Job
        {
            name = "North Wall East", kind = "wall", seed = seed++, axis = 0, st = wall,
            field = WallStrip(0, V(19.3f, 24.2f, 19.8f, 23.2f, 21.0f, 22.4f, 21.8f, 23.4f, 22.0f, 24.2f), V(19.3f, 24.28f, 22.0f, 24.28f))
        });
    }

    static List<Job> Jobs()
    {
        var jobs = new List<Job>();
        int seed = 100;
        AddWallJobs(jobs, ref seed);

        // backdrop walls outside the playable rectangle (no colliders)
        var back = new Style { pBig = 0.2f, bigScale = 1.7f, rFront = 0.17f, rBack = 0.32f, hFront = 1.0f, hBack = 2.2f, rise = 1.2f, pSnap = 0.05f, pLean = 0.2f, colliders = false, props = false };
        jobs.Add(new Job { name = "Backdrop North", kind = "backdrop", seed = seed++, axis = 0, st = back, chunk = 3.2f, field = WallStrip(0, V(3.0f, 24.5f, 29.3f, 24.5f), V(3.0f, 26.4f, 29.3f, 26.4f)) });
        jobs.Add(new Job { name = "Backdrop South", kind = "backdrop", seed = seed++, axis = 0, st = back, chunk = 3.2f, field = WallStrip(0, V(29.3f, 1.55f, 3.0f, 1.55f), V(29.3f, -0.35f, 3.0f, -0.35f)) });
        jobs.Add(new Job { name = "Backdrop West", kind = "backdrop", seed = seed++, axis = 1, st = back, chunk = 3.2f, field = WallStrip(1, V(4.95f, 1.6f, 4.95f, 24.45f), V(3.0f, 1.6f, 3.0f, 24.45f)) });
        jobs.Add(new Job { name = "Backdrop East", kind = "backdrop", seed = seed++, axis = 1, st = back, chunk = 3.2f, field = WallStrip(1, V(27.3f, 24.45f, 27.3f, 1.6f), V(29.3f, 24.45f, 29.3f, 1.6f)) });

        // interior mounds, spires and low debris fields
        var mound = new Style { rFront = 0.085f, rBack = 0.17f, hFront = 0.3f, hBack = 1.45f, rise = 0.8f, blocksPerUnit = 0.9f, rubblePerUnit = 14f };
        jobs.Add(new Job { name = "Mound A", kind = "mound", seed = seed++, st = mound, field = new Blob(new Vector2(8.2f, 8.0f), 1.0f, 0.8f, 20f) });
        jobs.Add(new Job { name = "Mound B", kind = "mound", seed = seed++, st = mound, field = new Blob(new Vector2(13.6f, 9.0f), 0.9f, 0.7f, -25f) });
        jobs.Add(new Job { name = "Mound C", kind = "mound", seed = seed++, st = mound, field = new Blob(new Vector2(8.4f, 18.2f), 1.0f, 0.8f, 30f) });
        jobs.Add(new Job { name = "Mound E", kind = "mound", seed = seed++, st = mound, field = new Blob(new Vector2(15.2f, 7.0f), 0.7f, 0.5f, 0f) });
        var spire = new Style { pBig = 0f, bigScale = 1f, rFront = 0.07f, rBack = 0.1f, hFront = 0.7f, hBack = 1.7f, rise = 0.3f, pSnap = 0.05f, blocksPerUnit = 1.2f, rubblePerUnit = 16f };
        jobs.Add(new Job { name = "Spires A", kind = "spires", seed = seed++, st = spire, field = new Blob(new Vector2(11.2f, 9.3f), 0.5f, 0.45f, 0f) });
        jobs.Add(new Job { name = "Spires B", kind = "spires", seed = seed++, st = spire, field = new Blob(new Vector2(21.9f, 8.3f), 0.5f, 0.45f, 0f) });
        jobs.Add(new Job { name = "Spires C", kind = "spires", seed = seed++, st = spire, field = new Blob(new Vector2(15.9f, 7.9f), 0.45f, 0.4f, 0f) });
        jobs.Add(new Job { name = "Spires D", kind = "spires", seed = seed++, st = spire, field = new Blob(new Vector2(24.0f, 7.6f), 0.5f, 0.45f, 0f) });
        var stubs = new Style { pBig = 0f, bigScale = 1f, rFront = 0.06f, rBack = 0.1f, hFront = 0.08f, hBack = 0.38f, rise = 0.5f, pSnap = 0.3f, pLean = 0.5f, leanMax = 16f, maxTilt = 30f, blocksPerUnit = 1.4f, rubblePerUnit = 18f };
        var spots = new[] { new Vector2(9.8f, 8.7f), new Vector2(19.2f, 8.4f), new Vector2(14.2f, 6.1f), new Vector2(7.0f, 16.2f), new Vector2(12.6f, 10.2f) };
        for (int i = 0; i < spots.Length; i++)
            jobs.Add(new Job { name = "Debris " + (char)('A' + i), kind = "debris", seed = seed++, st = stubs, field = new Blob(spots[i], 0.7f, 0.55f, i * 37f) });
        AddMazeJob(jobs, seed++);
        return jobs;
    }

    // ------------------------------------------------------------------ cells (weighted voronoi)

    class Site
    {
        public Vector2 p; public float r; public bool ghost, removed, exposed;
        public List<Vector2> cell; public List<int> nbr = new List<int>(); public int idx;
        public float h;
    }

    static readonly float[] StepLevels = { 0.5f, 0.7f, 0.85f, 1.0f, 1.15f, 1.3f };

    static List<Site> Scatter(Field f, Rng rng, Style st, float rMax, int maxAttempts)
    {
        var sites = new List<Site>();
        float margin = rMax * 1.7f;
        float cs = rMax * 2.4f;
        Vector2 o = f.min - new Vector2(margin, margin);
        int gw = Mathf.CeilToInt((f.max.x - f.min.x + 2f * margin) / cs) + 1, gh = Mathf.CeilToInt((f.max.y - f.min.y + 2f * margin) / cs) + 1;
        var grid = new List<int>[gw * gh];
        int attempts = f.Attempts(st, margin, maxAttempts);
        for (int a = 0; a < attempts; a++)
        {
            Vector2 p = f.Sample(rng, margin);
            float sd = f.SignedDist(p);
            if (sd > margin) continue;
            float prof = Mathf.Clamp01(f.EdgeDist(p) / st.rise);
            if (sd > 0f) prof = 0f;
            float r = Mathf.Lerp(st.rFront, st.rBack, prof) * rng.R(0.85f, 1.15f);
            if (prof > 0.45f && rng.C(st.pBig)) r *= rng.R(1.4f, st.bigScale);
            int gx = Mathf.FloorToInt((p.x - o.x) / cs), gz = Mathf.FloorToInt((p.y - o.y) / cs);
            bool ok = true;
            for (int dz = -1; dz <= 1 && ok; dz++)
                for (int dx = -1; dx <= 1 && ok; dx++)
                {
                    int x = gx + dx, z = gz + dz;
                    if (x < 0 || z < 0 || x >= gw || z >= gh) continue;
                    var cell = grid[z * gw + x];
                    if (cell == null) continue;
                    foreach (int i in cell) if ((sites[i].p - p).magnitude < (r + sites[i].r) * 0.95f) { ok = false; break; }
                }
            if (!ok) continue;
            var s = new Site { p = p, r = r, ghost = !f.Inside(p), idx = sites.Count };
            sites.Add(s);
            int gi = gz * gw + gx;
            if (gi >= 0 && gi < grid.Length) { if (grid[gi] == null) grid[gi] = new List<int>(); grid[gi].Add(s.idx); }
        }
        return sites;
    }

    static void BuildCells(List<Site> sites, float rMax)
    {
        float cs = rMax * 3f;
        Vector2 mn = new Vector2(float.MaxValue, float.MaxValue), mx = new Vector2(float.MinValue, float.MinValue);
        foreach (var s in sites) { mn = Vector2.Min(mn, s.p); mx = Vector2.Max(mx, s.p); }
        int gw = Mathf.CeilToInt((mx.x - mn.x) / cs) + 2, gh = Mathf.CeilToInt((mx.y - mn.y) / cs) + 2;
        var grid = new List<int>[gw * gh];
        foreach (var s in sites)
        {
            int gi = Mathf.FloorToInt((s.p.y - mn.y) / cs) * gw + Mathf.FloorToInt((s.p.x - mn.x) / cs);
            if (grid[gi] == null) grid[gi] = new List<int>();
            grid[gi].Add(s.idx);
        }
        foreach (var s in sites)
        {
            if (s.ghost) continue;
            float half = s.r * 2.6f;
            var cell = new List<Vector2> { new Vector2(-half, -half), new Vector2(half, -half), new Vector2(half, half), new Vector2(-half, half) };
            int gx = Mathf.FloorToInt((s.p.x - mn.x) / cs), gz = Mathf.FloorToInt((s.p.y - mn.y) / cs);
            var near = new List<Site>();
            for (int dz = -2; dz <= 2; dz++)
                for (int dx = -2; dx <= 2; dx++)
                {
                    int x = gx + dx, z = gz + dz;
                    if (x < 0 || z < 0 || x >= gw || z >= gh || grid[z * gw + x] == null) continue;
                    foreach (int i in grid[z * gw + x]) if (i != s.idx && (sites[i].p - s.p).magnitude < (s.r + sites[i].r) * 2.8f) near.Add(sites[i]);
                }
            near.Sort((a, b) => (a.p - s.p).sqrMagnitude.CompareTo((b.p - s.p).sqrMagnitude));
            foreach (var nb in near)
            {
                Vector2 d = nb.p - s.p;
                float A = 2f * d.x, Bc = 2f * d.y, C = -(d.sqrMagnitude + s.r * s.r - nb.r * nb.r);
                bool all = true;
                foreach (var c in cell) if (A * c.x + Bc * c.y + C > 0f) { all = false; break; }
                if (all) continue;
                cell = Clip(cell, A, Bc, C);
                s.nbr.Add(nb.idx);
                if (cell.Count < 3) break;
            }
            if (cell.Count < 3) { s.removed = true; continue; }
            while (cell.Count > 6)
            {
                int best = 0; float bl = float.MaxValue;
                for (int i = 0; i < cell.Count; i++) { float l = (cell[(i + 1) % cell.Count] - cell[i]).sqrMagnitude; if (l < bl) { bl = l; best = i; } }
                int j = (best + 1) % cell.Count;
                cell[best] = (cell[best] + cell[j]) * 0.5f;
                cell.RemoveAt(j);
            }
            for (int i = 0; i < cell.Count; i++) cell[i] *= 0.97f;
            if (PolyArea(cell) < 0.0015f) { s.removed = true; continue; }
            s.cell = cell;
        }
    }

    // ------------------------------------------------------------------ building a field into chunks

    class Chunk
    {
        public string name, kind;
        public CornerStyle style;
        public List<Piece> pieces = new List<Piece>();
        public Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
        public float maxH;
        public void Add(Piece p)
        {
            pieces.Add(p);
            min = Vector2.Min(min, p.pos); max = Vector2.Max(max, p.pos);
            maxH = Mathf.Max(maxH, p.topY);
        }
    }

    static List<Chunk> BuildJob(Job job, List<Zone> zones, StringBuilder log)
    {
        var rng = new Rng(job.seed);
        var st = job.st;
        var f = job.field;
        float rMax = st.rBack * 1.15f * st.bigScale;
        var sites = Scatter(f, rng, st, rMax, 90000);
        BuildCells(sites, rMax);

        var grid = new HeightGrid(f.min, f.max, 0.1f);
        var chunks = new Dictionary<long, Chunk>();
        if (f is Blob) job.style = MapCorners.At(((Blob)f).c);
        int cols = 0;

        // pass 1: heights, zone rejection
        foreach (var s in sites)
        {
            if (s.ghost || s.removed) continue;
            bool blocked = false;
            foreach (var c in s.cell) if (!Free(zones, s.p + c, 0f)) { blocked = true; break; }
            if (!blocked && !Free(zones, s.p, 0f)) blocked = true;
            if (blocked) { s.removed = true; continue; }
            float prof = Mathf.Clamp01(f.EdgeDist(s.p) / st.rise);
            float hb = Mathf.Lerp(st.hFront, st.hBack, Mathf.Pow(Smooth(0f, 1f, prof), 1.2f));
            hb *= 0.75f + 0.5f * Mathf.PerlinNoise(s.p.x * 1.6f + job.seed, s.p.y * 1.6f);
            hb *= f.HeightScale(s.p);
            float h = hb * StepLevels[rng.I(StepLevels.Length)] * rng.R(0.93f, 1.07f);
            if (rng.C(st.pSnap * (1.25f - prof))) h *= rng.R(0.25f, 0.6f);
            else if (prof > 0.35f && rng.C(st.pSpire)) h *= rng.R(1.2f, 1.45f);
            s.h = Mathf.Clamp(h, st.minH, 2.4f);
            grid.Splat(s.p, s.r * 0.95f, s.h);
        }

        // exposure for colliders: next to missing neighbours, plus one more ring
        if (st.colliders || st.props)
        {
            foreach (var s in sites)
            {
                if (s.ghost || s.removed) continue;
                if (s.nbr.Count < 3) s.exposed = true;
                foreach (int j in s.nbr) if (sites[j].ghost || sites[j].removed) { s.exposed = true; break; }
            }
            var ring = new List<Site>();
            foreach (var s in sites)
                if (s.exposed) foreach (int j in s.nbr) if (!sites[j].ghost && !sites[j].removed && !sites[j].exposed) ring.Add(sites[j]);
            foreach (var s in ring) s.exposed = true;
        }

        // pass 2: column pieces
        var exposedSites = new List<Site>();
        foreach (var s in sites)
        {
            if (s.ghost || s.removed) continue;
            float prof = Mathf.Clamp01(f.EdgeDist(s.p) / st.rise);
            Vector2 outv = f.Outward(s.p);
            float lean = 0f, az = rng.R(0f, 6.2832f);
            if (rng.C(st.pLean)) { lean = rng.R(3f, st.leanMax); az = Mathf.Atan2(outv.y, outv.x) + rng.R(-0.7f, 0.7f); }
            else lean = rng.R(0f, 1.5f);
            Vector2 lv = new Vector2(Mathf.Cos(az), Mathf.Sin(az));
            if (lean > 1.5f && !Free(zones, s.p + lv * (s.h * Mathf.Sin(lean * Mathf.Deg2Rad)), 0f)) lean = 0f;

            var poly = new List<Vector2>(s.cell);
            if (PolyArea(poly) < 0f) poly.Reverse();
            var tops = MakeTops(poly, s.h, rng, st.pFlat, st.pSlant, st.maxTilt);
            var bottom = new TopPlane(-0.06f, 0f, 0f);
            var faces = Prism(poly, tops, bottom, false, rng, rng.F());
            if (faces.Count == 0) continue;
            var style = StyleFor(job, s.p);
            if (style != CornerStyle.Basalt) faces = MetalColumn(style, poly, s.h, job, s.idx);

            var pc = new Piece
            {
                faces = faces, style = style,
                origin = new Vector3(s.p.x, GroundY, s.p.y),
                rot = Quaternion.FromToRotation(Vector3.up, new Vector3(Mathf.Sin(lean * Mathf.Deg2Rad) * lv.x, Mathf.Cos(lean * Mathf.Deg2Rad), Mathf.Sin(lean * Mathf.Deg2Rad) * lv.y)),
                tint = rng.R(0.62f, 1f) * Mathf.Lerp(1f, 0.82f, prof),
                hue = rng.R(-1f, 1f),
                pos = s.p, grid = grid, kind = 0
            };
            if (style != CornerStyle.Basalt) pc.tint = MetalTint(pc.tint);
            float maxTop = 0f;
            foreach (var q in poly) foreach (var pl in tops) maxTop = Mathf.Max(maxTop, pl.At(q.x, q.y));
            float minTop = float.MaxValue;
            foreach (var q in poly) { float m = float.MaxValue; foreach (var pl in tops) m = Mathf.Min(m, pl.At(q.x, q.y)); minTop = Mathf.Min(minTop, m); }
            pc.topY = minTop;
            if (st.colliders && s.exposed && minTop > 0.05f)
            {
                Vector2 mn = new Vector2(float.MaxValue, float.MaxValue), mx = new Vector2(float.MinValue, float.MinValue);
                foreach (var q in poly) { mn = Vector2.Min(mn, q); mx = Vector2.Max(mx, q); }
                float top = Mathf.Max(minTop, 0.09f);
                pc.col = new ColSpec { center = new Vector3((mn.x + mx.x) * 0.5f, (top - 0.05f) * 0.5f, (mn.y + mx.y) * 0.5f), size = new Vector3((mx.x - mn.x) * 0.92f, top + 0.05f, (mx.y - mn.y) * 0.92f) };
            }
            if (s.exposed) exposedSites.Add(s);
            cols++;
            AddToChunk(chunks, job, pc);
        }

        // fallen blocks and rubble
        int blocks = 0, rubble = 0;
        if (st.props && exposedSites.Count > 0)
        {
            Vector2[] edge = f.Edge();
            float len = f.EdgeLength();
            int nBlocks = Mathf.RoundToInt(len * st.blocksPerUnit), nRub = Mathf.RoundToInt(len * st.rubblePerUnit);
            for (int i = 0; i < nBlocks; i++)
            {
                Piece b = MakeBlock(job, f, edge, len, rng, zones, grid);
                if (b != null) { AddToChunk(chunks, job, b); blocks++; }
            }
            for (int i = 0; i < nRub; i++)
            {
                var s = exposedSites[rng.I(exposedSites.Count)];
                Vector2 outv = f.Outward(s.p), perp = new Vector2(-outv.y, outv.x);
                Vector2 p = s.p + outv * (s.r * 1.1f + rng.R(0f, 0.4f) * rng.F()) + perp * rng.R(-0.2f, 0.2f);
                if (!Free(zones, p, 0.05f) || grid.At(p) > 0.01f) continue;
                AddToChunk(chunks, job, MakeRubble(p, rng, grid, StyleFor(job, p)));
                rubble++;
            }
        }
        var list = new List<Chunk>();
        var keys = new List<long>(chunks.Keys); keys.Sort();
        int n = -1; long lastCell = long.MinValue;
        foreach (long k in keys)
        {
            long cell = k >> 2;
            if (cell != lastCell) { n++; lastCell = cell; }
            var ch = chunks[k];
            ch.name = job.name + (ch.style == CornerStyle.Basalt ? "" : " " + ch.style) + " " + n.ToString("00");
            ch.kind = job.kind;
            list.Add(ch);
        }
        log.AppendLine(job.name + ": sites " + sites.Count + " columns " + cols + " blocks " + blocks + " rubble " + rubble + " chunks " + list.Count);
        return list;
    }

    static void AddToChunk(Dictionary<long, Chunk> chunks, Job job, Piece pc)
    {
        int key = 0;
        if (job.axis >= 0) key = Mathf.FloorToInt((job.axis == 0 ? pc.pos.x : pc.pos.y) / job.chunk);
        else if (job.tile > 0f) key = (Mathf.FloorToInt(pc.pos.x / job.tile) + 512) * 1024 + Mathf.FloorToInt(pc.pos.y / job.tile) + 512;
        long ck = (long)key * 4 + (int)pc.style;
        Chunk ch;
        if (!chunks.TryGetValue(ck, out ch)) { ch = new Chunk { style = pc.style }; chunks[ck] = ch; }
        ch.Add(pc);
    }

    static Piece MakeRubble(Vector2 p, Rng rng, HeightGrid grid, CornerStyle style)
    {
        int n = 4 + rng.I(3);
        float rr = Mathf.Lerp(0.012f, 0.06f, Mathf.Pow(rng.F(), 2f));
        var poly = RegularPoly(n, rr, rng, 0.3f);
        float h = rr * rng.R(0.5f, 1.3f);
        var tops = MakeTops(poly, h, rng, 0.2f, 0.6f, 35f);
        var faces = Prism(poly, tops, new TopPlane(-rr * 0.6f, 0f, 0f), false, rng, rng.F());
        if (style != CornerStyle.Basalt) faces = MetalRubble(style, rr, h, p);
        var pc = new Piece
        {
            faces = faces, style = style, origin = new Vector3(p.x, GroundY + rr * 0.1f, p.y), rot = Quaternion.Euler(rng.R(-25f, 25f), rng.R(0f, 360f), rng.R(-25f, 25f)),
            tint = rng.R(0.55f, 1f), hue = rng.R(-1f, 1f), pos = p, topY = h, grid = grid, kind = 2
        };
        if (style != CornerStyle.Basalt) pc.tint = MetalTint(pc.tint);
        return pc;
    }

    static Piece MakeBlock(Job job, Field f, Vector2[] edge, float edgeLen, Rng rng, List<Zone> zones, HeightGrid grid)
    {
        // a point on the walkable edge
        float t = rng.F() * edgeLen, acc = 0f; Vector2 e = edge[0], tg = Vector2.right;
        for (int i = 0; i < edge.Length - 1; i++)
        {
            float l = (edge[i + 1] - edge[i]).magnitude;
            if (acc + l >= t) { tg = (edge[i + 1] - edge[i]).normalized; e = edge[i] + tg * (t - acc); break; }
            acc += l;
        }
        Vector2 nrm = new Vector2(-tg.y, tg.x);
        if (f.Inside(e + nrm * 0.15f)) nrm = -nrm;

        float r = rng.R(0.06f, 0.16f), L = rng.R(0.35f, 1.1f);
        bool chunky = rng.C(0.4f);
        if (chunky) { r = rng.R(0.04f, 0.09f); L = rng.R(0.1f, 0.3f); }
        int sides = rng.C(0.65f) ? 6 : (rng.C(0.85f) ? 4 : 5);
        bool lean = !chunky && rng.C(0.45f);
        float elev = lean ? rng.R(54f, 70f) : (chunky ? rng.R(4f, 22f) : rng.R(2f, 11f));
        Vector2 dirH, foot;
        if (lean)
        {
            float ang = rng.R(-0.6f, 0.6f), cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
            Vector2 toWall = -nrm;
            dirH = new Vector2(toWall.x * cs - toWall.y * sn, toWall.x * sn + toWall.y * cs);
            foot = e + nrm * (L * Mathf.Cos(elev * Mathf.Deg2Rad) * 0.85f) + tg * rng.R(-0.2f, 0.2f);
        }
        else
        {
            float ang = rng.R(0f, 6.2832f);
            dirH = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
            foot = e + nrm * rng.R(0.2f, 1.0f) + tg * rng.R(-0.3f, 0.3f);
        }
        Vector2 tip = foot + dirH * (L * Mathf.Cos(elev * Mathf.Deg2Rad));
        if (!FreeSeg(zones, foot, tip, r + 0.05f)) return null;

        List<Vector2> poly;
        if (sides == 4)
        {
            float w = r * rng.R(0.8f, 1.3f), d = r * rng.R(0.7f, 1.2f);
            poly = new List<Vector2> { new Vector2(-w, -d), new Vector2(w, -d), new Vector2(w, d), new Vector2(-w, d) };
            for (int i = 0; i < 4; i++) poly[i] += new Vector2(rng.R(-0.12f, 0.12f), rng.R(-0.12f, 0.12f)) * r;
        }
        else poly = RegularPoly(sides, r, rng, 0.12f);
        if (PolyArea(poly) < 0f) poly.Reverse();
        var tops = MakeTops(poly, L, rng, 0.3f, 0.4f, 30f);
        float bs = Mathf.Tan(rng.R(0f, 28f) * Mathf.Deg2Rad), baz = rng.R(0f, 6.2832f);
        TopPlane bottom = rng.C(0.5f) ? new TopPlane(0f, 0f, 0f) : new TopPlane(0f, bs * Mathf.Cos(baz), bs * Mathf.Sin(baz));
        var faces = Prism(poly, tops, bottom, true, rng, rng.F());
        var style = StyleFor(job, foot);
        if (style != CornerStyle.Basalt) faces = MetalBlock(style, poly, r, L, foot);

        Vector3 axis = new Vector3(Mathf.Cos(elev * Mathf.Deg2Rad) * dirH.x, Mathf.Sin(elev * Mathf.Deg2Rad), Mathf.Cos(elev * Mathf.Deg2Rad) * dirH.y);
        Quaternion q = Quaternion.FromToRotation(Vector3.up, axis);
        // roll so the longest base edge faces down when the block lies low
        if (!lean)
        {
            int bi = 0; float bl = 0f;
            for (int i = 0; i < poly.Count; i++) { float l = (poly[(i + 1) % poly.Count] - poly[i]).magnitude; if (l > bl) { bl = l; bi = i; } }
            Vector2 em = (poly[bi] + poly[(bi + 1) % poly.Count]) * 0.5f, en = em.normalized;
            Vector3 faceN = q * new Vector3(en.x, 0f, en.y);
            Vector3 downProj = Vector3.ProjectOnPlane(Vector3.down, axis);
            if (downProj.sqrMagnitude > 1e-4f)
            {
                float roll = Vector3.SignedAngle(faceN, downProj, axis) + rng.R(-4f, 4f);
                q = Quaternion.AngleAxis(roll, axis) * q;
            }
        }
        else q = Quaternion.AngleAxis(rng.R(0f, 360f), axis) * q;

        float minY = float.MaxValue;
        foreach (var fc in faces) foreach (var pt in fc.p) minY = Mathf.Min(minY, (q * pt).y);
        var pc = new Piece
        {
            faces = faces, style = style, rot = q, origin = new Vector3(foot.x, GroundY - minY - 0.012f, foot.y),
            tint = rng.R(0.7f, 1f), hue = rng.R(-1f, 1f), pos = foot, topY = L * Mathf.Sin(elev * Mathf.Deg2Rad) + r, grid = grid, kind = 1, dir = dirH, len = L, elev = elev
        };
        Vector2 mn = new Vector2(float.MaxValue, float.MaxValue), mx = new Vector2(float.MinValue, float.MinValue);
        foreach (var qq in poly) { mn = Vector2.Min(mn, qq); mx = Vector2.Max(mx, qq); }
        pc.col = new ColSpec { center = new Vector3((mn.x + mx.x) * 0.5f, L * 0.5f, (mn.y + mx.y) * 0.5f), size = new Vector3((mx.x - mn.x) * 0.9f, L * 0.96f, (mx.y - mn.y) * 0.9f) };
        if (style != CornerStyle.Basalt) pc.tint = MetalTint(pc.tint);
        return pc;
    }

    // ------------------------------------------------------------------ scene construction

    static void SaveMesh(UnityEngine.Mesh mesh, string path)
    {
        bool done = false;
        try
        {
            var tmp = UnityEngine.Object.Instantiate(mesh);
            tmp.name = Path.GetFileNameWithoutExtension(path);
            UnityEditorInternal.InternalEditorUtility.SaveToSerializedFileAndForget(new UnityEngine.Object[] { tmp }, path, false);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            done = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path) != null;
        }
        catch (Exception) { done = false; }
        if (!done)
        {
            var existing = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
            if (existing != null) EditorUtility.CopySerialized(mesh, existing);
            else AssetDatabase.CreateAsset(mesh, path);
        }
    }

    static GameObject MakeChunkObject(Chunk ch, Transform parent, Material mat, StringBuilder log, ref int tris, ref int verts, ref int colliders)
    {
        Vector3 origin = new Vector3((ch.min.x + ch.max.x) * 0.5f, GroundY, (ch.min.y + ch.max.y) * 0.5f);
        var acc = new MeshAcc();
        foreach (var pc in ch.pieces) Emit(acc, pc, origin);
        if (acc.v.Count == 0) return null;

        var mesh = new UnityEngine.Mesh();
        mesh.name = ch.name.Replace(' ', '_');
        mesh.indexFormat = acc.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertexBufferParams(acc.v.Count,
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.SNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
        mesh.SetVertexBufferData(acc.v, 0, 0, acc.v.Count);
        mesh.SetIndexBufferParams(acc.tri.Count, mesh.indexFormat);
        if (mesh.indexFormat == IndexFormat.UInt16)
        {
            var idx = new ushort[acc.tri.Count];
            for (int i = 0; i < idx.Length; i++) idx[i] = (ushort)acc.tri[i];
            mesh.SetIndexBufferData(idx, 0, 0, idx.Length);
        }
        else mesh.SetIndexBufferData(acc.tri, 0, 0, acc.tri.Count);
        mesh.subMeshCount = 1;
        mesh.SetSubMesh(0, new SubMeshDescriptor(0, acc.tri.Count, MeshTopology.Triangles));
        mesh.RecalculateBounds();

        string path = Dir + "/Generated/" + mesh.name + ".asset";
        madeMeshes.Add(path);
        SaveMesh(mesh, path);
        var saved = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
        if (saved != null) { AssetDatabase.SetLabels(saved, new[] { Label }); mesh = saved; }

        var go = new GameObject(ch.name);
        go.transform.SetParent(parent, false);
        go.transform.position = origin;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ch.kind == "backdrop" ? ShadowCastingMode.Off : ShadowCastingMode.On;
        mr.receiveShadows = true;
        mr.lightProbeUsage = LightProbeUsage.Off;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);

        int cc = 0;
        foreach (var pc in ch.pieces)
        {
            if (pc.col == null) continue;
            Vector3 wp = pc.origin + pc.rot * pc.col.center;
            if (Quaternion.Angle(pc.rot, Quaternion.identity) < 3f)
            {
                var bc = go.AddComponent<BoxCollider>();
                bc.center = wp - origin; bc.size = pc.col.size;
            }
            else
            {
                var c = new GameObject("Col");
                c.transform.SetParent(go.transform, false);
                c.transform.position = wp; c.transform.rotation = pc.rot;
                var bc = c.AddComponent<BoxCollider>();
                bc.size = pc.col.size;
                GameObjectUtility.SetStaticEditorFlags(c, StaticEditorFlags.OccluderStatic);
            }
            cc++;
        }
        tris += acc.tri.Count / 3; verts += acc.v.Count; colliders += cc;
        return go;
    }

    // ------------------------------------------------------------------ layout export

    class OutCluster { public string name, kind; public float cx, cz, radius, maxHeight; public int pieces; }
    class OutBlock { public float x, z, len, yaw, elev; }

    static string LayoutJson(List<OutCluster> cl, List<OutBlock> blocks, List<Job> jobs)
    {
        var sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine("  \"groundY\": " + GroundY.ToString("0.###") + ",");
        sb.AppendLine("  \"note\": \"clusters are combined rock chunks; radius covers all rocks of the chunk; wallFronts are the walkable edge of each wall (rock bases sit along them)\",");
        sb.AppendLine("  \"clusters\": [");
        for (int i = 0; i < cl.Count; i++)
        {
            var c = cl[i];
            sb.AppendLine("    {\"name\": \"" + c.name + "\", \"kind\": \"" + c.kind + "\", \"x\": " + c.cx.ToString("0.##") + ", \"z\": " + c.cz.ToString("0.##") + ", \"radius\": " + c.radius.ToString("0.##") + ", \"maxHeight\": " + c.maxHeight.ToString("0.##") + "}" + (i < cl.Count - 1 ? "," : ""));
        }
        sb.AppendLine("  ],");
        sb.AppendLine("  \"fallenBlocks\": [");
        for (int i = 0; i < blocks.Count; i++)
        {
            var b = blocks[i];
            sb.AppendLine("    {\"x\": " + b.x.ToString("0.##") + ", \"z\": " + b.z.ToString("0.##") + ", \"length\": " + b.len.ToString("0.##") + ", \"yawDeg\": " + b.yaw.ToString("0") + ", \"elevationDeg\": " + b.elev.ToString("0") + "}" + (i < blocks.Count - 1 ? "," : ""));
        }
        sb.AppendLine("  ],");
        sb.AppendLine("  \"wallFronts\": [");
        var fronts = new List<string>();
        var outlines = new List<string>();
        foreach (var j in jobs)
        {
            if (j.kind == "backdrop" || j.kind == "maze") continue;
            var e = j.field.Edge();
            var pts = new StringBuilder();
            for (int i = 0; i < e.Length; i++) pts.Append((i > 0 ? ", " : "") + "[" + e[i].x.ToString("0.##") + ", " + e[i].y.ToString("0.##") + "]");
            string entry = "    {\"name\": \"" + j.name + "\", \"points\": [" + pts + "]}";
            if (j.field is Blob) outlines.Add(entry); else fronts.Add(entry);
        }
        sb.AppendLine(string.Join(",\n", fronts.ToArray()));
        sb.AppendLine("  ],");
        sb.AppendLine("  \"outlines\": [");
        sb.AppendLine(string.Join(",\n", outlines.ToArray()));
        sb.AppendLine("  ]");
        sb.AppendLine("}");
        return sb.ToString();
    }

    // ------------------------------------------------------------------ main build

    public static string Build(bool rebake)
    {
        var log = new StringBuilder();
        EnsureFolders();
        if (rebake || !File.Exists(Dir + "/Textures/Basalt_Albedo.png") || !File.Exists(Dir + "/Textures/Basalt_Normal.png")) BakeTextures();
        var mat = MakeMaterial();
        var mats = new Dictionary<CornerStyle, Material> { { CornerStyle.Basalt, mat } };
        foreach (var ms in MetalStyles)
        {
            if (rebake || !MetalTexturesExist(ms)) BakeMetalTextures(ms);
            mats[ms] = MakeMetalMaterial(ms);
        }
        madeMeshes.Clear();
        var styleTris = new Dictionary<CornerStyle, int[]>();

        var old = GameObject.Find(RootName);
        if (old != null) UnityEngine.Object.DestroyImmediate(old);
        var root = new GameObject(RootName);
        GameObjectUtility.SetStaticEditorFlags(root, StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);

        var zones = Zones();
        var jobs = Jobs();
        int tris = 0, verts = 0, colliders = 0, chunksN = 0, mazeTris = 0, mazeChunks = 0;
        var outCl = new List<OutCluster>();
        var outBlocks = new List<OutBlock>();
        var pending = new List<Chunk>();
        foreach (var job in jobs) pending.AddRange(BuildJob(job, zones, log));

        foreach (var ch in pending)
        {
            int trisBefore = tris, colBefore = colliders;
            var go = MakeChunkObject(ch, root.transform, mats[ch.style], log, ref tris, ref verts, ref colliders);
            if (go == null) continue;
            chunksN++;
            int[] sc; if (!styleTris.TryGetValue(ch.style, out sc)) { sc = new int[3]; styleTris[ch.style] = sc; }
            sc[0]++; sc[1] += tris - trisBefore; sc[2] += colliders - colBefore;
            if (ch.kind == "maze") { mazeTris += tris - trisBefore; mazeChunks++; }
            Vector2 c = new Vector2(go.transform.position.x, go.transform.position.z);
            float rad = 0f;
            foreach (var pc in ch.pieces) rad = Mathf.Max(rad, (pc.pos - c).magnitude + 0.2f);
            foreach (var pc in ch.pieces) if (pc.kind == 1) outBlocks.Add(new OutBlock { x = pc.pos.x, z = pc.pos.y, len = pc.len, elev = pc.elev, yaw = Mathf.Atan2(pc.dir.x, pc.dir.y) * Mathf.Rad2Deg });
            outCl.Add(new OutCluster { name = ch.name, kind = ch.kind, cx = c.x, cz = c.y, radius = rad, maxHeight = ch.maxH, pieces = ch.pieces.Count });
        }
        foreach (var job in jobs) if (job.field is MazeField) colliders += AddMazeColliders(root.transform, (MazeField)job.field, log);
        RemoveStaleMeshes(log);
        AssetDatabase.SaveAssets();
        string json = LayoutJson(outCl, outBlocks, jobs);
        File.WriteAllText(Dir + "/basalt_layout.json", json);
        AssetDatabase.ImportAsset(Dir + "/basalt_layout.json");
        var ta = AssetDatabase.LoadAssetAtPath<TextAsset>(Dir + "/basalt_layout.json");
        if (ta != null) AssetDatabase.SetLabels(ta, new[] { Label });
        var scene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        foreach (var kv in styleTris) log.AppendLine("STYLE " + kv.Key + " chunks " + kv.Value[0] + " tris " + kv.Value[1] + " colliders " + kv.Value[2]);
        log.AppendLine("MAZE chunks " + mazeChunks + " tris " + mazeTris);
        log.AppendLine("TOTAL chunks " + chunksN + " tris " + tris + " verts " + verts + " colliders " + colliders);
        return log.ToString();
    }
}

internal static class BasaltMath
{
    public static int Mod(int a, int m) { int r = a % m; return r < 0 ? r + m : r; }
    public static float DistSeg(Vector2 p, Vector2 a, Vector2 b, out Vector2 nearest)
    {
        Vector2 ab = b - a; float t = ab.sqrMagnitude < 1e-10f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        nearest = a + ab * t;
        return (p - nearest).magnitude;
    }

    public static float DistLine(Vector2[] pts, Vector2 p, out Vector2 nearest)
    {
        float best = float.MaxValue; nearest = pts[0];
        for (int i = 0; i < pts.Length - 1; i++)
        {
            Vector2 q; float d = DistSeg(p, pts[i], pts[i + 1], out q);
            if (d < best) { best = d; nearest = q; }
        }
        return best;
    }

    public static bool InPoly(Vector2[] poly, Vector2 p)
    {
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            if (((poly[i].y > p.y) != (poly[j].y > p.y)) && (p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)) inside = !inside;
        return inside;
    }

}
