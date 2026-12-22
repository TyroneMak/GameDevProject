using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class ShipTextures
{
    public const string TexDir = "Assets/SpaceshipInterior/Textures";
    public const string MatDir = "Assets/SpaceshipInterior/Materials";
    const string Label = "AIGenerated";

    public class Set
    {
        public Material wall, ceiling, floor, grate, door, hazard, trim, rail, crate, pipe, screen, emergency, lampRed, lampGreen, glass;
    }

    public static Set LoadExisting()
    {
        Material L(string n) => AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{n}.mat");
        var s = new Set
        {
            wall = L("ShipWall"), ceiling = L("ShipCeiling"), floor = L("ShipFloor"), door = L("ShipDoorPanel"),
            hazard = L("ShipHazard"), crate = L("ShipCrate"), trim = L("ShipTrim"), rail = L("ShipRail"),
            pipe = L("ShipPipe"), glass = L("ShipGlass"), grate = L("ShipGrate"), screen = L("ShipScreen"),
            emergency = L("ShipEmergencyStrip"), lampRed = L("DoorLampRed"), lampGreen = L("DoorLampGreen"),
        };
        foreach (var m in new[] { s.wall, s.ceiling, s.floor, s.door, s.hazard, s.crate, s.trim, s.rail, s.pipe, s.glass,
                                  s.grate, s.screen, s.emergency, s.lampRed, s.lampGreen })
            if (m == null) return GenerateAll();
        return s;
    }

    public static Material Plain(string name, Color color, float metallic, float smoothness) =>
        Labelled(Lit(name, null, null, color, metallic, smoothness));

    public static Material Glow(string name, Color color) => Labelled(Unlit(name, null, color));

    static Material Labelled(Material m)
    {
        AssetDatabase.SetLabels(m, new[] { Label });
        return m;
    }

    public static Set GenerateAll()
    {
        Folder(TexDir);
        Folder(MatDir);

        var wall = WallPanels(512);
        var floor = TreadPlate(512);
        var door = DoorPanel(256, 512);
        var grate = Grating(256);
        var hazard = Hazard(256, 64);
        var screen = ScreenPattern(256);

        var wallA = Save("ShipWall_Albedo", wall.albedo, 512, 512, TexKind.Color);
        var wallN = Save("ShipWall_Normal", NormalsFromHeight(wall.height, 512, 512, 2.2f), 512, 512, TexKind.Normal);
        var floorA = Save("ShipFloor_Albedo", floor.albedo, 512, 512, TexKind.Color);
        var floorN = Save("ShipFloor_Normal", NormalsFromHeight(floor.height, 512, 512, 2.5f), 512, 512, TexKind.Normal);
        var doorA = Save("ShipDoor_Albedo", door.albedo, 256, 512, TexKind.Color);
        var doorN = Save("ShipDoor_Normal", NormalsFromHeight(door.height, 256, 512, 2.5f), 256, 512, TexKind.Normal);
        var grateA = Save("ShipGrate_Albedo", grate, 256, 256, TexKind.Cutout);
        var hazardA = Save("ShipHazard_Albedo", hazard, 256, 64, TexKind.Color);
        var screenA = Save("ShipScreen_Albedo", screen, 256, 256, TexKind.Color);

        var s = new Set
        {
            wall = Lit("ShipWall", wallA, wallN, new Color(1f, 1f, 1f), 0.55f, 0.42f),
            ceiling = Lit("ShipCeiling", wallA, wallN, new Color(0.66f, 0.68f, 0.72f), 0.55f, 0.38f),
            floor = Lit("ShipFloor", floorA, floorN, Color.white, 0.75f, 0.5f),
            door = Lit("ShipDoorPanel", doorA, doorN, Color.white, 0.8f, 0.58f),
            hazard = Lit("ShipHazard", hazardA, null, Color.white, 0.25f, 0.35f),
            crate = Lit("ShipCrate", wallA, wallN, new Color(0.62f, 0.66f, 0.48f), 0.35f, 0.3f),
            trim = Lit("ShipTrim", null, null, new Color(0.17f, 0.18f, 0.2f), 0.85f, 0.5f),
            rail = Lit("ShipRail", null, null, new Color(0.88f, 0.62f, 0.1f), 0.3f, 0.45f),
            pipe = Lit("ShipPipe", null, null, new Color(0.62f, 0.4f, 0.24f), 0.85f, 0.62f),
            glass = Lit("ShipGlass", null, null, new Color(0.05f, 0.08f, 0.12f), 0.2f, 0.92f),
            grate = Lit("ShipGrate", grateA, null, Color.white, 0.8f, 0.45f),
            screen = Unlit("ShipScreen", screenA, new Color(1.3f, 1.3f, 1.3f)),
            emergency = Unlit("ShipEmergencyStrip", null, new Color(1.6f, 0.62f, 0.12f)),
            lampRed = Unlit("DoorLampRed", null, new Color(2.2f, 0.18f, 0.12f)),
            lampGreen = Unlit("DoorLampGreen", null, new Color(0.2f, 2.2f, 0.45f)),
        };
        MakeCutout(s.grate);
        AssetDatabase.SaveAssets();
        return s;
    }

    // ------------------------------------------------------------------ patterns

    struct Maps { public Color[] albedo; public float[] height; }

    static Maps WallPanels(int S)
    {
        var col = new Color[S * S];
        var h = new float[S * S];
        int[] xs = { 0, S / 2, S };
        int[] ys = { 0, (int)(S * 0.4f), S };
        var baseCol = new Color(0.5f, 0.53f, 0.57f);
        for (int y = 0; y < S; y++)
        for (int x = 0; x < S; x++)
        {
            int pi = x < xs[1] ? 0 : 1, pj = y < ys[1] ? 0 : 1;
            int x0 = xs[pi], x1 = xs[pi + 1], y0 = ys[pj], y1 = ys[pj + 1];
            float ex = Mathf.Min(x - x0, x1 - 1 - x), ey = Mathf.Min(y - y0, y1 - 1 - y);
            float edge = Mathf.Min(ex, ey);
            float u = (float)x / S, v = (float)y / S;

            // plate height: groove at the seam, bevel up to the plate face
            float ht = edge < 2.5f ? -1f : edge < 7f ? Mathf.Lerp(-0.5f, 0.3f, (edge - 2.5f) / 4.5f) : 0.3f;

            float tint = 0.94f + 0.12f * Hash(pi, pj, 11);
            float streak = Noise(u * 3f, v * 160f, 3, 160, 5);
            float grime = Fbm(u, v, 4, 4, 21);
            Color c = baseCol * tint * (0.9f + 0.16f * streak);
            c *= 1f - 0.28f * Mathf.SmoothStep(0.5f, 0.85f, grime);
            c *= 1f - 0.12f * (1f - Mathf.Clamp01(v * 3f)) * (pj == 0 ? 1f : 0f); // dirtier near the floor

            // rivets near the plate corners
            foreach (var rc in new[] { new Vector2(x0 + 14, y0 + 14), new Vector2(x1 - 15, y0 + 14), new Vector2(x0 + 14, y1 - 15), new Vector2(x1 - 15, y1 - 15) })
            {
                float d = Vector2.Distance(new Vector2(x, y), rc);
                if (d < 5f) { ht += 0.6f * Mathf.Sqrt(1f - (d / 5f) * (d / 5f)); c = Color.Lerp(c, new Color(0.62f, 0.64f, 0.67f), 0.6f); }
            }

            if (pi == 0 && pj == 1)
            {
                // vent slots
                for (int k = 0; k < 6; k++)
                {
                    int sy = y0 + 50 + k * 28;
                    if (x > x0 + 40 && x < x1 - 40 && y >= sy && y < sy + 12)
                    {
                        float inner = Mathf.Min(y - sy, sy + 11 - y);
                        ht = inner < 2 ? -0.3f : -0.9f;
                        c = new Color(0.07f, 0.075f, 0.08f);
                    }
                }
            }
            else if (pi == 1 && pj == 0)
            {
                // small hazard label
                if (x > x0 + 28 && x < x0 + 120 && y > y1 - 52 && y < y1 - 26)
                {
                    bool yellow = ((x + y) / 8) % 2 == 0;
                    c = yellow ? new Color(0.85f, 0.63f, 0.1f) : new Color(0.08f, 0.08f, 0.09f);
                    ht += 0.05f;
                }
            }
            else if (pi == 1 && pj == 1)
            {
                // blue ID stripe
                if (y > y0 + 34 && y < y0 + 48 && edge >= 7f) { c = new Color(0.16f, 0.32f, 0.5f); ht -= 0.1f; }
            }

            if (ht <= -0.5f) c *= 0.35f;                               // seams are dark
            else if (edge >= 2.5f && edge < 5f) c *= 1.12f;             // worn bright bevel
            col[y * S + x] = Opaque(c);
            h[y * S + x] = ht;
        }
        return new Maps { albedo = col, height = h };
    }

    static Maps TreadPlate(int S)
    {
        var col = new Color[S * S];
        var h = new float[S * S];
        var baseCol = new Color(0.36f, 0.37f, 0.39f);
        const int cell = 32, plate = 256;
        for (int y = 0; y < S; y++)
        for (int x = 0; x < S; x++)
        {
            float u = (float)x / S, v = (float)y / S;
            int cx = x / cell, cy = y / cell;
            var l = new Vector2(x % cell - cell * 0.5f + 0.5f, y % cell - cell * 0.5f + 0.5f);
            float ang = ((cx + cy) % 2 == 0 ? 45f : -45f) * Mathf.Deg2Rad;
            var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
            float tAlong = Mathf.Clamp(Vector2.Dot(l, dir), -9f, 9f);
            float dist = (l - dir * tAlong).magnitude;
            float ht = dist < 3.6f ? 0.7f * Mathf.Sqrt(1f - (dist / 3.6f) * (dist / 3.6f)) : 0f;

            float ex = Mathf.Min(x % plate, plate - 1 - x % plate), ey = Mathf.Min(y % plate, plate - 1 - y % plate);
            float edge = Mathf.Min(ex, ey);
            if (edge < 2f) ht = -1f;

            float streak = Noise(u * 120f, v * 4f, 120, 4, 3);
            float grime = Fbm(u, v, 4, 4, 41);
            Color c = baseCol * (0.9f + 0.14f * streak);
            c = Color.Lerp(c, new Color(0.62f, 0.63f, 0.65f), Mathf.Clamp01(ht) * 0.55f); // worn bump tops
            c *= 1f - 0.3f * Mathf.SmoothStep(0.45f, 0.85f, grime);

            int px = x % plate, py = y % plate;
            foreach (var bc in new[] { new Vector2(12, 12), new Vector2(plate - 13, 12), new Vector2(12, plate - 13), new Vector2(plate - 13, plate - 13) })
            {
                float d = Vector2.Distance(new Vector2(px, py), bc);
                if (d < 6f) { ht = 0.5f * Mathf.Sqrt(1f - (d / 6f) * (d / 6f)); c = new Color(0.55f, 0.56f, 0.58f); }
                if (d < 6f && Mathf.Abs(px - bc.x) < 1.2f) { ht = 0.1f; c *= 0.5f; }  // screw slot
            }
            if (ht <= -0.5f) c *= 0.3f;
            col[y * S + x] = Opaque(c);
            h[y * S + x] = ht;
        }
        return new Maps { albedo = col, height = h };
    }

    static Maps DoorPanel(int W, int H)
    {
        var col = new Color[W * H];
        var h = new float[W * H];
        var steel = new Color(0.58f, 0.6f, 0.63f);
        for (int y = 0; y < H; y++)
        for (int x = 0; x < W; x++)
        {
            float u = (float)x / W, v = (float)y / H;
            float edge = Mathf.Min(Mathf.Min(x, W - 1 - x), Mathf.Min(y, H - 1 - y));
            float ht = edge < 8f ? Mathf.Lerp(0.6f, 0.2f, edge / 8f) : 0.2f;
            float streak = Noise(u * 120f, v * 3f, 120, 3, 9);
            Color c = steel * (0.88f + 0.18f * streak);
            c *= 1f - 0.2f * Mathf.SmoothStep(0.55f, 0.9f, Fbm(u, v, 3, 4, 77));

            // rubber seal down both long edges
            if (x < 4 || x > W - 5) { c = new Color(0.06f, 0.06f, 0.065f); ht = 0f; }

            // hazard band near the bottom
            if (y > 22 && y < 86 && x >= 8 && x < W - 8)
            {
                bool yellow = ((x + y) / 22) % 2 == 0;
                c = yellow ? new Color(0.9f, 0.66f, 0.1f) : new Color(0.07f, 0.07f, 0.08f);
                c *= 0.9f + 0.1f * streak;
                ht = 0.1f;
            }
            // three vertical ribs
            foreach (int rx in new[] { W / 4, W / 2, 3 * W / 4 })
            {
                float d = Mathf.Abs(x - rx);
                if (d < 7f && y > 110 && y < 290) { ht = 0.2f + 0.6f * Mathf.Sqrt(1f - (d / 7f) * (d / 7f)); c *= 1.08f; }
            }
            // grooves
            if ((y >= 312 && y < 318) || (y >= 330 && y < 336)) { ht = -0.7f; c *= 0.35f; }
            // window
            if (x > 40 && x < W - 40 && y > 362 && y < 472)
            {
                float inner = Mathf.Min(Mathf.Min(x - 40, W - 40 - x), Mathf.Min(y - 362, 472 - y));
                if (inner < 6f) { ht = -0.2f; c = new Color(0.12f, 0.13f, 0.14f); }
                else
                {
                    ht = -0.45f;
                    float glint = Mathf.Clamp01(1f - Mathf.Abs((x - 40) * 0.8f - (y - 362) - 20f) / 14f) * 0.35f;
                    c = new Color(0.05f, 0.08f, 0.12f) + new Color(glint, glint * 1.1f, glint * 1.25f);
                }
            }
            col[y * W + x] = Opaque(c);
            h[y * W + x] = ht;
        }
        return new Maps { albedo = col, height = h };
    }

    static Color[] Grating(int S)
    {
        var col = new Color[S * S];
        const int pitch = 32, bar = 6;
        for (int y = 0; y < S; y++)
        for (int x = 0; x < S; x++)
        {
            int bx = x % pitch, by = y % pitch;
            bool onX = bx < bar, onY = by < bar;
            if (!onX && !onY) { col[y * S + x] = new Color(0f, 0f, 0f, 0f); continue; }
            float across = onX && onY ? 0.5f : onX ? Mathf.Abs(bx - (bar - 1) * 0.5f) / (bar * 0.5f) : Mathf.Abs(by - (bar - 1) * 0.5f) / (bar * 0.5f);
            float shade = 1.15f - 0.45f * across;   // rounded bar: bright centre, darker sides
            var c = new Color(0.3f, 0.31f, 0.33f) * shade * (0.9f + 0.15f * Hash(x / 8, y / 8, 3));
            c.a = 1f;
            col[y * S + x] = c;
        }
        return col;
    }

    static Color[] Hazard(int W, int H)
    {
        var col = new Color[W * H];
        for (int y = 0; y < H; y++)
        for (int x = 0; x < W; x++)
        {
            bool yellow = ((x + y) % 64) < 32;
            Color c = yellow ? new Color(0.92f, 0.68f, 0.09f) : new Color(0.07f, 0.07f, 0.08f);
            float wear = Fbm((float)x / W, (float)y / H, 8, 3, 15);
            if (wear > 0.68f) c = Color.Lerp(c, new Color(0.42f, 0.43f, 0.45f), 0.7f); // chipped paint
            col[y * W + x] = Opaque(c);
        }
        return col;
    }

    static Color[] ScreenPattern(int S)
    {
        var col = new Color[S * S];
        var bg = new Color(0.02f, 0.05f, 0.09f);
        var cyan = new Color(0.25f, 0.85f, 1f);
        var center = new Vector2(84, 160);
        for (int y = 0; y < S; y++)
        for (int x = 0; x < S; x++)
        {
            Color c = bg;
            if (x % 32 == 0 || y % 32 == 0) c += new Color(0.03f, 0.1f, 0.13f);
            var p = new Vector2(x, y);
            float r = Vector2.Distance(p, center);
            foreach (float ring in new[] { 60f, 40f, 20f })
                if (Mathf.Abs(r - ring) < 1.2f) c = Color.Lerp(c, cyan, 0.8f);
            if (r < 60f)
            {
                float a = Mathf.Atan2(y - center.y, x - center.x) * Mathf.Rad2Deg;
                float behind = Mathf.Repeat(35f - a, 360f);
                if (behind < 70f) c += cyan * 0.35f * (1f - behind / 70f);
            }
            foreach (var b in new[] { new Vector2(104, 178), new Vector2(60, 140), new Vector2(96, 128) })
                if (Vector2.Distance(p, b) < 3.2f) c = new Color(1f, 0.55f, 0.2f);
            // bar chart
            if (x >= 162 && x < 244 && y >= 112 && y < 220)
            {
                int i = (x - 162) / 14;
                float barH = 20 + 80 * Hash(i, 1, 51);
                if ((x - 162) % 14 < 10 && y - 112 < barH) c = new Color(0.3f, 1f, 0.6f) * (0.7f + 0.3f * (y - 112) / barH);
            }
            // text lines
            if (y >= 24 && y < 88 && x >= 18 && x < 238)
            {
                int line = (y - 24) / 12;
                if ((y - 24) % 12 < 5)
                {
                    float len = 90 + 120 * Hash(line, 7, 63);
                    int word = (x - 18) / 18;
                    if (x - 18 < len && (x - 18) % 18 < 13 + Hash(word, line, 5) * 4) c = new Color(0.55f, 0.8f, 0.9f) * 0.8f;
                }
            }
            if (x < 4 || y < 4 || x > S - 5 || y > S - 5) c = new Color(0.12f, 0.22f, 0.28f);
            col[y * S + x] = Opaque(c);
        }
        return col;
    }

    // ------------------------------------------------------------------ helpers

    static Color Opaque(Color c) { c.a = 1f; return c; }

    static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 362437 + 1013904223);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777215f;
        }
    }

    static int Mod(int a, int m) { int r = a % m; return r < 0 ? r + m : r; }

    static float Noise(float x, float y, int px, int py, int seed)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        int X0 = Mod(x0, px), X1 = Mod(x0 + 1, px), Y0 = Mod(y0, py), Y1 = Mod(y0 + 1, py);
        float a = Hash(X0, Y0, seed), b = Hash(X1, Y0, seed), c = Hash(X0, Y1, seed), d = Hash(X1, Y1, seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }

    static float Fbm(float u, float v, int period, int octaves, int seed)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        int p = period;
        for (int o = 0; o < octaves; o++)
        {
            sum += amp * Noise(u * p, v * p, p, p, seed + o * 17);
            norm += amp;
            amp *= 0.5f;
            p *= 2;
        }
        return sum / norm;
    }

    static Color[] NormalsFromHeight(float[] h, int W, int H, float strength)
    {
        var c = new Color[W * H];
        for (int y = 0; y < H; y++)
        for (int x = 0; x < W; x++)
        {
            float l = h[y * W + Mod(x - 1, W)], r = h[y * W + Mod(x + 1, W)];
            float d = h[Mod(y - 1, H) * W + x], u = h[Mod(y + 1, H) * W + x];
            var n = new Vector3((l - r) * strength, (d - u) * strength, 1f).normalized;
            c[y * W + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
        }
        return c;
    }

    enum TexKind { Color, Normal, Cutout }

    static Texture2D Save(string name, Color[] pixels, int W, int H, TexKind kind)
    {
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false, kind == TexKind.Normal);
        tex.SetPixels(pixels);
        tex.Apply();
        string path = $"{TexDir}/{name}.png";
        File.WriteAllBytes(Path.Combine(Directory.GetParent(Application.dataPath).FullName, path), tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = kind == TexKind.Normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        imp.sRGBTexture = kind != TexKind.Normal;
        imp.alphaSource = kind == TexKind.Cutout ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
        imp.alphaIsTransparency = kind == TexKind.Cutout;
        imp.mipmapEnabled = true;
        imp.mipMapsPreserveCoverage = kind == TexKind.Cutout;   // grating holes keep their size at a distance
        imp.alphaTestReferenceValue = 0.5f;
        imp.wrapMode = TextureWrapMode.Repeat;
        imp.filterMode = FilterMode.Trilinear;
        imp.anisoLevel = 4;
        imp.maxTextureSize = 512;
        imp.SaveAndReimport();

        var asset = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        AssetDatabase.SetLabels(asset, new[] { Label });
        return asset;
    }

    static Material LoadOrCreate(string name, Shader shader)
    {
        string path = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(m, path);
        }
        else m.shader = shader;
        return m;
    }

    static Material Lit(string name, Texture2D albedo, Texture2D normal, Color tint, float metallic, float smoothness)
    {
        var m = LoadOrCreate(name, Shader.Find("Universal Render Pipeline/Lit"));
        m.SetTexture("_BaseMap", albedo);
        m.SetColor("_BaseColor", tint);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smoothness);
        m.SetTexture("_BumpMap", normal);
        m.SetFloat("_BumpScale", 1f);
        if (normal != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material Unlit(string name, Texture2D tex, Color color)
    {
        var m = LoadOrCreate(name, Shader.Find("Universal Render Pipeline/Unlit"));
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", color);
        EditorUtility.SetDirty(m);
        return m;
    }

    static void MakeCutout(Material m)
    {
        m.SetFloat("_AlphaClip", 1f);
        m.SetFloat("_Cutoff", 0.5f);
        m.SetFloat("_Cull", (float)CullMode.Off);
        m.EnableKeyword("_ALPHATEST_ON");
        m.SetOverrideTag("RenderType", "TransparentCutout");
        m.renderQueue = (int)RenderQueue.AlphaTest;
        m.doubleSidedGI = true;
        EditorUtility.SetDirty(m);
    }

    static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
