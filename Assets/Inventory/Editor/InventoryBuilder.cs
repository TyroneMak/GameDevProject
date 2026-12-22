using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class InventoryBuilder
{
    const string Dir = "Assets/Inventory/Items";

    [MenuItem("Tools/Inventory/Set Up Inventory, Blaster, Gear and Ship Lights")]
    public static void SetUp()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first."); return; }
        EnsureItems();

        var player = Object.FindFirstObjectByType<CharacterController>();
        if (player != null)
        {
            var inv = player.GetComponent<Inventory>();
            if (inv == null) inv = Undo.AddComponent<Inventory>(player.gameObject);
            if (player.GetComponent<InventoryUI>() == null) Undo.AddComponent<InventoryUI>(player.gameObject);
            var blaster = player.GetComponent<Blaster>();
            if (blaster == null) blaster = Undo.AddComponent<Blaster>(player.gameObject);
            Undo.RecordObject(inv, "Inventory start");
            Undo.RecordObject(blaster, "Blaster");
            // The hotbar starts empty: the flashlight isn't a hotbar item (F works at any time). All three slots are
            // open from the start.
            if (inv.hotbar == null || inv.hotbar.Length != Inventory.HotbarSize) inv.hotbar = new InventoryItem[Inventory.HotbarSize];
            for (int i = 0; i < inv.hotbar.Length; i++) inv.hotbar[i] = null;
            inv.unlockedSlots = Inventory.HotbarSize;
            inv.startEquippedSlot = -1;
            inv.collectables.Clear();
            blaster.viewOffset = new Vector3(0.2f, -0.13f, 0.7f); // right hand (the flashlight moves to the left hand while it's out)
            EditorUtility.SetDirty(inv);
            EditorUtility.SetDirty(blaster);
        }

        BuildShipLights();
        AddParkourReward();
        PuzzleBuilder.BuildWeighingGate(); // places the gear reward (first mission)
        PuzzleBuilder.BuildLightwell();    // places the blaster reward (second mission)
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("Inventory set up: gear in the Weighing Gate cache, blaster in the Lightwell, ship lights waiting for the gear.");
    }

    [MenuItem("Tools/Inventory/Gear in Weighing Gate, Blaster in Lightwell")]
    public static void SwapPuzzleRewards()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first."); return; }
        var gate = GameObject.Find("Puzzle_WeighingGate");
        var well = GameObject.Find("Puzzle_Lightwell");
        if (gate == null || well == null) { Debug.LogWarning("Puzzle_WeighingGate or Puzzle_Lightwell is not in the open scene."); return; }

        // Weighing Gate cache: the gear takes the blaster's place on the pedestal.
        Vector3 cache = gate.transform.position + new Vector3(-0.3f, 0f, 2.45f);
        var oldPed = gate.transform.Find("Blaster Pedestal") ?? gate.transform.Find("Gear Pedestal");
        if (oldPed != null) cache = oldPed.position - Vector3.up * oldPed.lossyScale.y * 0.5f;
        RemoveChildren(gate.transform, "Blaster Pedestal", "Blaster (pickup)", "Gear Pedestal", "Ship Gear (pickup)");
        AddGearPickup(gate.transform, cache, pedestal: true);

        // Lightwell: the blaster takes the gear's place inside the well (switched on when the puzzle is solved).
        var reward = well.transform.Find("Reward (on solve)");
        if (reward == null) { Debug.LogWarning("The Lightwell has no 'Reward (on solve)'."); return; }
        Vector3 wellPos = well.transform.position + new Vector3(-3.0f, 0f, -2.2f);
        var oldGear = reward.Find("Ship Gear (pickup)");
        if (oldGear != null) wellPos = oldGear.position - Vector3.up * 0.07f;
        RemoveChildren(reward, "Ship Gear (pickup)", "Blaster Pedestal", "Blaster (pickup)");
        AddBlasterPickup(reward, wellPos);

        EditorSceneManager.MarkSceneDirty(gate.scene);
        Debug.Log("[Rewards] Power Gear placed in the Weighing Gate cache, blaster inside the Lightwell. Save the scene (Cmd+S).");
    }

    [MenuItem("Tools/Inventory/Rebuild Ship Gear Socket and Power Source")]
    public static void RebuildShipSockets()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first."); return; }
        var ship = GameObject.Find("SpaceShip_2");
        if (ship == null) { Debug.LogWarning("SpaceShip_2 not found."); return; }
        var power = ship.GetComponent<ShipPower>();
        if (power == null) { Debug.LogWarning("SpaceShip_2 has no ShipPower: run Set Up Inventory, Blaster, Gear and Ship Lights."); return; }
        BuildGearFixture(ship.transform, power);
        BuildPowerColumn(ship.transform);
        EditorSceneManager.MarkSceneDirty(ship.scene);
        Debug.Log("[ShipSockets] Gear socket (back wall, right) and power-source column (back wall, centre) rebuilt. Save the scene (Cmd+S).");
    }

    static void RemoveChildren(Transform parent, params string[] names)
    {
        foreach (var n in names)
        {
            Transform t;
            while ((t = parent.Find(n)) != null) Undo.DestroyObjectImmediate(t.gameObject);
        }
    }

    // ---------------------------------------------------------------- items
    public static InventoryItem BlasterItem => EnsureItems().blaster;
    public static InventoryItem GearItem => EnsureItems().gear;
    public static InventoryItem OxygenBoostItem => EnsureItems().boost;

    static (InventoryItem blaster, InventoryItem gear, InventoryItem torch, InventoryItem boost) EnsureItems()
    {
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Inventory", "Items");
        var blaster = Item("Blaster", i =>
        {
            i.id = "blaster"; i.displayName = "Blaster";
            i.description = "Stuns creatures for a few seconds. Left-click to fire.";
            i.unlocksHotbarSlots = 3; i.showCrosshair = true;
            i.iconStyle = ItemIconStyle.Blaster; i.iconColor = new Color(0.4f, 0.9f, 1f);
        });
        var gear = Item("ShipGear", i =>
        {
            i.id = "ship_gear"; i.displayName = "Ship Part: Power Gear"; i.collectable = true;
            i.description = "Restores power to the ship's interior lights. Bring it back to the ship.";
            i.iconStyle = ItemIconStyle.Gear; i.iconColor = new Color(1f, 0.78f, 0.35f);
        });
        // The Torch item isn't put in the hotbar any more (22 December 2026); the asset is kept so nothing breaks.
        var torch = Item("Torch", i =>
        {
            i.id = "torch"; i.displayName = "Torch";
            i.description = "Lights the way. F switches it on/off. The monster can see you while it's on.";
            i.iconStyle = ItemIconStyle.Torch; i.iconColor = new Color(1f, 0.92f, 0.6f);
        });
        var boost = Item("OxygenBoost", i =>
        {
            i.id = "oxygen_boost"; i.displayName = "Oxygen Canister";
            i.description = "Press Q to use: refills your oxygen and stops it draining for 2 minutes. Canisters don't take a hotbar slot; you can carry 3.";
            i.consumable = true; i.oxygenBoostSeconds = 120f;
            i.unlocksHotbarSlots = 2; // opens hotbar slot 2
            i.iconStyle = ItemIconStyle.OxygenTank; i.iconColor = new Color(0.35f, 0.75f, 1f);
        });
        return (blaster, gear, torch, boost);
    }

    static InventoryItem Item(string file, System.Action<InventoryItem> setup)
    {
        string path = $"{Dir}/{file}.asset";
        var item = AssetDatabase.LoadAssetAtPath<InventoryItem>(path);
        if (item != null) return item;
        item = ScriptableObject.CreateInstance<InventoryItem>();
        setup(item);
        AssetDatabase.CreateAsset(item, path);
        return item;
    }

    // ---------------------------------------------------------------- rewards (called by PuzzleBuilder)
    const float PedestalH = 0.07f;

    static void AddPedestal(Transform parent, Vector3 groundPoint, string name)
    {
        var stone = AssetDatabase.LoadAssetAtPath<Material>("Assets/Puzzles/Materials/Stone.mat");
        var ped = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ped.name = name;
        ped.transform.localScale = new Vector3(0.12f, PedestalH, 0.12f);
        ped.transform.position = groundPoint + Vector3.up * (PedestalH * 0.5f);
        ped.transform.SetParent(parent, true);
        if (stone != null) ped.GetComponent<Renderer>().sharedMaterial = stone;
        Undo.RegisterCreatedObjectUndo(ped, name);
    }

    public static void AddBlasterPickup(Transform parent, Vector3 groundPoint)
    {
        AddPedestal(parent, groundPoint, "Blaster Pedestal");

        var root = new GameObject("Blaster (pickup)");
        Undo.RegisterCreatedObjectUndo(root, "Blaster pickup");
        root.transform.position = groundPoint + Vector3.up * 0.1f;
        root.transform.SetParent(parent, true);
        var col = root.AddComponent<BoxCollider>();
        col.size = new Vector3(0.06f, 0.05f, 0.07f);
        var visual = new GameObject("Visual").transform;
        visual.SetParent(root.transform, false);
        visual.localScale = Vector3.one * 0.2f;
        BlasterModel.Create(visual, out _);
        var pickup = root.AddComponent<ItemPickup>();
        pickup.item = BlasterItem;
        pickup.visual = visual;
        AddGlow(root.transform, new Color(0.3f, 0.9f, 1f));
    }

    public static void AddGearPickup(Transform parent, Vector3 groundPoint, bool pedestal = false)
    {
        if (pedestal) AddPedestal(parent, groundPoint, "Gear Pedestal");
        var root = new GameObject("Ship Gear (pickup)");
        Undo.RegisterCreatedObjectUndo(root, "Gear pickup");
        root.transform.position = groundPoint + Vector3.up * ((pedestal ? PedestalH : 0f) + 0.065f);
        root.transform.SetParent(parent, true);
        var col = root.AddComponent<SphereCollider>();
        col.radius = 0.05f;
        var spin = new GameObject("Visual").transform;
        spin.SetParent(root.transform, false);
        var gear = new GameObject("Gear", typeof(MeshFilter), typeof(MeshRenderer));
        gear.transform.SetParent(spin, false);
        gear.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // stand it up
        gear.GetComponent<MeshFilter>().sharedMesh = GearMesh();
        gear.GetComponent<MeshRenderer>().sharedMaterial = GearMaterial();
        var pickup = root.AddComponent<ItemPickup>();
        pickup.item = GearItem;
        pickup.visual = spin;
        // The marker light hangs above the gear, like a display light: inside it, it lit the holes and bore
        // from within and the gear looked like a lamp.
        AddGlow(root.transform, new Color(1f, 0.75f, 0.35f), GearGlowOffset, GearGlowIntensity, GearGlowRange);
    }

    public static readonly Vector3 GearGlowOffset = new Vector3(0f, 0.12f, 0f);
    public const float GearGlowIntensity = 0.5f, GearGlowRange = 0.35f;

    [MenuItem("Tools/Inventory/Place Oxygen Boost on Parkour Platform")]
    public static void PlaceParkourReward()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first."); return; }
        AddParkourReward();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("Oxygen Boost placed on the parkour platform. Save the scene (Cmd+S).");
    }

    // The parkour on Alien Ground 1: push-cube steps up to the floating "Cube" platform. The boost waits on top.
    static void AddParkourReward()
    {
        var platform = GameObject.Find("Cube");
        if (platform == null) { Debug.LogWarning("Parkour platform 'Cube' not found - oxygen boost not placed."); return; }
        if (platform.GetComponent<Collider>() == null) Undo.AddComponent<BoxCollider>(platform); // so you can stand on it
        var old = GameObject.Find("Oxygen Boost (pickup)");
        if (old != null) Undo.DestroyObjectImmediate(old);

        var b = platform.GetComponent<Renderer>().bounds;
        var root = new GameObject("Oxygen Boost (pickup)");
        Undo.RegisterCreatedObjectUndo(root, "Oxygen boost");
        root.transform.position = new Vector3(b.center.x, b.max.y + 0.05f, b.center.z);
        var col = root.AddComponent<BoxCollider>();
        col.size = new Vector3(0.05f, 0.08f, 0.05f);
        var visual = new GameObject("Visual").transform;
        visual.SetParent(root.transform, false);

        var tankMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Inventory/Items/OxygenTank.mat");
        if (tankMat == null)
        {
            tankMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            tankMat.SetColor("_BaseColor", new Color(0.25f, 0.6f, 1f));
            tankMat.SetFloat("_Metallic", 0.5f);
            tankMat.SetFloat("_Smoothness", 0.7f);
            tankMat.EnableKeyword("_EMISSION");
            tankMat.SetColor("_EmissionColor", new Color(0.05f, 0.25f, 0.6f));
            tankMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            AssetDatabase.CreateAsset(tankMat, "Assets/Inventory/Items/OxygenTank.mat");
        }
        var metal = AssetDatabase.LoadAssetAtPath<Material>("Assets/Puzzles/Materials/Emitter.mat");
        void Part(PrimitiveType type, string name, Vector3 lp, Vector3 scale, Material m)
        {
            var p = GameObject.CreatePrimitive(type);
            p.name = name;
            Object.DestroyImmediate(p.GetComponent<Collider>());
            p.transform.SetParent(visual, false);
            p.transform.localPosition = lp;
            p.transform.localScale = scale;
            p.GetComponent<Renderer>().sharedMaterial = m;
        }
        Part(PrimitiveType.Cylinder, "Canister", new Vector3(0f, 0f, 0f), new Vector3(0.035f, 0.025f, 0.035f), tankMat);
        Part(PrimitiveType.Sphere, "Dome", new Vector3(0f, 0.025f, 0f), new Vector3(0.035f, 0.02f, 0.035f), tankMat);
        Part(PrimitiveType.Cylinder, "Valve", new Vector3(0f, 0.04f, 0f), new Vector3(0.012f, 0.006f, 0.012f), metal);
        Part(PrimitiveType.Cylinder, "Band", new Vector3(0f, -0.005f, 0f), new Vector3(0.037f, 0.003f, 0.037f), metal);

        var pickup = root.AddComponent<ItemPickup>();
        pickup.item = OxygenBoostItem;
        pickup.visual = visual;
        AddGlow(root.transform, new Color(0.35f, 0.75f, 1f));
    }

    static void AddGlow(Transform parent, Color c) => AddGlow(parent, c, Vector3.zero, 0.08f, 0.3f);

    static void AddGlow(Transform parent, Color c, Vector3 offset, float intensity, float range)
    {
        var g = new GameObject("Glow", typeof(Light));
        g.transform.SetParent(parent, false);
        g.transform.localPosition = offset;
        var l = g.GetComponent<Light>();
        l.type = LightType.Point; l.range = range; l.intensity = intensity; l.color = c; l.shadows = LightShadows.None;
    }

    // The gear's look (machined brass, 18 involute teeth, lightening holes, keyed hub) is made by GearModelBuilder:
    // Tools > Inventory > Rebuild Power Gear Model.
    static Material GearMaterial() => GearModelBuilder.EnsureMaterial();

    static Mesh GearMesh() => GearModelBuilder.EnsureMesh();

    // ---------------------------------------------------------------- ship lights
    static void BuildShipLights()
    {
        var ship = GameObject.Find("SpaceShip_2");
        if (ship == null) { Debug.LogWarning("SpaceShip_2 not found - skipping ship lights."); return; }
        var old = ship.transform.Find("Interior Lights (powered)");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

        var group = new GameObject("Interior Lights (powered)");
        Undo.RegisterCreatedObjectUndo(group, "Ship lights");
        group.transform.SetParent(ship.transform, false);

        var strip = AssetDatabase.LoadAssetAtPath<Material>("Assets/Inventory/Items/ShipLightStrip.mat");
        if (strip == null)
        {
            strip = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            strip.SetColor("_BaseColor", new Color(1.6f, 1.5f, 1.3f));
            AssetDatabase.CreateAsset(strip, "Assets/Inventory/Items/ShipLightStrip.mat");
        }

        // Ship-local positions (see WalkInShipColliders: room behind the door, corridor in front of it).
        void Light(string name, Vector3 local, float range, float intensity)
        {
            var go = new GameObject(name, typeof(Light));
            go.transform.SetParent(group.transform, false);
            go.transform.localPosition = local;
            var l = go.GetComponent<Light>();
            l.type = LightType.Point; l.range = range; l.intensity = intensity;
            l.color = new Color(1f, 0.93f, 0.82f);
            l.shadows = LightShadows.None; // no shadow maps -> no hitching inside the ship
        }
        void Strip(string name, Vector3 local, Vector3 size)
        {
            var s = GameObject.CreatePrimitive(PrimitiveType.Cube);
            s.name = name;
            Object.DestroyImmediate(s.GetComponent<Collider>());
            s.transform.SetParent(group.transform, false);
            s.transform.localPosition = local;
            s.transform.localScale = size;
            var r = s.GetComponent<Renderer>();
            r.sharedMaterial = strip;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        Light("Room Light", new Vector3(0f, 0.03f, -0.42f), 0.55f, 0.12f);
        Light("Corridor Light", new Vector3(0f, 0.0f, 0.1f), 0.35f, 0.06f);
        Strip("Ceiling Strip L", new Vector3(-0.15f, 0.064f, -0.42f), new Vector3(0.02f, 0.006f, 0.6f));
        Strip("Ceiling Strip R", new Vector3(0.15f, 0.064f, -0.42f), new Vector3(0.02f, 0.006f, 0.6f));
        Strip("Corridor Strip", new Vector3(0f, 0.044f, 0.11f), new Vector3(0.02f, 0.006f, 0.25f));
        group.SetActive(false);

        var power = ship.GetComponent<ShipPower>();
        if (power == null) power = Undo.AddComponent<ShipPower>(ship);
        power.shipZone = null;
        power.autoInstallInZone = false; // installed through the wall fixture instead
        power.poweredObjects = new[] { group };

        BuildGearFixture(ship.transform, power);
        BuildPowerColumn(ship.transform);
    }

    // Ship-local layout. The room's floor, ceiling and back wall come from WalkInShipColliders (set by
    // ShipInteriorBuilder); the gear socket sits under the right walkway (deck at -0.015, |x| > 0.075).
    const float GearSocketX = 0.175f;    // back wall, lower level, right of the column
    const float GearSocketUp = 0.095f;   // centre height above the floor (the player's eye is ~0.08)
    const float ColumnOut = 0.05f;       // power column centre, in front of the back wall
    const float Plate = 0.13f;

    static void Room(Transform ship, out float floor, out float ceil, out float back)
    {
        var walkIn = ship.GetComponent<WalkInShipColliders>();
        floor = walkIn != null ? walkIn.innerMin.y : -0.2f;
        ceil = walkIn != null ? walkIn.innerMax.y : 0.12f;
        back = walkIn != null ? walkIn.innerMin.z : -0.75f;
    }

    // Gear socket on the back wall, lower level, under the right walkway. A see-through amber "ghost" gear shows
    // what's missing; a pipe runs from it to the power column. Right-click it with the gear to fit the gear.
    static void BuildGearFixture(Transform ship, ShipPower power)
    {
        var old = ship.Find("Gear Fixture");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        Room(ship, out float floor, out _, out float back);

        var root = new GameObject("Gear Fixture");
        Undo.RegisterCreatedObjectUndo(root, "Gear fixture");
        root.transform.SetParent(ship, false);
        // ShipInteriorBuilder.AdjustExisting keeps this z (back + 0.012) when the interior is rebuilt.
        root.transform.localPosition = new Vector3(GearSocketX, floor + GearSocketUp, back + 0.012f);
        root.transform.localRotation = Quaternion.identity; // +Z = out of the wall, into the room
        var t = root.transform;

        var dark = AssetDatabase.LoadAssetAtPath<Material>("Assets/Puzzles/Materials/Emitter.mat");
        var hazard = AssetDatabase.LoadAssetAtPath<Material>("Assets/SpaceshipInterior/Materials/ShipHazard.mat");
        var pipe = AssetDatabase.LoadAssetAtPath<Material>("Assets/SpaceshipInterior/Materials/ShipPipe.mat");

        // Hazard-edged wall plate, a brass socket ring with a dark hole, an axle, and a status lamp in the corner.
        Part(t, PrimitiveType.Cube, "Hazard Frame", new Vector3(0f, 0f, -0.010f), Vector3.zero, new Vector3(Plate + 0.012f, Plate + 0.012f, 0.004f), hazard ?? dark);
        Part(t, PrimitiveType.Cube, "Wall Plate", new Vector3(0f, 0f, -0.006f), Vector3.zero, new Vector3(Plate, Plate, 0.012f), dark);
        Part(t, PrimitiveType.Cylinder, "Socket Ring", new Vector3(0f, 0f, 0.002f), new Vector3(90f, 0f, 0f), new Vector3(0.115f, 0.002f, 0.115f), SocketBrassMaterial());
        Part(t, PrimitiveType.Cylinder, "Socket Hole", new Vector3(0f, 0f, 0.0045f), new Vector3(90f, 0f, 0f), new Vector3(0.1f, 0.001f, 0.1f), dark);
        Part(t, PrimitiveType.Cylinder, "Axle", new Vector3(0f, 0f, 0.012f), new Vector3(90f, 0f, 0f), new Vector3(0.022f, 0.01f, 0.022f), AxleSteelMaterial());
        var lamp = Part(t, PrimitiveType.Sphere, "Status Lamp", new Vector3(Plate * 0.4f, Plate * 0.4f, 0.006f), Vector3.zero, Vector3.one * 0.012f, LampMaterial());

        // Pipe along the wall from behind the plate to the power column's lower bracket.
        float run = GearSocketX - Plate * 0.5f;
        Part(t, PrimitiveType.Cylinder, "Conduit To Column", new Vector3(-Plate * 0.5f - run * 0.5f, 0.035f - GearSocketUp, -0.006f),
            new Vector3(0f, 0f, 90f), new Vector3(0.012f, run * 0.5f + 0.006f, 0.012f), pipe ?? dark);

        // The ghost gear (until fitted) and the real gear that appears on the axle (axis out of the wall).
        var ghost = MeshPart(t, "Missing Gear (ghost)", GearMesh(), GhostMaterial(), new Vector3(0f, 0f, 0.014f), new Vector3(90f, 0f, 0f));
        ghost.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var mounted = MeshPart(t, "Mounted Gear", GearMesh(), GearMaterial(), new Vector3(0f, 0f, 0.014f), new Vector3(90f, 0f, 0f));
        mounted.SetActive(false);

        // Blinking label above the plate (just under the walkway).
        var label = WorldLabel(t, "Missing Label", "POWER GEAR MISSING", 0.09f, new Vector3(0f, Plate * 0.5f + 0.011f, 0.001f), new Vector2(Plate + 0.02f, 0.016f));

        // Click target.
        var col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0f, 0.008f);
        col.size = new Vector3(Plate, Plate, 0.03f);

        var fixture = root.AddComponent<ShipGearFixture>();
        fixture.requiredItemId = "ship_gear";
        fixture.partName = "Power Gear";
        fixture.power = power;
        fixture.mountedGear = mounted;
        fixture.statusLamp = lamp.GetComponent<Renderer>();
        fixture.showWhileMissing = new[] { ghost, label.gameObject };
        fixture.missingLabel = label;
    }

    static TextMeshPro WorldLabel(Transform parent, string name, string text, float fontSize, Vector3 lp, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = lp;
        go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // TMP reads along its +Z: turn it to face the room
        var tmp = go.AddComponent<TextMeshPro>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.characterSpacing = 4f;
        tmp.lineSpacing = -10f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.color = new Color(1f, 0.25f, 0.18f);
        tmp.rectTransform.sizeDelta = size;
        return tmp;
    }

    // Replaces the old gear in the middle of the back wall: a column with one cylinder coming down from the ceiling
    // (braced to the wall) and one coming up from the floor. The gap between them is where the power source goes;
    // until then it's empty, the emitters glow red and a sign says POWER SOURCE MISSING. Nothing in the game gives
    // the player a "power_source" item yet, so it stays missing.
    static void BuildPowerColumn(Transform ship)
    {
        var old = ship.Find("Power Source Column");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        Room(ship, out float floor, out float ceil, out float back);

        var root = new GameObject("Power Source Column");
        Undo.RegisterCreatedObjectUndo(root, "Power source column");
        root.transform.SetParent(ship, false);
        root.transform.localPosition = new Vector3(0f, 0f, back + ColumnOut); // y stays ship-local: parts use floor/ceil
        root.transform.localRotation = Quaternion.identity;
        var t = root.transform;

        var dark = AssetDatabase.LoadAssetAtPath<Material>("Assets/Puzzles/Materials/Emitter.mat");
        var trim = AssetDatabase.LoadAssetAtPath<Material>("Assets/SpaceshipInterior/Materials/ShipTrim.mat") ?? dark;
        var hazard = AssetDatabase.LoadAssetAtPath<Material>("Assets/SpaceshipInterior/Materials/ShipHazard.mat") ?? dark;
        var copper = AssetDatabase.LoadAssetAtPath<Material>("Assets/SpaceshipInterior/Materials/ShipPipe.mat") ?? dark;
        var rail = AssetDatabase.LoadAssetAtPath<Material>("Assets/SpaceshipInterior/Materials/ShipRail.mat") ?? trim;
        var core = AssetDatabase.LoadAssetAtPath<Material>("Assets/Puzzles/Materials/PowerCore.mat") ?? GearMaterial();
        var red = EmitterRedMaterial();

        const float d = 0.05f;                       // cylinder diameter
        float gapLo = floor + 0.06f, gapHi = floor + 0.15f, gapMid = (gapLo + gapHi) * 0.5f;
        Vector3 none = Vector3.zero; // no rotation
        void Cyl(string part, float y0, float y1, float diameter, Material m) =>
            Part(t, PrimitiveType.Cylinder, part, new Vector3(0f, (y0 + y1) * 0.5f, 0f), none, new Vector3(diameter, (y1 - y0) * 0.5f, diameter), m);

        // Bottom: plinth, cylinder from the floor, hazard band, copper collar, red emitter facing up into the gap.
        Cyl("Floor Plinth", floor, floor + 0.012f, 0.08f, dark);
        Cyl("Lower Cylinder", floor + 0.012f, gapLo - 0.006f, d, trim);
        Cyl("Lower Hazard Band", floor + 0.024f, floor + 0.034f, d + 0.002f, hazard);
        Cyl("Lower Collar", gapLo - 0.014f, gapLo - 0.006f, d + 0.008f, copper);
        Cyl("Lower Emitter", gapLo - 0.006f, gapLo, 0.04f, red);
        // Top: red emitter facing down, collar, cylinder up to the ceiling, hazard band, ceiling flange.
        Cyl("Upper Emitter", gapHi, gapHi + 0.006f, 0.04f, red);
        Cyl("Upper Collar", gapHi + 0.006f, gapHi + 0.014f, d + 0.008f, copper);
        Cyl("Upper Cylinder", gapHi + 0.006f, ceil, d, trim);
        Cyl("Upper Hazard Band", gapHi + 0.04f, gapHi + 0.05f, d + 0.002f, hazard);
        Cyl("Ceiling Flange", ceil - 0.008f, ceil, 0.075f, dark);
        // Two thin rods behind the gap hold the top and bottom together.
        for (int s = -1; s <= 1; s += 2)
            Part(t, PrimitiveType.Cylinder, s < 0 ? "Rod L" : "Rod R", new Vector3(s * 0.018f, gapMid, -0.012f), none,
                new Vector3(0.004f, (gapHi - gapLo) * 0.5f, 0.004f), rail);
        // Brackets into the back wall (the gear socket's pipe ends at the lower one).
        foreach (var (label, y) in new[] { ("Wall Bracket Upper", 0.02f), ("Wall Bracket Lower", floor + 0.035f) })
            Part(t, PrimitiveType.Cube, label, new Vector3(0f, y, -ColumnOut * 0.5f), none, new Vector3(0.022f, 0.014f, ColumnOut), trim);

        var lamp = Part(t, PrimitiveType.Sphere, "Status Lamp", new Vector3(0f, gapHi + 0.027f, d * 0.5f + 0.001f), none, Vector3.one * 0.01f, LampMaterial());

        // While missing: a blinking red sign in the gap and a faint red glow.
        var tmp = WorldLabel(t, "Missing Sign", "<size=75%>POWER SOURCE</size>\nMISSING", 0.2f, new Vector3(0f, gapMid, 0.006f), new Vector2(0.16f, 0.07f));
        var sign = tmp.gameObject;

        var glow = new GameObject("Missing Glow", typeof(Light));
        glow.transform.SetParent(t, false);
        glow.transform.localPosition = new Vector3(0f, gapMid, 0.02f);
        var l = glow.GetComponent<Light>();
        l.type = LightType.Point; l.range = 0.18f; l.intensity = 0.05f; l.color = new Color(1f, 0.2f, 0.12f); l.shadows = LightShadows.None;

        // What it will look like once a power source is fitted (hidden until then).
        var mounted = Part(t, PrimitiveType.Sphere, "Mounted Power Source", new Vector3(0f, gapMid, 0f), none, Vector3.one * 0.05f, core);
        mounted.SetActive(false);

        // Solid, and the target for the look-at hint ("MISSING SHIP PART: POWER SOURCE").
        var col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, (floor + ceil) * 0.5f, 0f);
        col.size = new Vector3(0.06f, ceil - floor, 0.06f);

        var fixture = root.AddComponent<ShipGearFixture>();
        fixture.requiredItemId = "power_source";
        fixture.partName = "Power Source";
        fixture.power = null;
        fixture.mountedGear = mounted;
        fixture.spinSpeed = 0f;
        fixture.statusLamp = lamp.GetComponent<Renderer>();
        fixture.showWhileMissing = new[] { sign, glow };
        fixture.missingLabel = tmp;
    }

    static GameObject Part(Transform parent, PrimitiveType type, string name, Vector3 lp, Vector3 euler, Vector3 scale, Material m)
    {
        var p = GameObject.CreatePrimitive(type);
        p.name = name;
        Object.DestroyImmediate(p.GetComponent<Collider>());
        p.transform.SetParent(parent, false);
        p.transform.localPosition = lp;
        p.transform.localRotation = Quaternion.Euler(euler);
        p.transform.localScale = scale;
        if (m != null) p.GetComponent<Renderer>().sharedMaterial = m;
        return p;
    }

    static GameObject MeshPart(Transform parent, string name, Mesh mesh, Material m, Vector3 lp, Vector3 euler)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = lp;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = m;
        return go;
    }

    static Material LampMaterial() => LitMaterial("FixtureLamp", new Color(1f, 0.15f, 0.1f), new Color(2f, 0.3f, 0.2f), false);
    static Material EmitterRedMaterial() => LitMaterial("PowerEmitterRed", new Color(0.55f, 0.06f, 0.04f), new Color(1.6f, 0.14f, 0.08f), false);
    // Unlit and see-through, like a hologram of the part that goes there (a lit transparent material keeps its full
    // specular highlight and looks solid).
    // Plain metals for the socket ring and axle: the gear's textured material is laid out for the gear's own shape.
    public static Material SocketBrassMaterial() => MetalMaterial("SocketBrass", new Color(0.62f, 0.48f, 0.26f), 0.5f);
    public static Material AxleSteelMaterial() => MetalMaterial("AxleSteel", new Color(0.56f, 0.57f, 0.6f), 0.6f);

    static Material MetalMaterial(string name, Color color, float smoothness)
    {
        string path = $"{Dir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Metallic", 1f);
        m.SetFloat("_Smoothness", smoothness);
        AssetDatabase.CreateAsset(m, path);
        AssetDatabase.SetLabels(m, new[] { "AIGenerated" });
        return m;
    }

    static Material GhostMaterial() => MakeMaterial("GearGhost", new Color(1f, 0.7f, 0.25f, 0.22f), null, transparent: true, unlit: true);

    static Material LitMaterial(string name, Color color, Color emission, bool transparent) =>
        MakeMaterial(name, color, emission, transparent, unlit: false);

    static Material MakeMaterial(string name, Color color, Color? emission, bool transparent, bool unlit)
    {
        string path = $"{Dir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", color);
        if (!unlit) m.SetFloat("_Smoothness", 0.5f);
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission.Value);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        if (transparent)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
}
