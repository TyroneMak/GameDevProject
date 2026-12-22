using TMPro;
using UnityEngine;

public class ShipGearFixture : MonoBehaviour
{
    public string requiredItemId = "ship_gear";
    public string partName = "Power Gear";
    public ShipPower power;
    [Tooltip("The part as it looks once fitted (keep inactive until installed).")]
    public GameObject mountedGear;
    public float spinSpeed = 30f;
    [Tooltip("Small lamp that pulses red until installed, then turns green.")]
    public Renderer statusLamp;
    [Tooltip("Shown only while the part is missing (ghost outline, warning sign). Hidden once installed.")]
    public GameObject[] showWhileMissing;
    [Tooltip("Optional warning text that blinks while the part is missing.")]
    public TMP_Text missingLabel;

    public bool Installed { get; private set; }

    Material _lamp;
    Color _labelColor;

    void Awake()
    {
        if (statusLamp != null) { _lamp = statusLamp.material; _lamp.EnableKeyword("_EMISSION"); }
        if (mountedGear != null) mountedGear.SetActive(false);
        if (missingLabel != null)
        {
            var font = UIKit.Bold; // the HUD font (built at runtime), so the sign matches the HUD
            if (font != null) missingLabel.font = font;
            _labelColor = missingLabel.color;
        }
        SetLamp(1f);
    }

    public string HintFor(Inventory inv)
    {
        if (Installed) return "";
        return inv != null && inv.Has(requiredItemId)
            ? "Right-click: insert " + partName
            : "Missing ship part: " + partName;
    }

    public bool Interact(GameObject player)
    {
        if (Installed) return false;
        var inv = player != null ? player.GetComponentInParent<Inventory>() : null;
        if (inv == null || !inv.Has(requiredItemId))
        {
            if (inv != null) inv.Notify("This socket needs the " + partName);
            return false;
        }
        inv.RemoveCollectable(requiredItemId);
        Installed = true;
        if (mountedGear != null) mountedGear.SetActive(true);
        if (showWhileMissing != null) foreach (var g in showWhileMissing) if (g != null) g.SetActive(false);
        if (power != null) power.PowerOn();
        SetLamp(1f);
        inv.Notify(partName + " installed" + (power != null ? " - interior lights restored" : ""));
        return true;
    }

    void SetLamp(float strength)
    {
        if (_lamp == null) return;
        Color c = Installed ? new Color(0.2f, 1f, 0.35f) : new Color(1f, 0.15f, 0.1f);
        _lamp.SetColor("_BaseColor", c);
        _lamp.SetColor("_EmissionColor", c * (2f * strength));
    }

    void Update()
    {
        if (Installed)
        {
            if (mountedGear != null) mountedGear.transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.Self);
            return;
        }
        // Missing: the lamp and the warning text pulse.
        float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 4f);
        SetLamp(0.3f + pulse);
        if (missingLabel != null)
        {
            var c = _labelColor;
            c.a *= 0.35f + 0.65f * pulse;
            missingLabel.color = c;
        }
    }
}
