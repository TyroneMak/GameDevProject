using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Grenades > Set Up Grenades: creates the Grenade item (max 5 carried), its materials and the
/// "Grenade Crate (pickup)" prefab (gives 5), and adds GrenadeThrower to the player.
/// To add more grenades to the map, drag Assets/Grenades/Grenade Crate (pickup).prefab into the scene
/// (change its Amount on the Item Pickup component).
/// </summary>
public static class GrenadeBuilder
{
    const string Dir = "Assets/Grenades";
    const string MatDir = Dir + "/Materials";
    public const string ItemPath = Dir + "/Grenade.asset";
    public const string CratePath = Dir + "/Grenade Crate (pickup).prefab";

    [MenuItem("Tools/Grenades/Set Up Grenades")]
    public static void SetUp()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first."); return; }
        var item = EnsureItem();
        EnsureCratePrefab(item);
        EnsureExplosionMaterials();

        var player = Object.FindFirstObjectByType<CharacterController>();
        if (player != null)
        {
            var thrower = player.GetComponent<GrenadeThrower>();
            if (thrower == null) thrower = Undo.AddComponent<GrenadeThrower>(player.gameObject);
            Undo.RecordObject(thrower, "Grenade materials");
            thrower.bodyMaterial = Mat("GrenadeBody", new Color(0.3f, 0.36f, 0.22f), 0.3f, 0.45f);
            thrower.metalMaterial = Mat("GrenadeMetal", new Color(0.55f, 0.56f, 0.58f), 0.85f, 0.6f);
            thrower.glowMaterial = Mat("GrenadeGlow", new Color(1f, 0.5f, 0.12f), 0f, 0.5f, new Color(1f, 0.45f, 0.1f) * 2f);
            thrower.gloveMaterial = Mat("Glove", new Color(0.2f, 0.21f, 0.24f), 0f, 0.35f);
            thrower.sleeveMaterial = Mat("Sleeve", new Color(0.72f, 0.74f, 0.78f), 0f, 0.3f);
            EditorUtility.SetDirty(thrower);
            EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
        }
        else Debug.LogWarning("No player (CharacterController) in the open scene - GrenadeThrower not added.");

        AssetDatabase.SaveAssets();
        Debug.Log("Grenades set up. Drag '" + CratePath + "' into the scene to place more grenade pickups.");
    }

    /// <summary>Explosion materials in a Resources folder, so builds include them (they're made at runtime otherwise).</summary>
    public static void EnsureExplosionMaterials()
    {
        const string res = Dir + "/Resources";
        if (!AssetDatabase.IsValidFolder(res)) AssetDatabase.CreateFolder(Dir, "Resources");
        var unlit = Shader.Find("Universal Render Pipeline/Unlit");
        if (AssetDatabase.LoadAssetAtPath<Material>(res + "/GrenadeExplosionFire.mat") == null)
            AssetDatabase.CreateAsset(new Material(unlit), res + "/GrenadeExplosionFire.mat");
        if (AssetDatabase.LoadAssetAtPath<Material>(res + "/GrenadeExplosionSmoke.mat") == null)
        {
            var smoke = new Material(unlit);
            GrenadeExplosion.MakeFade(smoke);
            AssetDatabase.CreateAsset(smoke, res + "/GrenadeExplosionSmoke.mat");
        }
    }

    public static InventoryItem EnsureItem()
    {
        var item = AssetDatabase.LoadAssetAtPath<InventoryItem>(ItemPath);
        if (item == null)
        {
            item = ScriptableObject.CreateInstance<InventoryItem>();
            AssetDatabase.CreateAsset(item, ItemPath);
        }
        item.id = "grenade";
        item.displayName = "Grenade";
        item.description = "Left-click to throw. Goes off after a short fuse, or at once when it touches the monster. " +
                           "You can carry 5 - find more around the map.";
        item.collectable = false;
        item.consumable = false;
        item.showCrosshair = true;
        item.unlocksHotbarSlots = 2;
        item.maxStack = 5;
        item.iconStyle = ItemIconStyle.Grenade;
        item.iconColor = new Color(0.62f, 0.74f, 0.4f);
        EditorUtility.SetDirty(item);
        return item;
    }

    public static GameObject EnsureCratePrefab(InventoryItem item)
    {
        var body = Mat("GrenadeBody", new Color(0.3f, 0.36f, 0.22f), 0.3f, 0.45f);
        var metal = Mat("GrenadeMetal", new Color(0.55f, 0.56f, 0.58f), 0.85f, 0.6f);
        var glow = Mat("GrenadeGlow", new Color(1f, 0.5f, 0.12f), 0f, 0.5f, new Color(1f, 0.45f, 0.1f) * 2f);
        var crate = Mat("GrenadeCrate", new Color(0.16f, 0.19f, 0.13f), 0.4f, 0.35f);

        var root = new GameObject("Grenade Crate (pickup)");
        try
        {
            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.002f, 0f);
            col.size = new Vector3(0.066f, 0.046f, 0.052f);
            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);

            Part(visual, PrimitiveType.Cube, "Crate", new Vector3(0f, -0.011f, 0f), new Vector3(0.062f, 0.022f, 0.048f), crate);
            Part(visual, PrimitiveType.Cube, "Rim Front", new Vector3(0f, 0.001f, -0.0225f), new Vector3(0.062f, 0.004f, 0.003f), metal);
            Part(visual, PrimitiveType.Cube, "Rim Back", new Vector3(0f, 0.001f, 0.0225f), new Vector3(0.062f, 0.004f, 0.003f), metal);
            Part(visual, PrimitiveType.Cube, "Stripe", new Vector3(0f, -0.011f, -0.0242f), new Vector3(0.044f, 0.005f, 0.001f), glow);
            // Five grenades sitting in it: three at the back, two in front.
            Vector3[] spots =
            {
                new Vector3(-0.019f, 0.007f, 0.01f), new Vector3(0f, 0.007f, 0.01f), new Vector3(0.019f, 0.007f, 0.01f),
                new Vector3(-0.0095f, 0.007f, -0.009f), new Vector3(0.0095f, 0.007f, -0.009f),
            };
            for (int i = 0; i < spots.Length; i++)
            {
                var g = GrenadeModel.Create(visual, 0.014f, body, metal, glow);
                g.name = "Grenade " + (i + 1);
                g.localPosition = spots[i];
                g.localRotation = Quaternion.Euler(0f, i * 47f, 0f);
            }

            var light = new GameObject("Glow", typeof(Light));
            light.transform.SetParent(root.transform, false);
            light.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            var l = light.GetComponent<Light>();
            l.type = LightType.Point; l.range = 0.3f; l.intensity = 0.08f; l.color = new Color(1f, 0.6f, 0.25f); l.shadows = LightShadows.None;

            var pickup = root.AddComponent<ItemPickup>();
            pickup.item = item;
            pickup.amount = 5;
            pickup.visual = visual;
            pickup.spinSpeed = 35f;

            return PrefabUtility.SaveAsPrefabAsset(root, CratePath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static void Part(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material m)
    {
        var p = GameObject.CreatePrimitive(type);
        p.name = name;
        Object.DestroyImmediate(p.GetComponent<Collider>());
        p.transform.SetParent(parent, false);
        p.transform.localPosition = pos;
        p.transform.localScale = scale;
        p.GetComponent<Renderer>().sharedMaterial = m;
    }

    static Material Mat(string name, Color c, float metallic, float smooth, Color? emission = null)
    {
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder(Dir, "Materials");
        string path = MatDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smooth);
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor("_EmissionColor", emission.Value);
        }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
}
