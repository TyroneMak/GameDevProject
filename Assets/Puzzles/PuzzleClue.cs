using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class PuzzleClue : MonoBehaviour
{
    public string title = "PUZZLE";
    [Tooltip("Seconds spent in the area, unsolved, before each extra clue appears.")]
    public float secondsPerClue = 40f;
    [Tooltip("How far around the puzzle's objects the area reaches (world units).")]
    public float areaMargin = 0.9f;

    Lightwell _well;
    PlateGroup _plates;
    Bounds _area;
    Transform _player;
    Inventory _inv;
    float _timeNear, _solvedAt = -1f;
    int _shownClues = 1;

    public bool Solved => (_well != null && _well.Solved) || (_plates != null && _plates.Solved);
    public bool InventoryOpen => _inv != null && _inv.IsOpen;

    void Start()
    {
        _well = GetComponent<Lightwell>();
        _plates = GetComponent<PlateGroup>();
        var cc = FindFirstObjectByType<CharacterController>();
        if (cc != null) { _player = cc.transform; _inv = cc.GetComponent<Inventory>(); }

        bool any = false;
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            if (!any) { _area = r.bounds; any = true; }
            else _area.Encapsulate(r.bounds);
        }
        if (!any) _area = new Bounds(transform.position, Vector3.one * 4f);
        _area.Expand(new Vector3(areaMargin * 2f, 2f, areaMargin * 2f));
    }

    bool PlayerInside()
    {
        if (_player == null) return false;
        Vector3 p = _player.position;
        return p.x >= _area.min.x && p.x <= _area.max.x && p.z >= _area.min.z && p.z <= _area.max.z
               && p.y >= _area.min.y - 1f && p.y <= _area.max.y + 1f;
    }

    void Update()
    {
        if (!PlayerInside()) return;
        bool solved = Solved;
        if (solved)
        {
            if (_solvedAt < 0f) _solvedAt = Time.time;
            if (Time.time - _solvedAt < 7f) ClueCard.Claim(this);
            return;
        }
        _timeNear += Time.deltaTime;
        int max = Clues().Count;
        int want = Mathf.Min(max, 1 + Mathf.FloorToInt(_timeNear / Mathf.Max(5f, secondsPerClue)));
        if (want > _shownClues)
        {
            _shownClues = want;
            if (_inv != null) _inv.Notify(ClueCard.Hidden ? $"Stuck? A new clue for {title} - press H to see it" : $"New clue for {title}");
            ClueCard.Pulse();
        }
        ClueCard.Claim(this);
    }

    public float NextClueIn => _shownClues >= Clues().Count ? -1f : _shownClues * Mathf.Max(5f, secondsPerClue) - _timeNear;

    // ------------------------------------------------------------------ text
    public string SolvedText()
    {
        if (_well != null) return "<color=#6BFFAD>SOLVED</color>  The well is open - the <color=#FFB547>blaster</color> is inside!";
        if (_plates != null) return "<color=#6BFFAD>SOLVED</color>  The gate is open - the <color=#FFB547>Power Gear</color> and an oxygen refill are inside.";
        return "<color=#6BFFAD>SOLVED</color>";
    }

    public List<string> Clues()
    {
        string K(string k) => UIKit.Key(k);
        var list = new List<string>();
        if (_well != null)
        {
            list.Add($"Carry the glowing orange <b>Power Core</b> (south of here) to the round cradle next to the light emitter. {K("RMB")} picks things up and drops them.");
            list.Add($"Put the two mirrors on the two glowing pads. Look at a mirror on a pad and press {K("R")} to turn it 45°.");
            list.Add($"Switch your flashlight off {K("F")}: glowing arrows on the ground show which way the beam has to leave each pad.");
            list.Add("The rock wall blocks the straight path. From the first pad the beam turns <b>north</b> to the second pad, then <b>west</b> to the receiver. Each mirror needs one turn.");
        }
        else if (_plates != null)
        {
            list.Add("Dots show what each plate wants: 3 dots = heavy, 2 = medium, 1 = light (up on the pillar). A plate glows cyan when the weight is right and flickers red when it's wrong.");
            list.Add($"Use the cubes and the alien egg lying around. Small things can be carried {K("RMB")}; the big cube is too heavy - hold {K("RMB")} to push or pull it.");
            list.Add("Same material, so bigger = heavier: the big cube goes on the heavy plate, the middle-sized cube on the medium plate.");
            list.Add($"The light plate is on the pillar: carry the small cube or the egg, look up at the pillar and throw it with {K("LMB")}.");
        }
        return list;
    }

    public int ShownClues => _shownClues;
}

public class ClueCard : MonoBehaviour
{
    public static bool Hidden { get; private set; }

    static ClueCard _instance;
    PuzzleClue _claim;
    int _claimFrame = -1;
    float _pulse;

    RectTransform _card, _tab;
    TextMeshProUGUI _title, _solved, _clues, _foot;
    UnityEngine.UI.Image _edge;
    UIFade _fade, _tabFade;

