using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class GearModelBuilder
{
    const string Dir = "Assets/Inventory/Items/";
    public const string MeshPath = Dir + "GearMesh.asset";
    public const string MaterialPath = Dir + "GearBrass.mat";
    const string AlbedoPath = Dir + "GearBrass_Albedo.png";
    const string MaskPath = Dir + "GearBrass_MetalSmooth.png";
    const string NormalPath = Dir + "GearBrass_Normal.png";
    const string AiLabel = "AIGenerated";

    // ---------------------------------------------------------------- shape
    // Gear axis = local Y, faces at +-Y. Same size as the old gear: 0.1 across, 0.014 thick at the teeth.
    const int Teeth = 18;
    const float Module = 0.005f;                                     // tooth size (pitch diameter / teeth)
    static readonly float Pressure = 20f * Mathf.Deg2Rad;            // standard pressure angle
    static readonly float Rp = Module * Teeth * 0.5f;                // pitch circle, 0.045
    static readonly float Ra = Rp + Module;                          // tip circle, 0.05
    static readonly float Rf = Rp - 1.25f * Module;                  // root circle, 0.03875
    static readonly float Rb = Rp * Mathf.Cos(20f * Mathf.Deg2Rad);  // base circle the involute unrolls from
    const float RimIn = 0.0315f;        // inside edge of the toothed rim
    const float HubOut = 0.0185f;       // outside edge of the raised hub
    const float Bore = 0.0125f;         // shaft hole (the ship's axle is 0.011 radius)
    const float BushingOut = Bore + 0.0018f;
    const float KeyHalfWidth = 0.003f, KeyDepth = 0.0155f;
    static readonly float KeyAngle = 90f * Mathf.Deg2Rad;
    const int Holes = 6;
    const float HoleCentre = 0.025f, HoleRadius = 0.0045f;
    const float HalfRim = 0.007f, HalfWeb = 0.0032f, HalfHub = 0.0095f;
    const float Chamfer = 0.0005f;

    // ---------------------------------------------------------------- texture layout
    // Faces are mapped straight from above (tips land at 0.03..0.97). Walls use two thin strips along the bottom
    // (tooth flanks) and top (bore, holes, hub and rim walls) edges of the same textures.
    const int Tex = 1024;
    const float UvScale = 0.47f / 0.05f;
    const float TeethBand0 = 0.002f, TeethBand1 = 0.022f;
    const float OtherBand0 = 0.978f, OtherBand1 = 0.998f;

    [MenuItem("Tools/Inventory/Rebuild Power Gear Model")]
    public static void Rebuild()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first."); return; }
        var mesh = BuildMesh();
        BuildTextures();
        BuildMaterial();
        AssetDatabase.SaveAssets();
        Debug.Log($"[Gear] Power Gear rebuilt: {mesh.vertexCount} vertices, {mesh.triangles.Length / 3} triangles; " +
                  "textures and GearBrass.mat updated.");
    }

    public static Mesh EnsureMesh()
    {
        var m = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        return m != null && m.uv.Length > 0 ? m : BuildMesh();   // the old flat gear had no UVs
    }

    public static Material EnsureMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (m != null && m.GetTexture("_BaseMap") != null) return m;
        BuildTextures();
        return BuildMaterial();
    }

    // ================================================================ mesh
    class MeshData
    {
        public readonly List<Vector3> V = new List<Vector3>();
        public readonly List<Vector3> N = new List<Vector3>();
        public readonly List<Vector2> UV = new List<Vector2>();
        public readonly List<int> T = new List<int>();

        public int Add(Vector3 p, Vector3 n, Vector2 uv) { V.Add(p); N.Add(n.normalized); UV.Add(uv); return V.Count - 1; }

        // Winds the triangle so it faces the way its vertex normals point.
        public void Tri(int a, int b, int c)
        {
            var fn = Vector3.Cross(V[b] - V[a], V[c] - V[a]);
            if (fn.sqrMagnitude < 1e-22f) return;
            if (Vector3.Dot(fn, N[a] + N[b] + N[c]) < 0f) { T.Add(a); T.Add(c); T.Add(b); }
            else { T.Add(a); T.Add(b); T.Add(c); }
        }

        public void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }
    }

    static Mesh BuildMesh()
    {
        var md = new MeshData();
        var web = WebAngles();
        var tooth = ToothOutline();
        var toothN = SegmentNormals(tooth, 1f);
        var toothIn = Inset(tooth, toothN, Chamfer);
        var rim = Circle(web, RimIn);
        var rimIn = Circle(web, RimIn + Chamfer);
        var hub = Circle(web, HubOut);
        var hubIn = Circle(web, HubOut - Chamfer);
        var bore = new List<Vector2>();
        foreach (float a in web) bore.Add(Polar(a, BoreAt(a)));
        var boreN = SegmentNormals(bore, -1f);
        var boreIn = Inset(bore, boreN, Chamfer);

        for (int s = -1; s <= 1; s += 2)
        {
            // Toothed rim: flat face, chamfers on both edges, the step down to the web.
            Zip(md, rimIn, toothIn, s * HalfRim, s);
            Chamfered(md, tooth, toothIn, toothN, s * (HalfRim - Chamfer), s * HalfRim, s);
            Chamfered(md, rim, rimIn, SegmentNormals(rim, -1f), s * (HalfRim - Chamfer), s * HalfRim, s);
            Wall(md, rim, -1f, s * HalfWeb, s * (HalfRim - Chamfer), false);
            WebFace(md, web, s * HalfWeb, s);
            // Raised hub with the bushing and keyway.
            Wall(md, hub, 1f, s * HalfWeb, s * (HalfHub - Chamfer), false);
            Chamfered(md, hub, hubIn, SegmentNormals(hub, 1f), s * (HalfHub - Chamfer), s * HalfHub, s);
            Zip(md, boreIn, hubIn, s * HalfHub, s);
            Chamfered(md, bore, boreIn, boreN, s * (HalfHub - Chamfer), s * HalfHub, s);
        }
        Wall(md, tooth, 1f, -(HalfRim - Chamfer), HalfRim - Chamfer, true);
        Wall(md, bore, -1f, -(HalfHub - Chamfer), HalfHub - Chamfer, false);
        HoleWalls(md, web);

        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        bool isNew = mesh == null;
        if (isNew) mesh = new Mesh();
        mesh.Clear();
        mesh.name = "GearMesh";
        mesh.indexFormat = md.V.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(md.V);
        mesh.SetNormals(md.N);
        mesh.SetUVs(0, md.UV);
        mesh.SetTriangles(md.T, 0);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        if (isNew) AssetDatabase.CreateAsset(mesh, MeshPath);
        else EditorUtility.SetDirty(mesh);
        Label(mesh);
        return mesh;
    }

    static Vector2 Polar(float a, float r) => new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
    static Vector3 At(Vector2 p, float y) => new Vector3(p.x, y, p.y);
    static Vector2 FaceUv(Vector2 p) => new Vector2(0.5f + p.x * UvScale, 0.5f + p.y * UvScale);
    static float Pitch => 2f * Mathf.PI / Teeth;
    static float Involute(float a) => Mathf.Tan(a) - a;
    static float HalfToothAtBase => Mathf.PI / (2f * Teeth) + Involute(Pressure);
    static float FilletWidth => 0.55f * (Pitch * 0.5f - HalfToothAtBase);

    static float HalfTooth(float r)
    {
        if (r >= Rb) return HalfToothAtBase - Involute(Mathf.Acos(Mathf.Min(1f, Rb / r)));
        float u = 1f - Mathf.Clamp01((r - Rf) / (Rb - Rf));
        return HalfToothAtBase + FilletWidth * (1f - Mathf.Sqrt(Mathf.Max(0f, 1f - u * u)));
    }

    static List<Vector2> ToothOutline()
    {
        var radii = new List<float>();
        for (int j = 0; j <= 6; j++) radii.Add(Rf + (Rb - Rf) * (1f - Mathf.Cos(j / 6f * Mathf.PI * 0.5f)));
        float roll = Mathf.Sqrt((Ra / Rb) * (Ra / Rb) - 1f);
        for (int j = 1; j <= 8; j++) { float t = roll * j / 8f; radii.Add(Rb * Mathf.Sqrt(1f + t * t)); }
        radii[radii.Count - 1] = Ra;

        var pts = new List<Vector2> { Polar(0f, Rf) };
        float tip = HalfTooth(Ra);
        for (int k = 0; k < Teeth; k++)
        {
            float c = (k + 0.5f) * Pitch;
            foreach (float r in radii) pts.Add(Polar(c - HalfTooth(r), r));
            for (int j = 1; j <= 3; j++) pts.Add(Polar(c - tip + 2f * tip * j / 4f, Ra));
            for (int j = radii.Count - 1; j >= 0; j--) pts.Add(Polar(c + HalfTooth(radii[j]), radii[j]));
            if (k < Teeth - 1) pts.Add(Polar((k + 1) * Pitch, Rf));
        }
        return pts;
    }

    static List<float> WebAngles()
    {
        var a = new List<float> { 0f };
        float beta = Mathf.Asin(HoleRadius / HoleCentre);
        float sector = 2f * Mathf.PI / Holes;
        for (int k = 0; k < Holes; k++)
        {
            float c = k * sector;
            for (int j = 0; j < 5; j++) a.Add(c - sector * 0.5f + (sector * 0.5f - beta) * j / 5f);
            for (int j = 0; j <= 16; j++) a.Add(c - beta * Mathf.Cos(Mathf.PI * j / 16f));
            for (int j = 1; j < 5; j++) a.Add(c + beta + (sector * 0.5f - beta) * j / 5f);
        }
        float db = Mathf.Asin(KeyHalfWidth / Bore), dc = Mathf.Atan2(KeyHalfWidth, KeyDepth);
        a.Add(KeyAngle); a.Add(KeyAngle - db); a.Add(KeyAngle + db); a.Add(KeyAngle - dc); a.Add(KeyAngle + dc);
        for (int i = 0; i < a.Count; i++) a[i] = Mathf.Repeat(a[i], 2f * Mathf.PI);
        a.Sort();
        var clean = new List<float>();
        foreach (float x in a)
            if ((clean.Count == 0 || x - clean[clean.Count - 1] > 1e-5f) && x < 2f * Mathf.PI - 1e-5f) clean.Add(x);
        return clean;
    }

    static float BoreAt(float a)
    {
        float d = Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, KeyAngle * Mathf.Rad2Deg)) * Mathf.Deg2Rad;
        if (d >= Mathf.PI * 0.5f) return Bore;
        float side = KeyHalfWidth / Mathf.Max(Mathf.Sin(d), 1e-6f);
        float bottom = KeyDepth / Mathf.Cos(d);
        return Mathf.Max(Bore, Mathf.Min(side, bottom));
    }

    static List<Vector2> Circle(List<float> angles, float r)
    {
        var l = new List<Vector2>(angles.Count);
        foreach (float a in angles) l.Add(Polar(a, r));
        return l;
    }

    static List<Vector2> SegmentNormals(List<Vector2> ring, float sign)
    {
        var n = new List<Vector2>(ring.Count);
        for (int i = 0; i < ring.Count; i++)
        {
            var d = ring[(i + 1) % ring.Count] - ring[i];
            n.Add(new Vector2(d.y, -d.x).normalized * sign);
        }
        return n;
    }

    static Vector2 SmoothNormal(List<Vector2> segN, int v) =>
        (segN[(v - 1 + segN.Count) % segN.Count] + segN[v]).normalized;

    static Vector2 WallNormal(List<Vector2> segN, int v, int s)
    {
        var a = segN[(v - 1 + segN.Count) % segN.Count];
        var b = segN[v % segN.Count];
        return Vector2.Dot(a, b) > 0.82f ? (a + b).normalized : segN[s];
    }

    static List<Vector2> Inset(List<Vector2> ring, List<Vector2> segN, float d)
    {
        var l = new List<Vector2>(ring.Count);
        for (int i = 0; i < ring.Count; i++)
        {
            var a = segN[(i - 1 + ring.Count) % ring.Count];
            var b = segN[i];
            l.Add(ring[i] - d * (a + b) / Mathf.Max(1f + Vector2.Dot(a, b), 0.3f));
        }
        return l;
    }

    static void Zip(MeshData md, List<Vector2> inner, List<Vector2> outer, float y, float side)
    {
        var up = new Vector3(0f, side, 0f);
        var ia = new int[inner.Count];
        var ib = new int[outer.Count];
        for (int i = 0; i < inner.Count; i++) ia[i] = md.Add(At(inner[i], y), up, FaceUv(inner[i]));
        for (int j = 0; j < outer.Count; j++) ib[j] = md.Add(At(outer[j], y), up, FaceUv(outer[j]));
        var aa = Unwrap(inner);
        var ab = Unwrap(outer);
        int na = inner.Count, nb = outer.Count, ci = 0, cj = 0;
        while (ci < na || cj < nb)
        {
            float nextA = ci < na ? (ci + 1 < na ? aa[ci + 1] : aa[0] + 2f * Mathf.PI) : float.MaxValue;
            float nextB = cj < nb ? (cj + 1 < nb ? ab[cj + 1] : ab[0] + 2f * Mathf.PI) : float.MaxValue;
            if (nextA <= nextB) { md.Tri(ia[ci % na], ia[(ci + 1) % na], ib[cj % nb]); ci++; }
            else { md.Tri(ia[ci % na], ib[(cj + 1) % nb], ib[cj % nb]); cj++; }
        }
    }

    static float[] Unwrap(List<Vector2> ring)
    {
        var a = new float[ring.Count];
        a[0] = Mathf.Atan2(ring[0].y, ring[0].x);
        for (int i = 1; i < ring.Count; i++)
        {
            float raw = Mathf.Atan2(ring[i].y, ring[i].x);
            a[i] = a[i - 1] + Mathf.DeltaAngle(a[i - 1] * Mathf.Rad2Deg, raw * Mathf.Rad2Deg) * Mathf.Deg2Rad;
        }
        return a;
    }

    static void Chamfered(MeshData md, List<Vector2> edge, List<Vector2> inset, List<Vector2> segN, float yEdge, float yFace, float side)
    {
        int n = edge.Count;
        var ie = new int[n];
        var ii = new int[n];
        for (int i = 0; i < n; i++)
        {
            var sn = SmoothNormal(segN, i);
            var nrm = new Vector3(sn.x, side, sn.y);
            ie[i] = md.Add(At(edge[i], yEdge), nrm, FaceUv(edge[i]));
            ii[i] = md.Add(At(inset[i], yFace), nrm, FaceUv(inset[i]));
        }
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            md.Quad(ie[i], ie[j], ii[j], ii[i]);
        }
    }

    static void Wall(MeshData md, List<Vector2> ring, float sign, float y0, float y1, bool teeth, List<Vector2> fixedNormals = null)
    {
        int n = ring.Count;
        var segN = SegmentNormals(ring, sign);
        float total = 0f;
        for (int i = 0; i < n; i++) total += (ring[(i + 1) % n] - ring[i]).magnitude;
        float k = Mathf.Max(1f, Mathf.Round(total * UvScale)) / total;  // whole number of texture repeats: no seam
        float u = 0f;
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            float len = (ring[j] - ring[i]).magnitude;
            var ni = fixedNormals != null ? fixedNormals[i] : WallNormal(segN, i, i);
            var nj = fixedNormals != null ? fixedNormals[j] : WallNormal(segN, j, i);
            var a = md.Add(At(ring[i], y0), new Vector3(ni.x, 0f, ni.y), new Vector2(u, WallV(y0, teeth)));
            var b = md.Add(At(ring[j], y0), new Vector3(nj.x, 0f, nj.y), new Vector2(u + len * k, WallV(y0, teeth)));
            var c = md.Add(At(ring[j], y1), new Vector3(nj.x, 0f, nj.y), new Vector2(u + len * k, WallV(y1, teeth)));
            var d = md.Add(At(ring[i], y1), new Vector3(ni.x, 0f, ni.y), new Vector2(u, WallV(y1, teeth)));
            md.Quad(a, b, c, d);
            u += len * k;
        }
    }

    static float WallV(float y, bool teeth) => teeth
        ? Mathf.Lerp(TeethBand0, TeethBand1, (y + HalfRim) / (2f * HalfRim))
        : Mathf.Lerp(OtherBand0, OtherBand1, (y + HalfHub) / (2f * HalfHub));

    // Where a lightening hole crosses the ray at angle a: near (lo) and far (hi) radius. False if it misses.
    static bool HoleSpan(float a, out int hole, out float lo, out float hi)
    {
        float sector = 2f * Mathf.PI / Holes;
        hole = Mathf.RoundToInt(a / sector) % Holes;
        float d = Mathf.DeltaAngle(hole * sector * Mathf.Rad2Deg, a * Mathf.Rad2Deg) * Mathf.Deg2Rad;
        float beta = Mathf.Asin(HoleRadius / HoleCentre);
        float mid = HoleCentre * Mathf.Cos(beta);
        lo = hi = mid;
        if (Mathf.Abs(d) > beta + 1e-5f) return false;
        float s = HoleCentre * Mathf.Sin(d);
        float w = Mathf.Sqrt(Mathf.Max(0f, HoleRadius * HoleRadius - s * s));
        lo = HoleCentre * Mathf.Cos(d) - w;
        hi = HoleCentre * Mathf.Cos(d) + w;
        return true;
    }

    static void WebFace(MeshData md, List<float> angles, float y, float side)
    {
        var up = new Vector3(0f, side, 0f);
        int n = angles.Count;
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            float ai = angles[i], aj = angles[j];
            bool inI = HoleSpan(ai, out int hI, out float loI, out float hiI);
            bool inJ = HoleSpan(aj, out int hJ, out float loJ, out float hiJ);
            float am = j == 0 ? (ai + aj + 2f * Mathf.PI) * 0.5f : (ai + aj) * 0.5f;
            bool open = inI && inJ && hI == hJ && HoleSpan(am, out _, out _, out _);
            int V(float a, float r) { var p = Polar(a, r); return md.Add(At(p, y), up, FaceUv(p)); }
            if (open)
            {
                md.Quad(V(ai, HubOut), V(aj, HubOut), V(aj, loJ), V(ai, loI));
                md.Quad(V(ai, hiI), V(aj, hiJ), V(aj, RimIn), V(ai, RimIn));
            }
            else
            {
                md.Quad(V(ai, HubOut), V(aj, HubOut), V(aj, loJ), V(ai, loI));
                md.Quad(V(ai, loI), V(aj, loJ), V(aj, RimIn), V(ai, RimIn));
            }
        }
    }

    static void HoleWalls(MeshData md, List<float> angles)
    {
        float sector = 2f * Mathf.PI / Holes;
        for (int h = 0; h < Holes; h++)
        {
            var inHole = new List<float>();
            foreach (float a in angles)
                if (HoleSpan(a, out int idx, out _, out _) && idx == h) inHole.Add(a);
            // Sort by angle relative to the hole's centre so the hole at angle 0 doesn't wrap.
            inHole.Sort((p, q) => Mathf.DeltaAngle(h * sector * Mathf.Rad2Deg, p * Mathf.Rad2Deg)
                .CompareTo(Mathf.DeltaAngle(h * sector * Mathf.Rad2Deg, q * Mathf.Rad2Deg)));
            var ring = new List<Vector2>();
            foreach (float a in inHole) { HoleSpan(a, out _, out float lo, out _); ring.Add(Polar(a, lo)); }
            for (int i = inHole.Count - 2; i >= 1; i--) { HoleSpan(inHole[i], out _, out _, out float hi); ring.Add(Polar(inHole[i], hi)); }
            var c = Polar(h * sector, HoleCentre);
            var normals = new List<Vector2>();
            foreach (var p in ring) normals.Add((c - p).normalized);
            Wall(md, ring, 1f, -HalfWeb, HalfWeb, false, normals);
        }
    }

    // ================================================================ textures
    struct Surface { public Color Col; public float Metal, Smooth, Height; }

    static readonly Color Brass = new Color(0.84f, 0.68f, 0.40f);
    static readonly Color Tarnished = new Color(0.50f, 0.37f, 0.19f);
    static readonly Color Polished = new Color(0.93f, 0.81f, 0.55f);
    static readonly Color Grime = new Color(0.10f, 0.08f, 0.055f);
    static readonly Color Steel = new Color(0.62f, 0.63f, 0.65f);

    static void BuildTextures()
    {
        const int n = Tex;
        var albedo = new Color32[n * n];
        var mask = new Color32[n * n];
        var height = new float[n * n];
        var scratches = Scratches(n);
        for (int py = 0; py < n; py++)
        {
            float v = (py + 0.5f) / n;
            for (int px = 0; px < n; px++)
            {
                float u = (px + 0.5f) / n;
                Surface s = v < 0.026f ? TeethWall(u, (v - TeethBand0) / (TeethBand1 - TeethBand0))
                          : v > 0.974f ? OtherWall(u, (v - OtherBand0) / (OtherBand1 - OtherBand0))
                          : Face((u - 0.5f) / UvScale, (v - 0.5f) / UvScale);
                int i = py * n + px;
                float sc = scratches[i];
                if (sc > 0f)
                {
                    s.Height -= 0.000012f * sc;
                    s.Col = Color.Lerp(s.Col, Polished, 0.35f * sc);
                    s.Smooth -= 0.12f * sc;
                }
                albedo[i] = (Color32)new Color(Mathf.Clamp01(s.Col.r), Mathf.Clamp01(s.Col.g), Mathf.Clamp01(s.Col.b), 1f);
                mask[i] = (Color32)new Color(Mathf.Clamp01(s.Metal), 0f, 0f, Mathf.Clamp01(s.Smooth));
                height[i] = s.Height;
            }
        }

        // Normals from the height field. A texel is this many world units on the faces and up the walls.
        float face = 1f / (n * UvScale);
        float teethUp = 2f * HalfRim / ((TeethBand1 - TeethBand0) * n);
        float otherUp = 2f * HalfHub / ((OtherBand1 - OtherBand0) * n);
        var normal = new Color32[n * n];
        for (int py = 0; py < n; py++)
        {
            float v = (py + 0.5f) / n;
            float dy = v < 0.026f ? teethUp : v > 0.974f ? otherUp : face;
            int up = (py + 1) % n, dn = (py - 1 + n) % n;
            for (int px = 0; px < n; px++)
            {
                int rt = (px + 1) % n, lf = (px - 1 + n) % n;
                float sx = (height[py * n + rt] - height[py * n + lf]) / (2f * face);
                float sy = (height[up * n + px] - height[dn * n + px]) / (2f * dy);
                var nv = new Vector3(-sx, -sy, 1f).normalized;
                normal[py * n + px] = (Color32)new Color(nv.x * 0.5f + 0.5f, nv.y * 0.5f + 0.5f, nv.z * 0.5f + 0.5f, 1f);
            }
        }

        WriteTexture(AlbedoPath, albedo, n, srgb: true, alpha: false, isNormal: false);
        WriteTexture(MaskPath, mask, n, srgb: false, alpha: true, isNormal: false);
        WriteTexture(NormalPath, normal, n, srgb: false, alpha: false, isNormal: true);
    }

    static void WriteTexture(string path, Color32[] px, int n, bool srgb, bool alpha, bool isNormal)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.SetPixels32(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        ti.sRGBTexture = srgb;
        ti.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
        ti.alphaIsTransparency = false;
        ti.mipmapEnabled = true;
        ti.wrapMode = TextureWrapMode.Repeat;
        ti.filterMode = FilterMode.Trilinear;
        ti.anisoLevel = 4;
        ti.maxTextureSize = n;
        ti.textureCompression = TextureImporterCompression.Compressed;
        ti.SaveAndReimport();
        Label(AssetDatabase.LoadMainAssetAtPath(path));
    }

    static Surface Face(float x, float z)
    {
        float r = Mathf.Sqrt(x * x + z * z);
        float a = Mathf.Atan2(z, x);
        float blot = Fbm(x * 150f + 3.1f, z * 150f - 7.7f);
        float grain = Noise(x * 1800f, z * 1800f);
        Color col = Brass;
        float smooth = 0.62f, wear = 0f, dirt = 0f, ringLen, ringAmp, h = 0f;

        if (r < BushingOut)
        {
            // Steel bushing pressed into the hub, with a thin seam round it.
            col = Steel; smooth = 0.66f; ringLen = 0.0005f; ringAmp = 0.000010f;
            wear = 1f - Smooth(0f, 0.0008f, r - BoreAt(a));
        }
        else if (r < HubOut)
        {
            ringLen = 0.0007f; ringAmp = 0.00001f;
            wear = 1f - Smooth(0f, 0.0012f, HubOut - r);
            // Punched timing mark opposite the keyway.
            var mark = Polar(KeyAngle + Mathf.PI, (BushingOut + HubOut) * 0.5f);
            float dm = Vector2.Distance(new Vector2(x, z), mark) / 0.0006f;
            if (dm < 1f) { h -= 0.00012f * Mathf.Sqrt(1f - dm * dm); dirt = 0.35f; }
        }
        else if (r < RimIn)
        {
            // The thinner web: a rougher cut, oily dirt in the inside corners and round the holes.
            col = Brass * 0.93f; smooth = 0.5f; ringLen = 0.0012f; ringAmp = 0.00002f;
            dirt = Mathf.Max(1f - Smooth(0f, 0.0035f, r - HubOut), 1f - Smooth(0f, 0.0035f, RimIn - r));
            float sector = 2f * Mathf.PI / Holes;
            var hc = Polar(Mathf.Round(a / sector) * sector, HoleCentre);
            float holeEdge = Mathf.Abs(Vector2.Distance(new Vector2(x, z), hc) - HoleRadius);
            dirt = Mathf.Max(dirt, 0.5f * (1f - Smooth(0f, 0.0014f, holeEdge)));
        }
        else
        {
            ringLen = 0.0008f; ringAmp = 0.000014f;
            wear = 1f - Smooth(0f, 0.0016f, Mathf.Min(r - RimIn, ToothEdge(r, a)));
        }

        // Lathe rings: concentric tool marks, slightly uneven in depth.
        float phase = 2f * Mathf.PI * r / ringLen + 2.5f * Noise(r * 2500f, 0.5f);   // tool passes aren't perfectly even
        float chatter = 0.7f + 0.3f * Mathf.Sin(a * 7f + r * 900f);
        h += ringAmp * Mathf.Sin(phase) * chatter;
        col *= 1f + 0.035f * Mathf.Sin(phase);
        if (r > BushingOut - 0.0002f && r < BushingOut + 0.0002f) { h -= 0.00004f; dirt = Mathf.Max(dirt, 0.6f); }

        float tarnish = Smooth(0.42f, 0.72f, blot) * 0.85f * (1f - wear);
        col = Color.Lerp(col, r < BushingOut ? Steel * 0.6f : Tarnished, tarnish);
        smooth -= 0.22f * tarnish;
        col = Color.Lerp(col, r < BushingOut ? Steel * 1.2f : Polished, 0.8f * wear);
        smooth = Mathf.Lerp(smooth, 0.8f, 0.8f * wear);
        dirt *= 0.5f + 0.5f * Fbm(x * 400f - 1.3f, z * 400f + 5.2f);
        col = Color.Lerp(col, Grime, 0.85f * dirt);
        smooth = Mathf.Lerp(smooth, 0.42f, dirt);
        col *= 0.96f + 0.08f * grain;
        smooth += (grain - 0.5f) * 0.06f;
        return new Surface { Col = col, Metal = 1f - 0.85f * dirt, Smooth = smooth, Height = h };
    }

    static float ToothEdge(float r, float a)
    {
        float c = (Mathf.Floor(a / Pitch) + 0.5f) * Pitch;
        float d = Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, c * Mathf.Rad2Deg)) * Mathf.Deg2Rad;
        float rOut;
        if (d <= HalfTooth(Ra)) rOut = Ra;
        else if (d >= HalfTooth(Rf)) rOut = Rf;
        else
        {
            float lo = Rf, hi = Ra;
            for (int i = 0; i < 12; i++) { float m = (lo + hi) * 0.5f; if (HalfTooth(m) > d) lo = m; else hi = m; }
            rOut = (lo + hi) * 0.5f;
        }
        float edge = rOut - r;
        if (r >= Rf && r <= Ra) edge = Mathf.Min(edge, (HalfTooth(r) - d) * r);
        return edge;
    }

    static Surface TeethWall(float u, float s)
    {
        s = Mathf.Clamp01(s);
        float streak = 0.5f * PNoise(u, 70) + 0.3f * PNoise(u, 190) + 0.2f * PNoise(u, 430);
        float contact = Smooth(0.15f, 0.5f, 1f - Mathf.Abs(2f * s - 1f));
        float tarnish = Smooth(0.5f, 0.8f, PNoise(u, 11)) * 0.6f * (1f - contact);
        float edgeOil = 1f - Smooth(0f, 0.14f, Mathf.Min(s, 1f - s));
        var col = Color.Lerp(Brass * 0.95f, Polished, 0.55f * contact);
        col = Color.Lerp(col, Tarnished, tarnish);
        col *= 0.94f + 0.12f * streak;
        col = Color.Lerp(col, Grime, 0.35f * edgeOil);
        float smooth = 0.55f + 0.25f * contact - 0.15f * tarnish - 0.1f * edgeOil;
        return new Surface { Col = col, Metal = 1f - 0.3f * edgeOil, Smooth = smooth, Height = 0.000012f * (streak - 0.5f) };
    }

    static Surface OtherWall(float u, float s)
    {
        s = Mathf.Clamp01(s);
        float rings = Mathf.Sin(2f * Mathf.PI * (s * 16f + 0.3f * PNoise(u, 9)));
        float tarnish = Smooth(0.45f, 0.8f, PNoise(u, 13)) * 0.7f;
        var col = Color.Lerp(Brass * 0.88f, Tarnished, tarnish) * (0.97f + 0.03f * rings);
        return new Surface { Col = col, Metal = 1f, Smooth = 0.5f - 0.15f * tarnish, Height = 0.00001f * rings };
    }

    static float[] Scratches(int n)
    {
        var buf = new float[n * n];
        var rnd = new System.Random(18);
        float R() => (float)rnd.NextDouble();
        for (int k = 0; k < 140; k++)
        {
            var p = Polar(R() * 2f * Mathf.PI, Mathf.Lerp(BushingOut, Ra, Mathf.Sqrt(R())));
            float dir = R() * 2f * Mathf.PI, bend = (R() - 0.5f) * 60f;
            float len = 0.0015f + 0.005f * R(), depth = 0.3f + 0.7f * R();
            int steps = Mathf.CeilToInt(len * UvScale * n * 2f);
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps;
                float ang = dir + bend * (t - 0.5f) * len;
                var q = p + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * (t - 0.5f) * len;
                float w = depth * Mathf.Sin(t * Mathf.PI);
                float fx = (0.5f + q.x * UvScale) * n - 0.5f, fy = (0.5f + q.y * UvScale) * n - 0.5f;
                int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
                float tx = fx - x0, ty = fy - y0;
                Splat(buf, n, x0, y0, w * (1f - tx) * (1f - ty));
                Splat(buf, n, x0 + 1, y0, w * tx * (1f - ty));
                Splat(buf, n, x0, y0 + 1, w * (1f - tx) * ty);
                Splat(buf, n, x0 + 1, y0 + 1, w * tx * ty);
            }
        }
        return buf;
    }

    static void Splat(float[] buf, int n, int x, int y, float w)
    {
        if (x < 0 || y < 0 || x >= n || y >= n) return;
        int i = y * n + x;
        buf[i] = Mathf.Max(buf[i], w);
    }

    // ---------------------------------------------------------------- noise
    static float Smooth(float e0, float e1, float x) { float t = Mathf.Clamp01((x - e0) / (e1 - e0)); return t * t * (3f - 2f * t); }

    static float Hash(int x, int y)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffffff) / 16777215f;
        }
    }

    static float Noise(float x, float y)
    {
        int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
        float fx = x - xi, fy = y - yi;
        fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
        float a = Mathf.Lerp(Hash(xi, yi), Hash(xi + 1, yi), fx);
        float b = Mathf.Lerp(Hash(xi, yi + 1), Hash(xi + 1, yi + 1), fx);
        return Mathf.Lerp(a, b, fy);
    }

    static float Fbm(float x, float y)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        for (int o = 0; o < 4; o++) { sum += amp * Noise(x, y); norm += amp; x = x * 2.03f + 17.1f; y = y * 2.03f - 9.4f; amp *= 0.5f; }
        return sum / norm;
    }

    static float PNoise(float u, int cells)
    {
        float x = Mathf.Repeat(u, 1f) * cells;
        int i = Mathf.FloorToInt(x);
        float f = x - i;
        f = f * f * (3f - 2f * f);
        return Mathf.Lerp(Hash(i % cells, cells), Hash((i + 1) % cells, cells), f);
    }

    // ================================================================ material
    static Material BuildMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        bool isNew = m == null;
        if (isNew) m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(AlbedoPath);
        var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(MaskPath);
        var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(NormalPath);
        m.SetColor("_BaseColor", Color.white);
        m.SetTexture("_BaseMap", albedo);
        m.SetTexture("_MetallicGlossMap", mask);
        m.SetFloat("_Metallic", 1f);
        m.SetFloat("_Smoothness", 1f);              // multiplies the map's alpha
        m.SetFloat("_SmoothnessTextureChannel", 0f);
        m.EnableKeyword("_METALLICSPECGLOSSMAP");
        m.SetTexture("_BumpMap", normal);
        m.SetFloat("_BumpScale", 1f);
        m.EnableKeyword("_NORMALMAP");
        // A faint glow from the brass itself so the part can still be found in the dark (the old gear glowed orange).
        m.SetTexture("_EmissionMap", albedo);
        m.SetColor("_EmissionColor", new Color(0.05f, 0.05f, 0.05f));
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        m.SetFloat("_EnvironmentReflections", 1f);
        m.SetFloat("_SpecularHighlights", 1f);
        if (isNew) AssetDatabase.CreateAsset(m, MaterialPath);
        else EditorUtility.SetDirty(m);
        Label(m);
        return m;
    }

    static void Label(Object o)
    {
        if (o == null) return;
        var labels = new List<string>(AssetDatabase.GetLabels(o));
        if (labels.Contains(AiLabel)) return;
        labels.Add(AiLabel);
        AssetDatabase.SetLabels(o, labels.ToArray());
    }
}
