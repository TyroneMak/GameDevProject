using System.Runtime.InteropServices;
using StarterAssets;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Esc pauses the game and opens a small menu:
///  - Resume (or Esc again) carries on.
///  - Restart starts the whole game over from the beginning (respawn at the start, everything reset).
/// In a web build the browser frees the mouse when you press Esc; that also opens the menu.
/// Builds its own UI at runtime. Put on the Player.
/// </summary>
[DefaultExecutionOrder(-30)] // before Inventory/InventoryUI, so the Esc that closes the inventory doesn't also pause
public class PauseMenu : MonoBehaviour
{
    /// <summary>True while the game is paused. Input scripts ignore keys and clicks while this is set.</summary>
    public static bool IsPaused { get; private set; }

    public Key pauseKey = Key.Escape;
    public Color accent = new Color(0.3f, 0.9f, 1f, 1f);

    Inventory _inv;
    PlayerHealth _health;
    OxygenSystem _oxygen;
    StarterAssetsInputs _inputs;
    GameObject _root;
    Font _font;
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
        _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        EnsureEventSystem();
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
            if (esc && Time.frameCount != _openedFrame) Resume();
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
        _root.SetActive(true);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    public void Resume()
    {
        if (!IsPaused) return;
        IsPaused = false;
        Time.timeScale = _timeScale;
        AudioListener.pause = false;
        _root.SetActive(false);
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

    /// <summary>Start the game over from the beginning.</summary>
    public void RestartGame()
    {
        IsPaused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        if (_health != null) { _health.Restart(); return; }
        var scene = SceneManager.GetActiveScene();
        SceneManager.LoadScene(scene.buildIndex >= 0 ? scene.buildIndex : 0);
    }

    // ------------------------------------------------------------------ ui
    static void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() != null) return;
        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
    }

    void Build()
    {
        _root = new GameObject("PauseCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        _root.transform.SetParent(transform, false);
        var canvas = _root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500; // above the HUD and inventory
        var scaler = _root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1f;
        var root = (RectTransform)_root.transform;

        // Dim the game and swallow clicks so they don't reach the HUD underneath.
        var dim = Rect("Dim", root); Stretch(dim);
        Img(dim, new Color(0.01f, 0.02f, 0.04f, 0.7f)).raycastTarget = true;

        var frame = Rect("Frame", root);
        frame.sizeDelta = new Vector2(524, 384);
        Img(frame, new Color(accent.r, accent.g, accent.b, 0.35f));
        var panel = Rect("Panel", frame);
        panel.sizeDelta = new Vector2(520, 380);
        Img(panel, new Color(0.04f, 0.06f, 0.09f, 0.95f));

        var title = Txt("Title", panel, 46, TextAnchor.MiddleCenter, new Vector2(0, 130), new Vector2(480, 60));
        title.text = "PAUSED";
        title.fontStyle = FontStyle.Bold;

        Button("Resume", panel, new Vector2(0, 38), Resume, true);
        Button("Restart", panel, new Vector2(0, -46), RestartGame, false);

        var note = Txt("Note", panel, 17, TextAnchor.MiddleCenter, new Vector2(0, -108), new Vector2(480, 24));
        note.text = "Restart starts the game over from the beginning.";
        note.color = new Color(1f, 1f, 1f, 0.55f);
        var hint = Txt("Hint", panel, 16, TextAnchor.MiddleCenter, new Vector2(0, -158), new Vector2(480, 24));
        hint.text = "Esc  -  resume";
        hint.color = new Color(1f, 1f, 1f, 0.4f);
    }

    void Button(string label, RectTransform parent, Vector2 pos, UnityAction onClick, bool primary)
    {
        var rt = Rect(label + " Button", parent);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(320, 64);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = Color.white;
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        var cb = b.colors;
        cb.normalColor = primary ? new Color(0.1f, 0.3f, 0.38f, 1f) : new Color(0.12f, 0.15f, 0.2f, 1f);
        cb.highlightedColor = primary ? new Color(0.18f, 0.5f, 0.62f, 1f) : new Color(0.22f, 0.27f, 0.35f, 1f);
        cb.pressedColor = accent;
        cb.selectedColor = cb.normalColor;
        cb.fadeDuration = 0.08f;
        b.colors = cb;
        b.onClick.AddListener(onClick);
        var t = Txt("Label", rt, 26, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero);
        Stretch(t.rectTransform);
        t.text = label;
    }

    static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        return rt;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }

    static Image Img(RectTransform rt, Color c)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    Text Txt(string name, Transform parent, int size, TextAnchor anchor, Vector2 pos, Vector2 box)
    {
        var rt = Rect(name, parent);
        rt.anchoredPosition = pos;
        rt.sizeDelta = box;
        var t = rt.gameObject.AddComponent<Text>();
        t.font = _font; t.fontSize = size; t.alignment = anchor; t.color = Color.white; t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
        rt.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.6f);
        return t;
    }
}
