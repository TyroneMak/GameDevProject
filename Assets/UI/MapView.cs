using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MapView : MonoBehaviour
{
    const float Side = 538f;   // the biggest square that fits under the tabs (page content is about 800 x 552)
    const float HubLabelLift = 5.5f;
    const float RefreshEvery = 0.2f;

    static readonly Color HubColor = new Color(0.36f, 0.92f, 0.95f, 1f);
    static readonly Color BadgeFill = new Color(0.05f, 0.08f, 0.13f, 0.94f);
    static readonly Color GateColor = new Color(1f, 0.66f, 0.22f, 0.95f);

    ExplorationMap _map;
    Transform _player;
    RectTransform _marker;
    GameObject _gates;
    TextMeshProUGUI _total;
    Image[] _badgeFill, _badgeRing, _badgeLock;
    TextMeshProUGUI[] _badgeNum;
    Color[] _badgeTint;
    int[] _badgeZone;
    float _next;

    public static MapView Build(RectTransform page, ExplorationMap map, Transform player, TutorialSystem tutorial)
    {
        var view = page.gameObject.AddComponent<MapView>();
        view._map = map;
        view._player = player;
        view.Layout(page);
        return view;
    }

    void OnEnable()
    {
        _next = 0f;
    }

    void Layout(RectTransform page)
    {
        var frame = UIKit.Rect("Map Frame", page, new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(Side + 14f, Side + 14f));
        UIKit.Img(frame, UIKit.Rounded, new Color(0.01f, 0.02f, 0.035f, 0.96f), true, 1f);
        var area = UIKit.Rect("Map", frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Side, Side));
        area.gameObject.AddComponent<RectMask2D>();
        var edge = UIKit.Rect("Edge", frame);
        UIKit.Stretch(edge);
        UIKit.Img(edge, UIKit.RoundedLine, UIKit.Edge, true, 1f);

        bool ready = _map != null && _map.Ready;
        if (ready) BuildMap(area);
        else UIKit.Text(area, "Missing", "NO MAP DATA", 22f, UIKit.InkFaint, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Side, 40f), TextAlignmentOptions.Center, true);

        // Explored percentage in the top-right corner of the page.
        var label = UIKit.Text(page, "Explored Label", "EXPLORED", 16f, UIKit.Accent, new Vector2(1f, 1f), new Vector2(-30f, -112f), new Vector2(130f, 22f), TextAlignmentOptions.TopRight, true);
        label.characterSpacing = 6f;
        _total = UIKit.Text(page, "Explored Total", "0%", 44f, UIKit.Ink, new Vector2(1f, 1f), new Vector2(-30f, -134f), new Vector2(130f, 50f), TextAlignmentOptions.TopRight, true);
    }

    void BuildMap(RectTransform area)
    {
        var data = _map.MapData;
        var art = UIKit.Rect("Art", area);
        UIKit.Stretch(art);
        var artImg = art.gameObject.AddComponent<RawImage>();
        artImg.texture = _map.Art;
        artImg.raycastTarget = false;

        var detail = UIKit.Rect("Detail", area);
        UIKit.Stretch(detail);

        _gates = UIKit.Rect("Sealed Passages", detail).gameObject;
        UIKit.Stretch((RectTransform)_gates.transform);
        float ppu = Side / data.size;
        if (data.gates != null)
        {
            foreach (var g in data.gates)
            {
                if (!g.locked) continue;
                var bar = At("Gate", _gates.transform, Pos(g.x, g.z), new Vector2(g.width * ppu + 4f, 6f));
                bar.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(g.ax, -g.az) * Mathf.Rad2Deg);
                UIKit.Img(bar, UIKit.Pill, GateColor, true, 4f);
                var lk = At("Lock", _gates.transform, Pos(g.x, g.z), new Vector2(15f, 15f));
                UIKit.Img(lk, IconFactory.Lock(), GateColor);
            }
        }

        var hub = UIKit.Text(detail, "Hub", "HUB", 22f, HubColor, TextAlignmentOptions.Center, true);
        hub.characterSpacing = 6f;
        Set(hub.rectTransform, Pos(data.hubX, data.hubZ + HubLabelLift), new Vector2(90f, 30f));

        int count = data.zones != null ? data.zones.Length : 0;
        _badgeFill = new Image[count];
        _badgeRing = new Image[count];
        _badgeLock = new Image[count];
        _badgeNum = new TextMeshProUGUI[count];
        _badgeTint = new Color[count];
        _badgeZone = new int[count];
        for (int i = 0; i < count; i++)
        {
            var z = data.zones[i];
            var b = At("Zone " + z.number.ToString("00"), detail, Pos(z.x, z.z), new Vector2(32f, 32f));
            _badgeFill[i] = UIKit.Img(b, UIKit.Circle, BadgeFill);
            var ring = UIKit.Rect("Ring", b);
            UIKit.Stretch(ring);
            _badgeRing[i] = UIKit.Img(ring, UIKit.Ring(30f), SectorColor(z.sector));
            _badgeNum[i] = UIKit.Text(b, "Number", z.number.ToString("00"), 15f, UIKit.Ink, TextAlignmentOptions.Center, true);
            UIKit.Stretch(_badgeNum[i].rectTransform);
            var lk = UIKit.Rect("Lock", b, new Vector2(1f, 0f), new Vector2(5f, -5f), new Vector2(15f, 15f));
            _badgeLock[i] = UIKit.Img(lk, IconFactory.Lock(), UIKit.Ink);
            _badgeTint[i] = SectorColor(z.sector);
            _badgeZone[i] = z.number;
        }

        var cover = UIKit.Rect("Cover", area);
        UIKit.Stretch(cover);
        var coverImg = cover.gameObject.AddComponent<RawImage>();
        coverImg.texture = _map.Cover;
        coverImg.raycastTarget = false;

        // You: a white dot with a dark rim, so it shows on light and dark parts of the map.
        _marker = At("You", area, Vector2.zero, new Vector2(12f, 12f));
        var glow = UIKit.Rect("Glow", _marker, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));
        UIKit.Img(glow, UIKit.Glow, new Color(1f, 1f, 1f, 0.35f));
        var rim = UIKit.Rect("Rim", _marker);
        UIKit.Stretch(rim, -3f);
        UIKit.Img(rim, UIKit.Circle, new Color(0f, 0f, 0f, 0.7f));
        var dot = UIKit.Rect("Dot", _marker);
        UIKit.Stretch(dot);
        UIKit.Img(dot, UIKit.Circle, Color.white);
    }

    void Update()
    {
        if (_map == null || !_map.Ready) return;
        if (_marker != null && _player != null)
            _marker.anchoredPosition = Pos(_player.position.x, _player.position.z);
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + RefreshEvery;
        _map.Flush();
        RefreshText();
    }

    void RefreshText()
    {
        SetText(_total, Percent(_map.TotalExplored()));

        var progress = ZoneProgress.Instance != null ? ZoneProgress.Instance : FindFirstObjectByType<ZoneProgress>();
        bool sealedOuter = progress != null && !progress.IsUnlocked;
        int need = progress != null ? progress.requiredZones : 5;
        if (_gates != null && _gates.activeSelf != sealedOuter) _gates.SetActive(sealedOuter);

        if (_badgeFill == null) return;
        for (int i = 0; i < _badgeFill.Length; i++)
        {
            int n = _badgeZone[i];
            bool completed = progress != null && ZoneProgress.IsZoneCompleted(n);
            bool locked = sealedOuter && n > need;
            _badgeFill[i].color = completed ? new Color(0.1f, 0.32f, 0.2f, 0.96f) : BadgeFill;
            _badgeRing[i].color = completed ? UIKit.Good : locked ? new Color(_badgeTint[i].r, _badgeTint[i].g, _badgeTint[i].b, 0.45f) : _badgeTint[i];
            _badgeNum[i].color = locked ? UIKit.InkDim : UIKit.Ink;
            if (_badgeLock[i].enabled != locked) _badgeLock[i].enabled = locked;
        }
    }

    Color SectorColor(int sector)
    {
        var c = _map != null && _map.MapData != null ? _map.MapData.sectorColors : null;
        if (c == null || sector < 0 || sector >= c.Length) return UIKit.InkDim;
        return c[sector];
    }

    Vector2 Pos(float x, float z)
    {
        var d = _map.MapData;
        return new Vector2((x - d.x0) / d.size * Side, (z - d.z0) / d.size * Side);
    }

    static RectTransform At(string name, Transform parent, Vector2 pos, Vector2 size)
    {
        var rt = UIKit.Rect(name, parent);
        Set(rt, pos, size);
        return rt;
    }

    static void Set(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    static string Percent(float v)
    {
        return Mathf.FloorToInt(Mathf.Clamp01(v) * 100f + 0.0001f) + "%";
    }

    static void SetText(TextMeshProUGUI t, string s)
    {
        if (t != null && t.text != s) t.text = s;
    }
}
