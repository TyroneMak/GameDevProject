using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using StarterAssets;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-30)] // before Inventory/InventoryUI, so the Esc that closes the inventory doesn't also pause
public class PauseMenu : MonoBehaviour
{
    public static bool IsPaused { get; private set; }

    public Key pauseKey = Key.Escape;

    Inventory _inv;
    PlayerHealth _health;
    OxygenSystem _oxygen;
    StarterAssetsInputs _inputs;
    GameObject _root;
    UIFade _fade;
    GameObject _settingsPage, _controlsPage, _confirm;
    float _timeScale = 1f;
    bool _hadLock;
    int _openedFrame = -1;

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern int PauseMenu_IsPointerLocked();
    static bool MouseLocked => PauseMenu_IsPointerLocked() != 0; // ask the browser itself
#else
    static bool MouseLocked => Cursor.lockState == CursorLockMode.Locked;
#endif

    void Awake()
    {
        IsPaused = false;
        _inv = GetComponent<Inventory>();
        _health = GetComponent<PlayerHealth>();
        _oxygen = GetComponent<OxygenSystem>();
        _inputs = GetComponent<StarterAssetsInputs>();
        UIKit.EnsureEventSystem();
        Build();
        _root.SetActive(false);
        KeyBindings.Changed += RefreshKeys;
    }

    void Start()
    {
        // After every OnEnable, so PlayerInput has its actions ready.
        var playerInput = GetComponent<PlayerInput>();
        _actions = playerInput != null ? playerInput.actions : null;
        KeyBindings.ApplyTo(_actions);
    }

    void OnDestroy()
    {
        KeyBindings.Changed -= RefreshKeys;
        if (!IsPaused) return;
        IsPaused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
    }

    // No pausing on top of the death / out-of-oxygen screens or the inventory screen.
    bool Blocked => (_health != null && _health.IsDead) || (_oxygen != null && _oxygen.IsDepleted) || (_inv != null && _inv.IsOpen);

    void Update()
    {
        var kb = Keyboard.current;
        bool esc = kb != null && kb[pauseKey].wasPressedThisFrame;

        if (IsPaused)
        {
            if (_listening != null) { ListenForKey(kb); return; }
            if (esc && Time.frameCount != _openedFrame)
            {
                // Esc closes the restart question, then a sub-page, then the menu.
                if (_confirm.activeSelf) ShowRestartConfirm(false);
                else if (_settingsPage.activeSelf || _controlsPage.activeSelf) ShowPage(null);
                else Resume();
            }
            return;
        }
        if (Blocked) { _hadLock = false; return; }

        // Browsers (and the Editor's Game view) free the mouse on Esc, sometimes before the game sees the key.
        bool locked = MouseLocked;
        bool lostLock = _hadLock && !locked && Application.isFocused;
        _hadLock = locked;
        if (esc || lostLock) Pause();
    }

