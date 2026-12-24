using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

public static class RedGlowBuilder
{
    public const float GroundY = 0.937f;
    const string RootName = "Red Glow";
    const string Folder = "Assets/Environment/Atmosphere";
    const string MixFolderName = "Mix";
    const int MaxLights = 12;
    const float LightScale = 0.6f;
    const int LightBudget = 88;
    const int HazeBudget = 700;
    const string LayoutPath = "Assets/Environment/Basalt/basalt_layout.json";
    static readonly Color CyanHaze = new Color(0.08f, 0.82f, 0.95f);
    static readonly Color CyanLight = new Color(0.3f, 0.92f, 1f);
    static readonly string[] PureTints = { "Red", "Blue", "Green", "Purple" };
    static readonly float[] TintStrength = { 1f, 1.25f, 0.6f, 1.1f };
    const string TintLetters = "RBGP";
    static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

    // Playable ground (world x/z) and the things the glow keeps away from.
    static Rect Map { get { return MapSize.NewRect; } }
    static readonly Vector2 ShipMin = new Vector2(15.8f, 9.2f), ShipMax = new Vector2(19.6f, 13.0f);
    static readonly Vector2 Mouth = new Vector2(17.47f, 11.32f), MouthDir = new Vector2(-0.72f, 0.69f);
    static readonly Rect WeighingGate = Rect.MinMaxRect(13.3f, 17.5f, 18.8f, 23.5f);
    static readonly Rect Lightwell = Rect.MinMaxRect(5.5f, 10.4f, 11.8f, 15.3f);
    static readonly Vector3[] Avoid =
    {
        new Vector3(5.75f, 10.78f, 1.5f),    // Lightwell circle
        new Vector3(16.06f, 22.84f, 1.5f),   // Cache circle
        new Vector3(25.8f, 10.8f, 3f),       // Red Pill Monster patrol
        new Vector3(11.2f, 22.25f, 1.5f),    // Skitter Nest
        new Vector3(24.1f, 20.5f, 1.5f),     // Brute Pocket
        new Vector3(11.59f, 12.15f, 1.2f),   // Oxygen Boost
        new Vector3(24.6f, 23.2f, 1.2f),
    };
    static readonly string[] RockWords = { "mountain", "rock", "basalt", "boulder", "column", "canyon", "cliff", "slab", "spire", "cluster" };

    class Spot
    {
        public Vector3 pos; public float range, intensity, score;
        public bool cyan;
    }

    class Haze
    {
        public float x, z, width, height;
        public bool round;
        public string tint;
        public Haze(float x, float z, float width, float height) { this.x = x; this.z = z; this.width = width; this.height = height; }
    }

