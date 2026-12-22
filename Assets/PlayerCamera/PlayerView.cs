using StarterAssets;
using UnityEngine;

[DefaultExecutionOrder(-50)]
public class PlayerView : MonoBehaviour
{
    public Camera playerCamera;
    [Tooltip("The field of view the hand-held items were posed for.")]
    public float designFov = 24f;
    [Tooltip("How far you can look up and down (degrees).")]
    public float lookUpLimit = 80f, lookDownLimit = 80f;

    void Awake()
    {
        if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();
        var tpc = GetComponent<ThirdPersonController>();
        if (tpc != null) { tpc.TopClamp = lookDownLimit; tpc.BottomClamp = -lookUpLimit; }
        GameSettings.Changed += Apply;
        Apply();
    }

    void OnDestroy() => GameSettings.Changed -= Apply;

    void Apply()
    {
        if (playerCamera == null) return;
        float fov = GameSettings.Fov;
        playerCamera.fieldOfView = fov;
        float k = Mathf.Tan(designFov * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
        ViewModelRoot(playerCamera).localScale = new Vector3(1f, 1f, k);
    }

    public static Transform ViewModelRoot(Camera cam)
    {
        var t = cam.transform.Find("View Models");
        if (t == null)
        {
            t = new GameObject("View Models").transform;
            t.SetParent(cam.transform, false);
        }
        return t;
    }
}
