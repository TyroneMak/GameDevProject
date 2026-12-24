using System;
using System.Collections.Generic;
using System.Threading.Tasks;

// Bakes the cracked-soil textures. Pure C# (no engine types) so it can be tested outside the Editor.
// Pixel (0,0) is the bottom-left of the image (v = 0), like Unity textures.
public static class GroundTextureBaker
{
    public class Settings
    {
        public int size = 2048;
        public int maskSize = 1024;
        public int macroSize = 512;
        public float period = 1.2667f;      // world units covered by one tile of the base maps
        public int seed = 4417;
        public float plateMin = 0.040f;     // plate spacing range in world units
        public float plateMax = 0.083f;
        public float crackHalfWidth = 0.0013f;
        public float crackDepth = 0.0036f;
        public float lipHeight = 0.0011f;
        public float curlHeight = 0.0016f;
        public float grainHeight = 0.00022f;
        public float pebbleDensity = 0.42f;
        public float baseTone = 0.20f;
        public float macroNormalHeight = 0.09f;
        public float macroPeriodU = 11.6f, macroPeriodV = 7.5f;
    }

    public class Result
    {
        public int size, maskSize, macroSize;
        public byte[] albedo;       // RGBA, sRGB
        public byte[] normal;       // RGBA tangent-space normal
        public byte[] mask;         // R metallic 0, G occlusion, B 0, A smoothness
        public byte[] macroAlbedo;  // RGBA, linear, 0.5 = neutral
        public byte[] macroNormal;  // RGBA tangent-space normal
        public float[] stats;       // plate diameters (world units), for checking
    }

    // ---- hashing and noise ----

    static uint Hash(uint x)
    {
        x ^= x >> 16; x *= 0x7feb352du; x ^= x >> 15; x *= 0x846ca68bu; x ^= x >> 16; return x;
    }

    static float H01(int x, int y, int seed)
    {
        uint h = Hash((uint)(x * 73856093) ^ Hash((uint)(y * 19349663) + (uint)seed * 2654435761u));
        return (h & 0xFFFFFF) / 16777216f;
    }

    static int Mod(int a, int n) { int r = a % n; return r < 0 ? r + n : r; }
    static float Fade(float t) { return t * t * t * (t * (t * 6f - 15f) + 10f); }
    static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
    static float Clamp01(float x) { return x < 0f ? 0f : (x > 1f ? 1f : x); }
    static float Smooth(float a, float b, float x) { float t = Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

    // tileable value noise; (u,v) in tile fractions, 'cells' lattice cells per tile
    static float VNoise(float u, float v, int cells, int seed)
    {
        float x = u * cells, y = v * cells;
        int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y);
        float fx = x - xi, fy = y - yi;
        int x0 = Mod(xi, cells), x1 = Mod(xi + 1, cells), y0 = Mod(yi, cells), y1 = Mod(yi + 1, cells);
        float a = H01(x0, y0, seed), b = H01(x1, y0, seed), c = H01(x0, y1, seed), d = H01(x1, y1, seed);
        float uu = Fade(fx), vv = Fade(fy);
        return Lerp(Lerp(a, b, uu), Lerp(c, d, uu), vv);
    }

