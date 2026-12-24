using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ShipWorkSoundsBuilder
{
    const string ClipPath = "Assets/Environment/ShipSounds/Audio/MetalWeldingMachine.mp3";
    const string ObjectName = "Ship Work Sounds";

    [MenuItem("Tools/Environment/Add Ship Work Sounds")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Ship Work Sounds: stop Play mode first."); return; }
        var ship = GameObject.Find("SpaceShip_2");
        if (ship == null) { Debug.LogWarning("Ship Work Sounds: SpaceShip_2 is not in the open scene."); return; }

        var old = ship.transform.Find(ObjectName);
        if (old != null) Object.DestroyImmediate(old.gameObject);

        // behind the ship, a little off the ground
        var go = new GameObject(ObjectName);
        go.transform.SetParent(ship.transform, false);
        Vector3 back = -ship.transform.forward; back.y = 0f; back.Normalize();
        Vector3 c = ship.transform.position;
        go.transform.position = new Vector3(c.x, 1.19f, c.z) + back * 1.3f;

        var s = go.AddComponent<ShipWorkSounds>();
        var zone = GameObject.Find("Oxygen Zone (Ship)");
        if (zone != null) s.shipZone = zone.GetComponent<OxygenZone>();
        var player = GameObject.Find("PlayerCapsule");
        if (player == null) player = GameObject.FindWithTag("Player");
        if (player != null) s.player = player.transform;

        s.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);
        if (s.clip == null) Debug.LogWarning("Ship Work Sounds: missing " + ClipPath);
        else AssetDatabase.SetLabels(s.clip, new[] { "AIGenerated" });

        EditorSceneManager.MarkSceneDirty(ship.scene);
        Selection.activeGameObject = go;
        Debug.Log("Ship Work Sounds added at " + go.transform.position.ToString("F2") + (s.shipZone == null ? " (no ship zone found, it will play right away)" : ""));
    }
}
