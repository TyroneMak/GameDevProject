using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

public static class UIKit
{
    // ------------------------------------------------------------------ palette
    public static readonly Color Ink = new Color(0.95f, 0.96f, 0.93f, 1f);
    public static readonly Color InkDim = new Color(0.95f, 0.96f, 0.93f, 0.66f);
    public static readonly Color InkFaint = new Color(0.95f, 0.96f, 0.93f, 0.38f);
    public static readonly Color PanelFill = new Color(0.02f, 0.035f, 0.05f, 0.8f);
    public static readonly Color PanelSoft = new Color(0.07f, 0.1f, 0.13f, 0.72f);
    public static readonly Color Edge = new Color(1f, 1f, 1f, 0.2f);
    public static readonly Color Accent = new Color(1f, 0.71f, 0.28f, 1f);
    public static readonly Color Oxygen = new Color(0.32f, 0.8f, 1f, 1f);
    public static readonly Color Health = new Color(1f, 0.34f, 0.3f, 1f);
    public static readonly Color Stamina = new Color(0.98f, 0.93f, 0.66f, 1f);
    public static readonly Color NightVision = new Color(0.45f, 1f, 0.52f, 1f);
    public static readonly Color Danger = new Color(1f, 0.3f, 0.22f, 1f);
    public static readonly Color Good = new Color(0.42f, 1f, 0.68f, 1f);
    public const string AccentHex = "FFB547";

    public const float RefWidth = 1920f, RefHeight = 1080f;

    public static string Key(string k) => $"<color=#{AccentHex}><b>[{k}]</b></color>";

    public static string Tint(string s, Color c) => $"<color=#{ColorUtility.ToHtmlStringRGBA(c)}>{s}</color>";

    // ------------------------------------------------------------------ fonts
    static TMP_FontAsset _regular, _bold;
    public static TMP_FontAsset Regular => _regular != null ? _regular : (_regular = LoadFont("Rajdhani-SemiBold"));
    public static TMP_FontAsset Bold => _bold != null ? _bold : (_bold = LoadFont("Rajdhani-Bold"));

