using System;
using UnityEngine;
using UnityEngine.InputSystem;

public enum Bind
{
    Forward, Left, Back, Right, Sprint, Jump, Crouch, Flashlight, NightVision,
    Interact, Turn, Slot1, Slot2, Slot3, Canister, Inventory, Clues
}

// The keys the player can change on the pause menu's Controls page, saved in PlayerPrefs.
public static class KeyBindings
{
    static readonly Key[] Defaults =
    {
        Key.W, Key.A, Key.S, Key.D, Key.LeftShift, Key.Space, Key.C, Key.F, Key.N,
        Key.E, Key.R, Key.Digit1, Key.Digit2, Key.Digit3, Key.Q, Key.Tab, Key.H
    };

    static readonly string[] Names =
    {
        "Move forward", "Move left", "Move back", "Move right", "Sprint", "Jump", "Crouch", "Flashlight", "Night vision",
        "Pick up", "Turn", "Hotbar slot 1", "Hotbar slot 2", "Hotbar slot 3", "Oxygen canister", "Inventory", "Clues"
    };

    public static event Action Changed;

    static Key[] _keys;

    static Key[] Keys
    {
        get
        {
            if (_keys == null) Load();
            return _keys;
        }
    }

    public static Key Get(Bind b) => Keys[(int)b];

    public static string Label(Bind b) => Names[(int)b];

    public static bool Pressed(Bind b)
    {
        var kb = Keyboard.current;
        return kb != null && kb[Get(b)].wasPressedThisFrame;
    }

    public static string Name(Bind b) => KeyName(Get(b));

    // The key as the on-screen hints show it, e.g. [Q].
    public static string Hint(Bind b) => UIKit.Key(Name(b));

    // Esc pauses and cancels a change, so it can't be given to anything else.
    public static bool CanUse(Key k) => k != Key.None && k != Key.Escape;

    public static bool IsDefault
    {
        get
        {
            for (int i = 0; i < Defaults.Length; i++)
                if (Keys[i] != Defaults[i]) return false;
            return true;
        }
    }

    // Which action already uses a key, or -1.
    public static int UsedBy(Key k) => Array.IndexOf(Keys, k);

    // Giving an action a key that another action already uses swaps the two.
    public static void Set(Bind b, Key k)
    {
        if (!CanUse(k)) return;
        var keys = Keys;
        Key old = keys[(int)b];
        if (old == k) return;
        for (int i = 0; i < keys.Length; i++)
            if (keys[i] == k) keys[i] = old;
        keys[(int)b] = k;
        Save();
    }

    public static void ResetAll()
    {
        _keys = (Key[])Defaults.Clone();
        Save();
    }

    static string Pref(int i) => "keys." + ((Bind)i).ToString().ToLowerInvariant();

    static void Load()
    {
        _keys = (Key[])Defaults.Clone();
        for (int i = 0; i < _keys.Length; i++)
        {
            string s = PlayerPrefs.GetString(Pref(i), "");
            if (Enum.TryParse(s, out Key k) && CanUse(k)) _keys[i] = k;
        }
        // Two actions on one key means the saved keys are broken: start over from the defaults.
        for (int i = 0; i < _keys.Length; i++)
            if (Array.IndexOf(_keys, _keys[i]) != i) { _keys = (Key[])Defaults.Clone(); break; }
    }

    static void Save()
    {
        for (int i = 0; i < _keys.Length; i++) PlayerPrefs.SetString(Pref(i), _keys[i].ToString());
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    // ------------------------------------------------------------------ input actions
    // Moving, jumping and sprinting go through the Starter Assets input actions, so those keys are changed there.
    public static void ApplyTo(InputActionAsset actions)
    {
        if (actions == null) return;
        var move = actions.FindAction("Move");
        Override(move, "up", Bind.Forward);
        Override(move, "left", Bind.Left);
        Override(move, "down", Bind.Back);
        Override(move, "right", Bind.Right);
        Override(actions.FindAction("Jump"), null, Bind.Jump);
        Override(actions.FindAction("Sprint"), null, Bind.Sprint);
    }

    // Only the binding that holds the default key changes, so the arrow keys and gamepads keep working.
    static void Override(InputAction action, string part, Bind b)
    {
        if (action == null) return;
        string original = Path(Defaults[(int)b]);
        string wanted = Path(Get(b));
        var bindings = action.bindings;
        for (int i = 0; i < bindings.Count; i++)
        {
            var bd = bindings[i];
            if (bd.isComposite || (part != null && bd.name != part)) continue;
            if (!string.Equals(bd.path, original, StringComparison.OrdinalIgnoreCase)) continue;
            if (wanted == original) action.RemoveBindingOverride(i);
            else action.ApplyBindingOverride(i, wanted);
        }
    }

    static string Path(Key k)
    {
        var kb = Keyboard.current;
        if (kb != null) return "<Keyboard>/" + kb[k].name;
        string s = k.ToString();
        if (s.StartsWith("Digit")) return "<Keyboard>/" + s.Substring(5);
        return "<Keyboard>/" + char.ToLowerInvariant(s[0]) + s.Substring(1);
    }

    // ------------------------------------------------------------------ names
    public static string KeyName(Key k)
    {
        switch (k)
        {
            case Key.LeftShift: return "Shift";
            case Key.RightShift: return "R Shift";
            case Key.LeftCtrl: return "Ctrl";
            case Key.RightCtrl: return "R Ctrl";
            case Key.LeftAlt: return Application.platform == RuntimePlatform.OSXPlayer || Application.platform == RuntimePlatform.OSXEditor ? "Option" : "Alt";
            case Key.RightAlt: return "R Alt";
            case Key.LeftMeta: case Key.RightMeta: return Application.platform == RuntimePlatform.OSXPlayer || Application.platform == RuntimePlatform.OSXEditor ? "Cmd" : "Win";
            case Key.Space: return "Space";
            case Key.Enter: return "Enter";
            case Key.NumpadEnter: return "Num Enter";
            case Key.Tab: return "Tab";
            case Key.Backspace: return "Backspace";
            case Key.CapsLock: return "Caps";
            case Key.UpArrow: return "Up";
            case Key.DownArrow: return "Down";
            case Key.LeftArrow: return "Left";
            case Key.RightArrow: return "Right";
            case Key.Delete: return "Del";
            case Key.Insert: return "Ins";
            case Key.PageUp: return "PgUp";
            case Key.PageDown: return "PgDn";
        }
        string s = k.ToString();
        if (s.StartsWith("Digit")) return s.Substring(5);
        if (s.StartsWith("Numpad")) return "Num " + s.Substring(6);
        return LayoutName(k, s);
    }

    // Letters and symbols as printed on the player's own keyboard (an AZERTY Q shows as A).
    static string LayoutName(Key k, string fallback)
    {
        var kb = Keyboard.current;
        string dn = kb != null ? kb[k].displayName : null;
        if (!string.IsNullOrEmpty(dn) && dn.Length <= 3) return dn.ToUpperInvariant();
        return fallback;
    }
}
