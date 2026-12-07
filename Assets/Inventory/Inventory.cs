using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The player's inventory: a 3-slot hotbar (equip with 1/2/3) and a separate list of collectables.
/// Slots start locked; picking up an item with "unlocks hotbar slots" opens more.
/// </summary>
[DefaultExecutionOrder(-20)]
public class Inventory : MonoBehaviour
{
    public const int HotbarSize = 3;

    [Range(0, HotbarSize)] public int unlockedSlots = 1;
    public InventoryItem[] hotbar = new InventoryItem[HotbarSize];
    public List<InventoryItem> collectables = new List<InventoryItem>();
    [Tooltip("Slot equipped when the game starts (-1 = nothing). The torch starts in slot 1 and in your hand.")]
    public int startEquippedSlot = 0;

    public int EquippedSlot { get; private set; } = -1;
    public InventoryItem Equipped => EquippedSlot >= 0 ? hotbar[EquippedSlot] : null;
    /// <summary>True while the inventory screen is open (set by InventoryUI).</summary>
    public bool IsOpen { get; set; }

    readonly Dictionary<string, int> _counts = new Dictionary<string, int>();

    public event Action Changed;
    public event Action<string> Message;
    /// <summary>Fired when a consumable item is used from the hotbar.</summary>
    public event Action<InventoryItem> Used;

    static readonly Key[] SlotKeys = { Key.Digit1, Key.Digit2, Key.Digit3 };

    void Awake()
    {
        if (hotbar == null || hotbar.Length != HotbarSize) Array.Resize(ref hotbar, HotbarSize);
        if (IsUnlocked(startEquippedSlot) && hotbar[startEquippedSlot] != null) EquippedSlot = startEquippedSlot;
    }

    /// <summary>Equip the hotbar item with this id (does nothing if you don't have it).</summary>
    public void EquipById(string id)
    {
        for (int i = 0; i < unlockedSlots; i++)
            if (hotbar[i] != null && hotbar[i].id == id)
            {
                if (EquippedSlot != i) { EquippedSlot = i; Changed?.Invoke(); }
                return;
            }
    }

    /// <summary>Remove a collectable (e.g. a ship part once it's installed).</summary>
    public bool RemoveCollectable(string id)
    {
        int i = collectables.FindIndex(c => c != null && c.id == id);
        if (i < 0) return false;
        collectables.RemoveAt(i);
        Changed?.Invoke();
        return true;
    }

    public bool HasInHotbar(string id)
    {
        foreach (var h in hotbar) if (h != null && h.id == id) return true;
        return false;
    }

    public bool IsUnlocked(int slot) => slot >= 0 && slot < unlockedSlots;

    /// <summary>Hotbar slot holding the item with this id, or -1.</summary>
    public int SlotOf(string id)
    {
        for (int i = 0; i < hotbar.Length; i++) if (hotbar[i] != null && hotbar[i].id == id) return i;
        return -1;
    }

    /// <summary>How many of a stacked item (e.g. grenades) you're carrying.</summary>
    public int CountOf(string id) => id != null && _counts.TryGetValue(id, out int n) ? n : 0;

    /// <summary>
    /// Pick up some of a stacked item (Max Stack > 0). The first time it takes a free hotbar slot.
    /// Returns how many were taken: 0 if you're already carrying the maximum or the hotbar has no room.
    /// </summary>
    public int AddStack(InventoryItem item, int amount)
    {
        if (item == null || amount <= 0) return 0;
        int have = CountOf(item.id);
        int max = item.maxStack > 0 ? item.maxStack : int.MaxValue;
        int take = Mathf.Min(amount, max - have);
        if (take <= 0) { Notify($"You can't carry more {item.displayName} ({have}/{max})"); return 0; }

        int slot = SlotOf(item.id);
        if (slot < 0)
        {
            if (item.unlocksHotbarSlots > unlockedSlots) unlockedSlots = Mathf.Min(HotbarSize, item.unlocksHotbarSlots);
            for (int i = 0; i < unlockedSlots && slot < 0; i++) if (hotbar[i] == null) slot = i;
            if (slot < 0) { Notify("Hotbar is full"); return 0; }
            hotbar[slot] = item;
        }
        _counts[item.id] = have + take;
        Notify($"Picked up {item.displayName} x{take}  ({have + take}/{max}). Press {slot + 1} to equip.");
        return take;
    }

    /// <summary>Use up one of a stacked item. Returns false if you have none.</summary>
    public bool UseOne(string id, bool removeWhenEmpty = true)
    {
        int have = CountOf(id);
        if (have <= 0) return false;
        _counts[id] = have - 1;
        if (have - 1 == 0 && removeWhenEmpty) RemoveFromHotbar(id);
        else Changed?.Invoke();
        return true;
    }

    /// <summary>Take an item out of the hotbar (unequipping it if it was in your hand).</summary>
    public void RemoveFromHotbar(string id)
    {
        int slot = SlotOf(id);
        if (slot < 0) return;
        hotbar[slot] = null;
        if (EquippedSlot == slot) EquippedSlot = -1;
        Changed?.Invoke();
    }

    public bool Add(InventoryItem item)
    {
        if (item == null) return false;
        bool unlocked = false;
        if (item.unlocksHotbarSlots > unlockedSlots)
        {
            unlockedSlots = Mathf.Min(HotbarSize, item.unlocksHotbarSlots);
            unlocked = true;
        }

        if (item.collectable)
        {
            collectables.Add(item);
            Notify($"Collected: {item.displayName}  (Tab to view)");
            return true;
        }

        for (int i = 0; i < unlockedSlots; i++)
        {
            if (hotbar[i] != null) continue;
            hotbar[i] = item;
            Notify(unlocked
                ? $"Picked up {item.displayName} - {unlockedSlots} hotbar slots unlocked. Press {i + 1} to equip."
                : $"Picked up {item.displayName}. Press {i + 1} to equip.");
            return true;
        }
        Notify("Hotbar is full");
        return false;
    }

    public bool Has(string id)
    {
        foreach (var c in collectables) if (c != null && c.id == id) return true;
        foreach (var h in hotbar) if (h != null && h.id == id) return true;
        return false;
    }

    public void Swap(int a, int b)
    {
        if (a == b || !IsUnlocked(a) || !IsUnlocked(b)) return;
        (hotbar[a], hotbar[b]) = (hotbar[b], hotbar[a]);
        if (EquippedSlot == a) EquippedSlot = b;
        else if (EquippedSlot == b) EquippedSlot = a;
        Changed?.Invoke();
    }

    /// <summary>Equip the item in this slot, or put it away if it's already equipped. Consumables are used up instead.</summary>
    public void ToggleEquip(int slot)
    {
        if (!IsUnlocked(slot) || hotbar[slot] == null) return;
        var item = hotbar[slot];
        if (item.consumable)
        {
            hotbar[slot] = null;
            if (EquippedSlot == slot) EquippedSlot = -1;
            Used?.Invoke(item);
            Changed?.Invoke();
            return;
        }
        EquippedSlot = EquippedSlot == slot ? -1 : slot;
        Changed?.Invoke();
    }

    public void Notify(string message)
    {
        Message?.Invoke(message);
        Changed?.Invoke();
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null || PauseMenu.IsPaused) return;
        for (int i = 0; i < SlotKeys.Length; i++)
            if (kb[SlotKeys[i]].wasPressedThisFrame) ToggleEquip(i);
    }
}
