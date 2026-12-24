using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Builds the held flashlight's look: a lathe-turned mesh with a ribbed head, plus painted textures
// (albedo, normal, metallic/smoothness, emission) and new materials. The original FBX and materials are not touched.
public static class FlashlightLookBuilder
{
    const string Root = "Assets/PlayerFlashlight/Look";
    const string TexDir = Root + "/Textures";
    const string MatDir = Root + "/Materials";
    const int W = 1024, H = 1024, Sides = 40;

    // Same envelope as the bundled mesh: long axis Y, lens end +Y, centred on the origin.
    const float TailY = -0.1153f, FrontY = 0.1153f;
    const float BodyR = 0.0262f;
    const float CageR = 0.0306f, RibTopR = 0.0358f, CageY0 = 0.0805f, CageY1 = 0.1075f;
    const int RibCount = 8;
    const float RibHalfTop = 9f, RibHalfBase = 12.5f, RibOffset = 22.5f; // degrees
    const float LensY = 0.1069f;
    // Where the top layout (display, strips, grip edge) is centred around the barrel, in degrees from the top.
    // The held pose shows the up-left side to the camera, so the details are turned that way.
    const float Phi0 = -28f;
    const float EmissionScale = 2.4f;

    enum Kind { TailFace, TailEdge, TailCap, TailRing, Dark, Body, Collar, HeadBack, BackRing, Cage, FrontRing, FrontPlate, Bore }

    class Seg
    {
        public Kind kind;
        public float r0, y0, r1, y1;
        public int row0, rows;
        public bool Slanted { get { return Mathf.Abs(r1 - r0) > 1e-6f && Mathf.Abs(y1 - y0) > 1e-6f; } }
    }

    struct Px { public Color c, e; public float m, s, h; }