    [MenuItem("Tools/Environment/Build Red Glow")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Red Glow: stop Play mode first."); return; }

        var old = GameObject.Find(RootName);
        if (old != null) Object.DestroyImmediate(old);
        var root = new GameObject(RootName);
        var rnd = new System.Random(2024);
        materials.Clear();

        var maze = MazeLayout.Get();
        var spots = PlaceLights(rnd, maze);
        var hazes = PlaceHaze(rnd, spots);
        // every third patch is a ball of haze instead of a flat glow
        for (int i = 2; i < hazes.Count; i += 3) hazes[i].round = true;
        AddMazeGlow(maze, spots, hazes);

        var lights = new GameObject("Lights").transform; lights.SetParent(root.transform, false);
        int n = 0;
        foreach (var s in spots)
        {
            var go = new GameObject("Glow " + (++n).ToString("00"));
            go.transform.SetParent(lights, false); go.transform.position = s.pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = s.cyan ? CyanLight : MapCorners.LightColorAt(new Vector2(s.pos.x, s.pos.z)); l.intensity = s.intensity; l.range = s.range * LightScale;
            l.shadows = LightShadows.None; l.bounceIntensity = 0f; l.lightmapBakeType = LightmapBakeType.Realtime;
        }

        var quad = Resources.GetBuiltinResource<UnityEngine.Mesh>("Quad.fbx");
        var hz = new GameObject("Haze").transform; hz.SetParent(root.transform, false);
        var tintCount = new SortedDictionary<string, int>();
        n = 0;
        foreach (var h in hazes)
        {
            var tint = h.tint ?? TintAt(new Vector2(h.x, h.z));
            int c;
            tintCount.TryGetValue(tint, out c);
            tintCount[tint] = c + 1;
            var go = new GameObject((h.round ? "Haze Ball " : "Haze ") + tint + " " + (++n).ToString("00"));
            go.transform.SetParent(hz, false);
            if (h.round)
            {
                // sunk a little into the ground, like a dome of glowing mist
                float d = BallSize(h);
                go.transform.position = new Vector3(h.x, GroundY + d * 0.38f, h.z);
                go.transform.localScale = new Vector3(d, d, 1f);
            }
            else
            {
                go.transform.position = new Vector3(h.x, GroundY + h.height * 0.5f, h.z);
                go.transform.localScale = new Vector3(h.width, h.height, 1f);
            }
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = HazeMaterial(tint, h.round);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        AssetDatabase.SaveAssets();
        root.AddComponent<RedGlowController>();
        var mix = new StringBuilder();
        foreach (var kv in tintCount) mix.Append(" " + kv.Key + "=" + kv.Value);
        Debug.Log("Red Glow built: " + lights.childCount + " lights, " + hz.childCount + " haze patches, tints:" + mix);
    }

    static float BallSize(Haze h) { return Mathf.Clamp(h.height * 1.5f, 1.6f, 3.4f); }

    // Lights go in the nooks between rocks: free space right beside a rock base that is walled in on several sides.
    static List<Spot> PlaceLights(System.Random rnd, MazeLayout.Layout maze)
    {
        var rocks = new HashSet<Collider>();
        foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
            if (IsRock(c)) rocks.Add(c);
        Physics.SyncTransforms();

        var found = new List<Spot>();
        var hits = new Collider[32];
        var dirs = new Vector3[8];
        for (int i = 0; i < 8; i++) dirs[i] = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;

        for (float x = Map.xMin + 0.2f; x < Map.xMax; x += 0.25f)
            for (float z = Map.yMin + 0.2f; z < Map.yMax; z += 0.25f)
            {
                var p = new Vector3(x, GroundY + 0.18f, z);
                if (InClear(maze, new Vector2(x, z))) continue;
                if (Blocked(p, 2.0f) != null) continue;
                if (Touches(p, 0.22f, rocks, hits) > 0) continue;
                if (Touches(p, 0.5f, rocks, hits) == 0) continue;
                int around = 0;
                foreach (var d in dirs)
                    foreach (var h in Physics.RaycastAll(p, d, 1.2f, ~0, QueryTriggerInteraction.Ignore))
                        if (rocks.Contains(h.collider)) { around++; break; }
                if (around < 4) continue;
                int mass = Touches(p, 1.4f, rocks, hits);
                found.Add(new Spot { pos = p, score = around + 0.4f * Mathf.Min(mass, 8) + (float)rnd.NextDouble() * 1.5f });
            }

        found.Sort((a, b) => b.score.CompareTo(a.score));
        var picked = new List<Spot>();
        foreach (var s in found)
        {
            if (picked.Count >= MaxLights) break;
            bool far = true;
            foreach (var q in picked) if ((q.pos - s.pos).sqrMagnitude < 3.4f * 3.4f) { far = false; break; }
            if (!far) continue;
            s.pos.y = GroundY + 0.12f + (float)rnd.NextDouble() * 0.18f;
            s.range = 2.4f + (float)rnd.NextDouble() * 0.6f;
            s.intensity = 0.6f + (float)rnd.NextDouble() * 0.15f;
            if (Blocked(s.pos, s.range) != null) continue;
            picked.Add(s);
        }
        if (picked.Count == 0) Debug.LogWarning("Red Glow: found no rock nooks, no lights placed. Are there rock colliders in the scene?");
        return picked;
    }

    static bool InClear(MazeLayout.Layout maze, Vector2 p)
    {
        foreach (var z in maze.zones) if (Vector2.Distance(p, z.centre) < z.clearRadius + 0.3f) return true;
        return false;
    }

    static void AddMazeGlow(MazeLayout.Layout maze, List<Spot> spots, List<Haze> hazes)
    {
        var rnd = new System.Random(5150);
        var taken = new List<Vector2>();
        foreach (var h in hazes) taken.Add(new Vector2(h.x, h.z));
        foreach (var ps in maze.passages) if (ps.zoneA == 0 || ps.zoneB == 0) AddHubOpening(maze, spots, hazes, taken, ps, rnd);
        foreach (var ps in maze.passages) if (ps.zoneA != 0 && ps.zoneB != 0) AddPassageGlow(maze, spots, hazes, taken, ps, rnd);
        foreach (var z in maze.zones) AddZoneGlow(maze, spots, hazes, taken, z, rnd);
        AddStubGlow(maze, hazes, taken, rnd);
        AddRingGlow(maze, spots, hazes, taken, rnd);
        AddWallGlow(maze, spots, hazes, taken, rnd);
    }

    static bool AddSpot(List<Spot> spots, Spot s)
    {
        if (spots.Count >= LightBudget || Blocked(s.pos, s.range) != null) return false;
        spots.Add(s);
        return true;
    }

    static bool AddHaze(MazeLayout.Layout maze, List<Haze> hazes, List<Vector2> taken, Haze h, float spacing)
    {
        if (hazes.Count >= HazeBudget) return false;
        var p = new Vector2(h.x, h.z);
        if (!Map.Contains(p)) return false;
        if (Grow(Lightwell, 0.4f).Contains(p)) return false;
        foreach (var a in Avoid) if (Vector2.Distance(p, new Vector2(a.x, a.y)) < a.z + 1f) return false;
        float half = (h.round ? BallSize(h) : h.width) * 0.5f;
        foreach (var z in maze.zones) if (Vector2.Distance(p, z.centre) < z.clearRadius + half * 0.8f) return false;
        foreach (var t in taken) if (Vector2.Distance(p, t) < spacing) return false;
        taken.Add(p);
        hazes.Add(h);
        return true;
    }

    static void AddHubOpening(MazeLayout.Layout maze, List<Spot> spots, List<Haze> hazes, List<Vector2> taken, MazeLayout.Passage ps, System.Random rnd)
    {
        Vector2 outv = ps.zoneA == 0 ? ps.across : -ps.across;
        Vector2 side = new Vector2(-outv.y, outv.x);
        float half = ps.width * 0.5f + 0.4f;
        for (int s = -1; s <= 1; s += 2)
        {
            Vector2 p = ps.pos + side * (half * s) + outv * 0.3f;
            AddHaze(maze, hazes, taken, new Haze(p.x, p.y, 2.2f + Jit(rnd, 0.2f), 1.5f) { tint = "Cyan" }, 1.2f);
        }
        Vector2 o = ps.pos + outv * (ps.depth * 0.5f + 0.9f);
        AddHaze(maze, hazes, taken, new Haze(o.x, o.y, 2.4f, 1.4f) { tint = "Cyan" }, 1.2f);
        Vector2 lp = ps.pos + outv * 0.9f;
        AddSpot(spots, new Spot { pos = new Vector3(lp.x, GroundY + 0.3f, lp.y), range = 3.0f, intensity = 0.9f, cyan = true });
    }

    static void AddPassageGlow(MazeLayout.Layout maze, List<Spot> spots, List<Haze> hazes, List<Vector2> taken, MazeLayout.Passage ps, System.Random rnd)
    {
        float step = ps.depth * 0.5f + 0.7f;
        if (ps.locked)
        {
            bool aInner = ps.zoneA >= 1 && ps.zoneA <= MazeLayout.InnerZones;
            Vector2 q = ps.pos + ps.across * (aInner ? -step : step);
            AddHaze(maze, hazes, taken, new Haze(q.x, q.y, 1.7f, 1.0f), 1.2f);
            return;
        }
        for (int s = -1; s <= 1; s += 2)
        {
            Vector2 p = ps.pos + ps.across * (step * s);
            AddHaze(maze, hazes, taken, new Haze(p.x, p.y, 2.2f + Jit(rnd, 0.2f), 1.5f + Jit(rnd, 0.15f)), 1.2f);
        }
        Vector2 lp = ps.pos + ps.across * 0.3f;
        AddSpot(spots, new Spot { pos = new Vector3(lp.x, GroundY + 0.3f, lp.y), range = 2.4f, intensity = 0.7f });
    }

    static void AddZoneGlow(MazeLayout.Layout maze, List<Spot> spots, List<Haze> hazes, List<Vector2> taken, MazeLayout.Zone z, System.Random rnd)
    {
        Vector2 outv = z.centre - MazeLayout.HubCentre;
        outv = outv.sqrMagnitude < 1e-6f ? Vector2.up : outv.normalized;
        float need = z.clearRadius + 2.2f;
        float[] turns = { 0f, 30f, -30f, 60f, -60f, 90f, -90f, 135f, -135f, 180f };
        Vector2 dir = outv;
        float reach = 0f;
        foreach (float deg in turns)
        {
            float a = deg * Mathf.Deg2Rad, cs = Mathf.Cos(a), sn = Mathf.Sin(a);
            Vector2 d = new Vector2(outv.x * cs - outv.y * sn, outv.x * sn + outv.y * cs);
            float t = RayExit(z.outline, z.centre, d);
            if (t > reach) { reach = t; dir = d; }
            if (t >= need) { reach = t; dir = d; break; }
        }
        if (reach <= 0f || reach > 60f) reach = z.clearRadius + 3.5f;
        float tLight = Mathf.Max(z.clearRadius + 0.9f, reach - 1.9f);
        float tHaze = Mathf.Max(z.clearRadius + 1.7f, reach - 1.0f);
        Vector2 lp = z.centre + dir * tLight, hp = z.centre + dir * tHaze;
        AddSpot(spots, new Spot { pos = new Vector3(lp.x, GroundY + 0.35f, lp.y), range = 3.0f, intensity = 0.5f });
        AddHaze(maze, hazes, taken, new Haze(hp.x, hp.y, 3.0f + Jit(rnd, 0.5f), 1.15f + Jit(rnd, 0.15f)), 1.2f);
    }

    static float RayExit(List<Vector2> poly, Vector2 o, Vector2 d)
    {
        float best = float.MaxValue;
        if (poly == null) return best;
        for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
        {
            Vector2 a = poly[j], e = poly[i] - a;
            float den = d.x * e.y - d.y * e.x;
            if (Mathf.Abs(den) < 1e-6f) continue;
            Vector2 ao = a - o;
            float t = (ao.x * e.y - ao.y * e.x) / den;
            float u = (ao.x * d.y - ao.y * d.x) / den;
            if (t > 1e-4f && u >= 0f && u <= 1f && t < best) best = t;
        }
        return best;
    }

    static void AddStubGlow(MazeLayout.Layout maze, List<Haze> hazes, List<Vector2> taken, System.Random rnd)
    {
        var tips = new List<Vector2>(maze.stubTips);
        foreach (var w in maze.walls)
        {
            if (w.kind != "stub" || w.pts.Count == 0) continue;
            Vector2 e = w.pts[w.pts.Count - 1];
            bool known = false;
            foreach (var t in tips) if ((t - e).sqrMagnitude < 0.09f) { known = true; break; }
            if (!known) tips.Add(e);
        }
        foreach (var t in tips)
            AddHaze(maze, hazes, taken, new Haze(t.x, t.y, 1.5f + Jit(rnd, 0.2f), 1.2f + Jit(rnd, 0.15f)), 1.2f);
    }

    static bool NearPassage(MazeLayout.Layout maze, Vector2 p, float extra, bool hubOnly)
    {
        foreach (var ps in maze.passages)
        {
            if (hubOnly && ps.zoneA != 0 && ps.zoneB != 0) continue;
            if (Vector2.Distance(p, ps.pos) < ps.width * 0.5f + extra) return true;
        }
        return false;
    }

    static void AddRingGlow(MazeLayout.Layout maze, List<Spot> spots, List<Haze> hazes, List<Vector2> taken, System.Random rnd)
    {
        foreach (var w in maze.walls)
        {
            if (w.kind != "hub") continue;
            float carry = 2f + (float)rnd.NextDouble() * 2f;
            int count = 0;
            for (int i = 1; i < w.pts.Count; i++)
            {
                Vector2 a = w.pts[i - 1], b = w.pts[i];
                float len = Vector2.Distance(a, b);
                if (len < 1e-4f) continue;
                for (; carry < len; carry += 9.5f + Jit(rnd, 1.5f))
                {
                    Vector2 p = Vector2.Lerp(a, b, carry / len);
                    if (NearPassage(maze, p, 1.4f, true)) continue;
                    Vector2 n = p - MazeLayout.HubCentre;
                    n = n.sqrMagnitude < 1e-6f ? Vector2.up : n.normalized;
                    Vector2 q = p + n * (w.width * 0.5f + 0.5f);
                    if (!AddHaze(maze, hazes, taken, new Haze(q.x, q.y, 2.6f, 1.3f) { tint = "Cyan" }, 2.0f)) continue;
                    if (count++ % 3 == 1)
                    {
                        Vector2 lp = q + n * 0.3f;
                        AddSpot(spots, new Spot { pos = new Vector3(lp.x, GroundY + 0.3f, lp.y), range = 2.6f, intensity = 0.55f, cyan = true });
                    }
                }
                carry -= len;
            }
        }
    }

    static void AddWallGlow(MazeLayout.Layout maze, List<Spot> spots, List<Haze> hazes, List<Vector2> taken, System.Random rnd)
    {
        int placed = 0;
        foreach (var w in maze.walls)
        {
            if (w.kind == "stub") continue;
            bool hub = w.kind == "hub";
            float carry = 0.6f + (float)rnd.NextDouble() * 1.5f;
            for (int i = 1; i < w.pts.Count; i++)
            {
                Vector2 a = w.pts[i - 1], b = w.pts[i];
                float len = Vector2.Distance(a, b);
                if (len < 1e-4f) continue;
                for (; carry < len; carry += 5f + Jit(rnd, 0.9f))
                {
                    Vector2 p = Vector2.Lerp(a, b, carry / len);
                    if (NearMapEdge(p, 2.2f) || NearPassage(maze, p, 1.5f, false)) continue;
                    if (hub)
                    {
                        Vector2 n = p - MazeLayout.HubCentre;
                        p += (n.sqrMagnitude < 1e-6f ? Vector2.up : n.normalized) * 0.35f;
                    }
                    if (!AddHaze(maze, hazes, taken, new Haze(p.x, p.y, (2.6f + Jit(rnd, 0.4f)) * 1.1f, (1.6f + Jit(rnd, 0.25f)) * 1.1f), 2.4f)) continue;
                    if (placed++ % 4 != 2) continue;
                    Vector2 side = new Vector2(-(b - a).y, (b - a).x).normalized * (placed % 8 < 4 ? 1f : -1f);
                    Vector2 lp = p + side * 0.9f;
                    AddSpot(spots, new Spot { pos = new Vector3(lp.x, GroundY + 0.45f, lp.y), range = 2.4f, intensity = 0.4f });
                }
                carry -= len;
            }
        }
    }

    static bool NearMapEdge(Vector2 p, float m)
    {
        return p.x < Map.xMin + m || p.x > Map.xMax - m || p.y < Map.yMin + m || p.y > Map.yMax - m;
    }

    static int Touches(Vector3 p, float r, HashSet<Collider> rocks, Collider[] buf)
    {
        int n = Physics.OverlapSphereNonAlloc(p, r, buf, ~0, QueryTriggerInteraction.Ignore), count = 0;
        for (int i = 0; i < n; i++) if (rocks.Contains(buf[i])) count++;
        return count;
    }

    static bool IsRock(Collider c)
    {
        if (c.isTrigger || c.attachedRigidbody != null || c is CharacterController) return false;
        for (var t = c.transform; t != null; t = t.parent)
        {
            string n = t.name.ToLowerInvariant();
            if (n.Contains("ground") || n.Contains("boundary") || n.Contains("spaceship") || n.Contains("puzzle") || n.Contains("crystal")) return false;
            foreach (var w in RockWords) if (n.Contains(w)) return true;
        }
        return false;
    }

    // Red haze that the dark rock silhouettes against: a patch at every light, patches at the foot of the walls (so they glow
    // between and behind the columns) and a row across the open far end of the canyon.
    static List<Haze> PlaceHaze(System.Random rnd, List<Spot> spots)
    {
        var list = new List<Haze>();
        var taken = new List<Vector2>();
        foreach (var s in spots)
        {
            list.Add(new Haze(s.pos.x, s.pos.z, 2.8f + Jit(rnd, 0.6f), 0.9f));
            taken.Add(new Vector2(s.pos.x, s.pos.z));
        }

        var centre = MapSize.Centre;
        var fronts = ReadWallFronts();
        if (fronts == null)
        {
            // No layout file: a ring just inside the ground edge.
            fronts = new List<List<Vector2>>();
            var ring = new List<Vector2>();
            Rect r = Rect.MinMaxRect(Map.xMin + 0.8f, Map.yMin + 0.8f, Map.xMax - 0.8f, Map.yMax - 0.8f);
            float perimeter = 2f * (r.width + r.height);
            for (float d = 0f; d < perimeter; d += 1f) ring.Add(OnRect(r, d));
            fronts.Add(ring);
        }
        foreach (var line in fronts)
        {
            float carry = (float)rnd.NextDouble() * 2f;
            for (int i = 1; i < line.Count; i++)
            {
                Vector2 a = line[i - 1], b = line[i];
                float len = Vector2.Distance(a, b);
                for (; carry < len; carry += 3.6f + Jit(rnd, 0.8f))
                {
                    Vector2 p = Vector2.Lerp(a, b, carry / Mathf.Max(len, 0.001f));
                    p += (p - centre).normalized * 0.35f;
                    TryAddHaze(list, taken, p, 4.6f + Jit(rnd, 1.2f), 1.7f + Jit(rnd, 0.3f), 2.4f);
                }
                carry -= len;
            }
        }

        // A second, taller row further back, so the glow also shows between the columns and above the shorter ones.
        var behind = new List<Vector2>();
        foreach (var line in fronts)
        {
            float carry = (float)rnd.NextDouble() * 3f;
            for (int i = 1; i < line.Count; i++)
            {
                Vector2 a = line[i - 1], b = line[i];
                float len = Vector2.Distance(a, b);
                for (; carry < len; carry += 4.8f + Jit(rnd, 1f))
                {
                    Vector2 p = Vector2.Lerp(a, b, carry / Mathf.Max(len, 0.001f));
                    p += (p - centre).normalized * 1.5f;
                    TryAddHaze(list, behind, p, 5.4f + Jit(rnd, 1.2f), 2.4f + Jit(rnd, 0.4f), 2.6f);
                }
                carry -= len;
            }
        }

        // The far end of the canyon, where there is no wall: a low glow across the opening.
        for (float x = Map.xMin + 4.6f; x < Map.xMax - 4.6f; x += 3.6f)
            TryAddHaze(list, taken, new Vector2(x + Jit(rnd, 0.6f), Map.yMax + 0.4f), 4.4f + Jit(rnd, 1f), 1.5f + Jit(rnd, 0.3f), 2.4f);
        for (float x = Map.xMin + 3f; x < Map.xMax - 3f; x += 4.2f)
            TryAddHaze(list, behind, new Vector2(x + Jit(rnd, 0.8f), Map.yMax + 2.4f), 5.6f + Jit(rnd, 1f), 2.8f + Jit(rnd, 0.4f), 2.6f);
        return list;
    }

    static void TryAddHaze(List<Haze> list, List<Vector2> taken, Vector2 p, float width, float height, float spacing)
    {
        if (Grow(Lightwell, 0.4f).Contains(p)) return;
        foreach (var a in Avoid) if (Vector2.Distance(p, new Vector2(a.x, a.y)) < a.z + 1f) return;
        foreach (var t in taken) if (Vector2.Distance(p, t) < spacing) return;
        taken.Add(p);
        list.Add(new Haze(p.x, p.y, width, height));
    }

    // The rock builder publishes where the rock bases sit (wallFronts); null when its layout file is missing.
    static List<List<Vector2>> ReadWallFronts()
    {
        var file = AssetDatabase.LoadAssetAtPath<TextAsset>(LayoutPath);
        if (file == null) return null;
        string json = file.text;
        int at = json.IndexOf("\"wallFronts\"");
        if (at < 0) return null;
        int end = json.IndexOf("\"outlines\"", at);
        string section = json.Substring(at, (end < 0 ? json.Length : end) - at);
        var result = new List<List<Vector2>>();
        foreach (Match m in Regex.Matches(section, "\"points\"\\s*:\\s*\\[(.*?)\\]\\s*\\}", RegexOptions.Singleline))
        {
            var pts = new List<Vector2>();
            foreach (Match n in Regex.Matches(m.Groups[1].Value, "\\[\\s*(-?[0-9.eE+-]+)\\s*,\\s*(-?[0-9.eE+-]+)\\s*\\]"))
                pts.Add(new Vector2(float.Parse(n.Groups[1].Value, CultureInfo.InvariantCulture), float.Parse(n.Groups[2].Value, CultureInfo.InvariantCulture)));
            if (pts.Count > 1) result.Add(pts);
        }
        return result.Count > 0 ? result : null;
    }

    // A point d units along the rectangle's edge, counter-clockwise from its south-west corner.
    static Vector2 OnRect(Rect r, float d)
    {
        if (d < r.width) return new Vector2(r.xMin + d, r.yMin);
        d -= r.width;
        if (d < r.height) return new Vector2(r.xMax, r.yMin + d);
        d -= r.height;
        if (d < r.width) return new Vector2(r.xMax - d, r.yMax);
        d -= r.width;
        return new Vector2(r.xMin, r.yMax - d);
    }

    static float Jit(System.Random rnd, float amount) { return ((float)rnd.NextDouble() * 2f - 1f) * amount; }

    // Returns why a light may not go here, or null when it is fine.
    static string Blocked(Vector3 pos, float range)
    {
        Vector2 p = new Vector2(pos.x, pos.z);
        float dx = Mathf.Max(ShipMin.x - p.x, 0f, p.x - ShipMax.x), dz = Mathf.Max(ShipMin.y - p.y, 0f, p.y - ShipMax.y);
        if (Mathf.Sqrt(dx * dx + dz * dz) < range + 0.3f) return "its light would reach the ship";
        Vector2 dir = MouthDir.normalized, rel = p - Mouth;
        float along = Vector2.Dot(rel, dir), side = Mathf.Abs(rel.x * dir.y - rel.y * dir.x);
        if (along > -range && along < 3f + range && side < 0.6f + range) return "in the walk-out corridor";
        if (Grow(WeighingGate, 0.8f).Contains(p)) return "inside the Weighing Gate compound";
        if (Grow(Lightwell, 0.8f).Contains(p)) return "inside the Lightwell area";
        foreach (var a in Avoid) if (Vector2.Distance(p, new Vector2(a.x, a.y)) < a.z) return "near a marker";
        return null;
    }

    static Rect Grow(Rect r, float m) { return Rect.MinMaxRect(r.xMin - m, r.yMin - m, r.xMax + m, r.yMax + m); }

    static int[] Quarters(Vector4 w)
    {
        var q = new int[4];
        var f = new float[4];
        float s = 0f;
        for (int i = 0; i < 4; i++) s += Mathf.Max(0f, w[i]);
        if (s < 1e-6f) { q[0] = 4; return q; }
        int sum = 0;
        for (int i = 0; i < 4; i++)
        {
            float v = Mathf.Max(0f, w[i]) / s * 4f;
            q[i] = (int)v; f[i] = v - q[i]; sum += q[i];
        }
        for (; sum < 4; sum++)
        {
            int b = 0;
            for (int i = 1; i < 4; i++) if (f[i] > f[b]) b = i;
            q[b]++; f[b] = -1f;
        }
        return q;
    }

    static string TintAt(Vector2 p)
    {
        int[] q = Quarters(MapCorners.Weights(p));
        for (int i = 0; i < 4; i++) if (q[i] == 4) return PureTints[i];
        var sb = new StringBuilder("Mix_");
        for (int i = 0; i < 4; i++) if (q[i] > 0) sb.Append(TintLetters[i]).Append(q[i]);
        return sb.ToString();
    }

    static float[] TintWeights(string tint)
    {
        var w = new float[4];
        int pure = System.Array.IndexOf(PureTints, tint);
        if (pure >= 0) { w[pure] = 1f; return w; }
        if (!tint.StartsWith("Mix_")) { w[0] = 1f; return w; }
        for (int i = 4; i + 1 < tint.Length; i += 2)
        {
            int k = TintLetters.IndexOf(tint[i]);
            if (k >= 0) w[k] = (tint[i + 1] - '0') / 4f;
        }
        return w;
    }

    static void TintLook(string tint, out Color colour, out float strength)
    {
        if (tint == "Cyan") { colour = CyanHaze; strength = 0.75f; return; }
        var w = TintWeights(tint);
        colour = Color.black; strength = 0f;
        for (int i = 0; i < 4; i++)
        {
            colour += MapCorners.HazeColor((CornerStyle)i) * w[i];
            strength += TintStrength[i] * w[i];
        }
        colour.a = 1f;
    }

    static Material HazeMaterial(string tint, bool round)
    {
        string dir = Folder;
        if (tint.StartsWith("Mix_"))
        {
            dir = Folder + "/" + MixFolderName;
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(Folder, MixFolderName);
        }
        string path = dir + "/" + tint + (round ? "HazeBall" : "HazeGlow") + ".mat";
        Material mat;
        if (materials.TryGetValue(path, out mat) && mat != null) return mat;
        mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Environment/Red Haze Glow"));
            AssetDatabase.CreateAsset(mat, path);
            AssetDatabase.SetLabels(mat, new[] { "AIGenerated" });
        }
        Color c; float strength;
        TintLook(tint, out c, out strength);
        mat.SetColor("_Color", c);
        mat.SetFloat("_Intensity", (round ? 0.6f : 0.65f) * strength);
        mat.SetFloat("_Fade", 1f);
        mat.SetFloat("_Round", round ? 1f : 0f);
        EditorUtility.SetDirty(mat);
        materials[path] = mat;
        return mat;
    }
}
