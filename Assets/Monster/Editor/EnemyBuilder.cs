using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

public static class EnemyBuilder
{
    const float GroundTop = 0.937f;
    const string SkitterZone = "Monster Territory (Skitter Nest)";
    const string BruteZone = "Monster Territory (Brute Pocket)";
    const string CacheName = "Oxygen Canister (Brute cache)";

    [MenuItem("Tools/Monster/Build Skitters + Brute")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first."); return; }

        foreach (var name in new[] { SkitterZone, BruteZone, "Skitter A", "Skitter B", "Brute", CacheName })
        {
            var old = GameObject.Find(name);
            if (old != null) Undo.DestroyObjectImmediate(old);
        }

        // ---------------------------------------------------------------- Skitters
        var nest = Territory(SkitterZone, new Vector3(9.4f, 0f, 20.3f), new Vector3(13.0f, 0f, 24.2f),
            radius: 0.022f, height: 0.07f, climb: 0.025f, voxel: 0.01f);
        var skitterBody = Mat("SkitterAcid", new Color(0.62f, 0.82f, 0.08f), new Color(0.32f, 0.5f, 0.02f), 0.65f);
        var skitterLeg = Mat("SkitterLeg", new Color(0.1f, 0.12f, 0.04f), Color.black, 0.3f);
        var skitterEye = Mat("SkitterEye", new Color(0.05f, 0.01f, 0.01f), new Color(1f, 0.25f, 0.08f) * 2f, 0.8f);
        Skitter("Skitter A", nest, new Vector3(11.2f, GroundTop, 22.6f), skitterBody, skitterLeg, skitterEye);
        Skitter("Skitter B", nest, new Vector3(12.2f, GroundTop, 21.4f), skitterBody, skitterLeg, skitterEye);

        // ---------------------------------------------------------------- Brute
        var pocket = Territory(BruteZone, new Vector3(22.2f, 0f, 16.9f), new Vector3(26.0f, 0f, 24.2f),
            radius: 0.055f, height: 0.2f, climb: 0.04f, voxel: 0.015f);
        var bruteBody = Mat("BrutePurple", new Color(0.34f, 0.1f, 0.52f), new Color(0.22f, 0.04f, 0.4f), 0.45f);
        var bruteArmor = Mat("BruteArmor", new Color(0.12f, 0.08f, 0.16f), Color.black, 0.7f);
        var bruteEye = Mat("BruteEye", new Color(0.05f, 0.02f, 0.05f), new Color(1f, 0.35f, 1f) * 2.2f, 0.8f);
        Brute(pocket, new Vector3(24.2f, GroundTop, 21.0f), bruteBody, bruteArmor, bruteEye);

        // Something worth the risk: a spare oxygen canister at the back of the Brute's pocket.
        var canister = GameObject.Find("Oxygen Boost (pickup)");
        if (canister != null)
        {
            var cache = Object.Instantiate(canister);
            cache.name = CacheName;
            cache.transform.position = new Vector3(24.6f, canister.transform.position.y, 23.2f);
            Undo.RegisterCreatedObjectUndo(cache, "Enemies");
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[EnemyBuilder] Skitter nest, Brute pocket and canister cache built.");
    }

    static MonsterTerritory Territory(string name, Vector3 min, Vector3 max, float radius, float height, float climb, float voxel)
    {
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Enemies");
        go.transform.position = new Vector3((min.x + max.x) * 0.5f, GroundTop + 0.4f, (min.z + max.z) * 0.5f);
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(max.x - min.x, 1.4f, max.z - min.z);
        var t = go.AddComponent<MonsterTerritory>();
        t.agentRadius = radius;
        t.agentHeight = height;
        t.agentClimb = climb;
        t.voxelSize = voxel;
        return t;
    }

    static GameObject Root(string name, MonsterTerritory t, Vector3 pos, float colliderHeight)
    {
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Enemies");
        go.transform.position = pos;
        var col = go.AddComponent<CapsuleCollider>();
        col.radius = t.agentRadius;
        col.height = colliderHeight;
        col.center = new Vector3(0f, colliderHeight * 0.5f, 0f);
        go.AddComponent<Rigidbody>().isKinematic = true;
        go.AddComponent<NavMeshAgent>().enabled = false;
        return go;
    }

    static Transform Part(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Vector3 euler, Material m)
    {
        var p = GameObject.CreatePrimitive(type);
        p.name = name;
        Object.DestroyImmediate(p.GetComponent<Collider>());
        p.transform.SetParent(parent, false);
        p.transform.localPosition = pos;
        p.transform.localScale = scale;
        p.transform.localEulerAngles = euler;
        p.GetComponent<Renderer>().sharedMaterial = m;
        p.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return p.transform;
    }

    static Light Glow(Transform parent, float y, Color c, float range)
    {
        var go = new GameObject("Glow", typeof(Light));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, y, 0f);
        var l = go.GetComponent<Light>();
        l.type = LightType.Point; l.range = range; l.intensity = 0.04f; l.color = c;
        l.shadows = LightShadows.None;
        return l;
    }