    [MenuItem("Tools/Flashlight/Build Flashlight Look")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Flashlight look: leave Play mode first.");
            return;
        }
        BuildAssets(out var mesh, out var mats);
        ApplyToScene(mesh, mats);
    }

    [MenuItem("Tools/Flashlight/Restore Bundled Flashlight Look")]
    public static void Restore()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Flashlight look: leave Play mode first.");
            return;
        }
        UnityEngine.Mesh mesh = null;
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath("Assets/Flashlight/Misc/Flashlight.FBX"))
            if (o is UnityEngine.Mesh m) mesh = m;
        var names = new[] { "Flashlight_Body", "Flashlight_Lens", "Flashlight_Reflector", "Flashlight_Bulb" };
        var mats = new Material[names.Length];
        for (int i = 0; i < names.Length; i++) mats[i] = AssetDatabase.LoadAssetAtPath<Material>("Assets/PlayerFlashlight/Materials/" + names[i] + ".mat");
        if (mesh == null) { Debug.LogWarning("Flashlight look: bundled flashlight mesh not found."); return; }
        ApplyToScene(mesh, mats);
    }

    public static void BuildAssets(out UnityEngine.Mesh mesh, out Material[] mats)
    {
        Directory.CreateDirectory(TexDir);
        Directory.CreateDirectory(MatDir);
        var segs = Profile();
        Allocate(segs);
        var tex = PaintTextures(segs);
        mesh = BuildMesh(segs);
        mats = BuildMaterials(tex);
        AssetDatabase.SaveAssets();
        Debug.Log("Flashlight look built: " + mesh.triangles.Length / 3 + " triangles");
    }

    // The bundled mesh is replaced on the scene's flashlight model; position, scale and rotation stay as they are.
    public static void ApplyToScene(UnityEngine.Mesh mesh, Material[] mats)
    {
        var pf = Object.FindFirstObjectByType<PlayerFlashlight>();
        if (pf == null || pf.model == null) { Debug.LogWarning("Flashlight look: no PlayerFlashlight model in the open scene."); return; }
        var mf = pf.model.GetComponent<MeshFilter>();
        var mr = pf.model.GetComponent<MeshRenderer>();
        if (mf == null || mr == null) return;
        Undo.RecordObject(mf, "Flashlight look");
        Undo.RecordObject(mr, "Flashlight look");
        mf.sharedMesh = mesh;
        mr.sharedMaterials = mats; // slot 0 body, 1 lens, 2 reflector, 3 bulb: the glow slots stay the same
        EditorUtility.SetDirty(mf);
        EditorUtility.SetDirty(mr);
    }

    // ---------------------------------------------------------------- profile

    static List<Seg> Profile()
    {
        var l = new List<Seg>();
        void A(Kind k, float r0, float y0, float r1, float y1) { l.Add(new Seg { kind = k, r0 = r0, y0 = y0, r1 = r1, y1 = y1 }); }

        // tail cap: flat end, chamfer, four grooves
        A(Kind.TailFace, 0f, TailY, 0.0170f, TailY);
        A(Kind.TailEdge, 0.0170f, TailY, 0.0212f, -0.1115f);
        for (int j = 0; j < 4; j++)
        {
            float y0 = -0.1115f + j * 0.002375f;
            A(Kind.TailCap, 0.0212f, y0, 0.0228f, y0 + 0.0006f);
            A(Kind.TailCap, 0.0228f, y0 + 0.0006f, 0.0228f, y0 + 0.0016f);
            A(Kind.TailCap, 0.0228f, y0 + 0.0016f, 0.0212f, y0 + 0.002375f);
        }
        // silver tail ring
        A(Kind.Dark, 0.0212f, -0.1020f, 0.0262f, -0.1020f);
        A(Kind.TailRing, 0.0262f, -0.1020f, 0.0270f, -0.1012f);
        A(Kind.TailRing, 0.0270f, -0.1012f, 0.0270f, -0.0948f);
        A(Kind.TailRing, 0.0270f, -0.0948f, 0.0262f, -0.0940f);
        // groove, then the body
        A(Kind.Dark, 0.0262f, -0.0940f, 0.0248f, -0.0940f);
        A(Kind.Dark, 0.0248f, -0.0940f, 0.0248f, -0.0910f);
        A(Kind.Dark, 0.0248f, -0.0910f, 0.0262f, -0.0910f);
        A(Kind.Body, BodyR, -0.0910f, BodyR, 0.0540f);
        // silver band ring between body and head
        A(Kind.Dark, BodyR, 0.0540f, 0.0274f, 0.0540f);
        A(Kind.Collar, 0.0274f, 0.0540f, 0.0282f, 0.0548f);
        A(Kind.Collar, 0.0282f, 0.0548f, 0.0282f, 0.0602f);
        A(Kind.Collar, 0.0282f, 0.0602f, 0.0274f, 0.0610f);
        A(Kind.Dark, 0.0274f, 0.0610f, 0.0266f, 0.0610f);
        A(Kind.Dark, 0.0266f, 0.0610f, 0.0266f, 0.0630f);
        A(Kind.Dark, 0.0266f, 0.0630f, 0.0318f, 0.0630f);
        // head: smooth rear barrel, crown back ring, barrel inside the ribs, front ring with silver plates
        A(Kind.HeadBack, 0.0318f, 0.0630f, 0.0318f, 0.0745f);
        A(Kind.BackRing, 0.0318f, 0.0745f, 0.0356f, 0.0745f);
        A(Kind.BackRing, 0.0356f, 0.0745f, 0.0362f, 0.0751f);
        A(Kind.BackRing, 0.0362f, 0.0751f, 0.0362f, 0.0799f);
        A(Kind.BackRing, 0.0362f, 0.0799f, 0.0356f, CageY0);
        A(Kind.BackRing, 0.0356f, CageY0, CageR, CageY0);
        A(Kind.Cage, CageR, CageY0, CageR, CageY1);
        A(Kind.FrontRing, CageR, CageY1, 0.0360f, CageY1);
        A(Kind.FrontRing, 0.0360f, CageY1, 0.0366f, 0.1081f);
        A(Kind.FrontRing, 0.0366f, 0.1081f, 0.0366f, 0.1133f);
        A(Kind.FrontPlate, 0.0366f, 0.1133f, 0.0354f, FrontY);
        A(Kind.FrontPlate, 0.0354f, FrontY, 0.0292f, FrontY);
        A(Kind.Bore, 0.0292f, FrontY, 0.0288f, 0.1146f);
        A(Kind.Bore, 0.0288f, 0.1146f, 0.0288f, LensY);
        return l;
    }

    static void Allocate(List<Seg> segs)
    {
        var w = new float[segs.Count];
        float sum = 0f;
        for (int i = 0; i < segs.Count; i++)
        {
            var s = segs[i];
            float len = Mathf.Sqrt((s.r1 - s.r0) * (s.r1 - s.r0) + (s.y1 - s.y0) * (s.y1 - s.y0));
            w[i] = Mathf.Max(len, 0.0035f) * (s.kind == Kind.Body ? 1f : 0.6f);
            sum += w[i];
        }
        int used = 0, body = 0;
        for (int i = 0; i < segs.Count; i++)
        {
            segs[i].rows = Mathf.Max(6, Mathf.RoundToInt(w[i] / sum * H));
            used += segs[i].rows;
            if (segs[i].kind == Kind.Body) body = i;
        }
        segs[body].rows += H - used;
        int row = 0;
        foreach (var s in segs) { s.row0 = row; row += s.rows; }
    }

    // ---------------------------------------------------------------- mesh

    class MeshData
    {
        public List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        public List<Vector2> uv = new List<Vector2>();
        public List<int>[] tris = { new List<int>(), new List<int>(), new List<int>(), new List<int>() };
    }

    static Vector3 Pos(float r, float y, float phi) { return new Vector3(r * Mathf.Sin(phi), y, -r * Mathf.Cos(phi)); }

    // One ring-to-ring band of the lathe. Normals come in as (radial, axial) pairs.
    static void Band(MeshData d, int sub, float r0, float y0, float r1, float y1, Vector2 n0, Vector2 n1, float v0, float v1, bool planar, float planarR)
    {
        int b = d.v.Count;
        for (int ring = 0; ring < 2; ring++)
            for (int i = 0; i <= Sides; i++)
            {
                float phi = -Mathf.PI + 2f * Mathf.PI * i / Sides;
                float r = ring == 0 ? r0 : r1, y = ring == 0 ? y0 : y1;
                var n = ring == 0 ? n0 : n1;
                d.v.Add(Pos(r, y, phi));
                d.n.Add(new Vector3(n.x * Mathf.Sin(phi), n.y, -n.x * Mathf.Cos(phi)).normalized);
                if (planar) d.uv.Add(new Vector2(0.5f + r * Mathf.Sin(phi) / (2f * planarR), 0.5f - r * Mathf.Cos(phi) / (2f * planarR)));
                else d.uv.Add(new Vector2((float)i / Sides, ring == 0 ? v0 : v1));
            }
        int row = Sides + 1;
        for (int i = 0; i < Sides; i++)
        {
            int a = b + i, a1 = b + i + 1, c = b + row + i, c1 = b + row + i + 1;
            var want = d.n[a] + d.n[a1] + d.n[c] + d.n[c1];
            Tri(d, sub, a, c, a1, want);
            Tri(d, sub, a1, c, c1, want);
        }
    }

    static void Tri(MeshData d, int sub, int a, int b, int c, Vector3 want)
    {
        var g = Vector3.Cross(d.v[b] - d.v[a], d.v[c] - d.v[a]);
        if (Vector3.Dot(g, want) < 0f) { int t = b; b = c; c = t; }
        d.tris[sub].Add(a); d.tris[sub].Add(b); d.tris[sub].Add(c);
    }

    static float RowV(Seg s, float t)
    {
        // half a texel in from each end so filtering never reaches the next segment
        float a = (s.row0 + 0.5f) / H, b = (s.row0 + s.rows - 0.5f) / H;
        return Mathf.Lerp(a, b, t);
    }

    static UnityEngine.Mesh BuildMesh(List<Seg> segs)
    {
        var d = new MeshData();
        Seg cage = null;
        foreach (var s in segs)
        {
            float dr = s.r1 - s.r0, dy = s.y1 - s.y0;
            var n = new Vector2(dy, -dr).normalized;
            Band(d, 0, s.r0, s.y0, s.r1, s.y1, n, n, RowV(s, 0f), RowV(s, 1f), false, 0f);
            if (s.kind == Kind.Cage) cage = s;
        }
        AddRibs(d, cage);

        // lens: shallow dome
        {
            int n = 2;
            for (int i = 0; i < n; i++)
            {
                float a = (float)i / n, b = (float)(i + 1) / n;
                float ra = 0.0289f * a, rb = 0.0289f * b;
                float ya = LensY + 0.0007f * (1f - a * a), yb = LensY + 0.0007f * (1f - b * b);
                var na = new Vector2(2f * 0.0007f * ra / (0.0289f * 0.0289f), 1f).normalized;
                var nb = new Vector2(2f * 0.0007f * rb / (0.0289f * 0.0289f), 1f).normalized;
                Band(d, 1, ra, ya, rb, yb, na, nb, 0f, 0f, true, 0.0289f);
            }
        }
        // reflector: concave dish, normals face the axis and +Y
        {
            float k = (0.1058f - 0.0827f) / (0.0286f * 0.0286f);
            int n = 5;
            for (int i = n; i > 0; i--)
            {
                float ra = 0.0286f * i / n, rb = 0.0286f * (i - 1) / n;
                float ya = 0.0827f + k * ra * ra, yb = 0.0827f + k * rb * rb;
                var na = new Vector2(-2f * k * ra, 1f).normalized;
                var nb = new Vector2(-2f * k * rb, 1f).normalized;
                // walking from the rim to the centre, the dish faces +Y
                Band(d, 2, ra, ya, rb, yb, na, nb, 0f, 1f, false, 0f);
            }
        }
        // bulb: small sphere
        {
            float cy = 0.0883f, rad = 0.0072f;
            int n = 6;
            for (int i = 0; i < n; i++)
            {
                float a0 = Mathf.PI * i / n, a1 = Mathf.PI * (i + 1) / n;
                Band(d, 3, rad * Mathf.Sin(a0), cy + rad * Mathf.Cos(a0), rad * Mathf.Sin(a1), cy + rad * Mathf.Cos(a1),
                    new Vector2(Mathf.Sin(a0), Mathf.Cos(a0)), new Vector2(Mathf.Sin(a1), Mathf.Cos(a1)), 0f, 1f, false, 0f);
            }
        }

        // Refill the existing asset in place (Clear first) so references stay valid and the GPU copy is rebuilt.
        string path = Root + "/Flashlight_Look.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
        bool isNew = mesh == null;
        if (isNew) mesh = new UnityEngine.Mesh { name = "Flashlight_Look" };
        else mesh.Clear();
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.SetVertices(d.v);
        mesh.SetNormals(d.n);
        mesh.SetUVs(0, d.uv);
        mesh.subMeshCount = 4;
        for (int i = 0; i < 4; i++) mesh.SetTriangles(d.tris[i], i);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        if (isNew) AssetDatabase.CreateAsset(mesh, path);
        AssetDatabase.SetLabels(mesh, new[] { "AIGenerated" });
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    static void AddRibs(MeshData d, Seg cage)
    {
        float yb = CageY0 - 0.0002f, yf = CageY1 + 0.0002f;
        float v0 = RowV(cage, 0f), v1 = RowV(cage, 1f);
        System.Func<float, float> V = y => Mathf.Lerp(v0, v1, Mathf.Clamp01((y - CageY0) / (CageY1 - CageY0)));
        for (int k = 0; k < RibCount; k++)
        {
            float c = (RibOffset + 360f / RibCount * k) * Mathf.Deg2Rad - Mathf.PI;
            float hb = RibHalfBase * Mathf.Deg2Rad, ht = RibHalfTop * Mathf.Deg2Rad;
            // cross-section: base left, top left, three arcs across the top, top right, base right
            var pr = new List<Vector2>(); // (radius, phi)
            pr.Add(new Vector2(CageR - 0.0003f, c - hb));
            for (int i = 0; i <= 4; i++) pr.Add(new Vector2(RibTopR, Mathf.Lerp(c - ht, c + ht, i / 4f)));
            pr.Add(new Vector2(CageR - 0.0003f, c + hb));
            for (int e = 0; e < pr.Count - 1; e++)
            {
                bool top = e >= 1 && e <= 4;
                int b = d.v.Count;
                for (int end = 0; end < 2; end++)
                    for (int q = 0; q < 2; q++)
                    {
                        var p = pr[e + q];
                        float y = end == 0 ? yb : yf;
                        var pos = Pos(p.x, y, p.y);
                        d.v.Add(pos);
                        Vector3 nrm;
                        if (top) nrm = new Vector3(Mathf.Sin(p.y), 0f, -Mathf.Cos(p.y));
                        else
                        {
                            var a = Pos(pr[e].x, 0f, pr[e].y); var bb = Pos(pr[e + 1].x, 0f, pr[e + 1].y);
                            var edge = bb - a;
                            nrm = Vector3.Cross(Vector3.up, edge).normalized;
                            var mid = (a + bb) * 0.5f;
                            // sides lean towards the rib's own side: pick the direction pointing away from the rib centre
                            var ctr = Pos(RibTopR, 0f, c);
                            if (Vector3.Dot(nrm, mid - ctr) < 0f) nrm = -nrm;
                        }
                        d.n.Add(nrm);
                        d.uv.Add(new Vector2((p.y + Mathf.PI) / (2f * Mathf.PI), V(y)));
                    }
                // vertices: 0 = (q0,end0), 1 = (q1,end0), 2 = (q0,end1), 3 = (q1,end1)
                Vector3 want = (d.n[b] + d.n[b + 1]).normalized;
                Tri(d, 0, b, b + 2, b + 1, want);
                Tri(d, 0, b + 1, b + 2, b + 3, want);
            }
        }
    }

    // ---------------------------------------------------------------- painting helpers

    static float Sm(float a, float b, float x)
    {
        float t = Mathf.Clamp01((x - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

    static float Hash(int x, int y)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / (float)0x1000000;
        }
    }

    // value noise; period > 0 wraps the x axis so the texture stays seamless around the barrel
    static float VN(float x, float y, int period)
    {
        int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
        float fx = x - xi, fy = y - yi;
        fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
        int x0 = period > 0 ? ((xi % period) + period) % period : xi;
        int x1 = period > 0 ? (x0 + 1) % period : xi + 1;
        float a = Hash(x0, yi), b = Hash(x1, yi), c = Hash(x0, yi + 1), dd = Hash(x1, yi + 1);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, dd, fx), fy);
    }

    static float Rr(float x, float y, float cx, float cy, float hx, float hy, float r)
    {
        float qx = Mathf.Abs(x - cx) - (hx - r), qy = Mathf.Abs(y - cy) - (hy - r);
        return new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
    }

    static float Ds(float deg) { return deg * Mathf.Deg2Rad * BodyR; }

    static Color G(float v) { return new Color(v, v, v, 1f); }

    static float AngDist(float deg, float centre, float period)
    {
        float d = Mathf.Repeat(deg - centre + period * 0.5f, period) - period * 0.5f;
        return Mathf.Abs(d);
    }

    static Px Silver(float streak, float lift)
    {
        var p = new Px();
        float v = 0.66f + lift + (streak - 0.5f) * 0.16f;
        p.c = new Color(v, v * 1.01f, v * 1.03f, 1f);
        p.m = 0.92f;
        p.s = 0.5f + (streak - 0.5f) * 0.22f;
        p.h = (streak - 0.5f) * 0.5f;
        return p;
    }

    static Px Plastic(float shade, float grain, float smooth)
    {
        var p = new Px();
        float v = shade + (grain - 0.5f) * 0.03f;
        p.c = new Color(v, v, v * 1.05f, 1f);
        p.m = 0f;
        p.s = smooth + (grain - 0.5f) * 0.1f;
        p.h = (grain - 0.5f) * 0.4f;
        return p;
    }

    // ---------------------------------------------------------------- painting

    static Px Paint(Seg sg, float t, int px, float phi)
    {
        float r = Mathf.Lerp(sg.r0, sg.r1, t), y = Mathf.Lerp(sg.y0, sg.y1, t);
        float deg = phi * Mathf.Rad2Deg;
        float grain = VN(px * 0.9f, t * 90f + sg.row0, W);
        float streakAcross = VN(px * 1.7f, y * 25f, W);      // lines running along the axis
        float streakAround = VN(px * 0.05f, (sg.row0 + t * sg.rows) * 1.3f, 0); // lines running around the ring
        Px o;
        switch (sg.kind)
        {
            case Kind.TailFace:
                o = Plastic(0.16f, grain, 0.45f);
                o.m = 0.5f;
                foreach (float rr in new[] { 0.0100f, 0.0135f })
                    if (Mathf.Abs(r - rr) < 0.0004f) { o.c *= 0.45f; o.h -= 1.6f; }
                return o;
            case Kind.TailEdge:
                o = Silver(streakAround, -0.38f); o.m = 0.8f; o.s = 0.42f; return o;
            case Kind.TailCap:
                o = Plastic(0.15f, grain, 0.38f); o.m = 0.35f; return o;
            case Kind.TailRing:
            {
                float gap = Mathf.Min(AngDist(deg, 30f, 360f), Mathf.Min(AngDist(deg, 150f, 360f), AngDist(deg, -90f, 360f)));
                if (gap < 11f) { o = Plastic(0.10f, grain, 0.3f); if (gap > 9.5f) o.h -= 1f; return o; }
                return Silver(streakAround, 0f);
            }
            case Kind.Dark:
                return Plastic(0.10f, grain, 0.3f);
            case Kind.Collar:
            {
                o = Silver(streakAround, -0.02f);
                if (sg.Slanted) { o.c *= 0.8f; return o; }
                for (int k = 0; k < 6; k++)
                {
                    float sx = Mathf.DeltaAngle(deg, 30f + 60f * k) * Mathf.Deg2Rad * sg.r0;
                    float dd = Mathf.Sqrt(sx * sx + (y - 0.0575f) * (y - 0.0575f));
                    if (dd < 0.0011f) { o.c = G(0.07f); o.m = 0.3f; o.s = 0.4f; o.h = -1.4f; if (Mathf.Abs(sx) < 0.00018f && Mathf.Abs(y - 0.0575f) < 0.0008f) o.h = -2.5f; }
                    else if (dd < 0.0014f) { o.h = 0.6f; }
                }
                return o;
            }
            case Kind.HeadBack:
            {
                o = Plastic(0.14f, grain, 0.34f);
                for (int k = 0; k < 4; k++)
                {
                    float sx = Mathf.DeltaAngle(deg, 45f + 90f * k) * Mathf.Deg2Rad * sg.r0;
                    float dd = Mathf.Sqrt(sx * sx + (y - 0.0687f) * (y - 0.0687f));
                    if (dd < 0.0009f) { o.c = G(0.30f); o.m = 0.9f; o.s = 0.5f; o.h = -1.2f; }
                }
                return o;
            }
            case Kind.BackRing:
                if (sg.Slanted) { o = Silver(streakAround, -0.42f); o.m = 0.7f; o.s = 0.4f; return o; }
                return Plastic(0.14f, grain, 0.36f);
            case Kind.Cage:
            {
                float dr = AngDist(deg, RibOffset, 360f / RibCount);
                if (dr < RibHalfTop) { o = Plastic(0.105f, grain, 0.4f); o.c *= 1f + 0.55f * Sm(RibHalfTop - 2.2f, RibHalfTop, dr); return o; }
                if (dr < RibHalfBase) return Plastic(0.07f, grain, 0.3f);
                o = Plastic(0.045f, grain, 0.55f);
                o.h += Mathf.Sin(px * 0.9f) * 0.4f;
                return o;
            }
            case Kind.FrontRing:
            {
                float dw = AngDist(deg, RibOffset + 180f / RibCount, 720f / RibCount);
                if (!sg.Slanted && sg.y1 - sg.y0 > 0.003f && dw < 15f)
                {
                    o = Silver(streakAround, 0.02f);
                    if (dw > 13.4f) { o = Plastic(0.06f, grain, 0.3f); o.h -= 1f; }
                    return o;
                }
                if (sg.Slanted) { o = Silver(streakAround, -0.40f); o.m = 0.7f; o.s = 0.4f; return o; }
                return Plastic(0.15f, grain, 0.38f);
            }
            case Kind.FrontPlate:
            {
                float dw = AngDist(deg, RibOffset + 180f / RibCount, 720f / RibCount);
                if (dw < 15f && !(sg.r1 < 0.0300f && sg.r0 < 0.0300f))
                {
                    o = Silver(streakAround, 0.04f);
                    if (dw > 13.4f) { o = Plastic(0.06f, grain, 0.3f); o.h -= 1f; }
                    return o;
                }
                if (sg.Slanted) { o = Plastic(0.16f, grain, 0.4f); return o; }
                return Plastic(0.15f, grain, 0.38f);
            }
            case Kind.Bore:
                o = Plastic(0.03f, grain, 0.5f); return o;
            case Kind.Body:
                return PaintBody(phi, y, px, grain, streakAcross);
        }
        return Plastic(0.1f, grain, 0.3f);
    }

    static Px PaintBody(float phi, float y, int px, float grain, float streak)
    {
        float deg = Mathf.DeltaAngle(Phi0, phi * Mathf.Rad2Deg), ad = Mathf.Abs(deg), s = deg * Mathf.Deg2Rad * BodyR;
        Px o = Plastic(0.15f, grain, 0.33f);

        // rubber grip with diamond knurling over the sides and underside
        float grip = Sm(36.2f, 37.6f, ad) * Sm(-0.0875f, -0.0855f, y) * Sm(0.0510f, 0.0490f, y);
        if (grip > 0f)
        {
            float pa = s / 0.0034f, pb = y / 0.0062f;
            float f1 = Mathf.Abs(Mathf.Repeat(pa + pb, 1f) - 0.5f) * 2f, f2 = Mathf.Abs(Mathf.Repeat(pa - pb, 1f) - 0.5f) * 2f;
            float cell = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Max(f1, f2)), 0.55f);
            float groove = Sm(0.62f, 0.95f, Mathf.Max(f1, f2));
            var g = Plastic(0.115f, grain, 0.12f);
            g.c *= 0.55f + 0.95f * cell - 0.25f * groove;
            g.s = 0.12f + 0.28f * cell;
            g.h = cell * 6f + (grain - 0.5f) * 0.5f;
            o = Lerp(o, g, grip);
        }
        // groove where the grip meets the top plastic
        float edge = Mathf.Abs(ad - 36.9f);
        if (edge < 0.7f && y > -0.0855f && y < 0.0490f) { o.c *= 0.5f; o.h -= 3f * (1f - edge / 0.7f); }

        // silver strips along the top
        foreach (float sgn in new[] { -1f, 1f })
        {
            float sd = Rr(s, y, sgn * Ds(31f), -0.014f, Ds(4.5f), 0.0640f, Ds(4.5f));
            if (sd < 0f)
            {
                var m = Silver(streak, 0f);
                m.h = 1.6f * Sm(0f, -0.0006f, sd) + (streak - 0.5f) * 0.5f;
                if (sd > -0.00045f) m.c *= 0.85f;
                o = m;
            }
        }
        // silver tab and orange strip, on the right-hand shoulder
        {
            float sd = Rr(s, y, Ds(24.8f), -0.0230f, 0.0049f, 0.0205f, 0.0020f);
            if (sd < 0f)
            {
                var m = Silver(streak, 0.03f);
                m.h = 1.6f * Sm(0f, -0.0006f, sd);
                o = m;
                float rec = Rr(s, y, Ds(24f), -0.0230f, 0.0021f, 0.0155f, 0.0015f);
                if (rec < 0f)
                {
                    o = Plastic(0.03f, grain, 0.5f);
                    o.h = -2.4f * Sm(0f, -0.0005f, rec);
                    float st = Rr(s, y, Ds(24f), -0.0230f, 0.0009f, 0.0132f, 0.0009f);
                    float halo = Mathf.Exp(-Mathf.Max(st, 0f) / 0.0007f) * 0.28f;
                    float core = Sm(-0.0001f, -0.0005f, st);
                    var edgeC = new Color(1f, 0.60f, 0.07f);
                    var coreC = new Color(1f, 0.86f, 0.42f);
                    o.e = st < 0f ? Color.Lerp(edgeC, coreC, core) : edgeC * halo;
                    if (st < 0f) { o.c = new Color(1f, 0.6f, 0.12f); o.s = 0.3f; o.h += 1.0f; }
                }
            }
        }
        // display panel: recessed glass with four LED bars and a button at each end
        {
            float cy = 0.0345f;
            float sd = Rr(s, y, 0f, cy, 0.0062f, 0.0155f, 0.0018f);
            if (sd >= 0f && sd < 0.0010f)
            {
                o = Plastic(0.05f, grain, 0.3f);
                o.h = -1f * Sm(0.0010f, 0f, sd);
            }
            else if (sd < 0f && sd > -0.0009f)
            {
                o = Silver(streak, -0.30f);
                o.h = -2.8f * Sm(0f, -0.0009f, sd);
            }
            else if (sd <= -0.0009f)
            {
                o = new Px { c = new Color(0.012f, 0.016f, 0.026f), m = 0f, s = 0.9f, h = -2.8f };
                foreach (float by in new[] { cy - 0.0124f, cy + 0.0124f })
                {
                    float bs = Rr(s, y, 0f, by, 0.0034f, 0.0017f, 0.0006f);
                    if (bs < 0f) { o = Plastic(0.065f, grain, 0.35f); o.h = -2.0f + 1.6f * Sm(0f, -0.0004f, bs); }
                }
                // LED bars, slanted like parallelograms
                for (int i = 0; i < 4; i++)
                {
                    float yc = cy - 0.0086f + i * 0.0057f;
                    float lit = i < 3 ? 1f : 0.07f;
                    float sx = s - 0.55f * (y - yc);
                    float bs = Rr(sx, y, 0f, yc, 0.0030f, 0.0019f, 0.0004f);
                    var edgeC = new Color(0.08f, 0.52f, 1f);
                    var coreC = new Color(0.55f, 0.95f, 1f);
                    if (bs < 0f)
                    {
                        o.c = new Color(0.1f, 0.4f, 0.6f);
                        o.s = 0.7f;
                        o.h = -2.4f;
                        o.e = Color.Lerp(edgeC, coreC, Sm(-0.0002f, -0.0009f, bs)) * lit;
                    }
                    else
                    {
                        o.e += edgeC * (Mathf.Exp(-bs / 0.0009f) * 0.22f * lit);
                    }
                }
            }
        }
        // light wear
        float wear = VN(px * 0.06f, y * 160f, W);
        o.c *= 0.92f + 0.16f * wear;
        return o;
    }

    static Px Lerp(Px a, Px b, float t)
    {
        return new Px { c = Color.Lerp(a.c, b.c, t), e = Color.Lerp(a.e, b.e, t), m = Mathf.Lerp(a.m, b.m, t), s = Mathf.Lerp(a.s, b.s, t), h = Mathf.Lerp(a.h, b.h, t) };
    }

    class Maps { public Texture2D albedo, normal, metal, emis; }

    static Maps PaintTextures(List<Seg> segs)
    {
        var seg = new Seg[H];
        foreach (var sg in segs) for (int r = sg.row0; r < sg.row0 + sg.rows; r++) seg[r] = sg;
        var alb = new Color32[W * H]; var met = new Color32[W * H]; var emi = new Color32[W * H];
        var hgt = new float[W * H];
        for (int py = 0; py < H; py++)
        {
            var sg = seg[py];
            float t = (py - sg.row0 + 0.5f) / sg.rows;
            for (int px = 0; px < W; px++)
            {
                float phi = ((px + 0.5f) / W) * 2f * Mathf.PI - Mathf.PI;
                var p = Paint(sg, t, px, phi);
                int i = py * W + px;
                alb[i] = ToC32(p.c);
                met[i] = new Color32(B(p.m), 0, 0, B(p.s));
                // a faint glow of the surface's own colour keeps the shape readable in the dark (the night has almost no ambient light)
                Color lin = p.e.linear + p.c.linear * (Mathf.Lerp(0.9f, 0.22f, p.m) / EmissionScale);
                emi[i] = ToC32(new Color(Mathf.Min(lin.r, 1f), Mathf.Min(lin.g, 1f), Mathf.Min(lin.b, 1f)).gamma);
                hgt[i] = p.h;
            }
        }
        var nrm = new Color32[W * H];
        for (int py = 0; py < H; py++)
        {
            var sg = seg[py];
            for (int px = 0; px < W; px++)
            {
                int i = py * W + px;
                float dx = (hgt[py * W + (px + 1) % W] - hgt[py * W + (px + W - 1) % W]) * 0.5f;
                float up = py + 1 < H && seg[py + 1] == sg ? hgt[i + W] : hgt[i];
                float dn = py > 0 && seg[py - 1] == sg ? hgt[i - W] : hgt[i];
                float dy = (up - dn) * 0.5f;
                var n = new Vector3(-dx * 0.9f, -dy * 0.9f, 1f).normalized;
                nrm[i] = new Color32(B(n.x * 0.5f + 0.5f), B(n.y * 0.5f + 0.5f), B(n.z * 0.5f + 0.5f), 255);
            }
        }
        var m = new Maps();
        m.albedo = Save("Flashlight_Albedo", alb, true, false);
        m.normal = Save("Flashlight_Normal", nrm, false, true);
        m.metal = Save("Flashlight_MetalSmooth", met, false, false);
        m.emis = Save("Flashlight_Emission", emi, true, false);
        return m;
    }

    static byte B(float v) { return (byte)Mathf.RoundToInt(Mathf.Clamp01(v) * 255f); }
    static Color32 ToC32(Color c) { return new Color32(B(c.r), B(c.g), B(c.b), 255); }

    static Texture2D Save(string name, Color32[] px, bool srgb, bool normal, int w = W, int h = H)
    {
        string path = TexDir + "/" + name + ".png";
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false, !srgb);
        t.SetPixels32(px);
        t.Apply();
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        imp.sRGBTexture = srgb;
        imp.mipmapEnabled = true;
        imp.anisoLevel = 8;
        imp.maxTextureSize = 1024;
        imp.textureCompression = TextureImporterCompression.Compressed;
        imp.crunchedCompression = false;
        imp.wrapModeU = TextureWrapMode.Repeat;
        imp.wrapModeV = TextureWrapMode.Clamp;
        imp.alphaSource = TextureImporterAlphaSource.FromInput;
        imp.alphaIsTransparency = false;
        imp.SaveAndReimport();
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        AssetDatabase.SetLabels(tex, new[] { "AIGenerated" });
        return tex;
    }

    // ---------------------------------------------------------------- materials

    static Material Template(string original)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/PlayerFlashlight/Materials/" + original + ".mat");
        return m != null ? new Material(m) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
    }

    // The bundled materials use the specular workflow; the new ones use metallic maps.
    static void MetallicSetup(Material m)
    {
        m.SetFloat("_WorkflowMode", 1f);
        m.DisableKeyword("_SPECULAR_SETUP");
    }

    static Material Store(string name, Material fresh)
    {
        MetallicSetup(fresh);
        string path = MatDir + "/" + name + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing == null) { AssetDatabase.CreateAsset(fresh, path); existing = fresh; }
        else { existing.shader = fresh.shader; existing.CopyPropertiesFromMaterial(fresh); existing.shaderKeywords = fresh.shaderKeywords; Object.DestroyImmediate(fresh); }
        MetallicSetup(existing);
        if (existing.GetColor("_EmissionColor").maxColorComponent > 0f || existing.GetTexture("_EmissionMap") != null) existing.EnableKeyword("_EMISSION");
        existing.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        AssetDatabase.SetLabels(existing, new[] { "AIGenerated" });
        EditorUtility.SetDirty(existing);
        return existing;
    }

    static Material[] BuildMaterials(Maps t)
    {
        var body = Template("Flashlight_Body");
        body.name = "Flashlight_Look_Body";
        body.SetTexture("_BaseMap", t.albedo); body.SetColor("_BaseColor", Color.white);
        body.SetTexture("_BumpMap", t.normal); body.SetFloat("_BumpScale", 1f); body.EnableKeyword("_NORMALMAP");
        body.SetTexture("_MetallicGlossMap", t.metal); body.EnableKeyword("_METALLICSPECGLOSSMAP");
        body.SetFloat("_Metallic", 1f); body.SetFloat("_Smoothness", 1f); body.SetFloat("_SmoothnessTextureChannel", 0f);
        body.SetTexture("_EmissionMap", t.emis); body.SetColor("_EmissionColor", new Color(EmissionScale, EmissionScale, EmissionScale, 1f)); body.EnableKeyword("_EMISSION");
        body.SetTextureScale("_BaseMap", Vector2.one); body.SetTextureOffset("_BaseMap", Vector2.zero);

        var lensGlow = LensGlow();
        var lens = Template("Flashlight_Lens");
        lens.name = "Flashlight_Look_Lens";
        lens.SetTexture("_BaseMap", null); lens.SetTexture("_MetallicGlossMap", null);
        lens.SetColor("_BaseColor", new Color(0.62f, 0.78f, 0.9f, 0.28f));
        lens.SetFloat("_Smoothness", 0.96f); lens.SetFloat("_Metallic", 0f);
        lens.SetTexture("_EmissionMap", lensGlow); lens.EnableKeyword("_EMISSION"); lens.SetColor("_EmissionColor", Color.black);
        lens.DisableKeyword("_METALLICSPECGLOSSMAP");

        var refl = Template("Flashlight_Reflector");
        refl.name = "Flashlight_Look_Reflector";
        refl.SetColor("_BaseColor", new Color(0.86f, 0.87f, 0.9f, 1f));
        refl.SetFloat("_Metallic", 1f); refl.SetFloat("_Smoothness", 0.88f);

        var bulb = Template("Flashlight_Bulb");
        bulb.name = "Flashlight_Look_Bulb";
        bulb.SetColor("_BaseColor", new Color(1f, 0.97f, 0.9f, 0.6f));
        bulb.EnableKeyword("_EMISSION"); bulb.SetColor("_EmissionColor", Color.black);

        return new[] { Store("Flashlight_Look_Body", body), Store("Flashlight_Look_Lens", lens), Store("Flashlight_Look_Reflector", refl), Store("Flashlight_Look_Bulb", bulb) };
    }

    static Texture2D LensGlow()
    {
        const int n = 64;
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = new Vector2(x + 0.5f - n * 0.5f, y + 0.5f - n * 0.5f).magnitude / (n * 0.5f);
                float v = Mathf.Lerp(1f, 0.45f, Sm(0f, 0.95f, d)) * (1f - Sm(0.9f, 1f, d));
                byte b = B(v);
                px[y * n + x] = new Color32(b, b, b, 255);
            }
        string path = TexDir + "/Flashlight_LensGlow.png";
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        t.SetPixels32(px); t.Apply();
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.mipmapEnabled = false;
        imp.SaveAndReimport();
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        AssetDatabase.SetLabels(tex, new[] { "AIGenerated" });
        return tex;
    }
}
