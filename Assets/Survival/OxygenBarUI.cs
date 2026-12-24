using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class OxygenBarUI : MonoBehaviour
{
    public OxygenSystem oxygen;
    public Inventory inventory;

    [Header("Colours")]
    public Color fillColor = new Color(0.32f, 0.8f, 1f);
    public Color refillColor = new Color(0.55f, 1f, 1f);
    public Color lowColor = new Color(1f, 0.3f, 0.22f);
    public Color boostColor = new Color(0.45f, 1f, 0.82f);

    Image _arc;
    TextMeshProUGUI _time, _status, _o2, _rowValue, _canisters, _warning;
    Image _canisterIcon;
    UIFade _warningFade, _failFade;
    string _warningFitted;
    GameObject _fail;

    void Awake()
    {
        if (oxygen == null) oxygen = GetComponent<OxygenSystem>();
        if (inventory == null) inventory = GetComponent<Inventory>();
        Build();
    }

    void Build()
    {
        var root = VitalsGauge.Root;
        _arc = VitalsGauge.Arc("Oxygen Arc", VitalsGauge.Diameter, 15f, fillColor);

        _o2 = UIKit.Text(root, "O2", "O<sub>2</sub>", 22f, fillColor, new Vector2(0.5f, 0.5f), new Vector2(0f, 46f), new Vector2(120f, 30f), TextAlignmentOptions.Center, true);
        _time = UIKit.Text(root, "Time", "5:00", 52f, UIKit.Ink, new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(170f, 56f), TextAlignmentOptions.Center, true);
        _status = UIKit.Text(root, "Status", "TANK", 16f, UIKit.InkDim, new Vector2(0.5f, 0.5f), new Vector2(0f, -28f), new Vector2(170f, 22f), TextAlignmentOptions.Center, true);
        _status.characterSpacing = 8f;

        // Canisters, in the gap at the bottom of the gauge.
        var can = UIKit.Rect("Canisters", root, new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(150f, 34f));
        var icon = UIKit.Rect("Icon", can, new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(30f, 30f));
        _canisterIcon = UIKit.Img(icon, IconFactory.Canister(), fillColor);
        _canisterIcon.preserveAspect = true;
        _canisters = UIKit.Text(can, "Count", "", 22f, UIKit.Ink, new Vector2(0f, 0.5f), new Vector2(42f, 0f), new Vector2(110f, 30f), TextAlignmentOptions.Left, true);

        _rowValue = VitalsGauge.Row(0, "OXYGEN", fillColor, out _);

        // Low-oxygen warning (top centre).
        var warn = UIKit.Rect("Low Oxygen Warning", UIKit.Hud, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(980f, 54f));
        warn.gameObject.AddComponent<CanvasGroup>();
        _warningFade = warn.gameObject.AddComponent<UIFade>();
        UIKit.Panel(warn, new Color(0.25f, 0.03f, 0.02f, 0.78f), true, new Color(1f, 0.35f, 0.25f, 0.8f));
        _warning = UIKit.Text(warn, "Text", "", 24f, UIKit.Ink, TextAlignmentOptions.Center, true);
        UIKit.Stretch(_warning.rectTransform);
        _warning.rectTransform.offsetMin = new Vector2(30f, 0f);
        _warning.rectTransform.offsetMax = new Vector2(-30f, 0f);
        _warningFade.Show(false, true);

        // Out-of-oxygen screen.
        _fail = BuildEndScreen(UIKit.Hud, "OUT OF OXYGEN", FailText,
            lowColor, out _failFade);
    }

    static string FailText => "Your tank ran dry. Next time get back inside the ship to refill, or use a canister " + KeyBindings.Hint(Bind.Canister) + ".";

    // The end screens are built at the start, so the key they name is filled in again when one is shown.
    public static void SetEndSubtitle(GameObject screen, string subtitle)
    {
        var t = screen != null ? screen.transform.Find("Band/Subtitle") : null;
        var text = t != null ? t.GetComponent<TextMeshProUGUI>() : null;
        if (text != null) text.text = subtitle;
    }

    public static GameObject BuildEndScreen(RectTransform parent, string title, string subtitle, Color color, out UIFade fade)
    {
        var screen = UIKit.Rect(title + " Screen", parent);
        UIKit.Stretch(screen);
        screen.gameObject.AddComponent<CanvasGroup>();
        fade = screen.gameObject.AddComponent<UIFade>();
        fade.speed = 2.5f;
        UIKit.Img(screen, null, new Color(0f, 0f, 0f, 0.62f));
        var vig = UIKit.Rect("Vignette", screen); UIKit.Stretch(vig);
        UIKit.Img(vig, UIKit.Vignette, new Color(color.r * 0.4f, color.g * 0.1f, color.b * 0.1f, 0.9f));
        var band = UIKit.Rect("Band", screen, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(1920f, 250f));
        UIKit.Img(band, null, new Color(0.02f, 0.02f, 0.03f, 0.75f));
        var line1 = UIKit.Rect("Line Top", band, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1500f, 2f));
        UIKit.Img(line1, UIKit.FadeLine, new Color(color.r, color.g, color.b, 0.8f));
        var line2 = UIKit.Rect("Line Bottom", band, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1500f, 2f));
        UIKit.Img(line2, UIKit.FadeLine, new Color(color.r, color.g, color.b, 0.8f));
        var t = UIKit.Text(band, "Title", title, 88f, color, new Vector2(0.5f, 0.5f), new Vector2(0f, 46f), new Vector2(1600f, 100f), TextAlignmentOptions.Center, true);
        t.characterSpacing = 18f;
        UIKit.Text(band, "Subtitle", subtitle, 26f, UIKit.InkDim, new Vector2(0.5f, 0.5f), new Vector2(0f, -22f), new Vector2(1600f, 36f));
        UIKit.Text(band, "Restart", UIKit.Key("R") + "  RESTART", 30f, UIKit.Ink, new Vector2(0.5f, 0.5f), new Vector2(0f, -78f), new Vector2(600f, 40f), TextAlignmentOptions.Center, true)
            .characterSpacing = 6f;
        fade.Show(false, true);
        screen.gameObject.SetActive(false);
        return screen.gameObject;
    }

    void Update()
    {
        if (oxygen == null) return;

        float n = oxygen.Normalized;
        VitalsGauge.Fill(_arc, n);
        bool low = oxygen.IsLow && !oxygen.IsRefilling;
        Color c = oxygen.IsRefilling ? refillColor : fillColor;
        if (low) c = Color.Lerp(lowColor, fillColor, 0.5f + 0.5f * Mathf.Sin(Time.time * 7f) * 0.6f);

        if (oxygen.BoostRemaining > 0f)
        {
            int b = Mathf.CeilToInt(oxygen.BoostRemaining);
            _time.text = $"{b / 60}:{b % 60:00}";
            _status.text = "BOOST";
            c = Color.Lerp(boostColor, Color.white, 0.2f + 0.2f * Mathf.Sin(Time.time * 4f));
        }
        else if (oxygen.IsRefilling)
        {
            int s = Mathf.CeilToInt(oxygen.Normalized * oxygen.fullTankSeconds);
            _time.text = $"{s / 60}:{s % 60:00}";
            _status.text = "REFILLING";
        }
        else
        {
            int s = Mathf.CeilToInt(oxygen.SecondsRemaining);
            _time.text = $"{s / 60}:{s % 60:00}";
            _status.text = low ? "LOW" : "LEFT";
        }
        _arc.color = c;
        _o2.color = c;
        _time.color = low ? lowColor : UIKit.Ink;
        _rowValue.text = Mathf.RoundToInt(n * 100f).ToString();
        _rowValue.color = c;

        int cans = inventory != null ? inventory.Canisters : 0;
        _canisters.text = cans > 0 ? $"x{cans}  {KeyBindings.Hint(Bind.Canister)}" : "x0";
        _canisters.color = cans > 0 ? UIKit.Ink : UIKit.InkFaint;
        _canisterIcon.color = cans > 0 ? fillColor : UIKit.InkFaint;

        // Warning banner while low and not refilling.
        if (low && !oxygen.IsDepleted)
        {
            _warning.text = cans > 0
                ? $"LOW OXYGEN  -  press {KeyBindings.Hint(Bind.Canister)} to use a canister, or get back inside the ship"
                : "LOW OXYGEN  -  get back inside the ship to refill";
            _warning.alpha = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f);
            UIKit.FitTopMessage((RectTransform)_warning.transform.parent, _warning, -150f, 60f, 54f, 1100f, ref _warningFitted);
        }
        _warningFade.Show(low && !oxygen.IsDepleted);

        if (oxygen.IsDepleted && !_fail.activeSelf)
        {
            SetEndSubtitle(_fail, FailText);
            _fail.SetActive(true);
            _failFade.Show(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