    // Small, low and quick: a six-legged acid-green crawler with a tail spike.
    static void Skitter(string name, MonsterTerritory t, Vector3 pos, Material body, Material leg, Material eye)
    {
        var go = Root(name, t, pos, 0.06f);
        var b = Part(PrimitiveType.Sphere, "Body", go.transform, new Vector3(0f, 0.032f, 0f), new Vector3(0.046f, 0.03f, 0.058f), Vector3.zero, body);
        Part(PrimitiveType.Sphere, "Head", go.transform, new Vector3(0f, 0.034f, 0.03f), new Vector3(0.03f, 0.022f, 0.026f), Vector3.zero, body);
        for (int s = -1; s <= 1; s += 2)
        {
            for (int i = 0; i < 3; i++)
            {
                float z = 0.016f - i * 0.016f;
                Part(PrimitiveType.Capsule, "Leg", go.transform, new Vector3(s * 0.03f, 0.018f, z),
                    new Vector3(0.006f, 0.017f, 0.006f), new Vector3(0f, (i - 1) * 25f * s, s * 55f), leg);
            }
            Part(PrimitiveType.Sphere, "Eye", go.transform, new Vector3(s * 0.008f, 0.04f, 0.041f), Vector3.one * 0.008f, Vector3.zero, eye);
        }
        Part(PrimitiveType.Capsule, "Tail Spike", go.transform, new Vector3(0f, 0.05f, -0.03f), new Vector3(0.007f, 0.02f, 0.007f), new Vector3(-40f, 0f, 0f), leg);

        var ai = go.AddComponent<MonsterAI>();
        ai.territory = t;
        ai.kind = MonsterAI.Kind.Skitter;
        ai.bodyHeight = 0.06f;
        ai.bodyRenderer = b.GetComponent<Renderer>();
        ai.glow = Glow(go.transform, 0.04f, new Color(0.6f, 1f, 0.1f), 0.3f);
        ai.patrolSpeed = 0.7f;
        ai.chaseSpeedFromPlayer = true;
        ai.chaseBlend = 0.75f;        // faster than your walk, slower than your sprint
        ai.patrolInset = 0.5f;
        ai.patrolPoints = 8;
        ai.damage = 8f;
        ai.attackRange = 0.055f;
        ai.attackCooldown = 0.8f;
        ai.knockback = 0.12f;         // small: four bites used to push you ~3 units
        ai.needsFlashlightToSee = true;
        ai.trackAfterDarkSeconds = 3f;
        ai.searchTime = 2f;
        ai.retreatDistance = 0.6f;
        ai.retreatTime = 1.2f;
        ai.maxHealth = 40f;
        ai.hitStagger = 0.25f;
        ai.respawnSeconds = 30f;
    }