    // A ready-made font asset (made in the Editor with Tools > UI > Create HUD Fonts) is used if it exists;
    // otherwise one is generated from the .ttf at runtime; if even that fails, TextMeshPro's default font.
    static TMP_FontAsset LoadFont(string name)
    {
        var made = Resources.Load<TMP_FontAsset>("Fonts/" + name + " SDF");
        if (made != null) return made;
        TMP_FontAsset fallback = null;
        try { fallback = TMP_Settings.defaultFontAsset; } catch { /* no TMP settings */ }
        var src = Resources.Load<Font>("Fonts/" + name);
        if (src == null) return fallback;
        try
        {
            var fa = TMP_FontAsset.CreateFontAsset(src, 64, 6, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            if (fa == null) return fallback;
            fa.name = name + " (runtime)";
            if (fallback != null)
            {
                if (fallback.material != null && fa.material != null) fa.material.shader = fallback.material.shader;
                if (fa.fallbackFontAssetTable == null) fa.fallbackFontAssetTable = new List<TMP_FontAsset>();
                fa.fallbackFontAssetTable.Add(fallback);
            }
            return fa;
        }
        catch (Exception e)
        {
            Debug.LogWarning("UIKit: could not build the HUD font, using the default. " + e.Message);
            return fallback;
        }
    }

    // ------------------------------------------------------------------ canvases
    static RectTransform _hud;

    public static RectTransform Hud
    {
        get
        {
            if (_hud == null) _hud = Canvas("HUD", 110);
            return _hud;
        }
    }

    public static RectTransform Canvas(string name, int order, Transform parent = null, bool clickable = false)
    {
        var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler));
        if (clickable) go.AddComponent<GraphicRaycaster>();
        if (parent != null) go.transform.SetParent(parent, false);
        var c = go.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = order;
        var s = go.GetComponent<CanvasScaler>();
        s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        s.referenceResolution = new Vector2(RefWidth, RefHeight);
        s.matchWidthOrHeight = 1f;
        return (RectTransform)go.transform;
    }

    public static void EnsureEventSystem()
    {
        if (UnityEngine.Object.FindFirstObjectByType<EventSystem>() != null) return;
        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
    }

    // ------------------------------------------------------------------ rect helpers
    public static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    public static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var rt = Rect(name, parent);
        Place(rt, anchor, pos, size);
        return rt;
    }

    public static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    public const float LeftColumn = 624f;

    public static bool LeftColumnInUse = true;

    public static void FitTopMessage(RectTransform box, TextMeshProUGUI text, float y, float pad, float minHeight,
        float maxWidth, ref string fitted)
    {
        var parent = box.parent as RectTransform;
        float canvasW = parent != null && parent.rect.width > 1f ? parent.rect.width : RefWidth;
        float reserve = LeftColumnInUse ? LeftColumn : 0f;
        string key = text.text + "|" + Mathf.RoundToInt(canvasW) + "|" + reserve;
        if (key == fitted) return;
        fitted = key;

        float room = Mathf.Max(320f, canvasW - Mathf.Max(reserve, 24f) - 24f);
        float want = text.GetPreferredValues(text.text, 100000f, 0f).x + pad;
        float w = Mathf.Min(maxWidth, room, want);
        bool wrap = want > w + 1f;
        text.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        float h = wrap ? Mathf.Max(minHeight, text.GetPreferredValues(text.text, w - pad, 0f).y + 22f) : minHeight;
        box.sizeDelta = new Vector2(w, h);
        box.anchoredPosition = new Vector2(Mathf.Max(0f, reserve - (canvasW - w) * 0.5f), y);
    }

    public static void Stretch(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
    }

    public static Image Img(RectTransform rt, Sprite sprite, Color color, bool sliced = false, float sliceScale = 2f)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        if (sliced && sprite != null)
        {
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = sliceScale;
        }
        return img;
    }

    public static Image Panel(RectTransform rt, Color fill, bool edge = true, Color? edgeColor = null, float sliceScale = 2f)
    {
        var img = Img(rt, Rounded, fill, true, sliceScale);
        if (edge)
        {
            var e = Rect("Edge", rt);
            Stretch(e);
            Img(e, RoundedLine, edgeColor ?? Edge, true, sliceScale);
        }
        return img;
    }

    public static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color color,
        TextAlignmentOptions align = TextAlignmentOptions.Center, bool bold = false)
    {
        var rt = Rect(name, parent);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.font = bold ? Bold : Regular;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        t.richText = true;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.text = text;
        return t;
    }

    public static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color color,
        Vector2 anchor, Vector2 pos, Vector2 box, TextAlignmentOptions align = TextAlignmentOptions.Center, bool bold = false)
    {
        var t = Text(parent, name, text, size, color, align, bold);
        Place(t.rectTransform, anchor, pos, box);
        return t;
    }

    // ------------------------------------------------------------------ widgets
    public static Button Button(Transform parent, string label, UnityAction onClick, Vector2 size, bool primary = false)
    {
        var rt = Rect(label + " Button", parent);
        rt.sizeDelta = size;
        var bg = Img(rt, Chamfer, Color.white, true);
        bg.raycastTarget = true;
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = bg;
        var cb = b.colors;
        cb.normalColor = primary ? new Color(0.12f, 0.17f, 0.21f, 0.95f) : new Color(0.07f, 0.1f, 0.13f, 0.9f);
        cb.highlightedColor = new Color(0.17f, 0.23f, 0.28f, 1f);
        cb.selectedColor = cb.highlightedColor;
        cb.pressedColor = new Color(0.25f, 0.2f, 0.12f, 1f);
        cb.colorMultiplier = 1f;
        cb.fadeDuration = 0.08f;
        b.colors = cb;
        b.onClick.AddListener(onClick);

        var edge = Rect("Edge", rt); Stretch(edge);
        var edgeImg = Img(edge, ChamferLine, Edge, true);
        var bar = Rect("Accent", rt);
        bar.anchorMin = new Vector2(0f, 0.2f); bar.anchorMax = new Vector2(0f, 0.8f);
        bar.pivot = new Vector2(0f, 0.5f);
        bar.anchoredPosition = new Vector2(8f, 0f); bar.sizeDelta = new Vector2(4f, 0f);
        var barImg = Img(bar, null, Accent);
        var t = Text(rt, "Label", label.ToUpperInvariant(), 30f, primary ? Ink : InkDim, TextAlignmentOptions.Left, true);
        Stretch(t.rectTransform);
        t.rectTransform.offsetMin = new Vector2(30f, 0f);
        t.characterSpacing = 6f;
        var fx = rt.gameObject.AddComponent<UIButtonFX>();
        fx.label = t; fx.bar = barImg; fx.edge = edgeImg;
        fx.idleText = primary ? Ink : InkDim;
        return b;
    }

    public static Slider Slider(Transform parent, string label, float min, float max, float value, bool whole,
        Func<float, string> format, UnityAction<float> onChange, float width = 620f)
    {
        var row = Rect(label + " Row", parent);
        row.sizeDelta = new Vector2(width, 74f);
        var name = Text(row, "Label", label.ToUpperInvariant(), 24f, InkDim, new Vector2(0f, 1f), Vector2.zero, new Vector2(width * 0.6f, 32f), TextAlignmentOptions.Left, true);
        name.characterSpacing = 4f;
        var val = Text(row, "Value", format(value), 26f, Ink, new Vector2(1f, 1f), Vector2.zero, new Vector2(width * 0.4f, 32f), TextAlignmentOptions.Right, true);

        var sgo = Rect("Slider", row);
        sgo.anchorMin = new Vector2(0f, 0f); sgo.anchorMax = new Vector2(1f, 0f);
        sgo.pivot = new Vector2(0.5f, 0f);
        sgo.anchoredPosition = new Vector2(0f, 6f); sgo.sizeDelta = new Vector2(0f, 30f);
        var track = Rect("Track", sgo);
        track.anchorMin = new Vector2(0f, 0.5f); track.anchorMax = new Vector2(1f, 0.5f);
        track.sizeDelta = new Vector2(0f, 6f);
        Img(track, Pill, new Color(1f, 1f, 1f, 0.16f), true, 4f);
        var fillArea = Rect("Fill Area", sgo);
        fillArea.anchorMin = new Vector2(0f, 0.5f); fillArea.anchorMax = new Vector2(1f, 0.5f);
        fillArea.sizeDelta = new Vector2(0f, 6f);
        var fill = Rect("Fill", fillArea);
        fill.sizeDelta = Vector2.zero;
        Img(fill, Pill, Accent, true, 4f);
        var handleArea = Rect("Handle Area", sgo);
        Stretch(handleArea);
        handleArea.offsetMin = new Vector2(11f, 0f); handleArea.offsetMax = new Vector2(-11f, 0f);
        var handle = Rect("Handle", handleArea);
        handle.sizeDelta = new Vector2(22f, 22f);
        var himg = Img(handle, Circle, Ink);
        himg.raycastTarget = true;

        var s = sgo.gameObject.AddComponent<Slider>();
        s.fillRect = fill;
        s.handleRect = handle;
        s.targetGraphic = himg;
        s.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
        s.minValue = min; s.maxValue = max; s.wholeNumbers = whole;
        s.SetValueWithoutNotify(value);
        var cb = s.colors;
        cb.highlightedColor = Accent; cb.pressedColor = Accent; cb.selectedColor = Ink;
        s.colors = cb;
        // A transparent hit area over the whole track, so it's easy to grab.
        var hit = Img(sgo, null, new Color(0f, 0f, 0f, 0f));
        hit.raycastTarget = true;
        s.onValueChanged.AddListener(v => { val.text = format(v); onChange(v); });
        return s;
    }

    public static void Selector(Transform parent, string label, string[] options, int index, Action<int> onChange, float width = 620f)
    {
        var row = Rect(label + " Row", parent);
        row.sizeDelta = new Vector2(width, 74f);
        var name = Text(row, "Label", label.ToUpperInvariant(), 24f, InkDim, new Vector2(0f, 1f), Vector2.zero, new Vector2(width, 32f), TextAlignmentOptions.Left, true);
        name.characterSpacing = 4f;
        var box = Rect("Box", row);
        box.anchorMin = new Vector2(0f, 0f); box.anchorMax = new Vector2(1f, 0f);
        box.pivot = new Vector2(0.5f, 0f);
        box.anchoredPosition = Vector2.zero; box.sizeDelta = new Vector2(0f, 40f);
        Panel(box, PanelSoft);
        var value = Text(box, "Value", options[Mathf.Clamp(index, 0, options.Length - 1)], 26f, Ink, TextAlignmentOptions.Center, true);
        Stretch(value.rectTransform);
        int current = Mathf.Clamp(index, 0, options.Length - 1);
        void Step(int dir)
        {
            current = (current + dir + options.Length) % options.Length;
            value.text = options[current];
            onChange(current);
        }
        StepButton(box, "<", new Vector2(0f, 0.5f), () => Step(-1));
        StepButton(box, ">", new Vector2(1f, 0.5f), () => Step(1));
    }

    static void StepButton(RectTransform box, string glyph, Vector2 anchor, UnityAction onClick)
    {
        var rt = Rect("Arrow " + glyph, box, anchor, Vector2.zero, new Vector2(52f, 40f));
        var img = Img(rt, null, new Color(1f, 1f, 1f, 0f));
        img.raycastTarget = true;
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        var cb = b.colors;
        cb.normalColor = new Color(1f, 1f, 1f, 0f);
        cb.highlightedColor = new Color(1f, 0.71f, 0.28f, 0.25f);
        cb.pressedColor = new Color(1f, 0.71f, 0.28f, 0.45f);
        cb.selectedColor = cb.normalColor;
        b.colors = cb;
        b.onClick.AddListener(onClick);
        var t = Text(rt, "Glyph", glyph == "<" ? "‹" : "›", 40f, Accent, TextAlignmentOptions.Center, true);
        Stretch(t.rectTransform);
        t.rectTransform.anchoredPosition = new Vector2(0f, 3f);
    }

    // ------------------------------------------------------------------ procedural sprites
    static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

    public static Sprite Chamfer => Get("chamfer", () => Sliced(128, 36, (x, y, s) => Fill(ChamferDist(x, y, s, 26f))));
    public static Sprite ChamferLine => Get("chamferLine", () => Sliced(128, 36, (x, y, s) => Line(ChamferDist(x, y, s, 26f), 3f)));
    public static Sprite Rounded => Get("rounded", () => Sliced(128, 36, (x, y, s) => Fill(RoundDist(x, y, s, 30f))));
    public static Sprite RoundedLine => Get("roundedLine", () => Sliced(128, 36, (x, y, s) => Line(RoundDist(x, y, s, 30f), 3f)));
    public static Sprite Pill => Get("pill", () => Sliced(64, 31, (x, y, s) => Fill(RoundDist(x, y, s, 32f))));
    public static Sprite Circle => Get("circle", () => Plain(128, (x, y, s) => Fill(s * 0.5f - 1f - Vector2.Distance(new Vector2(x, y), new Vector2(s * 0.5f, s * 0.5f)))));
    public static Sprite Glow => Get("glow", () => Plain(128, (x, y, s) =>
    {
        float r = Vector2.Distance(new Vector2(x, y), new Vector2(s * 0.5f, s * 0.5f)) / (s * 0.5f);
        float a = Mathf.Clamp01(1f - r);
        return a * a;
    }));
    public static Sprite Vignette => Get("vignette", () => Plain(256, (x, y, s) =>
    {
        float dx = (x / s - 0.5f) * 2f, dy = (y / s - 0.5f) * 2f;
        float r = Mathf.Sqrt(dx * dx + dy * dy) / 1.41421f;
        float a = Mathf.InverseLerp(0.35f, 1f, r);
        return a * a * (3f - 2f * a);
    }));
    public static Sprite FadeLine => Get("fadeLine", () => Plain(256, (x, y, s) => Mathf.Sin(Mathf.Clamp01(x / s) * Mathf.PI)));

    public static Sprite Arrow => Get("arrow", () => Plain(128, (x, y, s) =>
    {
        float shaft = Mathf.Min(Mathf.Min(x - 10f, 72f - x), 13f - Mathf.Abs(y - 64f));
        // Head: triangle (66,112) - (120,64) - (66,16).
        float k = 0.6644f, c = 0.7474f; // normal of the slanted edges
        float head = Mathf.Min(x - 66f, Mathf.Min(((120f - x) * k - (y - 64f) * c), ((120f - x) * k + (y - 64f) * c)));
        return Fill(Mathf.Max(shaft, head));
    }));
    public static Sprite Diamond => Get("diamond", () => Plain(128, (x, y, s) => Fill((58f - (Mathf.Abs(x - 64f) + Mathf.Abs(y - 64f))) * 0.7071f)));
    public static Sprite DiamondLine => Get("diamondLine", () => Plain(128, (x, y, s) => Line((58f - (Mathf.Abs(x - 64f) + Mathf.Abs(y - 64f))) * 0.7071f, 6f)));

    public static Sprite Ring(float thickness) => Get("ring" + thickness, () => Plain(512, (x, y, s) =>
    {
        float d = Vector2.Distance(new Vector2(x, y), new Vector2(s * 0.5f, s * 0.5f));
        float outer = s * 0.5f - 2f;
        return Mathf.Clamp01(outer - d + 0.5f) * Mathf.Clamp01(d - (outer - thickness) + 0.5f);
    }));

    static Sprite Get(string key, Func<Sprite> make)
    {
        if (Cache.TryGetValue(key, out var s) && s != null) return s;
        s = make();
        s.name = "UIKit " + key;
        Cache[key] = s;
        return s;
    }

    static float Fill(float d) => Mathf.Clamp01(d + 0.5f);
    static float Line(float d, float t) => Mathf.Clamp01(d + 0.5f) * Mathf.Clamp01(t - d + 0.5f);

    static float ChamferDist(float x, float y, float s, float cut)
    {
        float d = Mathf.Min(Mathf.Min(x, s - x), Mathf.Min(y, s - y));
        const float k = 0.70710678f;
        d = Mathf.Min(d, (x + (s - y) - cut) * k);     // top-left corner
        d = Mathf.Min(d, ((s - x) + y - cut) * k);     // bottom-right corner
        return d;
    }

    static float RoundDist(float x, float y, float s, float r)
    {
        float qx = Mathf.Abs(x - s * 0.5f) - (s * 0.5f - r);
        float qy = Mathf.Abs(y - s * 0.5f) - (s * 0.5f - r);
        float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
        float inside = Mathf.Min(Mathf.Max(qx, qy), 0f);
        return r - (outside + inside) - 0.5f;
    }

    static Texture2D Tex(int size, Func<float, float, float, float> alpha)
    {
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha(x + 0.5f, y + 0.5f, size)) * 255f));
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
        {
            filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, anisoLevel = 2
        };
        tex.SetPixels32(px);
        tex.Apply(true, true);
        return tex;
    }

    static Sprite Plain(int size, Func<float, float, float, float> alpha) =>
        Sprite.Create(Tex(size, alpha), new UnityEngine.Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);

    static Sprite Sliced(int size, int border, Func<float, float, float, float> alpha) =>
        Sprite.Create(Tex(size, alpha), new UnityEngine.Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(border, border, border, border));
}

