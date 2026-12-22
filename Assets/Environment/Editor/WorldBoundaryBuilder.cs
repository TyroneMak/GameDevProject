using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class WorldBoundaryBuilder
{
    const string Name = "World Boundary";

    [MenuItem("Tools/Environment/Build World Boundary")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("Stop Play mode first."); return; }
        var old = GameObject.Find(Name);
        if (old != null) Undo.DestroyObjectImmediate(old);

        var ground = GameObject.Find("Alien Ground");
        if (ground == null) { Debug.LogWarning("Alien Ground not found."); return; }
        Bounds b = default; bool any = false;
        foreach (Transform block in ground.transform)
        {
            if (!block.name.StartsWith("Alien Ground Block") || !block.gameObject.activeInHierarchy) continue;
            foreach (var c in block.GetComponentsInChildren<Collider>())
            {
                if (c.isTrigger) continue;
                if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds);
            }
        }
        if (!any) { Debug.LogWarning("No ground block colliders found."); return; }

        var root = new GameObject(Name);
        Undo.RegisterCreatedObjectUndo(root, "World Boundary");
        const float thick = 0.5f, height = 3f;
        float y = b.max.y + height * 0.5f - 0.3f;
        Wall(root, "North", new Vector3(b.center.x, y, b.max.z + thick * 0.5f), new Vector3(b.size.x + thick * 2f, height, thick));
        Wall(root, "South", new Vector3(b.center.x, y, b.min.z - thick * 0.5f), new Vector3(b.size.x + thick * 2f, height, thick));
        Wall(root, "West", new Vector3(b.min.x - thick * 0.5f, y, b.center.z), new Vector3(thick, height, b.size.z + thick * 2f));
        Wall(root, "East", new Vector3(b.max.x + thick * 0.5f, y, b.center.z), new Vector3(thick, height, b.size.z + thick * 2f));

        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log($"[WorldBoundary] Walls around x {b.min.x:F2}..{b.max.x:F2}, z {b.min.z:F2}..{b.max.z:F2}");
    }

    static void Wall(GameObject root, string name, Vector3 centre, Vector3 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        go.transform.position = centre;
        go.isStatic = true;
        go.AddComponent<BoxCollider>().size = size;
    }
}