    public void Pause()
    {
        if (IsPaused) return;
        IsPaused = true;
        _openedFrame = Time.frameCount;
        _timeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        if (_inputs != null)
        {
            _inputs.cursorInputForLook = false;
            _inputs.cursorLocked = false;
            _inputs.look = Vector2.zero;
            _inputs.jump = false;
            _inputs.sprint = false;
        }
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        ShowPage(null);
        _confirm.SetActive(false);
        ShowHud(false);
        _root.SetActive(true);
        _fade.Show(false, true);
        _fade.Show(true);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    public void Resume()
    {
        if (!IsPaused) return;
        StopListening(null);
        IsPaused = false;
        Time.timeScale = _timeScale;
        AudioListener.pause = false;
        _root.SetActive(false);
        ShowHud(true);
        if (_inputs != null)
        {
            _inputs.cursorInputForLook = true;
            _inputs.cursorLocked = true;
            _inputs.jump = false;
        }
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        _hadLock = false; // in a browser the lock can come back a moment later; don't read that as Esc
    }

    // The HUD (gauges, hotbar, crosshair) would show through the menu's see-through column.
    static readonly string[] HudCanvases = { "HUD", "InventoryCanvas", "CrosshairCanvas" };
    static void ShowHud(bool visible)
    {
        foreach (var name in HudCanvases)
        {
            var go = GameObject.Find(name);
            var c = go != null ? go.GetComponent<Canvas>() : null;
            if (c != null) c.enabled = visible;
        }
    }

    public void RestartGame()
    {
        IsPaused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        if (_health != null) { _health.Restart(); return; }
        var scene = SceneManager.GetActiveScene();
        SceneManager.LoadScene(scene.buildIndex >= 0 ? scene.buildIndex : 0);
    }

    void ShowRestartConfirm(bool show)
    {
        StopListening(null);
        _confirm.SetActive(show);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    void ReplayTutorial()
    {
        Resume();
        var tut = GetComponent<TutorialSystem>();
        if (tut != null) tut.Replay();
    }

    void ShowPage(GameObject page)
    {
        StopListening(null);
        _settingsPage.SetActive(page == _settingsPage);
        _controlsPage.SetActive(page == _controlsPage);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    // ------------------------------------------------------------------ ui
    void Build()
    {
        var canvas = UIKit.Canvas("PauseCanvas", 500, transform, true); // above the HUD and inventory
        _root = canvas.gameObject;
        _root.AddComponent<CanvasGroup>();
        _fade = _root.AddComponent<UIFade>();
        _fade.speed = 8f;
        _fade.interactiveWhenShown = true;

        // Dim the game and swallow clicks so they don't reach the HUD underneath.
        var dim = UIKit.Rect("Dim", canvas); UIKit.Stretch(dim);
        UIKit.Img(dim, null, new Color(0.005f, 0.01f, 0.02f, 0.55f)).raycastTarget = true;
        var vig = UIKit.Rect("Vignette", canvas); UIKit.Stretch(vig);
        UIKit.Img(vig, UIKit.Vignette, new Color(0f, 0f, 0f, 0.8f));

        // Left column.
        var side = UIKit.Rect("Side", canvas);
        side.anchorMin = new Vector2(0f, 0f); side.anchorMax = new Vector2(0f, 1f);
        side.pivot = new Vector2(0f, 0.5f);
        side.anchoredPosition = Vector2.zero; side.sizeDelta = new Vector2(600f, 0f);
        UIKit.Img(side, null, new Color(0.015f, 0.025f, 0.035f, 0.9f));
        var edge = UIKit.Rect("Edge", side);
        edge.anchorMin = new Vector2(1f, 0f); edge.anchorMax = new Vector2(1f, 1f);
        edge.pivot = new Vector2(1f, 0.5f); edge.sizeDelta = new Vector2(2f, 0f); edge.anchoredPosition = Vector2.zero;
        UIKit.Img(edge, null, new Color(1f, 1f, 1f, 0.12f));

        var title = UIKit.Text(side, "Title", "PAUSED", 78f, UIKit.Ink, new Vector2(0f, 1f), new Vector2(84f, -120f), new Vector2(480f, 90f), TextAlignmentOptions.TopLeft, true);
        title.characterSpacing = 16f;
        var line = UIKit.Rect("Line", side, new Vector2(0f, 1f), new Vector2(86f, -222f), new Vector2(120f, 3f));
        UIKit.Img(line, null, UIKit.Accent);
        UIKit.Text(side, "Subtitle", "STRANDED  ·  ALIEN SURFACE", 19f, UIKit.InkFaint, new Vector2(0f, 1f), new Vector2(86f, -240f), new Vector2(480f, 26f), TextAlignmentOptions.TopLeft, true)
            .characterSpacing = 6f;

        var list = UIKit.Rect("Buttons", side, new Vector2(0f, 1f), new Vector2(70f, -320f), new Vector2(440f, 360f));
        var layout = list.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 14f;
        layout.childControlWidth = true; layout.childControlHeight = false;
        layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
        UIKit.Button(list, "Resume", Resume, new Vector2(440f, 66f), true);
        UIKit.Button(list, "Settings", () => ShowPage(_settingsPage.activeSelf ? null : _settingsPage), new Vector2(440f, 66f));
        UIKit.Button(list, "Controls", () => ShowPage(_controlsPage.activeSelf ? null : _controlsPage), new Vector2(440f, 66f));
        UIKit.Button(list, "Restart", () => ShowRestartConfirm(true), new Vector2(440f, 66f));

        UIKit.Text(side, "Note", "Restart starts the game over from the beginning.", 18f, UIKit.InkFaint, new Vector2(0f, 0f), new Vector2(86f, 110f), new Vector2(480f, 26f), TextAlignmentOptions.BottomLeft);
        UIKit.Text(side, "Hint", UIKit.Key("Esc") + "  RESUME", 20f, UIKit.InkDim, new Vector2(0f, 0f), new Vector2(86f, 64f), new Vector2(480f, 28f), TextAlignmentOptions.BottomLeft, true)
            .characterSpacing = 4f;

        _settingsPage = BuildSettings(canvas);
        _controlsPage = BuildControls(canvas);
        _confirm = BuildRestartConfirm(canvas);
    }

    // "Are you sure?" box in front of everything, so Restart can't wipe a run by a stray click.
    GameObject BuildRestartConfirm(RectTransform canvas)
    {
        var root = UIKit.Rect("Restart Confirm", canvas); UIKit.Stretch(root);
        UIKit.Img(root, null, new Color(0f, 0f, 0f, 0.6f)).raycastTarget = true; // blocks the menu behind it

        var box = UIKit.Rect("Box", root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640f, 300f));
        UIKit.Panel(box, new Color(0.02f, 0.035f, 0.05f, 0.97f));
        var h = UIKit.Text(box, "Heading", "RESTART?", 40f, UIKit.Ink, new Vector2(0f, 1f), new Vector2(50f, -34f), new Vector2(540f, 48f), TextAlignmentOptions.TopLeft, true);
        h.characterSpacing = 12f;
        var line = UIKit.Rect("Line", box, new Vector2(0f, 1f), new Vector2(52f, -90f), new Vector2(90f, 3f));
        UIKit.Img(line, null, UIKit.Accent);
        var body = UIKit.Text(box, "Body", "Are you sure? The game starts over from the beginning and everything you've done so far is lost.",
            22f, UIKit.InkDim, new Vector2(0f, 1f), new Vector2(50f, -112f), new Vector2(540f, 70f), TextAlignmentOptions.TopLeft);
        body.textWrappingMode = TextWrappingModes.Normal;

        var cancel = UIKit.Button(box, "Cancel", () => ShowRestartConfirm(false), new Vector2(250f, 60f), true);
        UIKit.Place((RectTransform)cancel.transform, new Vector2(0f, 0f), new Vector2(50f, 40f), new Vector2(250f, 60f));
        var restart = UIKit.Button(box, "Restart", () => { _confirm.SetActive(false); RestartGame(); }, new Vector2(250f, 60f));
        UIKit.Place((RectTransform)restart.transform, new Vector2(1f, 0f), new Vector2(-50f, 40f), new Vector2(250f, 60f));
        foreach (var b in new[] { cancel, restart })
        {
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            var label = b.GetComponentInChildren<TextMeshProUGUI>();
            label.fontSize = 24f;
            label.characterSpacing = 5f;
        }

        root.gameObject.SetActive(false);
        return root.gameObject;
    }

    RectTransform Page(RectTransform canvas, string name, string heading, float height)
    {
        var page = UIKit.Rect(name, canvas, new Vector2(0.5f, 0.5f), new Vector2(300f, 0f), new Vector2(820f, height));
        UIKit.Panel(page, new Color(0.02f, 0.035f, 0.05f, 0.92f));
        var h = UIKit.Text(page, "Heading", heading, 40f, UIKit.Ink, new Vector2(0f, 1f), new Vector2(50f, -34f), new Vector2(700f, 48f), TextAlignmentOptions.TopLeft, true);
        h.characterSpacing = 12f;
        var line = UIKit.Rect("Line", page, new Vector2(0f, 1f), new Vector2(52f, -90f), new Vector2(90f, 3f));
        UIKit.Img(line, null, UIKit.Accent);
        return page;
    }

    GameObject BuildSettings(RectTransform canvas)
    {
        var page = Page(canvas, "Settings Page", "SETTINGS", 720f);
        var body = UIKit.Rect("Body", page, new Vector2(0f, 1f), new Vector2(50f, -120f), new Vector2(720f, 560f));
        var layout = body.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 22f;
        layout.childControlWidth = false; layout.childControlHeight = false;
        layout.childForceExpandWidth = false; layout.childForceExpandHeight = false;

        UIKit.Slider(body, "Field of view", GameSettings.MinFov, GameSettings.MaxFov, GameSettings.Fov, true,
            v => $"{v:0}°", v => GameSettings.Fov = v, 720f);
        UIKit.Slider(body, "Mouse sensitivity", 0.2f, 3f, GameSettings.Sensitivity, false,
            v => $"{v:0.00}x", v => GameSettings.Sensitivity = v, 720f);
        UIKit.Selector(body, "Graphics", GameSettings.QualityNames, GameSettings.Quality, i => GameSettings.Quality = i, 720f);
        var note = UIKit.Text(body, "Graphics Note", "Pick PERFORMANCE if the game stutters (it's the default in the web version).", 18f, UIKit.InkFaint, TextAlignmentOptions.TopLeft);
        note.rectTransform.sizeDelta = new Vector2(720f, 24f);
        UIKit.Selector(body, "Show FPS", new[] { "OFF", "ON" }, GameSettings.ShowFps ? 1 : 0, i => GameSettings.ShowFps = i == 1, 720f);
        var tut = UIKit.Button(body, "Replay tutorial", ReplayTutorial, new Vector2(360f, 58f));
        tut.GetComponentInChildren<TextMeshProUGUI>().fontSize = 24f;

        page.gameObject.SetActive(false);
        return page.gameObject;
    }

    // ------------------------------------------------------------------ controls page
    // Orange keys can be changed: click one, then press the new key. Grey ones (mouse buttons, Esc) are fixed.
    class KeySlot
    {
        public Bind bind;
        public TextMeshProUGUI label;
        public bool wide;
    }

    const string KeysHelp = "Click an orange key to change it, then press the new key.";
    readonly List<KeySlot> _keySlots = new List<KeySlot>();
    readonly List<(TextMeshProUGUI text, Func<string> make)> _actionTexts = new List<(TextMeshProUGUI, Func<string>)>();
    TextMeshProUGUI _keysNote;
    KeySlot _listening;
    int _listenFrame;
    InputActionAsset _actions;

    GameObject BuildControls(RectTransform canvas)
    {
        var page = Page(canvas, "Controls Page", "CONTROLS", 890f);
        int r = 0;
        Row(page, r++, () => "Move", null, Bind.Forward, Bind.Left, Bind.Back, Bind.Right);
        Row(page, r++, () => "Look around", "Mouse");
        Row(page, r++, () => "Sprint (uses stamina)", null, Bind.Sprint);
        Row(page, r++, () => "Jump", null, Bind.Jump);
        Row(page, r++, () => $"Crouch on / off ({KeyBindings.Name(Bind.Jump)} or {KeyBindings.Name(Bind.Sprint)} also stands you up)", null, Bind.Crouch);
        Row(page, r++, () => "Flashlight on / off (the creatures see your light)", null, Bind.Flashlight);
        Row(page, r++, () => "Night vision (batteries don't recharge; spares in the ship)", null, Bind.NightVision);
        Row(page, r++, () => "Pick up / drop, collect items, use the ship socket", "LMB", Bind.Interact);
        Row(page, r++, () => "Push or pull something too heavy to lift", "Hold LMB");
        Row(page, r++, () => "Throw what you hold", "RMB");
        Row(page, r++, () => "Fire the blaster, throw a grenade", "LMB");
        Row(page, r++, () => "Turn a mirror or held object 45°", null, Bind.Turn);
        Row(page, r++, () => "Equip a hotbar slot", null, Bind.Slot1, Bind.Slot2, Bind.Slot3);
        Row(page, r++, () => "Use an oxygen canister", null, Bind.Canister);
        Row(page, r++, () => "Inventory and map (click the tabs at the top)", null, Bind.Inventory);
        Row(page, r++, () => "Show / hide puzzle clues", null, Bind.Clues);
        Row(page, r++, () => "Pause menu", "Esc");

        float footY = RowTop(r) - 14f;
        _keysNote = UIKit.Text(page, "Keys Note", KeysHelp, 18f, UIKit.InkDim, new Vector2(0f, 1f), new Vector2(50f, footY), new Vector2(500f, 46f), TextAlignmentOptions.Left);
        _keysNote.enableAutoSizing = true;
        _keysNote.fontSizeMin = 13f;
        _keysNote.fontSizeMax = 18f;
        var reset = UIKit.Button(page, "Reset keys", ResetKeys, new Vector2(210f, 46f));
        UIKit.Place((RectTransform)reset.transform, new Vector2(1f, 1f), new Vector2(-50f, footY), new Vector2(210f, 46f));
        reset.navigation = new Navigation { mode = Navigation.Mode.None };
        var resetLabel = reset.GetComponentInChildren<TextMeshProUGUI>();
        resetLabel.fontSize = 20f;
        resetLabel.characterSpacing = 4f;

        RefreshKeys();
        page.gameObject.SetActive(false);
        return page.gameObject;
    }

    static float RowTop(int i) => -118f - i * 40f;

    // One line: a fixed key (or none), the keys that can be changed, and what they do. They share a 180-wide column.
    void Row(RectTransform page, int i, Func<string> action, string fixedKey, params Bind[] binds)
    {
        const float column = 180f, gap = 6f, height = 34f;
        float y = RowTop(i);
        int n = binds.Length + (fixedKey != null ? 1 : 0);
        float w = (column - gap * (n - 1)) / n;
        float x = 50f;
        if (fixedKey != null)
        {
            var box = UIKit.Rect("Key " + i, page, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(w, height));
            UIKit.Panel(box, new Color(1f, 1f, 1f, 0.04f), true, new Color(1f, 1f, 1f, 0.2f), 3f);
            KeyLabel(box, fixedKey, UIKit.InkDim);
            x += w + gap;
        }
        foreach (var b in binds)
        {
            var box = UIKit.Rect("Key " + i + " " + b, page, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(w, height));
            var fill = UIKit.Panel(box, new Color(1f, 0.71f, 0.28f, 0.22f), true, new Color(1f, 0.71f, 0.28f, 0.5f), 3f);
            fill.raycastTarget = true;
            var button = box.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            button.navigation = new Navigation { mode = Navigation.Mode.None }; // Space or Enter must not click it again
            var cb = button.colors;
            cb.normalColor = cb.selectedColor = new Color(1f, 1f, 1f, 0.5f);
            cb.highlightedColor = cb.pressedColor = Color.white;
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.08f;
            button.colors = cb;
            var slot = new KeySlot { bind = b, label = KeyLabel(box, "", UIKit.Accent), wide = w >= 120f };
            button.onClick.AddListener(() => StartListening(slot));
            _keySlots.Add(slot);
            x += w + gap;
        }
        var t = UIKit.Text(page, "Action " + i, "", 21f, UIKit.Ink, new Vector2(0f, 1f), new Vector2(250f, y - 2f), new Vector2(520f, height), TextAlignmentOptions.Left);
        t.enableAutoSizing = true; // long lines shrink instead of running past the panel
        t.fontSizeMin = 14f;
        t.fontSizeMax = 21f;
        _actionTexts.Add((t, action));
    }

    static TextMeshProUGUI KeyLabel(RectTransform box, string text, Color color)
    {
        var t = UIKit.Text(box, "Text", text, 20f, color, TextAlignmentOptions.Center, true);
        UIKit.Stretch(t.rectTransform, 3f);
        t.enableAutoSizing = true;
        t.fontSizeMin = 10f;
        t.fontSizeMax = 20f;
        return t;
    }

    void RefreshKeys()
    {
        foreach (var s in _keySlots)
        {
            if (s == _listening) continue;
            s.label.text = KeyBindings.Name(s.bind);
            s.label.color = UIKit.Accent;
        }
        foreach (var (text, make) in _actionTexts) text.text = make();
        KeyBindings.ApplyTo(_actions);
    }

    void StartListening(KeySlot slot)
    {
        StopListening(null);
        _listening = slot;
        _listenFrame = Time.frameCount;
        slot.label.text = slot.wide ? "PRESS A KEY" : "?";
        slot.label.color = UIKit.Ink;
        _keysNote.text = $"Press the new key for <color=#{UIKit.AccentHex}>{KeyBindings.Label(slot.bind).ToUpperInvariant()}</color>.   {UIKit.Key("Esc")} cancels.";
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    void StopListening(string note)
    {
        _listening = null;
        if (_keysNote == null) return;
        RefreshKeys();
        _keysNote.text = note ?? KeysHelp;
    }

    void ListenForKey(Keyboard kb)
    {
        var slot = _listening;
        slot.label.alpha = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 8f);
        if (kb == null || Time.frameCount == _listenFrame) return;
        if (kb.escapeKey.wasPressedThisFrame) { StopListening(null); return; }
        foreach (var key in kb.allKeys)
        {
            if (key == null || !key.wasPressedThisFrame || !KeyBindings.CanUse(key.keyCode)) continue;
            Key k = key.keyCode, old = KeyBindings.Get(slot.bind);
            int other = KeyBindings.UsedBy(k);
            KeyBindings.Set(slot.bind, k);
            string note = $"{KeyBindings.Label(slot.bind)} is now {UIKit.Key(KeyBindings.KeyName(k))}.";
            if (other >= 0 && other != (int)slot.bind)
                note += $"   {KeyBindings.Label((Bind)other)} moved to {UIKit.Key(KeyBindings.KeyName(old))}.";
            StopListening(note);
            return;
        }
    }

    void ResetKeys()
    {
        StopListening(null);
        KeyBindings.ResetAll();
        _keysNote.text = "All keys are back to the defaults.";
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }
}