    static ClueCard Instance
    {
        get
        {
            if (_instance == null) _instance = new GameObject("Clue Card").AddComponent<ClueCard>();
            return _instance;
        }
    }

    public static void Claim(PuzzleClue p) { var i = Instance; i._claim = p; i._claimFrame = Time.frameCount; }
    public static void Pulse() => Instance._pulse = 1f;

    void Awake()
    {
        var canvas = UIKit.Canvas("ClueCanvas", 118, transform);
        _card = UIKit.Rect("Card", canvas, new Vector2(1f, 0.5f), new Vector2(-40f, 90f), new Vector2(520f, 400f));
        _card.gameObject.AddComponent<CanvasGroup>();
        _fade = _card.gameObject.AddComponent<UIFade>();
        UIKit.Img(_card, UIKit.Rounded, UIKit.PanelFill, true);
        var edge = UIKit.Rect("Edge", _card); UIKit.Stretch(edge);
        _edge = UIKit.Img(edge, UIKit.RoundedLine, UIKit.Edge, true);
        UIKit.Text(_card, "Label", "PUZZLE", 16f, UIKit.Accent, new Vector2(0f, 1f), new Vector2(26f, -18f), new Vector2(300f, 22f), TextAlignmentOptions.TopLeft, true).characterSpacing = 8f;
        _title = UIKit.Text(_card, "Title", "", 32f, UIKit.Ink, new Vector2(0f, 1f), new Vector2(26f, -40f), new Vector2(470f, 40f), TextAlignmentOptions.TopLeft, true);
        _title.characterSpacing = 6f;
        _solved = Para("Solved", 20f, UIKit.InkDim);
        _clues = Para("Clues", 19f, UIKit.Ink);
        _clues.lineSpacing = -4f;
        _clues.paragraphSpacing = 10f;
        _foot = Para("Foot", 15f, UIKit.InkFaint);
        _fade.Show(false, true);

        _tab = UIKit.Rect("Collapsed", canvas, new Vector2(1f, 0.5f), new Vector2(-40f, 90f), new Vector2(170f, 40f));
        _tab.gameObject.AddComponent<CanvasGroup>();
        _tabFade = _tab.gameObject.AddComponent<UIFade>();
        UIKit.Panel(_tab, UIKit.PanelFill);
        var tt = UIKit.Text(_tab, "Text", UIKit.Key("H") + "  CLUES", 19f, UIKit.Ink, TextAlignmentOptions.Center, true);
        UIKit.Stretch(tt.rectTransform);
        _tabFade.Show(false, true);
    }

    TextMeshProUGUI Para(string name, float size, Color color)
    {
        var t = UIKit.Text(_card, name, "", size, color, new Vector2(0f, 1f), Vector2.zero, new Vector2(468f, 30f), TextAlignmentOptions.TopLeft);
        t.textWrappingMode = TextWrappingModes.Normal;
        return t;
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null && !PauseMenu.IsPaused && kb.hKey.wasPressedThisFrame && _claimFrame >= Time.frameCount - 1) Hidden = !Hidden;
    }

    void LateUpdate()
    {
        bool active = _claim != null && _claimFrame >= Time.frameCount - 1 && !PauseMenu.IsPaused && !_claim.InventoryOpen;
        _fade.Show(active && !Hidden);
        _tabFade.Show(active && Hidden);
        _pulse = Mathf.MoveTowards(_pulse, 0f, Time.deltaTime * 0.8f);
        if (!active) return;

        var p = _claim;
        _title.text = p.title.ToUpperInvariant();
        float y = -86f;
        if (p.Solved)
        {
            Set(_solved, p.SolvedText(), ref y, 14f);
            Set(_clues, "", ref y, 0f);
            Set(_foot, "", ref y, 0f);
        }
        else
        {
            Set(_solved, "", ref y, 0f);
            var clues = p.Clues();
            var sb = new StringBuilder();
            sb.Append($"<color=#{UIKit.AccentHex}><b>CLUES</b></color>\n");
            for (int i = 0; i < Mathf.Min(p.ShownClues, clues.Count); i++)
                sb.Append($"<color=#{UIKit.AccentHex}>{i + 1}.</color> {clues[i]}\n");
            Set(_clues, sb.ToString().TrimEnd('\n'), ref y, 12f);
            float next = p.NextClueIn;
            Set(_foot, next >= 0f ? $"{UIKit.Key("H")} hide   ·   next clue in {Mathf.CeilToInt(next)} s" : $"{UIKit.Key("H")} hide   ·   all clues shown", ref y, 0f);
        }
        _card.sizeDelta = new Vector2(520f, -y + 18f);
        _edge.color = Color.Lerp(UIKit.Edge, UIKit.Accent, _pulse);
    }

    static void Set(TextMeshProUGUI t, string text, ref float y, float gap)
    {
        t.text = text;
        t.gameObject.SetActive(text.Length > 0);
        if (text.Length == 0) return;
        float h = t.GetPreferredValues(text, 468f, 0f).y;
        t.rectTransform.anchoredPosition = new Vector2(26f, y);
        t.rectTransform.sizeDelta = new Vector2(468f, h);
        y -= h + gap;
    }
}
