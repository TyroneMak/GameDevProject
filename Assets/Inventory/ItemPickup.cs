using UnityEngine;

/// <summary>An item lying in the world. Right-click it (or E) to put it in your inventory. Slowly spins and bobs.</summary>
public class ItemPickup : MonoBehaviour
{
    public InventoryItem item;
    [Tooltip("How many you get, for stacked items such as grenades (ignored otherwise).")]
    [Min(1)] public int amount = 1;
    [Tooltip("The part that spins/bobs (defaults to this).")]
    public Transform visual;
    public float spinSpeed = 60f;
    public float bobHeight = 0.006f;

    Vector3 _base;

    void Start()
    {
        if (visual == null) visual = transform;
        _base = visual.localPosition;
    }

    void Update()
    {
        visual.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);
        visual.localPosition = _base + Vector3.up * Mathf.Sin(Time.time * 2f) * bobHeight;
    }

    /// <summary>What the "pick up" hint calls it, e.g. "Grenade x5".</summary>
    public string Label => item == null ? "" : item.maxStack > 0 ? $"{item.displayName} x{amount}" : item.displayName;

    public bool Collect(GameObject player)
    {
        var inv = player != null ? player.GetComponentInParent<Inventory>() : null;
        if (inv == null || item == null) return false;
        if (item.maxStack > 0)
        {
            int took = inv.AddStack(item, amount);
            if (took <= 0) return false;
            amount -= took;
            if (amount <= 0) Destroy(gameObject); // anything you couldn't carry stays here
            return true;
        }
        if (!inv.Add(item)) return false;
        Destroy(gameObject);
        return true;
    }
}
