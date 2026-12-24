using System;
using UnityEngine;
using UnityEngine.Events;

public class ZoneProgress : MonoBehaviour
{
    public PuzzleZone[] zones;
    public ZoneBarrier[] barriers;
    [Min(1)] public int requiredZones = 5;
    public bool startUnlocked;
    public bool showMessages = true;
    public UnityEvent onUnlocked;

    public static ZoneProgress Instance { get; private set; }

    public bool IsUnlocked { get; private set; }
    public event Action Unlocked;

    Inventory _inv;

    public int CompletedRequired
    {
        get
        {
            int n = 0;
            if (zones == null) return 0;
            for (int i = 0; i < zones.Length; i++)
                if (zones[i] != null && zones[i].number >= 1 && zones[i].number <= requiredZones && zones[i].IsCompleted) n++;
            return n;
        }
    }

    public static bool CompleteZone(int number)
    {
        var progress = Instance != null ? Instance : FindFirstObjectByType<ZoneProgress>();
        if (progress == null) return false;
        var zone = progress.Find(number);
        if (zone == null) return false;
        zone.Complete();
        return true;
    }

    public static bool IsZoneCompleted(int number)
    {
        var progress = Instance != null ? Instance : FindFirstObjectByType<ZoneProgress>();
        if (progress == null) return false;
        var zone = progress.Find(number);
        return zone != null && zone.IsCompleted;
    }

    public PuzzleZone Find(int number)
    {
        if (zones == null) return null;
        for (int i = 0; i < zones.Length; i++)
            if (zones[i] != null && zones[i].number == number) return zones[i];
        return null;
    }

    public void CompleteByNumber(int number)
    {
        var zone = Find(number);
        if (zone != null) zone.Complete();
    }

    void Awake()
    {
        if (Instance == null || Instance == this) Instance = this;
    }

    void OnEnable()
    {
        Subscribe(true);
    }

    void OnDisable()
    {
        Subscribe(false);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Subscribe(bool on)
    {
        if (zones == null) return;
        for (int i = 0; i < zones.Length; i++)
        {
            if (zones[i] == null) continue;
            zones[i].Completed -= OnZoneCompleted;
            if (on) zones[i].Completed += OnZoneCompleted;
        }
    }

    void Start()
    {
        if (IsUnlocked) return;
        if (startUnlocked || CompletedRequired >= requiredZones) { SetUnlocked(false); return; }
        LockOuter();
    }

    void LockOuter()
    {
        if (barriers != null)
            for (int i = 0; i < barriers.Length; i++)
                if (barriers[i] != null) barriers[i].Close();
        if (zones != null)
            for (int i = 0; i < zones.Length; i++)
                if (zones[i] != null && zones[i].number > requiredZones) zones[i].SetLocked(true);
    }

    void SetUnlocked(bool animate)
    {
        if (IsUnlocked) return;
        IsUnlocked = true;
        if (barriers != null)
            for (int i = 0; i < barriers.Length; i++)
            {
                if (barriers[i] == null) continue;
                if (animate) barriers[i].Open();
                else barriers[i].OpenInstant();
            }
        if (zones != null)
            for (int i = 0; i < zones.Length; i++)
                if (zones[i] != null && zones[i].number > requiredZones) zones[i].SetLocked(false);
        onUnlocked?.Invoke();
        Unlocked?.Invoke();
    }

    void OnZoneCompleted(PuzzleZone zone)
    {
        bool wasUnlocked = IsUnlocked;
        int done = CompletedRequired;
        if (!IsUnlocked && done >= requiredZones) SetUnlocked(true);
        if (!showMessages) return;
        string head = "Zone " + zone.number + " complete";
        bool counts = zone.number >= 1 && zone.number <= requiredZones;
        if (!wasUnlocked && IsUnlocked) Say(head + " (" + done + "/" + requiredZones + ") - zones " + RangeText() + " are open");
        else if (counts) Say(head + " (" + done + "/" + requiredZones + ")");
        else Say(head);
    }

    string RangeText()
    {
        int last = requiredZones;
        if (zones != null)
            for (int i = 0; i < zones.Length; i++)
                if (zones[i] != null && zones[i].number > last) last = zones[i].number;
        return (requiredZones + 1) + "-" + last;
    }

    void Say(string message)
    {
        if (_inv == null) _inv = FindFirstObjectByType<Inventory>();
        if (_inv != null) _inv.Notify(message);
    }

    public void UnlockAll()
    {
        if (IsUnlocked) return;
        SetUnlocked(true);
        if (showMessages) Say("Zones " + RangeText() + " are open");
    }

    public void ResetProgress()
    {
        IsUnlocked = false;
        if (zones != null)
            for (int i = 0; i < zones.Length; i++)
                if (zones[i] != null) zones[i].ResetZone();
        LockOuter();
    }

    [ContextMenu("Unlock All (test)")]
    void MenuUnlockAll()
    {
        if (!Application.isPlaying) { Debug.LogWarning("ZoneProgress: enter Play mode to test unlocking."); return; }
        UnlockAll();
    }

    [ContextMenu("Reset Progress (test)")]
    void MenuReset()
    {
        if (!Application.isPlaying) { Debug.LogWarning("ZoneProgress: enter Play mode to test resetting."); return; }
        ResetProgress();
    }
}
