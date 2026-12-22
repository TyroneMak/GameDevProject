using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static class ShipInteriorBuilder
{
    const string ShipName = "SpaceShip_2";
    const string RootName = "Ship Interior";
    const string GenDir = "Assets/SpaceshipInterior/Generated";
    const string MeshAsset = GenDir + "/ShipInteriorMeshes.asset";
    const string CutMeshPath = GenDir + "/SpaceShip_2 (door cut).asset";
    const string OptimisedHull = "Assets/Performance/Optimised Meshes/SpaceShip_2 (optimised).asset";
    const string OriginalHull = "Assets/SpaceShip_other/Meshy_AI_Spaceship_with_lab_ha_1016224402_image-to-3d-texture.obj";

    // Room. Checked against the hull: anything wider or taller pokes out through the roof near the front and back.
    const float X = 0.28f;          // half width up to WallTop
    const float XC = 0.19f;         // half width of the flat ceiling
    const float Floor = -0.20f;
    const float WallTop = 0.02f;    // the straight walls end here and the shoulders slope in
    const float Ceil = 0.12f;       // the low ceiling: along the door wall and the back wall, and where the shoulders meet it
    // A raised middle section of the ceiling over the walkways and the bridge (22 December 2026: "make the ship second
    // level ceiling higher"). The hull's roof is at least 0.21 above it between these z values, but drops to about
    // 0.14 at the back wall, so the ceiling stays low (Ceil) along the front and back walls.
    const float CeilHigh = 0.18f;
    const float CoveFront = -0.08f, CoveBack = -0.70f;
    const float Front = -0.06f;     // inner face of the door wall
    const float Back = -0.75f;      // inner face of the back wall
    const float T = 0.012f;         // lining thickness

    // Door (in the front wall, centred on x = 0): a quarter smaller than the old 0.18 x 0.17, about twice the player's
    // height. Much lower and the player can't walk through standing: the controller's skin needs the top of the door
    // at least 0.154 world units above the floor (0.103 here).
    const float DoorW = 0.135f, DoorH = 0.128f;
    // The hull keeps the doorway cut for the old, bigger door. The door's frames and the walls round it cover the rest.
    const float HullCutW = 0.18f, HullCutH = 0.17f;
    const float PanelZ = -0.042f, PanelT = 0.005f;

    // Upper level
    const float DeckTop = -0.015f;  // walkway surface: 0.185 above the floor
    const float DeckT = 0.006f;
    const float WalkEdge = 0.075f;  // |x| of the walkways' inner edge (walkways are 0.205 wide)
    // Next to the wall the ceiling slopes down too low to stand under (the player's head is about 0.11 above the
    // deck), so the last WallBand of each walkway is a cable tray the player is kept off.
    const float WallBand = 0.06f;
    const float WalkFront = -0.13f; // the walkways stop short of the door wall
    const float BridgeZ0 = -0.53f, BridgeZ1 = -0.42f;
    const float LadderZ = -0.25f, LadderHalfW = 0.024f;

    // Door sound: soft, and only heard near the door (it plays every time you walk through).
    const float DoorVolume = 0.3f, DoorSoundRange = 1.0f;

    // The ship's size (Make Ship Bigger) and where the player starts (Put Player Start Inside Ship): the middle of
    // the room, facing the door.
    const float ShipSize = 1.5f;    // was 1.25 (22 December 2026), made bigger again the same day
    const float StartZ = -0.36f;

    // Entrance bay: the open bay in the hull between the top of the ramp and the door. Measured from the hull mesh:
    // its walls are at |x| = 0.145, its floor at -0.204, its ceiling at 0.05, and it opens onto the ramp at z = 0.21.
    const string BayName = "Entrance Bay";
    const string BayMeshAsset = GenDir + "/EntranceBayMeshes.asset";
    const float BayX = 0.140f;       // inner face of the lining walls
    const float BayFloor = -0.20f;   // the top of WalkInShipColliders' landing
    // The lining's ceiling: 0.185 above the floor, a quarter lower than the old 0.246, under the hull's own ceiling.
    // The signs above the racks reach 0.126 above the floor and the pipes run above them.
    const float BayCeil = -0.015f;
    const float BayHullCeil = 0.046f; // just under the hull's ceiling: the hull is cleared up to here, and the mouth is closed up to here
    const float BayZ0 = -0.022f;     // bay face of the door's outer frame
    const float BayZ1 = 0.212f;      // the mouth, where the ramp starts
    const float BayT = 0.006f;       // lining thickness
    static readonly float[] BayRibZ = { 0.035f, 0.175f };
    const float RackZ = 0.105f, RackY = -0.135f;  // battery racks: centred between the ribs, at the player's chest
    const string HullTexture = "Assets/SpaceShip_other/Meshy_AI_Spaceship_with_lab_ha_1016224402_image-to-3d-texture.png";

    static List<Mesh> _meshes;
    static ShipTextures.Set M;

    [MenuItem("Tools/Spaceship/Build Ship Interior (two levels, ladder, sliding door)")]
    public static void BuildMenu() => Build();

    public static string Build()
    {
        if (EditorApplication.isPlaying) return Warn("Stop Play mode first.");
        var shipGo = GameObject.Find(ShipName);
        if (shipGo == null) return Warn("SpaceShip_2 is not in the open scene.");
        var ship = shipGo.transform;
        var walkIn = ship.GetComponent<WalkInShipColliders>();
        if (walkIn == null) return Warn("SpaceShip_2 has no WalkInShipColliders.");

        M = ShipTextures.GenerateAll();
        Folder(GenDir);

        var old = ship.Find(RootName);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        if (AssetDatabase.LoadMainAssetAtPath(MeshAsset) != null) AssetDatabase.DeleteAsset(MeshAsset);
        _meshes = new List<Mesh>();

        // Collision shell for the bigger room. Its own door and lining are off: this builder makes both.
        walkIn.innerMin = new Vector3(-X, Floor, Back);
        walkIn.innerMax = new Vector3(X, CeilHigh, Front); // the low front and back strips of ceiling have their own colliders
        walkIn.doorSide = WalkInShipColliders.Side.PosZ;
        walkIn.doorOffset = 0f;
        walkIn.doorWidth = DoorW;
        walkIn.doorHeight = DoorH;
        walkIn.addSlidingDoor = false;
        walkIn.interiorMaterial = null;
        walkIn.Rebuild();
        EditorUtility.SetDirty(walkIn);

        var root = new GameObject(RootName).transform;
        root.SetParent(ship, false);

        BuildShell(Group(root, "Shell"));
        BuildDoor(Group(root, "Door"));
        BuildUpperLevel(Group(root, "Upper Walkways"));
        BuildLadder(root);
        BuildProps(Group(root, "Props"));
        BuildLights(Group(root, "Emergency Lights"));
        SaveMeshes();
        Finish(root);

        _meshes = new List<Mesh>();
        var bay = BuildEntranceBay(root);
        SaveMeshesInPlace(BayMeshAsset, bay);
        Finish(bay);
        SharpenHullTexture();

        string hull = CutHullDoorway(ship);
        AdjustExisting(ship);
        AddWalkwayCanister(root);
        ShipZoneInside(ship);

        EditorSceneManager.MarkSceneDirty(shipGo.scene);
        string msg = $"[ShipInterior] Built {root.GetComponentsInChildren<Renderer>(true).Length} renderers, {_meshes.Count} meshes. {hull}";
        Debug.Log(msg);
        return msg;
    }

    // ------------------------------------------------------------------ room

    static void BuildShell(Transform g)
    {
        float d = DoorW * 0.5f, doorTop = Floor + DoorH;
        Slab(g, "Floor", new Vector3(-X - T, Floor - T, Back - T), new Vector3(X + T, Floor, Front + T), M.floor, 0.1f);
        // Low ceiling along the door wall and the back wall (with colliders, so a jump can't put your head through
        // them), and the raised section between them: its top and four upright sides.
        Slab(g, "Ceiling Front", new Vector3(-XC - 0.006f, Ceil, CoveFront), new Vector3(XC + 0.006f, Ceil + T, Front + T), M.ceiling, 0.12f, true);
        Slab(g, "Ceiling Back", new Vector3(-XC - 0.006f, Ceil, Back - T), new Vector3(XC + 0.006f, Ceil + T, CoveBack), M.ceiling, 0.12f, true);
        Slab(g, "Ceiling Raised", new Vector3(-XC - T, CeilHigh, CoveBack - T), new Vector3(XC + T, CeilHigh + T, CoveFront + T), M.ceiling, 0.12f);
        Slab(g, "Ceiling Raised Side Left", new Vector3(-XC - T, Ceil, CoveBack - T), new Vector3(-XC, CeilHigh, CoveFront + T), M.wall, 0.12f);
        Slab(g, "Ceiling Raised Side Right", new Vector3(XC, Ceil, CoveBack - T), new Vector3(XC + T, CeilHigh, CoveFront + T), M.wall, 0.12f);
        Slab(g, "Ceiling Raised Side Front", new Vector3(-XC, Ceil, CoveFront), new Vector3(XC, CeilHigh, CoveFront + T), M.wall, 0.12f);
        Slab(g, "Ceiling Raised Side Back", new Vector3(-XC, Ceil, CoveBack - T), new Vector3(XC, CeilHigh, CoveBack), M.wall, 0.12f);
        Slab(g, "Wall Left", new Vector3(-X - T, Floor, Back - T), new Vector3(-X, WallTop, Front + T), M.wall, 0.12f);
        Slab(g, "Wall Right", new Vector3(X, Floor, Back - T), new Vector3(X + T, WallTop, Front + T), M.wall, 0.12f);
        Shoulder(g, -1);
        Shoulder(g, 1);
        Slab(g, "Wall Back", new Vector3(-X, Floor, Back - T), new Vector3(X, WallTop, Back), M.wall, 0.12f);
        Prism(g, "Wall Back Upper", UpperOutline(), Back - T, Back, M.wall, 0.12f);
        Slab(g, "Wall Front Left", new Vector3(-X, Floor, Front), new Vector3(-d, WallTop, Front + T), M.wall, 0.12f);
        Slab(g, "Wall Front Right", new Vector3(d, Floor, Front), new Vector3(X, WallTop, Front + T), M.wall, 0.12f);
        Slab(g, "Wall Front Lintel", new Vector3(-d, doorTop, Front), new Vector3(d, WallTop, Front + T), M.wall, 0.12f);
        Prism(g, "Wall Front Upper", UpperOutline(), Front, Front + T, M.wall, 0.12f);

        // Skirting, a band where the shoulders start, wall ribs and ceiling beams.
        const float sk = 0.008f, th = 0.003f;
        Slab(g, "Skirting Left", new Vector3(-X, Floor, Back), new Vector3(-X + th, Floor + sk, Front), M.trim, 0.1f);
        Slab(g, "Skirting Right", new Vector3(X - th, Floor, Back), new Vector3(X, Floor + sk, Front), M.trim, 0.1f);
        Slab(g, "Skirting Back", new Vector3(-X, Floor, Back), new Vector3(X, Floor + sk, Back + th), M.trim, 0.1f);
        Slab(g, "Skirting Front L", new Vector3(-X, Floor, Front - th), new Vector3(-d - 0.016f, Floor + sk, Front), M.trim, 0.1f);
        Slab(g, "Skirting Front R", new Vector3(d + 0.016f, Floor, Front - th), new Vector3(X, Floor + sk, Front), M.trim, 0.1f);
        Slab(g, "Band Left", new Vector3(-X, WallTop - 0.007f, Back), new Vector3(-X + 0.004f, WallTop, Front), M.trim, 0.1f);
        Slab(g, "Band Right", new Vector3(X - 0.004f, WallTop - 0.007f, Back), new Vector3(X, WallTop, Front), M.trim, 0.1f);
        foreach (float z in new[] { -0.15f, -0.30f, -0.45f, -0.60f })
        {
            Slab(g, $"Rib Left {z:F2}", new Vector3(-X, Floor, z - 0.006f), new Vector3(-X + 0.005f, WallTop, z + 0.006f), M.trim, 0.1f);
            Slab(g, $"Rib Right {z:F2}", new Vector3(X - 0.005f, Floor, z - 0.006f), new Vector3(X, WallTop, z + 0.006f), M.trim, 0.1f);
            Slab(g, $"Ceiling Beam {z:F2}", new Vector3(-XC, CeilHigh - 0.007f, z - 0.007f), new Vector3(XC, CeilHigh, z + 0.007f), M.trim, 0.1f);
        }
    }

    static Vector2[] UpperOutline() => new[]
    {
        new Vector2(-X, WallTop), new Vector2(-XC, Ceil), new Vector2(XC, Ceil), new Vector2(X, WallTop),
    };

    static void Shoulder(Transform g, int s)
    {
        Vector2 a = new Vector2(s * X, WallTop), b = new Vector2(s * XC, Ceil);
        Vector2 dir = b - a;
        float len = dir.magnitude;
        dir /= len;
        Vector2 n = new Vector2(-dir.y, dir.x);
        if (Vector2.Dot(n, new Vector2(s, 1f)) < 0f) n = -n; // out of the room
        Vector2 c = (a + b) * 0.5f + n * (T * 0.5f);
        var size = new Vector3(len + T, T, Front - Back + 2f * T);

        var go = MeshObject(g, s < 0 ? "Shoulder Left" : "Shoulder Right",
            BoxMesh((s < 0 ? "Shoulder Left" : "Shoulder Right"), -size * 0.5f, size * 0.5f, new Vector2(0.12f, 0.12f), Vector3.zero), M.wall);
        go.transform.localPosition = new Vector3(c.x, c.y, (Front + Back) * 0.5f);
        go.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        go.AddComponent<BoxCollider>().size = size; // keeps heads out of the slope
    }

    // ------------------------------------------------------------------ door

    static void BuildDoor(Transform g)
    {
        float d = DoorW * 0.5f, top = Floor + DoorH;
        const float fw = 0.016f;                        // frame border
        const float outZ0 = -0.0385f, outZ1 = -0.022f;  // bay side: covers the cut edge of the hull
        const float inZ0 = Front - 0.006f, inZ1 = -0.046f;

        // Frames on both faces of the wall. Their inner faces line the doorway; the gap between them is the
        // slot the panels run in.
        Slab(g, "Outer Frame Left", new Vector3(-d - fw, Floor, outZ0), new Vector3(-d, top + fw, outZ1), M.hazard, 0.04f);
        Slab(g, "Outer Frame Right", new Vector3(d, Floor, outZ0), new Vector3(d + fw, top + fw, outZ1), M.hazard, 0.04f);
        Slab(g, "Outer Frame Top", new Vector3(-d, top, outZ0), new Vector3(d, top + fw, outZ1), M.trim, 0.05f);
        Slab(g, "Inner Frame Left", new Vector3(-d - fw, Floor, inZ0), new Vector3(-d, top + fw, inZ1), M.trim, 0.05f);
        Slab(g, "Inner Frame Right", new Vector3(d, Floor, inZ0), new Vector3(d + fw, top + fw, inZ1), M.trim, 0.05f);
        Slab(g, "Inner Frame Top", new Vector3(-d, top, inZ0), new Vector3(d, top + fw, inZ1), M.hazard, 0.04f);
        Slab(g, "Door Track", new Vector3(-2f * d - 0.012f, top, inZ1), new Vector3(2f * d + 0.012f, top + 0.004f, outZ0), M.trim, 0.05f);
        Slab(g, "Threshold", new Vector3(-d, Floor - 0.003f, inZ0), new Vector3(d, Floor + 0.0008f, outZ1), M.trim, 0.05f);
        // Backing inside the wall pockets, so the slot doesn't show daylight through the hull.
        Slab(g, "Pocket Left", new Vector3(-2f * d - 0.012f, Floor, -0.039f), new Vector3(-d - fw + 0.002f, top, -0.035f), M.trim, 0.05f);
        Slab(g, "Pocket Right", new Vector3(d + fw - 0.002f, Floor, -0.039f), new Vector3(2f * d + 0.012f, top, -0.035f), M.trim, 0.05f);

        // The two panels: one textured metal slab each, sliding sideways into the wall.
        // Closed, they overlap a little in the middle so there is no see-through slit between them. The right
        // panel is a hair thinner, so the left one covers the joint on both faces without z-fighting.
        const float overlap = 0.001f;   // how far each panel reaches past the centre line
        var panels = new SlidingDoor.Panel[2];
        for (int i = 0; i < 2; i++)
        {
            float s = i == 0 ? -1f : 1f;
            float thick = i == 0 ? PanelT : PanelT - 0.0006f;
            var p = new GameObject(i == 0 ? "Panel Left" : "Panel Right").transform;
            p.SetParent(g, false);
            p.localPosition = new Vector3(s * d * 0.5f, Floor + DoorH * 0.5f, PanelZ);
            var slab = Prim(p, "Slab", PrimitiveType.Cube, new Vector3(-s * (overlap + 0.0003f) * 0.5f, 0f, 0f),
                new Vector3(d - 0.0003f + overlap, DoorH - 0.001f, thick), M.door, true);
            slab.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
            // glowing strip by the meeting edge, on both faces
            float ex = -s * (d * 0.5f - 0.009f);
            Prim(p, "Edge Light Out", PrimitiveType.Cube, new Vector3(ex, DoorH * 0.15f, thick * 0.5f + 0.0005f), new Vector3(0.0025f, DoorH * 0.3f, 0.001f), M.emergency, false);
            Prim(p, "Edge Light In", PrimitiveType.Cube, new Vector3(ex, DoorH * 0.15f, -thick * 0.5f - 0.0005f), new Vector3(0.0025f, DoorH * 0.3f, 0.001f), M.emergency, false);
            panels[i] = new SlidingDoor.Panel { transform = p, openOffset = new Vector3(s * (d + 0.003f), 0f, 0f) };
        }

        // Status lamps above the door, one on each side: red = closed, green = open.
        var lampOut = Prim(g, "Status Lamp Outside", PrimitiveType.Cube, new Vector3(0f, top + fw + 0.005f, outZ1 + 0.0015f), new Vector3(0.036f, 0.005f, 0.003f), M.lampRed, false);
        Prim(g, "Lamp Housing Outside", PrimitiveType.Cube, new Vector3(0f, top + fw + 0.005f, outZ1 - 0.001f), new Vector3(0.044f, 0.009f, 0.004f), M.trim, false);
        var lampIn = Prim(g, "Status Lamp Inside", PrimitiveType.Cube, new Vector3(0f, top + fw + 0.005f, inZ0 - 0.0015f), new Vector3(0.036f, 0.005f, 0.003f), M.lampRed, false);
        Prim(g, "Lamp Housing Inside", PrimitiveType.Cube, new Vector3(0f, top + fw + 0.005f, inZ0 + 0.001f), new Vector3(0.044f, 0.009f, 0.004f), M.trim, false);

        // Trigger on both sides of the wall: the door opens from inside and from outside.
        var trig = new GameObject("Door Trigger");
        trig.transform.SetParent(g, false);
        // From 0.17 inside the door panels to 0.23 outside: reaches further out, where the player walks up fast,
        // and stops short of the ladder (z = -0.25) so climbing it doesn't open the door.
        trig.transform.localPosition = new Vector3(0f, Floor + DoorH * 0.5f, -0.01f);
        var bc = trig.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.size = new Vector3(DoorW + 0.08f, DoorH, 0.4f);
        var door = trig.AddComponent<SlidingDoor>();
        door.panels = panels;
        door.openTime = 0.4f; // the player walks about 0.7 units a second, so the door has to be quick
        door.closeDelay = 0.5f;
        door.statusLamps = new[] { lampOut.GetComponent<Renderer>(), lampIn.GetComponent<Renderer>() };
        door.lampClosed = M.lampRed;
        door.lampOpen = M.lampGreen;
        var src = trig.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.priority = 200;
        src.spatialBlend = 1f;
        src.rolloffMode = AudioRolloffMode.Linear;
        src.minDistance = 0.05f * ShipScale(trig.transform);
        src.maxDistance = DoorSoundRange * ShipScale(trig.transform);
        src.volume = DoorVolume;
        src.dopplerLevel = 0f;
        door.audioSource = src;
        door.synthesizeSound = true;
    }

    // ------------------------------------------------------------------ upper level

    static void BuildUpperLevel(Transform g)
    {
        for (int s = -1; s <= 1; s += 2)
        {
            string side = s < 0 ? "Left" : "Right";
            float x0 = s < 0 ? -X : WalkEdge, x1 = s < 0 ? -WalkEdge : X;
            BuildDeck(g, "Walkway " + side, new Vector3(x0, DeckTop - DeckT, Back), new Vector3(x1, DeckTop, WalkFront), s < 0 ? 1 : -1, 0);
            foreach (float z in new[] { -0.17f, -0.36f, -0.57f, -0.72f })
            {
                var post = Prim(g, $"Support {side} {z:F2}", PrimitiveType.Cube,
                    new Vector3(s * (WalkEdge + 0.005f), (Floor + DeckTop - DeckT) * 0.5f, z),
                    new Vector3(0.008f, DeckTop - DeckT - Floor, 0.008f), M.trim, true);
                post.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
            }
        }
        BuildDeck(g, "Bridge", new Vector3(-WalkEdge, DeckTop - DeckT, BridgeZ0), new Vector3(WalkEdge, DeckTop, BridgeZ1), 0, 1);

        float gap0 = LadderZ - LadderHalfW - 0.006f, gap1 = LadderZ + LadderHalfW + 0.006f;
        const float r = 0.003f; // railings sit just inside the deck edge
        RailAlongZ(g, "Railing Left Front", -WalkEdge - r, WalkFront, gap1);
        RailAlongZ(g, "Railing Left Middle", -WalkEdge - r, gap0, BridgeZ1);
        RailAlongZ(g, "Railing Left Back", -WalkEdge - r, BridgeZ0, Back);
        RailAlongZ(g, "Railing Right Front", WalkEdge + r, WalkFront, BridgeZ1);
        RailAlongZ(g, "Railing Right Back", WalkEdge + r, BridgeZ0, Back);
        RailAlongX(g, "Railing Left End", WalkFront - r, -X, -WalkEdge);
        RailAlongX(g, "Railing Right End", WalkFront - r, WalkEdge, X);
        RailAlongX(g, "Railing Bridge Front", BridgeZ1 - r, -WalkEdge, WalkEdge);
        RailAlongX(g, "Railing Bridge Back", BridgeZ0 + r, -WalkEdge, WalkEdge);

        // Cable trays along the wall base, with an invisible wall up to the slope so the player's head stays clear
        // of the sloping ceiling. The left tray starts after the lockers, the right one after the supply crate.
        float inner = X - WallBand;
        float guardTop = WallTop + WallBand / (X - XC) * (Ceil - WallTop) + 0.004f;
        for (int s = -1; s <= 1; s += 2)
        {
            string side = s < 0 ? "Left" : "Right";
            var guard = new GameObject("Head Guard " + side);
            guard.transform.SetParent(g, false);
            var gc = guard.AddComponent<BoxCollider>();
            gc.center = new Vector3(s * (inner + X) * 0.5f, (DeckTop + guardTop) * 0.5f, (Back + WalkFront) * 0.5f);
            gc.size = new Vector3(WallBand, guardTop - DeckTop, WalkFront - Back);

            float z0 = s < 0 ? Back + 0.087f : -0.70f, z1 = WalkFront;
            float xa = s < 0 ? -X : inner, xb = s < 0 ? -inner : X;
            Slab(g, "Cable Tray " + side, new Vector3(xa, DeckTop, z0), new Vector3(xb, DeckTop + 0.012f, z1), M.trim, 0.1f);
            float e0 = s < 0 ? -inner - 0.004f : inner, e1 = e0 + 0.004f;
            Slab(g, "Cable Tray Stripe " + side, new Vector3(e0, DeckTop + 0.012f, z0), new Vector3(e1, DeckTop + 0.0125f, z1), M.hazard, 0.03f);
            for (int k = 0; k < (WallBand > 0.045f ? 3 : 2); k++)
            {
                var pipe = Prim(g, $"Tray Pipe {side} {k}", PrimitiveType.Cylinder,
                    new Vector3(s * (X - 0.010f - k * 0.016f), DeckTop + 0.012f + 0.008f, (z0 + z1) * 0.5f),
                    new Vector3(0.016f, (z1 - z0) * 0.5f, 0.016f), M.pipe, false, Quaternion.Euler(90f, 0f, 0f));
                pipe.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
            }
        }
    }

    static void BuildDeck(Transform g, string name, Vector3 min, Vector3 max, int edgeX, int edgeZ)
    {
        var deck = Slab(g, name, min, max, M.grate, 0.05f, true);
        deck.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
        const float fh = 0.009f, fw = 0.005f;
        float y0 = max.y - fh;
        Slab(g, name + " Frame A", new Vector3(min.x, y0, min.z), new Vector3(min.x + fw, max.y - 0.0005f, max.z), M.trim, 0.1f);
        Slab(g, name + " Frame B", new Vector3(max.x - fw, y0, min.z), new Vector3(max.x, max.y - 0.0005f, max.z), M.trim, 0.1f);
        Slab(g, name + " Frame C", new Vector3(min.x, y0, min.z), new Vector3(max.x, max.y - 0.0005f, min.z + fw), M.trim, 0.1f);
        Slab(g, name + " Frame D", new Vector3(min.x, y0, max.z - fw), new Vector3(max.x, max.y - 0.0005f, max.z), M.trim, 0.1f);

        void StripX(float x, float outward)
        {
            Slab(g, name + " Edge Stripe", new Vector3(x - (outward > 0 ? 0f : 0.0015f), y0, min.z), new Vector3(x + (outward > 0 ? 0.0015f : 0f), max.y, max.z), M.hazard, 0.03f);
            Slab(g, name + " Edge Light", new Vector3(x - 0.001f, y0 - 0.002f, min.z + 0.01f), new Vector3(x + 0.001f, y0, max.z - 0.01f), M.emergency, 0.1f);
        }
        void StripZ(float z, float outward)
        {
            Slab(g, name + " Edge Stripe", new Vector3(min.x, y0, z - (outward > 0 ? 0f : 0.0015f)), new Vector3(max.x, max.y, z + (outward > 0 ? 0.0015f : 0f)), M.hazard, 0.03f);
            Slab(g, name + " Edge Light", new Vector3(min.x + 0.01f, y0 - 0.002f, z - 0.001f), new Vector3(max.x - 0.01f, y0, z + 0.001f), M.emergency, 0.1f);
        }
        if (edgeX > 0) StripX(max.x, 1f);
        if (edgeX < 0) StripX(min.x, -1f);
        if (edgeZ != 0) { StripZ(max.z, 1f); StripZ(min.z, -1f); }
    }

    static void RailAlongZ(Transform g, string name, float x, float zA, float zB) =>
        Railing(g, name, new Vector3(x, DeckTop, zA), new Vector3(x, DeckTop, zB));

    static void RailAlongX(Transform g, string name, float z, float xA, float xB) =>
        Railing(g, name, new Vector3(xA, DeckTop, z), new Vector3(xB, DeckTop, z));

    static void Railing(Transform g, string name, Vector3 a, Vector3 b)
    {
        const float top = 0.055f, mid = 0.028f;
        var root = new GameObject(name).transform;
        root.SetParent(g, false);
        Vector3 dir = b - a;
        float len = dir.magnitude;
        bool alongX = Mathf.Abs(dir.x) > Mathf.Abs(dir.z);
        Vector3 c = (a + b) * 0.5f;

        int posts = Mathf.Max(2, Mathf.CeilToInt(len / 0.07f) + 1);
        for (int i = 0; i < posts; i++)
        {
            var p = Vector3.Lerp(a, b, i / (float)(posts - 1));
            var post = Prim(root, "Post " + i, PrimitiveType.Cube, p + Vector3.up * (top * 0.5f), new Vector3(0.004f, top, 0.004f), M.trim, false);
            post.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
        }
        Vector3 railSize = alongX ? new Vector3(len + 0.004f, 0.005f, 0.005f) : new Vector3(0.005f, 0.005f, len + 0.004f);
        Vector3 midSize = alongX ? new Vector3(len, 0.003f, 0.003f) : new Vector3(0.003f, 0.003f, len);
        var rail = Prim(root, "Hand Rail", PrimitiveType.Cube, c + Vector3.up * top, railSize, M.rail, false);
        rail.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
        Prim(root, "Mid Rail", PrimitiveType.Cube, c + Vector3.up * mid, midSize, M.trim, false);

        var col = root.gameObject.AddComponent<BoxCollider>();
        col.center = c + Vector3.up * 0.04f;
        col.size = alongX ? new Vector3(len, 0.08f, 0.008f) : new Vector3(0.008f, 0.08f, len);
    }

    // ------------------------------------------------------------------ ladder

    static void BuildLadder(Transform root)
    {
        float height = DeckTop - Floor;
        var lad = new GameObject("Ladder").transform;
        lad.SetParent(root, false);
        lad.localPosition = new Vector3(-WalkEdge, Floor, LadderZ);
        lad.localRotation = Quaternion.Euler(0f, 90f, 0f); // local +Z = ship +X: out into the middle of the room

        const float handles = 0.055f; // rails run up past the deck to hold on to
        for (int s = -1; s <= 1; s += 2)
        {
            var rail = Prim(lad, s < 0 ? "Rail A" : "Rail B", PrimitiveType.Cube,
                new Vector3(s * LadderHalfW, (height + handles) * 0.5f, 0.006f), new Vector3(0.004f, height + handles, 0.004f), M.rail, false);
            rail.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
            Prim(lad, s < 0 ? "Foot A" : "Foot B", PrimitiveType.Cube, new Vector3(s * LadderHalfW, 0.002f, 0.006f), new Vector3(0.008f, 0.004f, 0.008f), M.trim, false);
            Prim(lad, s < 0 ? "Bracket A" : "Bracket B", PrimitiveType.Cube, new Vector3(s * LadderHalfW, height - 0.004f, 0.0f), new Vector3(0.003f, 0.004f, 0.012f), M.trim, false);
        }
        for (float y = 0.02f; y < height - 0.004f; y += 0.022f)
        {
            var rung = Prim(lad, $"Rung {y:F3}", PrimitiveType.Cube, new Vector3(0f, y, 0.006f), new Vector3(LadderHalfW * 2f, 0.003f, 0.003f), M.trim, false);
            rung.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
        }

        // A solid block so nobody walks through the ladder (ShipLadder does the climbing).
        var block = new GameObject("Ladder Collider");
        block.transform.SetParent(lad, false);
        var bb = block.AddComponent<BoxCollider>();
        bb.center = new Vector3(0f, height * 0.5f, 0.005f);
        bb.size = new Vector3(LadderHalfW * 2f + 0.006f, height, 0.012f);

        // Climbing zone: from the floor to above the deck, from the deck edge out to where the player stands.
        var zone = lad.gameObject.AddComponent<BoxCollider>();
        zone.isTrigger = true;
        zone.center = new Vector3(0f, (height + 0.09f) * 0.5f, 0f);
        zone.size = new Vector3(0.08f, height + 0.11f, 0.17f);

        var ladder = lad.gameObject.AddComponent<ShipLadder>();
        ladder.height = height;
        ladder.standOff = 0.034f;
        ladder.exitDistance = 0.045f;
        ladder.climbSpeed = 0.11f;
    }

    // ------------------------------------------------------------------ props and lights

    static void BuildProps(Transform g)
    {
        // Lower level, front right: a console with a sloped screen and a wall display above it.
        Slab(g, "Console", new Vector3(0.14f, Floor, Front - 0.03f), new Vector3(0.27f, Floor + 0.05f, Front), M.trim, 0.1f, true);
        Prim(g, "Console Screen", PrimitiveType.Cube, new Vector3(0.205f, Floor + 0.055f, Front - 0.017f), new Vector3(0.11f, 0.002f, 0.028f), M.screen, false, Quaternion.Euler(-35f, 0f, 0f));
        Prim(g, "Wall Display", PrimitiveType.Cube, new Vector3(0.205f, -0.085f, Front - 0.0016f), new Vector3(0.1f, 0.06f, 0.002f), M.screen, false);
        Slab(g, "Wall Display Frame", new Vector3(0.15f, -0.12f, Front - 0.001f), new Vector3(0.26f, -0.05f, Front), M.trim, 0.1f);

        // Front left: a rack of oxygen cylinders.
        Slab(g, "Cylinder Rack", new Vector3(-0.27f, Floor, Front - 0.03f), new Vector3(-0.15f, Floor + 0.006f, Front), M.trim, 0.1f, true);
        for (int i = 0; i < 4; i++)
        {
            var cyl = Prim(g, "Cylinder " + i, PrimitiveType.Cylinder, new Vector3(-0.255f + i * 0.03f, Floor + 0.046f, Front - 0.016f), new Vector3(0.022f, 0.04f, 0.022f), M.pipe, false);
            cyl.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
            Prim(g, "Cylinder Cap " + i, PrimitiveType.Cylinder, new Vector3(-0.255f + i * 0.03f, Floor + 0.09f, Front - 0.016f), new Vector3(0.012f, 0.004f, 0.012f), M.trim, false);
        }
        Slab(g, "Cylinder Strap", new Vector3(-0.27f, Floor + 0.06f, Front - 0.004f), new Vector3(-0.15f, Floor + 0.066f, Front), M.hazard, 0.03f);
        var rackCol = new GameObject("Cylinder Rack Collider");
        rackCol.transform.SetParent(g, false);
        var rc = rackCol.AddComponent<BoxCollider>();
        rc.center = new Vector3(-0.21f, Floor + 0.05f, Front - 0.016f);
        rc.size = new Vector3(0.12f, 0.1f, 0.032f);

        // Under the left walkway: crates.
        Crate(g, "Crate A", new Vector3(-0.245f, Floor, -0.40f), new Vector3(0.05f, 0.05f, 0.05f));
        Crate(g, "Crate B", new Vector3(-0.247f, Floor + 0.05f, -0.40f), new Vector3(0.036f, 0.036f, 0.036f));
        Crate(g, "Crate C", new Vector3(-0.24f, Floor, -0.47f), new Vector3(0.06f, 0.04f, 0.05f));
        Crate(g, "Crate D", new Vector3(-0.24f, Floor, -0.69f), new Vector3(0.06f, 0.06f, 0.06f));

        // Under the right walkway: lockers.
        for (int i = 0; i < 3; i++)
        {
            float z1 = -0.28f - i * 0.038f, z0 = z1 - 0.035f;
            Slab(g, "Locker " + i, new Vector3(0.245f, Floor, z0), new Vector3(X, Floor + 0.11f, z1), M.door,
                new Vector2(0.035f, 0.11f), new Vector3(0f, Floor, z0), true);
        }
        Crate(g, "Crate E", new Vector3(0.24f, Floor, -0.62f), new Vector3(0.06f, 0.045f, 0.06f));

        // Pipes along both walls, under the walkways.
        for (int s = -1; s <= 1; s += 2)
        for (int k = 0; k < 2; k++)
        {
            float y = -0.09f - k * 0.014f;
            Prim(g, $"Pipe {(s < 0 ? "L" : "R")}{k}", PrimitiveType.Cylinder, new Vector3(s * (X - 0.008f - k * 0.002f), y, (WalkFront + Back) * 0.5f),
                new Vector3(0.009f, (WalkFront - Back) * 0.5f, 0.009f), M.pipe, false, Quaternion.Euler(90f, 0f, 0f));
        }

        // Back wall: a display at the end of each walkway, above the deck.
        for (int s = -1; s <= 1; s += 2)
        {
            float dx = s * 0.15f, dy = DeckTop + 0.048f;
            Prim(g, s < 0 ? "Back Display L" : "Back Display R", PrimitiveType.Cube, new Vector3(dx, dy, Back + 0.0012f), new Vector3(0.07f, 0.045f, 0.002f), M.screen, false);
            Slab(g, s < 0 ? "Back Display Frame L" : "Back Display Frame R", new Vector3(dx - 0.04f, dy - 0.0275f, Back), new Vector3(dx + 0.04f, dy + 0.0275f, Back + 0.0008f), M.trim, 0.1f);
        }

        // Floor markings: lines under the walkway edges and a strip in front of the door.
        Slab(g, "Floor Line L", new Vector3(-WalkEdge - 0.004f, Floor, Back), new Vector3(-WalkEdge + 0.004f, Floor + 0.0005f, WalkFront), M.hazard, 0.03f);
        Slab(g, "Floor Line R", new Vector3(WalkEdge - 0.004f, Floor, Back), new Vector3(WalkEdge + 0.004f, Floor + 0.0005f, WalkFront), M.hazard, 0.03f);
        Slab(g, "Floor Door Strip", new Vector3(-DoorW * 0.5f, Floor, Front - 0.02f), new Vector3(DoorW * 0.5f, Floor + 0.0005f, Front - 0.011f), M.hazard, 0.03f);

        // Upper level: lockers at the back of the left walkway, a supply crate on the right one, screens on the slopes.
        // The lockers stand against the straight part of the wall, so they stop below where the ceiling slopes in.
        float lockerH = Mathf.Min(0.08f, WallTop - DeckTop - 0.002f);
        for (int i = 0; i < 3; i++)
        {
            float z0 = Back + i * 0.028f, z1 = z0 + 0.026f;
            Slab(g, "Walkway Locker " + i, new Vector3(-X, DeckTop, z0), new Vector3(-X + WallBand, DeckTop + lockerH, z1), M.door,
                new Vector2(0.026f, lockerH), new Vector3(0f, DeckTop, z0), true);
        }
        Crate(g, "Supply Crate", new Vector3(0.258f, DeckTop, -0.725f), new Vector3(0.04f, 0.035f, 0.04f));
        for (int s = -1; s <= 1; s += 2)
        foreach (float z in new[] { -0.30f, -0.60f })
        {
            float ang = Mathf.Atan2(Ceil - WallTop, s * (XC - X)) * Mathf.Rad2Deg;
            var p = new Vector3(s * (X + XC) * 0.5f, (WallTop + Ceil) * 0.5f, z) - new Vector3(s, 0f, 0f) * 0.0012f - Vector3.up * 0.001f;
            // local X runs up the slope, local Y (the thin side) is the slope's normal
            Prim(g, $"Slope Display {(s < 0 ? "L" : "R")} {z:F2}", PrimitiveType.Cube, p, new Vector3(0.05f, 0.002f, 0.04f), M.screen, false,
                Quaternion.Euler(0f, 0f, ang));
        }
    }

    static void Crate(Transform g, string name, Vector3 baseCentre, Vector3 size)
    {
        var min = new Vector3(baseCentre.x - size.x * 0.5f, baseCentre.y, baseCentre.z - size.z * 0.5f);
        var go = Slab(g, name, min, min + size, M.crate, new Vector2(0.06f, 0.06f), min, true);
        go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
        // dark corner bands
        Slab(g, name + " Band", new Vector3(min.x - 0.0008f, min.y + size.y * 0.42f, min.z - 0.0008f),
            new Vector3(min.x + size.x + 0.0008f, min.y + size.y * 0.58f, min.z + size.z + 0.0008f), M.trim, 0.1f);
    }

    static void BuildLights(Transform g)
    {
        // Dim amber light that is always on, so the unpowered ship is readable. The ship's own lights come on
        // when the power gear is fitted (Interior Lights (powered)).
        var go = new GameObject("Emergency Light", typeof(Light));
        go.transform.SetParent(g, false);
        go.transform.localPosition = new Vector3(0f, 0.06f, -0.40f);
        var l = go.GetComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.55f, 0.25f);
        l.range = 0.7f * ShipScale(g);
        l.intensity = 0.05f;
        l.shadows = LightShadows.None;
        foreach (float z in new[] { -0.15f, -0.45f, -0.60f })
            Prim(g, $"Ceiling Emergency Strip {z:F2}", PrimitiveType.Cube, new Vector3(0f, CeilHigh - 0.0085f, z), new Vector3(0.08f, 0.002f, 0.004f), M.emergency, false);
    }

    // ------------------------------------------------------------------ entrance bay

    [MenuItem("Tools/Spaceship/Build Entrance Bay (lining, batteries and oxygen, sharper hull)")]
    public static void BuildBayMenu() => BuildBayOnly();

    public static string BuildBayOnly()
    {
        if (EditorApplication.isPlaying) return Warn("Stop Play mode first.");
        var shipGo = GameObject.Find(ShipName);
        if (shipGo == null) return Warn("SpaceShip_2 is not in the open scene.");
        var root = shipGo.transform.Find(RootName);
        if (root == null) return Warn("Build the ship interior first (Tools > Spaceship > Build Ship Interior).");

        M = ShipTextures.LoadExisting();
        Folder(GenDir);
        var old = root.Find(BayName);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        _meshes = new List<Mesh>();
        var bay = BuildEntranceBay(root);
        SaveMeshesInPlace(BayMeshAsset, bay);
        Finish(bay);
        SharpenHullTexture();
        QuietDoor(root);

        // The hull already has its doorway cut: take the bay's contents out of that same mesh asset.
        string hull = "Hull mesh not found: bay not cut.";
        var mf = shipGo.transform.Find("default")?.GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null && AssetDatabase.GetAssetPath(mf.sharedMesh) == CutMeshPath)
        {
            int n = CutBox(mf.sharedMesh, DoorSlotBox(), true) + CutBox(mf.sharedMesh, BayClearBox(), true);
            EditorUtility.SetDirty(mf.sharedMesh);
            AssetDatabase.SaveAssets();
            hull = $"{n} hull triangles removed from the bay.";
        }
        else if (mf != null) hull = CutHullDoorway(shipGo.transform);

        EditorSceneManager.MarkSceneDirty(shipGo.scene);
        string msg = $"[ShipInterior] Entrance bay built: {bay.GetComponentsInChildren<Renderer>(true).Length} renderers, " +
                     $"{bay.GetComponentsInChildren<NightVisionBattery>(true).Length} batteries, " +
                     $"{bay.GetComponentsInChildren<ItemPickup>(true).Length} oxygen canisters. {hull}";
        Debug.Log(msg);
        return msg;
    }

    static Transform BuildEntranceBay(Transform root)
    {
        var g = Group(root, BayName);
        float x = BayX, f = BayFloor, c = BayCeil, z0 = BayZ0, z1 = BayZ1, t = BayT;
        var lightPanel = ShipTextures.Glow("BayLightPanel", new Color(1.55f, 1.5f, 1.38f));

        Slab(g, "Bay Floor", new Vector3(-x - t, f - t, z0), new Vector3(x + t, f, z1), M.floor, 0.1f);
        Slab(g, "Bay Ceiling", new Vector3(-x - t, c, z0 - t), new Vector3(x + t, c + t, z1), M.ceiling, 0.12f);
        Slab(g, "Bay Wall Left", new Vector3(-x - t, f, z0 - t), new Vector3(-x, c, z1), M.wall, 0.12f);
        Slab(g, "Bay Wall Right", new Vector3(x, f, z0 - t), new Vector3(x + t, c, z1), M.wall, 0.12f);
        // The bay side of the door wall, round the door's outer frame.
        float d = DoorW * 0.5f + 0.016f, frameTop = Floor + DoorH + 0.016f;
        Slab(g, "Bay Door Wall Left", new Vector3(-x, f, z0 - t), new Vector3(-d, c, z0), M.wall, 0.12f);
        Slab(g, "Bay Door Wall Right", new Vector3(d, f, z0 - t), new Vector3(x, c, z0), M.wall, 0.12f);
        Slab(g, "Bay Door Wall Top", new Vector3(-d, frameTop, z0 - t), new Vector3(d, c, z0), M.wall, 0.12f);

        for (int s = -1; s <= 1; s += 2)
        {
            string side = s < 0 ? "Left" : "Right";
            // skirting with a thin amber light along its top, and a band under the ceiling
            WallSlab(g, s, "Bay Skirting " + side, 0f, 0.003f, f, f + 0.008f, z0, z1, M.trim, 0.1f);
            WallSlab(g, s, "Bay Floor Light " + side, 0f, 0.0025f, f + 0.008f, f + 0.0095f, z0 + 0.004f, z1 - 0.016f, M.emergency, 0.1f);
            WallSlab(g, s, "Bay Cornice " + side, 0f, 0.004f, c - 0.006f, c, z0, z1, M.trim, 0.1f);
            // two pipes along the top of the wall
            for (int k = 0; k < 2; k++)
            {
                var pipe = Prim(g, $"Bay Pipe {side} {k}", PrimitiveType.Cylinder,
                    new Vector3(s * (x - 0.0065f), c - 0.016f - k * 0.011f, (z0 + z1 - 0.012f) * 0.5f),
                    new Vector3(0.009f, (z1 - 0.012f - z0) * 0.5f, 0.009f), M.pipe, false, Quaternion.Euler(90f, 0f, 0f));
                pipe.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
            }
            // a small screen between the door and the first rib
            WallSlab(g, s, "Bay Screen Frame " + side, 0f, 0.0015f, -0.138f, -0.092f, -0.012f, 0.026f, M.trim, 0.1f);
            WallSlab(g, s, "Bay Screen " + side, 0.0015f, 0.0025f, -0.134f, -0.096f, -0.008f, 0.022f, M.screen, 0.04f);
            // door skirting on the bay side
            Slab(g, "Bay Door Skirting " + side, new Vector3(s < 0 ? -x : d, f, z0), new Vector3(s < 0 ? -d : x, f + 0.008f, z0 + 0.003f), M.trim, 0.1f);
            // Walking in from the ramp (facing -Z) the ship's -X side is on your right: oxygen there, batteries on the left.
            BuildWallRack(g, s, oxygen: s < 0);
        }

        // Ribs down the walls with beams across the ceiling, and light panels between them.
        foreach (float z in BayRibZ)
        {
            for (int s = -1; s <= 1; s += 2)
                WallSlab(g, s, $"Bay Rib {(s < 0 ? "Left" : "Right")} {z:F3}", 0f, 0.005f, f, c, z - 0.006f, z + 0.006f, M.trim, 0.1f);
            Slab(g, $"Bay Beam {z:F3}", new Vector3(-x, c - 0.007f, z - 0.007f), new Vector3(x, c, z + 0.007f), M.trim, 0.1f);
        }
        float pz0 = BayRibZ[0] + 0.013f, pz1 = BayRibZ[1] - 0.013f;
        Slab(g, "Bay Light Frame", new Vector3(-0.028f, c - 0.001f, pz0 - 0.005f), new Vector3(0.028f, c, pz1 + 0.005f), M.trim, 0.1f);
        Slab(g, "Bay Light Panel", new Vector3(-0.022f, c - 0.0016f, pz0), new Vector3(0.022f, c, pz1), lightPanel, 0.1f);
        Slab(g, "Bay Door Light Frame", new Vector3(-0.022f, c - 0.001f, z0 + 0.004f), new Vector3(0.022f, c, BayRibZ[0] - 0.012f), M.trim, 0.1f);
        Slab(g, "Bay Door Light", new Vector3(-0.017f, c - 0.0016f, z0 + 0.008f), new Vector3(0.017f, c, BayRibZ[0] - 0.016f), lightPanel, 0.1f);

        // A hazard-striped frame round the mouth, covering the seam with the hull, and a stripe across the floor.
        for (int s = -1; s <= 1; s += 2)
            Slab(g, s < 0 ? "Bay Mouth Post Left" : "Bay Mouth Post Right",
                new Vector3(s < 0 ? -x - 0.02f : x - 0.008f, f, z1 - 0.012f), new Vector3(s < 0 ? -x + 0.008f : x + 0.02f, c + 0.012f, z1), M.hazard, 0.04f);
        Slab(g, "Bay Mouth Lintel", new Vector3(-x - 0.02f, c - 0.008f, z1 - 0.012f), new Vector3(x + 0.02f, c + 0.012f, z1), M.hazard, 0.04f);
        // The ceiling is lower than the hull's opening, so a panel closes the mouth above the lintel, up to the hull.
        if (c < BayHullCeil)
            Slab(g, "Bay Mouth Header", new Vector3(-x - 0.02f, c + 0.012f, z1 - 0.012f), new Vector3(x + 0.02f, BayHullCeil + 0.012f, z1), M.wall, 0.12f);
        Slab(g, "Bay Mouth Floor Stripe", new Vector3(-x + 0.008f, f, z1 - 0.026f), new Vector3(x - 0.008f, f + 0.0006f, z1 - 0.012f), M.hazard, 0.03f);
        return g;
    }

    static GameObject WallSlab(Transform g, int s, string name, float d0, float d1, float y0, float y1, float z0, float z1, Material mat, float tile)
    {
        float xa = s * (BayX - d0), xb = s * (BayX - d1);
        return Slab(g, name, new Vector3(Mathf.Min(xa, xb), y0, z0), new Vector3(Mathf.Max(xa, xb), y1, z1), mat, tile);
    }

    static void BuildWallRack(Transform g, int s, bool oxygen)
    {
        var rack = Group(g, oxygen ? "Oxygen Rack" : "Battery Rack");
        var lampMat = oxygen ? ShipTextures.Glow("OxygenCell", new Color(0.3f, 1.05f, 2.2f)) : ShipTextures.Glow("BatteryCell", new Color(0.32f, 2f, 0.5f));
        Vector3 At(float d, float y, float z) => new Vector3(s * (BayX - d), y, z);
        var facing = Quaternion.LookRotation(new Vector3(s, 0f, 0f)); // TMP reads along its +Z: towards the wall
        float depth = oxygen ? 0.03f : 0.024f;      // how far the cradle comes out of the wall
        float half = oxygen ? 0.016f : 0.0125f;     // half width of one slot

        WallSlab(rack, s, "Back Plate", 0f, 0.004f, RackY - 0.036f, RackY + 0.034f, RackZ - 0.041f, RackZ + 0.041f, M.trim, 0.1f);
        WallSlab(rack, s, "Plate Stripe", 0.004f, 0.0048f, RackY - 0.036f, RackY - 0.031f, RackZ - 0.041f, RackZ + 0.041f, M.hazard, 0.03f);
        WallSlab(rack, s, "Sign Plate", 0f, 0.002f, RackY + 0.037f, RackY + 0.061f, RackZ - 0.041f, RackZ + 0.041f, M.trim, 0.1f);
        var sign = Sign(rack, "Sign", oxygen ? "OXYGEN\n<size=72%>SPARE CANISTERS</size>" : "NIGHT VISION\n<size=72%>SPARE BATTERIES</size>", 0.085f,
            At(0.0026f, RackY + 0.049f, RackZ), facing, new Vector2(0.08f, 0.024f),
            oxygen ? new Color(0.45f, 0.8f, 1f) : new Color(0.45f, 1f, 0.52f));

        // Solid, so the player bumps into the rack instead of walking through it.
        var col = rack.gameObject.AddComponent<BoxCollider>();
        // It stops short of the items' own colliders, so aiming at a battery or canister finds that first.
        col.center = At((depth - 0.006f) * 0.5f, RackY - 0.004f, RackZ);
        col.size = new Vector3(depth - 0.006f, 0.064f, 0.08f);

        for (int i = 0; i < 2; i++)
        {
            float zc = RackZ + (i == 0 ? -0.019f : 0.019f);
            // cradle: a shelf and two side guides, and the lamp's housing above
            WallSlab(rack, s, $"Shelf {i}", 0.004f, depth, RackY - 0.026f, RackY - 0.022f, zc - half, zc + half, M.trim, 0.1f);
            WallSlab(rack, s, $"Guide {i}A", 0.004f, depth - 0.003f, RackY - 0.022f, RackY + 0.012f, zc - half + 0.001f, zc - half + 0.003f, M.trim, 0.1f);
            WallSlab(rack, s, $"Guide {i}B", 0.004f, depth - 0.003f, RackY - 0.022f, RackY + 0.012f, zc + half - 0.003f, zc + half - 0.001f, M.trim, 0.1f);
            WallSlab(rack, s, $"Lamp Housing {i}", 0.004f, 0.0052f, RackY + 0.022f, RackY + 0.03f, zc - 0.006f, zc + 0.006f, M.trim, 0.1f);
            var lamp = Prim(rack, $"Lamp {i}", PrimitiveType.Cube, At(0.0058f, RackY + 0.026f, zc), new Vector3(0.0014f, 0.004f, 0.008f), lampMat, false);
            var slotLamp = lamp.AddComponent<RackSlotLamp>();
            slotLamp.empty = M.lampRed;
            slotLamp.label = sign;
            slotLamp.item = oxygen ? OxygenCanister(rack, i, At(0.018f, RackY - 0.022f + 0.015f, zc), s, zc, depth)
                                   : Battery(rack, i, At(0.014f, RackY - 0.004f, zc), lampMat);
        }
    }

    static GameObject Battery(Transform rack, int i, Vector3 pos, Material cell)
    {
        var casing = ShipTextures.Plain("BatteryCasing", new Color(0.2f, 0.22f, 0.24f), 0.75f, 0.62f);
        var slot = new GameObject($"Battery Slot {i}").transform;
        slot.SetParent(rack, false);
        slot.localPosition = pos;
        var bat = new GameObject("Battery").transform;
        bat.SetParent(slot, false);
        var body = Prim(bat, "Body", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.016f, 0.018f, 0.016f), casing, false);
        body.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
        Prim(bat, "Charge Band", PrimitiveType.Cylinder, new Vector3(0f, 0.002f, 0f), new Vector3(0.0168f, 0.0055f, 0.0168f), cell, false);
        Prim(bat, "Base Ring", PrimitiveType.Cylinder, new Vector3(0f, -0.0165f, 0f), new Vector3(0.017f, 0.0015f, 0.017f), M.trim, false);
        Prim(bat, "Top Cap", PrimitiveType.Cylinder, new Vector3(0f, 0.0175f, 0f), new Vector3(0.0166f, 0.0012f, 0.0166f), M.trim, false);
        Prim(bat, "Terminal", PrimitiveType.Cylinder, new Vector3(0f, 0.0205f, 0f), new Vector3(0.0065f, 0.0022f, 0.0065f), M.pipe, false);
        var bc = bat.gameObject.AddComponent<BoxCollider>(); // a little bigger than the battery: easier to aim at
        bc.center = new Vector3(0f, 0.002f, 0f);
        bc.size = new Vector3(0.022f, 0.046f, 0.022f);

        var nvb = slot.gameObject.AddComponent<NightVisionBattery>();
        nvb.battery = bat.gameObject;
        return bat.gameObject;
    }

    static GameObject OxygenCanister(Transform rack, int i, Vector3 pos, int s, float zc, float depth)
    {
        var tank = AssetDatabase.LoadAssetAtPath<Material>("Assets/Inventory/Items/OxygenTank.mat");
        var metal = AssetDatabase.LoadAssetAtPath<Material>("Assets/Puzzles/Materials/Emitter.mat") ?? M.trim;
        var item = AssetDatabase.LoadAssetAtPath<InventoryItem>("Assets/Inventory/Items/OxygenBoost.asset");
        var root = new GameObject($"Oxygen Canister {i} (pickup)").transform;
        root.SetParent(rack, false);
        root.localPosition = pos;
        var visual = new GameObject("Visual").transform;
        visual.SetParent(root, false);
        var body = Prim(visual, "Canister", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.026f, 0.015f, 0.026f), tank, false);
        body.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
        Prim(visual, "Dome", PrimitiveType.Sphere, new Vector3(0f, 0.015f, 0f), new Vector3(0.026f, 0.014f, 0.026f), tank, false);
        Prim(visual, "Valve", PrimitiveType.Cylinder, new Vector3(0f, 0.0245f, 0f), new Vector3(0.009f, 0.0035f, 0.009f), metal, false);
        Prim(visual, "Band", PrimitiveType.Cylinder, new Vector3(0f, -0.004f, 0f), new Vector3(0.0275f, 0.0016f, 0.0275f), metal, false);
        Prim(visual, "Base Ring", PrimitiveType.Cylinder, new Vector3(0f, -0.0142f, 0f), new Vector3(0.0272f, 0.0011f, 0.0272f), metal, false);
        var bc = root.gameObject.AddComponent<BoxCollider>();
        bc.center = new Vector3(0f, 0.004f, 0f);
        bc.size = new Vector3(0.03f, 0.044f, 0.03f);
        var pickup = root.gameObject.AddComponent<ItemPickup>();
        pickup.item = item;
        pickup.visual = visual;
        pickup.spinSpeed = 0f;   // it's strapped to the wall: no spinning or bobbing
        pickup.bobHeight = 0f;
        // the strap that holds it, across the front from guide to guide (stays when the canister is taken)
        WallSlab(rack, s, $"Strap {i}", depth - 0.0015f, depth + 0.0005f, RackY - 0.002f, RackY + 0.003f, zc - 0.015f, zc + 0.015f, M.hazard, 0.03f);
        return root.gameObject;
    }

    static TextMeshPro Sign(Transform parent, string name, string text, float fontSize, Vector3 lp, Quaternion rot, Vector2 size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = lp;
        go.transform.localRotation = rot;
        var tmp = go.AddComponent<TextMeshPro>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.characterSpacing = 4f;
        tmp.lineSpacing = -10f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.color = color;
        tmp.rectTransform.sizeDelta = size;
        go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        return tmp;
    }

    static void SharpenHullTexture()
    {
        if (!(AssetImporter.GetAtPath(HullTexture) is TextureImporter imp)) return;
        if (imp.maxTextureSize == 4096 && imp.anisoLevel >= 8 && imp.filterMode == FilterMode.Trilinear) return;
        imp.maxTextureSize = 4096;
        imp.anisoLevel = 8;
        imp.filterMode = FilterMode.Trilinear;
        imp.textureCompression = TextureImporterCompression.CompressedHQ;
        foreach (var platform in new[] { "Standalone", "WebGL", "iPhone" })
        {
            var ps = imp.GetPlatformTextureSettings(platform);
            if (!ps.overridden) continue;
            ps.maxTextureSize = 4096;
            imp.SetPlatformTextureSettings(ps);
        }
        imp.SaveAndReimport();
    }

    static void QuietDoor(Transform root)
    {
        var door = root.GetComponentInChildren<SlidingDoor>(true);
        if (door == null || door.audioSource == null) return;
        door.audioSource.volume = DoorVolume;
        door.audioSource.maxDistance = DoorSoundRange * ShipScale(root);
        door.audioSource.priority = 200;
        EditorUtility.SetDirty(door.audioSource);
    }

    // ------------------------------------------------------------------ temporary bright lights

    const string TempLightsName = "TEMP Bright Lights (remove when done)";

    [MenuItem("Tools/Spaceship/Temporary Bright Lights/Add")]
    public static void AddTemporaryLights()
    {
        if (EditorApplication.isPlaying) { Warn("Stop Play mode first."); return; }
        var ship = GameObject.Find(ShipName);
        if (ship == null) { Warn("SpaceShip_2 is not in the open scene."); return; }
        var old = ship.transform.Find(TempLightsName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        var g = new GameObject(TempLightsName).transform;
        g.SetParent(ship.transform, false);
        Undo.RegisterCreatedObjectUndo(g.gameObject, "Temporary bright lights");

        var warm = new Color(1f, 0.93f, 0.82f);
        var cool = new Color(0.85f, 0.92f, 1f);
        // Inside: two under the ceiling, one under each walkway, one in the entrance bay. These were 0.35 / 0.18 / 0.2;
        // the user asked for the inside of the ship to be 30% less bright, and since these give most (not all) of the
        // light in there, they're at 0.6 of that (measured: the inside is about 30% darker).
        TempLight(g, "Room Front", new Vector3(0f, 0.065f, -0.22f), 0.21f, 0.75f, warm);
        TempLight(g, "Room Back", new Vector3(0f, 0.065f, -0.55f), 0.21f, 0.75f, warm);
        TempLight(g, "Under Left Walkway", new Vector3(-0.19f, -0.07f, -0.45f), 0.108f, 0.45f, warm);
        TempLight(g, "Under Right Walkway", new Vector3(0.19f, -0.07f, -0.45f), 0.108f, 0.45f, warm);
        TempLight(g, "Entrance Bay", new Vector3(0f, BayCeil - 0.03f, 0.1f), 0.12f, 0.45f, warm);
        // Outside: floodlights round the hull, high enough to light the ground around it too.
        TempLight(g, "Flood Front", new Vector3(0f, 0.55f, 0.95f), 1.2f, 2.6f, cool);
        TempLight(g, "Flood Left", new Vector3(-0.95f, 0.45f, -0.4f), 1.2f, 2.6f, cool);
        TempLight(g, "Flood Right", new Vector3(0.95f, 0.45f, -0.4f), 1.2f, 2.6f, cool);
        TempLight(g, "Flood Back", new Vector3(0f, 0.55f, -1.5f), 1.2f, 2.6f, cool);

        EditorSceneManager.MarkSceneDirty(ship.scene);
        Debug.Log("[ShipInterior] Temporary bright lights added (" + g.childCount + " lights). Remove them with Tools > Spaceship > Temporary Bright Lights > Remove.");
    }

    [MenuItem("Tools/Spaceship/Temporary Bright Lights/Remove")]
    public static void RemoveTemporaryLights()
    {
        if (EditorApplication.isPlaying) { Warn("Stop Play mode first."); return; }
        var ship = GameObject.Find(ShipName);
        var old = ship != null ? ship.transform.Find(TempLightsName) : null;
        if (old == null) { Debug.Log("[ShipInterior] No temporary lights to remove."); return; }
        Undo.DestroyObjectImmediate(old.gameObject);
        EditorSceneManager.MarkSceneDirty(ship.scene);
        Debug.Log("[ShipInterior] Temporary bright lights removed.");
    }

    static void TempLight(Transform g, string name, Vector3 pos, float intensity, float range, Color color)
    {
        var go = new GameObject(name, typeof(Light));
        go.transform.SetParent(g, false);
        go.transform.localPosition = pos;
        var l = go.GetComponent<Light>();
        l.type = LightType.Point;
        l.intensity = intensity;
        l.range = range * ShipScale(g);
        l.color = color;
        l.shadows = LightShadows.None; // cheap: no shadow maps
    }

    // ------------------------------------------------------------------ ship size and player start

    static float ShipScale(Transform t) => t != null ? t.lossyScale.x : 1f;

    [MenuItem("Tools/Spaceship/Make Ship Bigger (1.5x, more room inside)")]
    public static void MakeShipBigger() => SetShipScale(ShipSize);

    static void SetShipScale(float target)
    {
        if (EditorApplication.isPlaying) { Warn("Stop Play mode first."); return; }
        var shipGo = GameObject.Find(ShipName);
        if (shipGo == null) { Warn("SpaceShip_2 is not in the open scene."); return; }
        var ship = shipGo.transform;
        float old = ship.localScale.x;
        if (Mathf.Abs(old - target) < 0.0001f) { Debug.Log("[ShipInterior] The ship is already at scale " + target + "."); return; }
        float k = target / old;

        // Lowest point of the ship = where it stands on the ground.
        float groundY = float.MaxValue;
        foreach (var r in shipGo.GetComponentsInChildren<Renderer>())
            if (r.enabled && r.gameObject.activeInHierarchy) groundY = Mathf.Min(groundY, r.bounds.min.y);
        if (groundY == float.MaxValue) groundY = ship.position.y;

        Undo.RecordObject(ship, "Make ship bigger");
        var p = ship.position;
        ship.position = new Vector3(p.x, groundY + (p.y - groundY) * k, p.z);
        ship.localScale = ship.localScale * k;

        int lights = 0, sounds = 0;
        foreach (var l in shipGo.GetComponentsInChildren<Light>(true))
        {
            Undo.RecordObject(l, "Make ship bigger");
            l.range *= k;
            lights++;
        }
        foreach (var a in shipGo.GetComponentsInChildren<AudioSource>(true))
        {
            Undo.RecordObject(a, "Make ship bigger");
            a.minDistance *= k;
            a.maxDistance *= k;
            sounds++;
        }
        var zone = GameObject.Find("Oxygen Zone (Ship)");
        var oz = zone != null ? zone.GetComponent<OxygenZone>() : null;
        if (oz != null)
        {
            Undo.RecordObject(oz, "Make ship bigger");
            oz.radius *= k;
        }
        EditorSceneManager.MarkSceneDirty(shipGo.scene);
        Debug.Log("[ShipInterior] Ship scale " + old + " -> " + target + " (ground at y " + groundY.ToString("F3") + "); " + lights +
                  " light ranges and " + sounds + " sound distances scaled" + (oz != null ? ", oxygen zone radius now " + oz.radius.ToString("F3") : "") + ".");
    }

    [MenuItem("Tools/Spaceship/Put Player Start Inside Ship")]
    public static void PlayerStartInsideShip()
    {
        if (EditorApplication.isPlaying) { Warn("Stop Play mode first."); return; }
        var shipGo = GameObject.Find(ShipName);
        var player = GameObject.Find("PlayerCapsule");
        if (shipGo == null || player == null) { Warn("SpaceShip_2 or PlayerCapsule is not in the open scene."); return; }
        var ship = shipGo.transform;
        Physics.SyncTransforms(); // in edit mode colliders don't follow a just-moved or resized ship until synced
        // Look down from just above the floor, under the bridge and walkways.
        Vector3 from = ship.TransformPoint(new Vector3(0f, Floor + 0.06f, StartZ));
        if (!Physics.Raycast(from, Vector3.down, out var hit, 0.5f, ~0, QueryTriggerInteraction.Ignore))
        {
            Warn("Couldn't find the ship's floor under the start point.");
            return;
        }
        Undo.RecordObject(player.transform, "Player start inside ship");
        player.transform.position = hit.point + Vector3.up * 0.002f;
        player.transform.rotation = Quaternion.Euler(0f, ship.eulerAngles.y, 0f); // the door is the room's +Z end
        EditorSceneManager.MarkSceneDirty(shipGo.scene);
        Debug.Log("[ShipInterior] Player start moved inside the ship, on " + hit.collider.name + " at " + player.transform.position.ToString("F3") + ".");
    }

    // ------------------------------------------------------------------ existing objects

    static void AdjustExisting(Transform ship)
    {
        var fixture = ship.Find("Gear Fixture");
        if (fixture != null)
        {
            var p = fixture.localPosition;
            fixture.localPosition = new Vector3(p.x, p.y, Back + 0.012f);
            EditorUtility.SetDirty(fixture);
        }
        var column = ship.Find("Power Source Column");
        if (column != null)
        {
            var p = column.localPosition;
            column.localPosition = new Vector3(p.x, p.y, Back + 0.05f);
            EditorUtility.SetDirty(column);
        }
        var lights = ship.Find("Interior Lights (powered)");
        if (lights == null) return;
        var room = lights.Find("Room Light");
        if (room != null)
        {
            room.localPosition = new Vector3(0f, 0.08f, -0.40f);
            var l = room.GetComponent<Light>();
            if (l != null) { l.range = 0.8f * ShipScale(ship); l.intensity = 0.16f; EditorUtility.SetDirty(l); }
            EditorUtility.SetDirty(room);
        }
        for (int s = -1; s <= 1; s += 2)
        {
            var strip = lights.Find(s < 0 ? "Ceiling Strip L" : "Ceiling Strip R");
            if (strip == null) continue;
            strip.localPosition = new Vector3(s * 0.1f, CeilHigh - 0.0095f, -0.40f); // just under the ceiling beams
            strip.localScale = new Vector3(0.016f, 0.005f, 0.56f);
            EditorUtility.SetDirty(strip);
        }
    }

    [MenuItem("Tools/Spaceship/Oxygen Refill Inside Ship Only (no circle)")]
    public static void ShipZoneInsideMenu()
    {
        if (EditorApplication.isPlaying) { Warn("Stop Play mode first."); return; }
        var shipGo = GameObject.Find(ShipName);
        if (shipGo == null) { Warn("SpaceShip_2 is not in the open scene."); return; }
        Debug.Log("[ShipInterior] " + ShipZoneInside(shipGo.transform));
        EditorSceneManager.MarkSceneDirty(shipGo.scene);
    }

    static string ShipZoneInside(Transform ship)
    {
        var zoneGo = GameObject.Find("Oxygen Zone (Ship)");
        var oz = zoneGo != null ? zoneGo.GetComponent<OxygenZone>() : null;
        if (oz == null) return "No Oxygen Zone (Ship) in the scene, so the ship has no refill.";
        const float below = 0.03f; // the player's position is at their feet, so reach a little under the floor
        var t = zoneGo.transform;
        t.SetParent(ship, false);
        t.localPosition = new Vector3(0f, (Floor - below + CeilHigh) * 0.5f, (Back + Front) * 0.5f);
        t.localRotation = Quaternion.identity;
        t.localScale = Vector3.one;
        oz.shape = OxygenZone.Shape.Box;
        oz.boxSize = new Vector3(2f * X, CeilHigh - Floor + below, Front - Back);
        EditorUtility.SetDirty(t);
        EditorUtility.SetDirty(oz);
        return "Oxygen Zone (Ship) is now the inside of the ship (no circle), heals: " + oz.restoresHealth + ".";
    }

    static void AddWalkwayCanister(Transform root)
    {
        var src = GameObject.Find("Oxygen Boost (pickup)");
        if (src == null || src.transform.IsChildOf(root)) return;
        var copy = Object.Instantiate(src, root);
        copy.name = "Oxygen Canister (ship walkway)";
        copy.transform.localPosition = new Vector3(0.16f, DeckTop + 0.03f, -0.67f);
        copy.transform.localRotation = Quaternion.identity;
    }

    static string CutHullDoorway(Transform ship)
    {
        var hullObj = ship.Find("default");
        var mf = hullObj != null ? hullObj.GetComponent<MeshFilter>() : null;
        if (mf == null) return "Hull MeshFilter not found: doorway not cut.";
        var src = mf.sharedMesh;
        if (src == null || src.name.Contains("(door cut)"))
            src = AssetDatabase.LoadAssetAtPath<Mesh>(OptimisedHull) ?? LargestMesh(OriginalHull);
        if (src == null) return "Hull mesh not found: doorway not cut.";

        var cut = Object.Instantiate(src);
        cut.name = "SpaceShip_2 (door cut)";
        var box = new Bounds();
        box.SetMinMax(new Vector3(-HullCutW * 0.5f - 0.004f, Floor + 0.003f, -0.075f), new Vector3(HullCutW * 0.5f + 0.004f, Floor + HullCutH + 0.004f, 0f));
        int removed = CutBox(cut, box) + CutBox(cut, DoorSlotBox(), true) + CutBox(cut, BayClearBox(), true);

        if (AssetDatabase.LoadMainAssetAtPath(CutMeshPath) != null) AssetDatabase.DeleteAsset(CutMeshPath);
        AssetDatabase.CreateAsset(cut, CutMeshPath);
        AssetDatabase.SetLabels(cut, new[] { "AIGenerated" });
        mf.sharedMesh = cut;
        EditorUtility.SetDirty(mf);
        return $"Doorway cut in the hull ({removed} triangles removed from a copy of {src.name}).";
    }

    static int CutBox(Mesh mesh, Bounds box, bool anyCorner = false)
    {
        var verts = mesh.vertices;
        int removed = 0;
        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            var tris = mesh.GetTriangles(s);
            var keep = new List<int>(tris.Length);
            for (int i = 0; i < tris.Length; i += 3)
            {
                Vector3 a = verts[tris[i]], b = verts[tris[i + 1]], c = verts[tris[i + 2]];
                if (anyCorner ? box.Contains(a) || box.Contains(b) || box.Contains(c) : box.Contains((a + b + c) / 3f)) continue;
                keep.Add(tris[i]); keep.Add(tris[i + 1]); keep.Add(tris[i + 2]);
            }
            if (keep.Count == tris.Length) continue;
            removed += (tris.Length - keep.Count) / 3;
            mesh.SetTriangles(keep, s, false);
        }
        return removed;
    }

    static Bounds BayClearBox()
    {
        var b = new Bounds();
        b.SetMinMax(new Vector3(-BayX + 0.0005f, BayFloor + 0.0005f, BayZ0 + 0.001f), new Vector3(BayX - 0.0005f, BayHullCeil - 0.0005f, BayZ1 - 0.006f));
        return b;
    }

    static Bounds DoorSlotBox()
    {
        var b = new Bounds();
        b.SetMinMax(new Vector3(-HullCutW * 0.5f - 0.002f, Floor + 0.0009f, -0.075f), new Vector3(HullCutW * 0.5f + 0.002f, Floor + HullCutH, 0f));
        return b;
    }

    static Mesh LargestMesh(string path)
    {
        Mesh best = null;
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
            if (o is Mesh m && (best == null || m.vertexCount > best.vertexCount)) best = m;
        return best;
    }

    // ------------------------------------------------------------------ mesh helpers

    static Transform Group(Transform parent, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    static GameObject MeshObject(Transform parent, string name, Mesh mesh, Material mat)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    static GameObject Slab(Transform parent, string name, Vector3 min, Vector3 max, Material mat, float tile, bool collider = false) =>
        Slab(parent, name, min, max, mat, new Vector2(tile, tile), Vector3.zero, collider);

    static GameObject Slab(Transform parent, string name, Vector3 min, Vector3 max, Material mat, Vector2 tile, Vector3 uvOrigin, bool collider)
    {
        var go = MeshObject(parent, name, BoxMesh(name, min, max, tile, uvOrigin), mat);
        if (collider)
        {
            var bc = go.AddComponent<BoxCollider>();
            bc.center = (min + max) * 0.5f;
            bc.size = max - min;
        }
        return go;
    }

    static GameObject Prim(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 size, Material mat, bool collider, Quaternion? rot = null)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot ?? Quaternion.identity;
        go.transform.localScale = size;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    class MeshData
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Vector3> n = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<int> t = new List<int>();

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Func<Vector3, Vector2> map)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            for (int k = 0; k < 4; k++) n.Add(normal);
            uv.Add(map(a)); uv.Add(map(b)); uv.Add(map(c)); uv.Add(map(d));
            // Unity's front face is the side Cross(b - a, c - a) points to.
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) > 0f) { t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3); }
            else { t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2); }
        }

        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Func<Vector3, Vector2> map)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            for (int k = 0; k < 3; k++) n.Add(normal);
            uv.Add(map(a)); uv.Add(map(b)); uv.Add(map(c));
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) > 0f) { t.Add(i); t.Add(i + 1); t.Add(i + 2); }
            else { t.Add(i); t.Add(i + 2); t.Add(i + 1); }
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateTangents();
            m.RecalculateBounds();
            _meshes.Add(m);
            return m;
        }
    }

    static Mesh BoxMesh(string name, Vector3 min, Vector3 max, Vector2 tile, Vector3 o)
    {
        var md = new MeshData();
        Vector2 MapX(Vector3 p) => new Vector2((p.z - o.z) / tile.x, (p.y - o.y) / tile.y);
        Vector2 MapY(Vector3 p) => new Vector2((p.x - o.x) / tile.x, (p.z - o.z) / tile.y);
        Vector2 MapZ(Vector3 p) => new Vector2((p.x - o.x) / tile.x, (p.y - o.y) / tile.y);
        float x0 = min.x, y0 = min.y, z0 = min.z, x1 = max.x, y1 = max.y, z1 = max.z;
        md.Quad(new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x1, y0, z1), Vector3.right, MapX);
        md.Quad(new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x0, y1, z1), new Vector3(x0, y0, z1), Vector3.left, MapX);
        md.Quad(new Vector3(x0, y1, z0), new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), Vector3.up, MapY);
        md.Quad(new Vector3(x0, y0, z0), new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, y0, z0), Vector3.down, MapY);
        md.Quad(new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), Vector3.forward, MapZ);
        md.Quad(new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x0, y1, z0), Vector3.back, MapZ);
        return md.ToMesh(name);
    }

    static GameObject Prism(Transform parent, string name, Vector2[] poly, float z0, float z1, Material mat, float tile)
    {
        var md = new MeshData();
        Vector2 Cap(Vector3 p) => new Vector2(p.x / tile, p.y / tile);
        for (int i = 1; i < poly.Length - 1; i++)
        {
            md.Tri(V(poly[0], z1), V(poly[i], z1), V(poly[i + 1], z1), Vector3.forward, Cap);
            md.Tri(V(poly[0], z0), V(poly[i], z0), V(poly[i + 1], z0), Vector3.back, Cap);
        }
        Vector2 centre = Vector2.zero;
        foreach (var p in poly) centre += p;
        centre /= poly.Length;
        for (int i = 0; i < poly.Length; i++)
        {
            Vector2 a = poly[i], b = poly[(i + 1) % poly.Length];
            Vector2 e = (b - a).normalized;
            Vector2 nn = new Vector2(e.y, -e.x);
            if (Vector2.Dot(nn, (a + b) * 0.5f - centre) < 0f) nn = -nn;
            Vector2 Side(Vector3 p) => new Vector2(Vector2.Dot((Vector2)p - a, e) / tile, p.z / tile);
            md.Quad(V(a, z0), V(b, z0), V(b, z1), V(a, z1), new Vector3(nn.x, nn.y, 0f), Side);
        }
        return MeshObject(parent, name, md.ToMesh(name), mat);
    }

    static Vector3 V(Vector2 p, float z) => new Vector3(p.x, p.y, z);

    static void SaveMeshes()
    {
        if (_meshes.Count == 0) return;
        var names = new HashSet<string>();
        for (int i = 0; i < _meshes.Count; i++)
        {
            string n = _meshes[i].name;
            while (!names.Add(n)) n += "+";
            _meshes[i].name = n;
        }
        AssetDatabase.CreateAsset(_meshes[0], MeshAsset);
        for (int i = 1; i < _meshes.Count; i++) AssetDatabase.AddObjectToAsset(_meshes[i], MeshAsset);
        AssetDatabase.SaveAssets();
        AssetDatabase.SetLabels(AssetDatabase.LoadMainAssetAtPath(MeshAsset), new[] { "AIGenerated" });
    }

    static void SaveMeshesInPlace(string path, Transform built)
    {
        if (_meshes.Count == 0) return;
        var names = new HashSet<string>();
        foreach (var m in _meshes)
        {
            string n = m.name;
            while (!names.Add(n)) n += "+";
            m.name = n;
        }
        var stored = new Dictionary<string, Mesh>();
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
            if (o is Mesh m) stored[m.name] = m;
        var main = AssetDatabase.LoadMainAssetAtPath(path);
        var swap = new Dictionary<Mesh, Mesh>();
        foreach (var fresh in _meshes)
        {
            if (stored.TryGetValue(fresh.name, out var old))
            {
                EditorUtility.CopySerialized(fresh, old);
                // CopySerialized changes the mesh data but the open Editor keeps drawing the old shape until it is re-uploaded.
                old.vertices = old.vertices;
                old.UploadMeshData(false);
                swap[fresh] = old;
                stored.Remove(fresh.name);
            }
            else if (main == null) { AssetDatabase.CreateAsset(fresh, path); main = fresh; }
            else AssetDatabase.AddObjectToAsset(fresh, path);
        }
        foreach (var unused in stored.Values)
            if (unused != main) AssetDatabase.RemoveObjectFromAsset(unused);
            else unused.Clear();
        foreach (var mf in built.GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh != null && swap.TryGetValue(mf.sharedMesh, out var keep)) mf.sharedMesh = keep;
        foreach (var fresh in swap.Keys) Object.DestroyImmediate(fresh);
        AssetDatabase.SaveAssets();
        AssetDatabase.SetLabels(AssetDatabase.LoadMainAssetAtPath(path), new[] { "AIGenerated" });
    }

    static void Finish(Transform root)
    {
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            var t = r.transform;
            if (t.GetComponentInParent<SlidingDoor>() != null || t.parent != null && t.parent.name.StartsWith("Panel")) continue;
            // batteries are hidden when taken and their lamps pulse; text meshes are rebuilt at runtime
            if (t.GetComponentInParent<NightVisionBattery>() != null || t.GetComponentInParent<ItemPickup>() != null
                || r.GetComponent<RackSlotLamp>() != null || r.GetComponent<TMP_Text>() != null) continue;
            GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic);
        }
    }

    static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'), System.IO.Path.GetFileName(path));
    }

    static string Warn(string msg)
    {
        Debug.LogWarning("[ShipInterior] " + msg);
        return msg;
    }
}
