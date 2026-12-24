using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-20)]
public class Inventory : MonoBehaviour
{
    public const int HotbarSize = 3;

    [Header("Oxygen canisters")]
    [Min(1)] public int maxCanisters = 3;
    public int Canisters { get; private set; }
    InventoryItem _canisterItem;

    public static bool IsCanister(InventoryItem item) => item != null && item.oxygenBoostSeconds > 0f && !item.collectable;

    public bool UseCanister()
    {
        if (Canisters <= 0 || _canisterItem == null)
        {
            Notify("No oxygen canisters - look for blue canisters around the map");
            return false;
        }
        var oxygen = GetComponent<OxygenSystem>();
        if (oxygen != null && oxygen.IsDepleted) return false;
        var health = GetComponent<PlayerHealth>();
        if (health != null && health.IsDead) return false;
        Canisters--;
        Used?.Invoke(_canisterItem);
        Changed?.Invoke();
        return true;
    }

    [Range(0, HotbarSize)] public int unlockedSlots = HotbarSize;
    public InventoryItem[] hotbar = new InventoryItem[HotbarSize];
    public List<InventoryItem> collectables = new List<InventoryItem>();
    [Tooltip("Slot equipped when the game starts (-1 = nothing). The hotbar starts empty: the flashlight isn't a hotbar item (F works at any time).")]
    public int startEquippedSlot = -1;

    public int EquippedSlot { get; private set; } = -1;
    public InventoryItem Equipped => EquippedSlot >= 0 ? hotbar[EquippedSlot] : null;
    public bool IsOpen { get; set; }

    readonly Dictionary<string, int> _counts = new Dictionary<string, int>();

    public event Action Changed;
    public event Action<string> Message;
    public event Action<InventoryItem> Used;

    static readonly Bind[] SlotKeys = { Bind.Slot1, Bind.Slot2, Bind.Slot3 };

    void Awake()
    {
        if (hotbar == null || hotbar.Length != HotbarSize) Array.Resize(ref hotbar, HotbarSize);
        if (IsUnlocked(startEquippedSlot) && hotbar[startEquippedSlot] != null) EquippedSlot = startEquippedSlot;
    }

    public void EquipById(string id)
    {
        for (int i = 0; i < unlockedSlots; i++)
            if (hotbar[i] != null && hotbar[i].id == id)
            {
                if (EquippedSlot != i) { EquippedSlot = i; Changed?.Invoke(); }
                return;
            }
    }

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

    public int SlotOf(string id)
    {
        for (int i = 0; i < hotbar.Length; i++) if (hotbar[i] != null && hotbar[i].id == id) return i;
        return -1;
    }

    public int CountOf(string id) => id != null && _counts.TryGetValue(id, out int n) ? n : 0;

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

    public bool UseOne(string id, bool removeWhenEmpty = true)
    {
        int have = CountOf(id);
        if (have <= 0) return false;
        _counts[id] = have - 1;
        if (have - 1 == 0 && removeWhenEmpty) RemoveFromHotbar(id);
        else Changed?.Invoke();
        return true;
    }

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

        if (IsCanister(item))
        {
            if (Canisters >= maxCanisters)
            {
                Notify($"You can't carry more {item.displayName}s ({Canisters}/{maxCanisters}) - press {KeyBindings.Name(Bind.Canister)} to use one");
                return false;
            }
            Canisters++;
            _canisterItem = item;
            Notify($"Picked up {item.displayName} ({Canisters}/{maxCanisters}). Press {KeyBindings.Name(Bind.Canister)} to use it." +
                   (unlocked ? $"  {unlockedSlots} hotbar slots unlocked." : ""));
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
            if (KeyBindings.Pressed(SlotKeys[i])) ToggleEquip(i);
        if (KeyBindings.Pressed(Bind.Canister) && !IsOpen) UseCanister();
    }
}
