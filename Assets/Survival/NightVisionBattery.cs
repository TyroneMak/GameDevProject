using UnityEngine;

public class NightVisionBattery : MonoBehaviour
{
    [Tooltip("The battery itself (with its collider): hidden once taken.")]
    public GameObject battery;

    public bool Taken { get; private set; }

    public bool Interact(GameObject player)
    {
        if (Taken) return false;
        var nv = player != null ? player.GetComponentInParent<NightVision>() : null;
        if (nv == null) return false;
        nv.AddBattery();
        Taken = true;
        if (battery != null) battery.SetActive(false);
        return true;
    }

    public string Hint => Taken ? "" : $"TAKE  <color=#{UIKit.AccentHex}>NIGHT VISION BATTERY</color>  +100%";
}