public class UIButtonFX : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    public TextMeshProUGUI label;
    public Image bar, edge;
    public Color idleText = UIKit.InkDim;
    bool _hover, _selected;
    float _k;

    void OnEnable() { _hover = _selected = false; _k = 0f; Apply(); }
    public void OnPointerEnter(PointerEventData e) => _hover = true;
    public void OnPointerExit(PointerEventData e) => _hover = false;
    public void OnSelect(BaseEventData e) => _selected = true;
    public void OnDeselect(BaseEventData e) => _selected = false;

    void Update()
    {
        float target = _hover || _selected ? 1f : 0f;
        _k = Mathf.MoveTowards(_k, target, Time.unscaledDeltaTime * 8f);
        Apply();
    }

    void Apply()
    {
        if (label != null) label.color = Color.Lerp(idleText, UIKit.Ink, _k);
        if (bar != null)
        {
            bar.color = new Color(UIKit.Accent.r, UIKit.Accent.g, UIKit.Accent.b, _k);
            bar.rectTransform.localScale = new Vector3(1f, Mathf.Lerp(0.3f, 1f, _k), 1f);
        }
        if (edge != null) edge.color = Color.Lerp(UIKit.Edge, new Color(UIKit.Accent.r, UIKit.Accent.g, UIKit.Accent.b, 0.7f), _k);
    }
}

[RequireComponent(typeof(CanvasGroup))]
public class UIFade : MonoBehaviour
{
    public float speed = 6f;
    public bool interactiveWhenShown;
    CanvasGroup _g;
    float _target;

    public bool Shown => _target > 0.5f;
    public float Alpha => G.alpha;
    CanvasGroup G => _g != null ? _g : (_g = GetComponent<CanvasGroup>());

    public void Show(bool on, bool instant = false)
    {
        _target = on ? 1f : 0f;
        G.blocksRaycasts = on && interactiveWhenShown;
        G.interactable = on && interactiveWhenShown;
        if (instant) G.alpha = _target;
    }

    void Update()
    {
        G.alpha = Mathf.MoveTowards(G.alpha, _target, Time.unscaledDeltaTime * speed);
    }
}