    // Big, slow and armoured: hunched purple body, shoulder plates, horns and heavy fists.
    static void Brute(MonsterTerritory t, Vector3 pos, Material body, Material armor, Material eye)
    {
        var go = Root("Brute", t, pos, 0.19f);
        var b = Part(PrimitiveType.Capsule, "Body", go.transform, new Vector3(0f, 0.095f, 0f), new Vector3(0.11f, 0.085f, 0.1f), new Vector3(12f, 0f, 0f), body);
        Part(PrimitiveType.Sphere, "Head", go.transform, new Vector3(0f, 0.155f, 0.045f), new Vector3(0.055f, 0.048f, 0.055f), Vector3.zero, body);
        for (int s = -1; s <= 1; s += 2)
        {
            Part(PrimitiveType.Cube, "Shoulder Plate", go.transform, new Vector3(s * 0.052f, 0.15f, 0f), new Vector3(0.05f, 0.03f, 0.065f), new Vector3(0f, 0f, s * -22f), armor);
            Part(PrimitiveType.Capsule, "Arm", go.transform, new Vector3(s * 0.068f, 0.09f, 0.02f), new Vector3(0.026f, 0.045f, 0.026f), new Vector3(15f, 0f, s * 8f), body);
            Part(PrimitiveType.Sphere, "Fist", go.transform, new Vector3(s * 0.072f, 0.035f, 0.035f), Vector3.one * 0.04f, Vector3.zero, armor);
            Part(PrimitiveType.Capsule, "Horn", go.transform, new Vector3(s * 0.02f, 0.185f, 0.04f), new Vector3(0.008f, 0.018f, 0.008f), new Vector3(-25f, 0f, s * -30f), armor);
            Part(PrimitiveType.Sphere, "Eye", go.transform, new Vector3(s * 0.013f, 0.162f, 0.07f), Vector3.one * 0.011f, Vector3.zero, eye);
        }
        Part(PrimitiveType.Sphere, "Eye", go.transform, new Vector3(0f, 0.172f, 0.072f), Vector3.one * 0.009f, Vector3.zero, eye);

        var ai = go.AddComponent<MonsterAI>();
        ai.territory = t;
        ai.kind = MonsterAI.Kind.Brute;
        ai.bodyHeight = 0.2f;
        ai.bodyRenderer = b.GetComponent<Renderer>();
        ai.glow = Glow(go.transform, 0.12f, new Color(0.75f, 0.25f, 1f), 0.6f);
        ai.patrolSpeed = 0.3f;
        ai.chaseSpeedFromPlayer = false;
        ai.chaseSpeed = 0.55f;        // slower than your walk: you can always walk away...
        ai.patrolInset = 0.6f;
        ai.patrolPoints = 8;
        ai.damage = 35f;
        ai.attackRange = 0.1f;
        ai.attackCooldown = 1.6f;
        ai.knockback = 1.2f;
        ai.needsFlashlightToSee = true;
        ai.trackAfterDarkSeconds = 4f;
        ai.senseRadius = 0.5f;        // ...but it smells you close by, light or not
        ai.chargeRange = 1.0f;
        ai.chargeSpeed = 2.2f;        // the charge beats your sprint: sidestep it during the wind-up
        ai.chargeWindup = 0.8f;
        ai.chargeTime = 0.75f;
        ai.chargeCooldown = 3.5f;
        ai.maxHealth = 300f;
        ai.hitStagger = 0.15f;
        ai.respawnSeconds = 45f;
    }

    static Material Mat(string name, Color color, Color emission, float smoothness)
    {
        const string dir = "Assets/Monster/Materials";
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/Monster", "Materials");
        string path = $"{dir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", smoothness);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", emission);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; // URP only keeps _EMISSION on when a GI emissive flag is set
        EditorUtility.SetDirty(m);
        return m;
    }
}