    static float Fbm(float u, float v, int cells, int octaves, int seed)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        for (int o = 0; o < octaves; o++)
        {
            sum += amp * VNoise(u, v, cells << o, seed + o * 17);
            norm += amp; amp *= 0.5f;
        }
        return sum / norm;
    }

    // ---- voronoi seeds on a torus ----

    class SeedSet
    {
        public float[] x, y;
        public int n, gridN;
        public int[] cellStart, cellItems;
    }

    static float TorusDelta(float d) { return d - (float)Math.Round(d); }

    static SeedSet MakeSeeds(int seed, float rMin, float rMax, int tries, int noiseCells, int noiseSeed, int gridN)
    {
        var rng = new System.Random(seed);
        var xs = new List<float>(); var ys = new List<float>(); var rs = new List<float>();
        for (int t = 0; t < tries; t++)
        {
            float u = (float)rng.NextDouble(), v = (float)rng.NextDouble();
            float r = Lerp(rMin, rMax, Smooth(0.25f, 0.75f, Fbm(u, v, noiseCells, 3, noiseSeed)));
            bool ok = true;
            for (int i = 0; i < xs.Count && ok; i++)
            {
                float dx = TorusDelta(xs[i] - u), dy = TorusDelta(ys[i] - v);
                float lim = 0.5f * (r + rs[i]);
                if (dx * dx + dy * dy < lim * lim) ok = false;
            }
            if (ok) { xs.Add(u); ys.Add(v); rs.Add(r); }
        }
        var s = new SeedSet { n = xs.Count, x = xs.ToArray(), y = ys.ToArray(), gridN = gridN };
        s.cellStart = new int[gridN * gridN + 1];
        var counts = new int[gridN * gridN];
        for (int i = 0; i < s.n; i++) counts[Cell(s, s.x[i], s.y[i])]++;
        for (int c = 0; c < counts.Length; c++) s.cellStart[c + 1] = s.cellStart[c] + counts[c];
        var fill = new int[gridN * gridN]; s.cellItems = new int[s.n];
        for (int i = 0; i < s.n; i++) { int c = Cell(s, s.x[i], s.y[i]); s.cellItems[s.cellStart[c] + fill[c]++] = i; }
        return s;
    }

    static int Cell(SeedSet s, float u, float v)
    {
        int gx = Mod((int)Math.Floor(u * s.gridN), s.gridN), gy = Mod((int)Math.Floor(v * s.gridN), s.gridN);
        return gy * s.gridN + gx;
    }

    // nearest seed and distance (tile fractions) to the border of its cell
    static void Query(SeedSet s, float u, float v, int range, out int id, out float edge, out float ox, out float oy)
    {
        int gx = (int)Math.Floor(u * s.gridN), gy = (int)Math.Floor(v * s.gridN);
        float best = float.MaxValue; id = -1;
        for (int dy = -range; dy <= range; dy++)
            for (int dx = -range; dx <= range; dx++)
            {
                int c = Mod(gy + dy, s.gridN) * s.gridN + Mod(gx + dx, s.gridN);
                for (int k = s.cellStart[c]; k < s.cellStart[c + 1]; k++)
                {
                    int j = s.cellItems[k];
                    float ddx = TorusDelta(s.x[j] - u), ddy = TorusDelta(s.y[j] - v);
                    float d2 = ddx * ddx + ddy * ddy;
                    if (d2 < best) { best = d2; id = j; }
                }
            }
        edge = 1f; ox = 0f; oy = 0f;
        if (id < 0) return;
        float px = TorusDelta(u - s.x[id]), py = TorusDelta(v - s.y[id]);
        ox = px; oy = py;
        for (int dy = -range; dy <= range; dy++)
            for (int dx = -range; dx <= range; dx++)
            {
                int c = Mod(gy + dy, s.gridN) * s.gridN + Mod(gx + dx, s.gridN);
                for (int k = s.cellStart[c]; k < s.cellStart[c + 1]; k++)
                {
                    int j = s.cellItems[k]; if (j == id) continue;
                    float sx = TorusDelta(s.x[j] - s.x[id]), sy = TorusDelta(s.y[j] - s.y[id]);
                    float len = (float)Math.Sqrt(sx * sx + sy * sy);
                    float e = (0.5f * len * len - (px * sx + py * sy)) / len;
                    if (e < edge) edge = e;
                }
            }
    }

    // ---- the base maps ----

    public static Result Bake(Settings st)
    {
        int N = st.size;
        float P = st.period;
        float texel = P / N;

        // plate seeds (tile units)
        float rMin = st.plateMin / P, rMax = st.plateMax / P;
        var plates = MakeSeeds(st.seed, rMin, rMax, 60000, 3, st.seed + 5, 24);
        var hair = MakeSeeds(st.seed + 99, 0.13f / P, 0.19f / P, 8000, 3, st.seed + 8, 8);
        int pn = plates.n;
        var rng = new System.Random(st.seed + 3);
        var tone = new float[pn]; var hue = new float[pn]; var h0 = new float[pn]; var slx = new float[pn]; var sly = new float[pn];
        var lipS = new float[pn]; var curlS = new float[pn]; var smS = new float[pn];
        for (int i = 0; i < pn; i++)
        {
            tone[i] = 0.91f + 0.18f * (float)rng.NextDouble();
            hue[i] = (float)rng.NextDouble() - 0.5f;
            h0[i] = ((float)rng.NextDouble() - 0.5f) * 0.0022f;
            float ang = (float)(rng.NextDouble() * Math.PI * 2.0), mag = 0.012f + 0.05f * (float)rng.NextDouble();
            slx[i] = (float)Math.Cos(ang) * mag; sly[i] = (float)Math.Sin(ang) * mag;
            lipS[i] = 0.45f + 1.1f * (float)rng.NextDouble();
            curlS[i] = (float)Math.Pow(rng.NextDouble(), 1.6);
            smS[i] = (float)rng.NextDouble();
        }

        var height = new float[N * N];
        var albR = new byte[N * N]; var albG = new byte[N * N]; var albB = new byte[N * N];
        var smooth = new float[N * N]; var occl = new float[N * N];
        var cellIdMap = new int[N * N];
        int sd = st.seed;
        int pebCells = (int)Math.Round(P / 0.0105f);
        float pebCellSize = P / pebCells;
        int pitCells = (int)Math.Round(P / 0.0072f);
        float pitCellSize = P / pitCells;

        Parallel.For(0, N, py =>
        {
            for (int px = 0; px < N; px++)
            {
                float u = (px + 0.5f) / N, v = (py + 0.5f) / N;
                // wiggle the cracks
                float wu = (VNoise(u, v, 26, sd + 31) - 0.5f) * 2f * 0.0075f / P + (VNoise(u, v, 90, sd + 32) - 0.5f) * 2f * 0.0022f / P;
                float wv = (VNoise(u, v, 26, sd + 33) - 0.5f) * 2f * 0.0075f / P + (VNoise(u, v, 90, sd + 34) - 0.5f) * 2f * 0.0022f / P;
                float qu = u + wu, qv = v + wv;
                int id; float edgeT, ox, oy;
                Query(plates, qu, qv, 3, out id, out edgeT, out ox, out oy);
                float e = edgeT * P;
                cellIdMap[py * N + px] = id;

                // soft darker patches
                float patch = Smooth(0.60f, 0.72f, Fbm(u, v, 12, 4, sd + 41));
                float soft = 1f - 0.10f * patch;

                float cwN = VNoise(u, v, 48, sd + 51);
                float cw = st.crackHalfWidth * (0.55f + 0.9f * cwN) * (1f + 0.45f * patch);

                // plate surface
                float hgt = h0[id] + (ox * slx[id] + oy * sly[id]) * P;
                float lw = 0.0035f;
                float lip = st.lipHeight * lipS[id] * (float)Math.Exp(-Math.Pow(e / lw, 1.4)) * (1f - 0.5f * patch);
                float curl = st.curlHeight * curlS[id] * (float)Math.Exp(-Math.Pow(e / 0.013f, 1.2)) * (1f - 0.5f * patch);
                float groove = st.crackDepth * (1f - 0.6f * patch) * (1f - Smooth(0f, cw * 1.35f, e));
                hgt += lip + curl - groove;

                // hairline cracks inside plates
                int hid; float hedgeT, hox, hoy;
                Query(hair, u + wu * 1.6f, v + wv * 1.6f, 2, out hid, out hedgeT, out hox, out hoy);
                float he = hedgeT * P;
                float hmask = Smooth(0.47f, 0.58f, Fbm(u, v, 7, 3, sd + 61)) * (1f - patch);
                float hcw = 0.00055f * (0.6f + 0.8f * VNoise(u, v, 70, sd + 62));
                float hair01 = hmask * (1f - Smooth(0f, hcw * 1.4f, he));
                hgt -= 0.0013f * hair01;

                // fine grain and pits
                float g1 = VNoise(u, v, 640, sd + 71), g2 = VNoise(u, v, 1400, sd + 72), g3 = VNoise(u, v, 250, sd + 73);
                float grain = (g1 - 0.5f) * 0.55f + (g2 - 0.5f) * 0.45f + (g3 - 0.5f) * 0.6f;
                hgt += grain * st.grainHeight * 5f;
                float mid = (Fbm(u, v, 60, 3, sd + 75) - 0.5f);
                hgt += mid * 0.0016f;
                float pit = 0f;
                {
                    float pgx = u * pitCells, pgy = v * pitCells;
                    int pcx = (int)Math.Floor(pgx), pcy = (int)Math.Floor(pgy);
                    int mpx = Mod(pcx, pitCells), mpy = Mod(pcy, pitCells);
                    if (H01(mpx, mpy, sd + 111) < 0.32f)
                    {
                        float prr = 0.00055f + 0.0009f * H01(mpx, mpy, sd + 112);
                        float prc = prr / pitCellSize;
                        float pcxF = pcx + prc + H01(mpx, mpy, sd + 113) * (1f - 2f * prc), pcyF = pcy + prc + H01(mpx, mpy, sd + 114) * (1f - 2f * prc);
                        float pdx = (pgx - pcxF) * pitCellSize, pdy = (pgy - pcyF) * pitCellSize;
                        float pd = (float)Math.Sqrt(pdx * pdx + pdy * pdy);
                        pit = 1f - Smooth(prr * 0.55f, prr, pd);
                    }
                }
                hgt -= pit * 0.0001f;

                // tiny pebbles
                float pebAlbedo = 1f; float pebH = 0f; float pebSm = 0f;
                float gx = u * pebCells, gy = v * pebCells;
                int cx = (int)Math.Floor(gx), cy = (int)Math.Floor(gy);
                int mcx = Mod(cx, pebCells), mcy = Mod(cy, pebCells);
                float dens = st.pebbleDensity * (0.35f + 1.3f * VNoise(u, v, 9, sd + 81));
                if (H01(mcx, mcy, sd + 91) < dens && e > cw * 1.2f)
                {
                    float rr = 0.00085f + 0.0021f * (float)Math.Pow(H01(mcx, mcy, sd + 92), 1.5f);
                    if (H01(mcx, mcy, sd + 93) > 0.93f) rr *= 1.9f;
                    float rc = rr / pebCellSize;
                    float cxF = cx + rc + H01(mcx, mcy, sd + 94) * (1f - 2f * rc), cyF = cy + rc + H01(mcx, mcy, sd + 95) * (1f - 2f * rc);
                    float asp = 0.75f + 0.5f * H01(mcx, mcy, sd + 96);
                    float dx = (gx - cxF) * pebCellSize * asp, dy = (gy - cyF) * pebCellSize / asp;
                    float d2 = dx * dx + dy * dy;
                    if (d2 < rr * rr)
                    {
                        float t = (float)Math.Sqrt(1f - d2 / (rr * rr));
                        pebH = rr * 0.55f * t;
                        float shade = H01(mcx, mcy, sd + 97);
                        pebAlbedo = shade < 0.55f ? 0.55f + 0.35f * shade : 1.15f + 0.5f * shade;
                        pebSm = 0.12f;
                    }
                }
                hgt += pebH;
                height[py * N + px] = hgt;

                // albedo
                float tn = tone[id];
                float mott = (Fbm(u, v, 40, 3, sd + 101) - 0.5f) * 0.28f + 1f;
                float fine = 1f + (g1 - 0.5f) * 0.20f + (g2 - 0.5f) * 0.22f + (g3 - 0.5f) * 0.10f;
                float dust = 1f + 0.16f * (float)Math.Exp(-Math.Pow(e / 0.0045f, 1.3));
                float lum = st.baseTone * tn * mott * fine * dust * soft * pebAlbedo;
                lum *= 1f - 0.35f * pit;
                float crackDark = 1f - Smooth(cw * 0.35f, cw * 2.0f, e);
                crackDark *= 1f - 0.45f * patch;
                lum *= Lerp(1f, 0.07f, crackDark);
                lum *= 1f - 0.55f * hair01;
                float hr = hue[id];
                float rch = lum * (1f + 0.028f * hr), gch = lum * (1f + 0.006f * hr), bch = lum * (1f - 0.03f * hr);
                albR[py * N + px] = (byte)(Clamp01(rch * 0.99f) * 255f + 0.5f);
                albG[py * N + px] = (byte)(Clamp01(gch) * 255f + 0.5f);
                albB[py * N + px] = (byte)(Clamp01(bch * 1.03f) * 255f + 0.5f);

                // smoothness and occlusion
                float sm = 0.10f + 0.08f * smS[id];
                sm = sm * (1f - 0.45f * patch) + pebSm + 0.04f * (1f - dust + 1f) * 0f;
                sm -= 0.03f * pit;
                smooth[py * N + px] = sm;
                float ao = 1f - 0.96f * (float)Math.Pow(1f - Smooth(0f, cw * 3.6f, e), 1.4f);
                ao *= 1f - 0.5f * hair01;
                ao *= 1f - 0.35f * pit;
                ao *= 1f - 0.12f * patch;
                occl[py * N + px] = ao;
            }
        });

        // normal map from the height field (wraps around)
        var normal = new byte[N * N * 4];
        Parallel.For(0, N, py =>
        {
            int y0 = Mod(py - 1, N), y1 = Mod(py + 1, N);
            for (int px = 0; px < N; px++)
            {
                int x0 = Mod(px - 1, N), x1 = Mod(px + 1, N);
                float dhx = (height[py * N + x1] - height[py * N + x0]) / (2f * texel);
                float dhy = (height[y1 * N + px] - height[y0 * N + px]) / (2f * texel);
                float nx = -dhx, ny = -dhy, nz = 1f;
                float l = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                int o = (py * N + px) * 4;
                normal[o] = (byte)((nx / l * 0.5f + 0.5f) * 255f + 0.5f);
                normal[o + 1] = (byte)((ny / l * 0.5f + 0.5f) * 255f + 0.5f);
                normal[o + 2] = (byte)((nz / l * 0.5f + 0.5f) * 255f + 0.5f);
                normal[o + 3] = 255;
            }
        });

        var albedo = new byte[N * N * 4];
        for (int i = 0; i < N * N; i++) { albedo[i * 4] = albR[i]; albedo[i * 4 + 1] = albG[i]; albedo[i * 4 + 2] = albB[i]; albedo[i * 4 + 3] = 255; }

        // mask at half resolution
        int M = st.maskSize, f = N / M;
        var mask = new byte[M * M * 4];
        for (int y = 0; y < M; y++)
            for (int x = 0; x < M; x++)
            {
                float s = 0f, a = 0f;
                for (int j = 0; j < f; j++) for (int i = 0; i < f; i++) { int k = (y * f + j) * N + x * f + i; s += smooth[k]; a += occl[k]; }
                s /= f * f; a /= f * f;
                int o = (y * M + x) * 4;
                mask[o] = 0; mask[o + 1] = (byte)(Clamp01(a) * 255f + 0.5f); mask[o + 2] = 0; mask[o + 3] = (byte)(Clamp01(s) * 255f + 0.5f);
            }

        var res = new Result { size = N, maskSize = M, albedo = albedo, normal = normal, mask = mask };
        BakeMacro(st, res);

        // plate size statistics from the id map
        var area = new int[pn];
        for (int i = 0; i < N * N; i++) if (cellIdMap[i] >= 0) area[cellIdMap[i]]++;
        var d = new float[pn];
        for (int i = 0; i < pn; i++) d[i] = (float)Math.Sqrt(area[i] * texel * texel * 4.0 / Math.PI);
        Array.Sort(d);
        res.stats = d;
        return res;
    }

    // ---- macro variation (detail maps, tiled at a larger scale) ----

    static void BakeMacro(Settings st, Result res)
    {
        int S = st.macroSize; int sd = st.seed + 500;
        var alb = new byte[S * S * 4]; var nrm = new byte[S * S * 4];
        var h = new float[S * S];
        Parallel.For(0, S, y =>
        {
            for (int x = 0; x < S; x++)
            {
                float u = (x + 0.5f) / S, v = (y + 0.5f) / S;
                float broad = Fbm(u, v, 3, 5, sd + 1);
                float blot = Smooth(0.50f, 0.68f, Fbm(u, v, 5, 4, sd + 2));
                float blot2 = Smooth(0.52f, 0.70f, Fbm(u, v, 11, 3, sd + 6));
                float light = Smooth(0.58f, 0.78f, Fbm(u, v, 6, 3, sd + 3));
                float val = 0.5f * (1f + 0.5f * (broad - 0.5f) * 2f);
                val *= 1f - 0.40f * blot;
                val *= 1f - 0.20f * blot2;
                val *= 1f + 0.16f * light;
                float tint = Fbm(u, v, 2, 3, sd + 4) - 0.5f;
                int o = (y * S + x) * 4;
                alb[o] = (byte)(Clamp01(val * (1f + 0.10f * tint)) * 255f + 0.5f);
                alb[o + 1] = (byte)(Clamp01(val) * 255f + 0.5f);
                alb[o + 2] = (byte)(Clamp01(val * (1f - 0.12f * tint)) * 255f + 0.5f);
                alb[o + 3] = 255;
                h[y * S + x] = st.macroNormalHeight * (Fbm(u, v, 3, 4, sd + 5) - 0.5f);
            }
        });
        float texelU = st.macroPeriodU / S, texelV = st.macroPeriodV / S;
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                int x0 = Mod(x - 1, S), x1 = Mod(x + 1, S), y0 = Mod(y - 1, S), y1 = Mod(y + 1, S);
                float dhx = (h[y * S + x1] - h[y * S + x0]) / (2f * texelU);
                float dhy = (h[y1 * S + x] - h[y0 * S + x]) / (2f * texelV);
                float nx = -dhx, ny = -dhy, nz = 1f; float l = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                int o = (y * S + x) * 4;
                nrm[o] = (byte)((nx / l * 0.5f + 0.5f) * 255f + 0.5f);
                nrm[o + 1] = (byte)((ny / l * 0.5f + 0.5f) * 255f + 0.5f);
                nrm[o + 2] = (byte)((nz / l * 0.5f + 0.5f) * 255f + 0.5f);
                nrm[o + 3] = 255;
            }
        res.macroSize = S; res.macroAlbedo = alb; res.macroNormal = nrm;
    }
}
