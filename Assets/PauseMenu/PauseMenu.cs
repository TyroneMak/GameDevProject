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
    GameObject _settingsPage, _controlsPage;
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
    }

    void OnDestroy()
    {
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
            if (esc && Time.frameCount != _openedFrame)
            {
                // Esc on a sub-page goes back to the main menu first.
                if (_settingsPage.activeSelf || _controlsPage.activeSelf) ShowPage(null);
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
        ShowHud(false);
        _root.SetActive(true);
        _fade.Show(false, true);
        _fade.Show(true);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    public void Resume()
    {
        if (!IsPaused) return;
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

    void ReplayTutorial()
    {
        Resume();
        var tut = GetComponent<TutorialSystem>();
        if (tut != null) tut.Replay();
    }

    void ShowPage(GameObject page)
    {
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
        UIKit.Button(list, "Restart", RestartGame, new Vector2(440f, 66f));

        UIKit.Text(side, "Note", "Restart starts the game over from the beginning.", 18f, UIKit.InkFaint, new Vector2(0f, 0f), new Vector2(86f, 110f), new Vector2(480f, 26f), TextAlignmentOptions.BottomLeft);
        UIKit.Text(side, "Hint", UIKit.Key("Esc") + "  RESUME", 20f, UIKit.InkDim, new Vector2(0f, 0f), new Vector2(86f, 64f), new Vector2(480f, 28f), TextAlignmentOptions.BottomLeft, true)
            .characterSpacing = 4f;

        _settingsPage = BuildSettings(canvas);
        _controlsPage = BuildControls(canvas);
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

    GameObject BuildControls(RectTransform canvas)
    {
        var page = Page(canvas, "Controls Page", "CONTROLS", 840f);
        string[,] rows =
        {
            { "W A S D", "Move" },
            { "Mouse", "Look around" },
            { "Shift", "Sprint (uses stamina; oxygen drains faster)" },
            { "Space", "Jump" },
            { "C", "Crouch on / off - Space or Shift also stands you up" },
            { "F", "Flashlight on / off - the creatures see your light" },
            { "N", "Night vision - batteries don't recharge; spares are in the ship's entrance" },
            { "RMB / E", "Pick up / drop, collect items, use the ship socket" },
            { "Hold RMB", "Push or pull something too heavy to lift" },
            { "LMB", "Throw what you hold, fire the blaster, throw a grenade" },
            { "R", "Turn a mirror or held object 45°" },
            { "1  2  3", "Equip a hotbar slot" },
            { "Q", "Use an oxygen canister" },
            { "Tab", "Inventory and objectives (click the tabs at the top)" },
            { "H", "Show / hide puzzle clues" },
            { "Esc", "Pause menu" },
        };
        for (int i = 0; i < rows.GetLength(0); i++)
        {
            float y = -122f - i * 42f;
            var key = UIKit.Rect("Key " + i, page, new Vector2(0f, 1f), new Vector2(50f, y), new Vector2(150f, 34f));
            UIKit.Panel(key, new Color(1f, 0.71f, 0.28f, 0.1f), true, new Color(1f, 0.71f, 0.28f, 0.45f), 3f);
            var kt = UIKit.Text(key, "Text", rows[i, 0], 20f, UIKit.Accent, TextAlignmentOptions.Center, true);
            UIKit.Stretch(kt.rectTransform);
            UIKit.Text(page, "Action " + i, rows[i, 1], 21f, UIKit.Ink, new Vector2(0f, 1f), new Vector2(222f, y - 2f), new Vector2(560f, 34f), TextAlignmentOptions.Left);
        }
        page.gameObject.SetActive(false);
        return page.gameObject;
    }
}
