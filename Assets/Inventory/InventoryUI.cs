using System.Collections.Generic;
using StarterAssets;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class InventoryUI : MonoBehaviour
{
    public Inventory inventory;
    public Key toggleKey = Key.Tab;
    public float slotSize = 76f;
    // Hotbar slot shape: corner sprites drawn at this scale (30-pixel radius / 2.5 = 12 units), inner rim inset.
    const float SlotCorner = 2.5f, RimInset = 4f;
    // The inventory panel's corners: the 30-pixel sprite radius drawn at 18 units.
    const float PanelCorner = 30f / 18f;
    public float slotGap = 12f;
    [Tooltip("Distance from the bottom of the screen.")]
    public float bottomMargin = 34f;

    RectTransform _canvasRect, _hotbar;
    InventorySlotUI[] _slots;
    GameObject _panel, _hotbarLabel, _crosshair;
    RectTransform _collectList, _toastBox, _hintBox;
    TextMeshProUGUI _collectEmpty, _toast, _hint, _description, _equippedName, _canisterText;
    Image _ghost, _canisterIcon;
    // Night-vision batteries (the count, and the charge of the one in use as a bar out of 100).
    const float ChargeBarWidth = 460f, ChargeBarHeight = 14f;
    NightVision _nv;
    TextMeshProUGUI _chargeText, _chargeStatus;
    Image _batteryIcon, _chargeFill;
    UIFade _toastFade, _hintFade, _panelFade;
    float _toastUntil, _nameUntil;
    string _toastFitted;
    int _dragFrom = -1;
    string _lastEquipped;
    StarterAssetsInputs _inputs;
    TutorialSystem _tutorial;
    Camera _cam;
    float _reach = 1.5f;
    ObjectInteractor _interactor;
    PlayerHealth _health;
    OxygenSystem _oxygen;

    // Tabs on the inventory screen.
    const int InventoryTab = 0, ObjectivesTab = 1;
    int _tab;
    RectTransform[] _pages;
    TextMeshProUGUI[] _tabLabels;
    RectTransform[] _tabLines;
    UIButtonFX[] _tabFx;
    TextMeshProUGUI _objText;

    public bool IsOpen => inventory != null && inventory.IsOpen;
    public RectTransform HotbarRect => _hotbar;

    void Awake()
    {
        if (inventory == null) inventory = GetComponent<Inventory>();
        _inputs = GetComponent<StarterAssetsInputs>();
        _cam = GetComponentInChildren<Camera>();
        _health = GetComponent<PlayerHealth>();
        _oxygen = GetComponent<OxygenSystem>();
        _tutorial = GetComponent<TutorialSystem>();
        _nv = GetComponent<NightVision>();
        if (_nv == null) _nv = FindFirstObjectByType<NightVision>();
        _interactor = GetComponent<ObjectInteractor>();
        if (_interactor != null) _reach = _interactor.reach;
        UIKit.EnsureEventSystem();
        Build();
        inventory.Changed += Refresh;
        inventory.Message += ShowToast;
        Refresh();
    }

    void OnDestroy()
    {
        if (inventory == null) return;
        inventory.Changed -= Refresh;
        inventory.Message -= ShowToast;
    }

    // ------------------------------------------------------------------ build
    void Build()
    {
        _canvasRect = UIKit.Canvas("InventoryCanvas", 115, null, true);

        // Crosshair (shown while the blaster is equipped): four thin arms and a dot.
        var ch = UIKit.Rect("Crosshair", _canvasRect, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44, 44));
        _crosshair = ch.gameObject;
        void Arm(Vector2 pos, Vector2 size)
        {
            var a = UIKit.Rect("Arm", ch, new Vector2(0.5f, 0.5f), pos, size);
            UIKit.Img(a, UIKit.Pill, new Color(1f, 1f, 1f, 0.9f), true, 16f);
        }
        Arm(new Vector2(0, 13), new Vector2(3, 11));
        Arm(new Vector2(0, -13), new Vector2(3, 11));
        Arm(new Vector2(13, 0), new Vector2(11, 3));
        Arm(new Vector2(-13, 0), new Vector2(11, 3));
        var dot = UIKit.Rect("Dot", ch, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4, 4));
        UIKit.Img(dot, UIKit.Circle, UIKit.Accent);

        // Hotbar.
        float width = Inventory.HotbarSize * slotSize + (Inventory.HotbarSize - 1) * slotGap;
        _hotbar = UIKit.Rect("Hotbar", _canvasRect, new Vector2(0.5f, 0f), new Vector2(0, bottomMargin), new Vector2(width, slotSize));
        _slots = new InventorySlotUI[Inventory.HotbarSize];
        for (int i = 0; i < Inventory.HotbarSize; i++)
        {
            var s = UIKit.Rect("Slot " + (i + 1), _hotbar, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(slotSize, slotSize));
            s.anchoredPosition = new Vector2(i * (slotSize + slotGap), 0f);
            var slot = s.gameObject.AddComponent<InventorySlotUI>();
            slot.index = i;
            slot.owner = this;
            // A box with round corners: the panel, its outline, and a second thin outline just inside it.
            // The sprites have a 30-pixel corner radius; drawn at SlotCorner scale that's 12 units on screen.
            slot.frame = UIKit.Img(s, UIKit.Rounded, UIKit.PanelFill, true, SlotCorner);
            slot.frame.raycastTarget = true; // catches clicks / drags / drops
            slot.background = slot.frame;
            var glow = UIKit.Rect("Glow", s, new Vector2(0.5f, 0f), new Vector2(0f, -6f), new Vector2(slotSize * 1.3f, 26f));
            slot.glow = UIKit.Img(glow, UIKit.Glow, new Color(UIKit.Accent.r, UIKit.Accent.g, UIKit.Accent.b, 0f));
            var edge = UIKit.Rect("Edge", s); UIKit.Stretch(edge);
            slot.edge = UIKit.Img(edge, UIKit.RoundedLine, UIKit.Edge, true, SlotCorner);
            // Inset by RimInset, drawn at the same scale so its line is as thick as the outer one.
            var rim = UIKit.Rect("Rim", s); UIKit.Stretch(rim, RimInset);
            slot.rim = UIKit.Img(rim, UIKit.RoundedLine, new Color(1f, 1f, 1f, 0.13f), true, SlotCorner);
            var ic = UIKit.Rect("Icon", s); UIKit.Stretch(ic, 13);
            slot.icon = UIKit.Img(ic, null, Color.white);
            slot.icon.preserveAspect = true;
            var lk = UIKit.Rect("Lock", s); UIKit.Stretch(lk, 24);
            slot.lockIcon = UIKit.Img(lk, IconFactory.Lock(), new Color(1f, 1f, 1f, 0.55f));
            slot.lockIcon.preserveAspect = true;
            slot.number = UIKit.Text(s, "Number", (i + 1).ToString(), 18f, UIKit.InkDim, new Vector2(0f, 1f), new Vector2(9f, -4f), new Vector2(24f, 24f), TextAlignmentOptions.TopLeft, true);
            slot.count = UIKit.Text(s, "Count", "", 20f, UIKit.Ink, new Vector2(1f, 0f), new Vector2(-8f, 4f), new Vector2(60f, 24f), TextAlignmentOptions.BottomRight, true);
            _slots[i] = slot;
        }

        _equippedName = UIKit.Text(_hotbar, "Equipped Name", "", 22f, UIKit.Ink, new Vector2(0.5f, 1f), new Vector2(0f, 12f), new Vector2(600f, 28f), TextAlignmentOptions.Bottom, true);
        _equippedName.characterSpacing = 8f;
        _equippedName.rectTransform.pivot = new Vector2(0.5f, 0f); // sit above the slots, not over them
        _hotbarLabel = UIKit.Text(_hotbar, "HotbarLabel", "DRAG TO REARRANGE", 18f, UIKit.Accent,
            new Vector2(0.5f, 1f), new Vector2(0f, 12f), new Vector2(700f, 26f), TextAlignmentOptions.Bottom, true).gameObject;
        _hotbarLabel.GetComponent<TextMeshProUGUI>().characterSpacing = 4f;
        ((RectTransform)_hotbarLabel.transform).pivot = new Vector2(0.5f, 0f);

        BuildPanel();

        // Drag ghost.
        var gh = UIKit.Rect("DragGhost", _canvasRect, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(slotSize * 0.8f, slotSize * 0.8f));
        _ghost = UIKit.Img(gh, null, new Color(1, 1, 1, 0.85f));
        _ghost.preserveAspect = true;
        _ghost.gameObject.SetActive(false);

        // Messages (top centre) and the look-at prompt (under the crosshair).
        _toastBox = UIKit.Rect("Toast", _canvasRect, new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(600f, 50f));
        _toastBox.gameObject.AddComponent<CanvasGroup>();
        _toastFade = _toastBox.gameObject.AddComponent<UIFade>();
        _toastFade.speed = 5f;
        UIKit.Panel(_toastBox, UIKit.PanelFill);
        var bar = UIKit.Rect("Accent", _toastBox, new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(4f, 26f));
        UIKit.Img(bar, UIKit.Pill, UIKit.Accent, true, 8f);
        _toast = UIKit.Text(_toastBox, "Text", "", 24f, UIKit.Ink, TextAlignmentOptions.Center, true);
        UIKit.Stretch(_toast.rectTransform);
        _toast.rectTransform.offsetMin = new Vector2(24f, 0f);
        _toastFade.Show(false, true);

        _hintBox = UIKit.Rect("Hint", _canvasRect, new Vector2(0.5f, 0.5f), new Vector2(0f, -78f), new Vector2(400f, 42f));
        _hintBox.gameObject.AddComponent<CanvasGroup>();
        _hintFade = _hintBox.gameObject.AddComponent<UIFade>();
        _hintFade.speed = 10f;
        UIKit.Panel(_hintBox, new Color(0.02f, 0.035f, 0.05f, 0.65f));
        _hint = UIKit.Text(_hintBox, "Text", "", 21f, UIKit.Ink, TextAlignmentOptions.Center, true);
        UIKit.Stretch(_hint.rectTransform);
        _hintFade.Show(false, true);
    }

    void BuildPanel()
    {
        var panel = UIKit.Rect("InventoryPanel", _canvasRect, new Vector2(0.5f, 0.5f), new Vector2(0f, 50f), new Vector2(860f, 680f));
        panel.gameObject.AddComponent<CanvasGroup>();
        _panelFade = panel.gameObject.AddComponent<UIFade>();
        _panelFade.speed = 9f;
        _panelFade.interactiveWhenShown = true; // for the tabs (the panel itself doesn't catch clicks)
        // Round corners like the hotbar slots (UIKit.Panel has cut corners): the panel and its thin light edge.
        UIKit.Img(panel, UIKit.Rounded, new Color(0.02f, 0.035f, 0.05f, 0.9f), true, PanelCorner);
        var panelEdge = UIKit.Rect("Edge", panel); UIKit.Stretch(panelEdge);
        UIKit.Img(panelEdge, UIKit.RoundedLine, UIKit.Edge, true, PanelCorner);
        _panel = panel.gameObject;

        // Tabs.
        string[] names = { "INVENTORY", "OBJECTIVES" };
        _pages = new RectTransform[names.Length];
        _tabLabels = new TextMeshProUGUI[names.Length];
        _tabLines = new RectTransform[names.Length];
        _tabFx = new UIButtonFX[names.Length];
        float x = 30f;
        for (int i = 0; i < names.Length; i++)
        {
            int index = i;
            var tab = UIKit.Rect(names[i] + " Tab", panel, new Vector2(0f, 1f), new Vector2(x, -20f), new Vector2(10f, 64f));
            var hit = UIKit.Img(tab, UIKit.Chamfer, Color.white, true);
            hit.raycastTarget = true;
            var b = tab.gameObject.AddComponent<Button>();
            b.targetGraphic = hit;
            // No plate behind a tab (even a faint one shows as a grey box in linear colour); hovering
            // brightens the tab's name instead (UIButtonFX below).
            var cb = b.colors;
            cb.normalColor = cb.highlightedColor = cb.selectedColor = cb.pressedColor = new Color(1f, 1f, 1f, 0f);
            cb.fadeDuration = 0f;
            b.colors = cb;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(() => ShowTab(index));
            var label = UIKit.Text(tab, "Label", names[i], 40f, UIKit.InkDim, TextAlignmentOptions.Center, true);
            label.characterSpacing = 10f;
            UIKit.Stretch(label.rectTransform);
            float w = label.GetPreferredValues(names[i], 10000f, 0f).x + 32f;
            tab.sizeDelta = new Vector2(w, 64f);
            var line = UIKit.Rect("Underline", tab, new Vector2(0.5f, 0f), new Vector2(0f, 2f), new Vector2(w - 28f, 4f));
            UIKit.Img(line, UIKit.Pill, UIKit.Accent, true, 8f);
            var fx = tab.gameObject.AddComponent<UIButtonFX>();
            fx.label = label;
            _tabLabels[i] = label;
            _tabLines[i] = line;
            _tabFx[i] = fx;
            x += w + 18f;

            var page = UIKit.Rect(names[i] + " Page", panel);
            UIKit.Stretch(page);
            _pages[i] = page;
        }

        Divider(panel, -96f);

        BuildInventoryPage(_pages[InventoryTab]);
        BuildObjectivesPage(_pages[ObjectivesTab]);
        ShowTab(InventoryTab);

        _panelFade.Show(false, true);
        _panel.SetActive(false);
        _hotbarLabel.SetActive(false);
    }

    void BuildInventoryPage(RectTransform page)
    {
        // Oxygen canisters.
        Section(page, "OXYGEN CANISTERS", -112f, UIKit.Oxygen);
        var icon = UIKit.Rect("Canister Icon", page, new Vector2(0f, 1f), new Vector2(46f, -150f), new Vector2(46f, 46f));
        _canisterIcon = UIKit.Img(icon, IconFactory.Canister(), UIKit.Oxygen);
        _canisterIcon.preserveAspect = true;
        _canisterText = UIKit.Text(page, "Canister Text", "", 21f, UIKit.Ink, new Vector2(0f, 1f), new Vector2(106f, -148f), new Vector2(720f, 54f), TextAlignmentOptions.TopLeft);
        _canisterText.textWrappingMode = TextWrappingModes.Normal;
        Divider(page, -216f);

        // Night-vision battery: the charge of the one in use as a bar out of 100, level with the icon.
        Section(page, "BATTERIES", -232f, UIKit.NightVision);
        var bIcon = UIKit.Rect("Battery Icon", page, new Vector2(0f, 1f), new Vector2(46f, -270f), new Vector2(46f, 46f));
        _batteryIcon = UIKit.Img(bIcon, IconFactory.Battery(), UIKit.NightVision);
        _batteryIcon.preserveAspect = true;
        var track = UIKit.Rect("Charge Bar", page, new Vector2(0f, 1f), new Vector2(106f, -286f), new Vector2(ChargeBarWidth, ChargeBarHeight));
        UIKit.Img(track, UIKit.Pill, new Color(1f, 1f, 1f, 0.12f), true, 4.4f);   // round ends at this height
        var fill = UIKit.Rect("Fill", track, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(ChargeBarWidth, ChargeBarHeight));
        _chargeFill = UIKit.Img(fill, UIKit.Pill, UIKit.NightVision, true, 4.4f);
        _chargeText = UIKit.Text(page, "Charge Text", "", 20f, UIKit.Ink, new Vector2(0f, 1f), new Vector2(580f, -279f), new Vector2(110f, 28f), TextAlignmentOptions.TopLeft, true);
        _chargeStatus = UIKit.Text(page, "Charge Status", "", 16f, UIKit.InkDim, new Vector2(0f, 1f), new Vector2(694f, -282f), new Vector2(130f, 24f), TextAlignmentOptions.TopLeft, true);
        _chargeStatus.characterSpacing = 6f;
        Divider(page, -336f);

        // Collectables.
        Section(page, "COLLECTABLES", -352f, UIKit.Accent);
        _collectList = UIKit.Rect("Collectables", page, new Vector2(0f, 1f), new Vector2(46f, -392f), new Vector2(770f, 130f));
        _collectEmpty = UIKit.Text(_collectList, "Empty", "Nothing collected yet - ship parts you find appear here", 20f, UIKit.InkFaint, TextAlignmentOptions.Left);
        UIKit.Stretch(_collectEmpty.rectTransform);
        _description = UIKit.Text(page, "Description", "", 18f, UIKit.InkDim, new Vector2(0f, 0f), new Vector2(46f, 26f), new Vector2(770f, 90f), TextAlignmentOptions.BottomLeft);
        _description.textWrappingMode = TextWrappingModes.Normal;
    }

    void BuildObjectivesPage(RectTransform page)
    {
        Section(page, "CURRENT OBJECTIVE", -112f, UIKit.Accent);
        _objText = UIKit.Text(page, "Objective", "", 25f, UIKit.Ink, new Vector2(0f, 1f), new Vector2(46f, -148f), new Vector2(770f, 92f), TextAlignmentOptions.TopLeft);
        _objText.textWrappingMode = TextWrappingModes.Normal;
        _objText.lineSpacing = -6f;
    }

    void ShowTab(int tab)
    {
        _tab = tab;
        for (int i = 0; i < _pages.Length; i++)
        {
            bool on = i == tab;
            _pages[i].gameObject.SetActive(on);
            _tabFx[i].idleText = on ? UIKit.Ink : UIKit.InkFaint; // hover brightens it to full white
            _tabLabels[i].color = _tabFx[i].idleText;
            _tabLines[i].gameObject.SetActive(on);
        }
        // Don't leave the clicked tab selected (it would swallow its hover highlight and react to Enter/Space).
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        if (tab == ObjectivesTab) RefreshObjectives();
    }

    void RefreshObjectives()
    {
        if (_tutorial == null)
        {
            SetText(_objText, "Fix your ship: find the <color=#FFB547>Power Gear</color> and fit it in the wall socket.");
            return;
        }
        SetText(_objText, _tutorial.CurrentObjective);
    }

    static void SetText(TextMeshProUGUI t, string s)
    {
        if (t.text != s) t.text = s;
    }

    static void Section(RectTransform panel, string label, float y, Color color)
    {
        var t = UIKit.Text(panel, label, label, 20f, color, new Vector2(0f, 1f), new Vector2(46f, y), new Vector2(600f, 26f), TextAlignmentOptions.TopLeft, true);
        t.characterSpacing = 8f;
    }

    static void Divider(RectTransform panel, float y)
    {
        var line = UIKit.Rect("Divider", panel, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(780f, 2f));
        UIKit.Img(line, UIKit.FadeLine, new Color(1f, 1f, 1f, 0.16f));
    }

    // ------------------------------------------------------------------ state
    void Refresh()
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            var s = _slots[i];
            bool unlocked = inventory.IsUnlocked(i);
            var item = inventory.hotbar[i];
            bool equipped = inventory.EquippedSlot == i;
            s.lockIcon.enabled = !unlocked;
            s.icon.enabled = unlocked && item != null;
            if (item != null) s.icon.sprite = IconFactory.For(item);
            s.frame.color = unlocked ? (equipped ? new Color(0.12f, 0.1f, 0.06f, 0.9f) : UIKit.PanelFill) : new Color(0.01f, 0.015f, 0.02f, 0.72f);
            s.edge.color = equipped ? UIKit.Accent : unlocked ? UIKit.Edge : new Color(1f, 1f, 1f, 0.08f);
            if (s.rim != null)
                s.rim.color = equipped ? new Color(UIKit.Accent.r, UIKit.Accent.g, UIKit.Accent.b, 0.45f)
                            : unlocked ? new Color(1f, 1f, 1f, 0.13f) : new Color(1f, 1f, 1f, 0.06f);
            s.glow.color = new Color(UIKit.Accent.r, UIKit.Accent.g, UIKit.Accent.b, equipped ? 0.55f : 0f);
            s.transform.localScale = Vector3.one * (equipped ? 1.06f : 1f);
            s.number.color = equipped ? UIKit.Accent : unlocked ? UIKit.InkDim : new Color(1, 1, 1, 0.25f);
            s.count.text = unlocked && item != null && item.maxStack > 0 ? "x" + inventory.CountOf(item.id) : "";
        }

        // Name of the equipped item pops up above the hotbar when it changes.
        var eq = inventory.Equipped;
        string id = eq != null ? eq.id : null;
        if (id != _lastEquipped)
        {
            _lastEquipped = id;
            if (eq != null) { _equippedName.text = eq.displayName.ToUpperInvariant(); _nameUntil = Time.time + 2.5f; }
        }

        // Oxygen canisters.
        int cans = inventory.Canisters;
        _canisterText.text = $"<b>{cans} / {inventory.maxCanisters}</b>     " +
                             (cans > 0 ? $"Press {UIKit.Key("Q")} to use one: fills your tank and stops oxygen loss for 2 minutes."
                                       : "None - blue canisters lie around the map. They don't need a hotbar slot.");
        _canisterIcon.color = cans > 0 ? UIKit.Oxygen : UIKit.InkFaint;
        RefreshBatteries();

        // Collectables list (only visible on the inventory screen).
        for (int i = _collectList.childCount - 1; i >= 0; i--)
        {
            var c = _collectList.GetChild(i);
            if (c != _collectEmpty.transform) Destroy(c.gameObject);
        }
        _collectEmpty.enabled = inventory.collectables.Count == 0;
        string desc = "";
        for (int i = 0; i < inventory.collectables.Count; i++)
        {
            var item = inventory.collectables[i];
            if (item == null) continue;
            var entry = UIKit.Rect("Collectable", _collectList, new Vector2(0f, 1f), new Vector2(i * 150f, 0f), new Vector2(138f, 126f));
            var box = UIKit.Rect("IconBox", entry, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(84f, 84f));
            UIKit.Panel(box, new Color(1f, 0.71f, 0.28f, 0.12f), true, new Color(1f, 0.71f, 0.28f, 0.6f));
            var ic = UIKit.Rect("Icon", box); UIKit.Stretch(ic, 12);
            var img = UIKit.Img(ic, IconFactory.For(item), Color.white);
            img.preserveAspect = true;
            var name = UIKit.Text(entry, "Name", item.displayName.ToUpperInvariant(), 16f, UIKit.Ink, new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(150f, 36f), TextAlignmentOptions.Top, true);
            name.textWrappingMode = TextWrappingModes.Normal;
            if (!string.IsNullOrEmpty(item.description)) desc += $"<b>{item.displayName}:</b> {item.description}\n";
        }
        _description.text = desc;
    }

    void RefreshBatteries()
    {
        if (_chargeFill == null) return;
        if (_nv == null)
        {
            _chargeFill.enabled = false;
            SetText(_chargeText, "");
            SetText(_chargeStatus, "");
            return;
        }
        int n = _nv.Batteries;
        int charge = Mathf.RoundToInt(_nv.Battery * 100f);
        _batteryIcon.color = n > 1 || charge > 0 ? UIKit.NightVision : UIKit.InkFaint;

        Color barColor = _nv.IsFlat ? UIKit.Danger : UIKit.NightVision;
        float w = ChargeBarWidth * Mathf.Clamp01(_nv.Battery);
        _chargeFill.enabled = w >= 1f;
        _chargeFill.color = barColor;
        _chargeFill.rectTransform.sizeDelta = new Vector2(Mathf.Max(w, ChargeBarHeight), ChargeBarHeight);
        SetText(_chargeText, $"{charge} / 100");
        // Without Recharge When Off a part-used battery just waits (it doesn't charge back up).
        SetText(_chargeStatus, _nv.IsOn ? "IN USE" : _nv.IsFlat ? "FLAT" : charge >= 100 ? "FULL" : _nv.rechargeWhenOff ? "CHARGING" : "OFF");
        _chargeStatus.color = _nv.IsOn ? UIKit.NightVision : _nv.IsFlat ? UIKit.Danger : UIKit.InkDim;
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null && !PauseMenu.IsPaused)
        {
            bool blocked = (_health != null && _health.IsDead) || (_oxygen != null && _oxygen.IsDepleted);
            if (kb[toggleKey].wasPressedThisFrame && !blocked) SetOpen(!IsOpen);
            else if (IsOpen && (kb.escapeKey.wasPressedThisFrame || blocked)) SetOpen(false);
        }

        if (IsOpen && _tab == ObjectivesTab) RefreshObjectives();
        if (IsOpen && _tab == InventoryTab) RefreshBatteries();

        // Crosshair while an item that wants one is equipped.
        var eq = inventory.Equipped;
        _crosshair.SetActive(eq != null && eq.showCrosshair && !IsOpen);

        // Equipped-name pop-up.
        float na = IsOpen ? 0f : Mathf.Clamp01((_nameUntil - Time.time) / 0.5f);
        _equippedName.alpha = na;

        // Message box: fit to the text, fade out after a few seconds.
        _toastFade.Show(Time.time < _toastUntil);
        // (kept clear of the tutorial / objective card in the top-left corner)
        UIKit.FitTopMessage(_toastBox, _toast, -86f, 70f, 50f, 1500f, ref _toastFitted);

        // "[RMB] pick up ..." when looking at something you can pick up,
        // or "Move closer ..." when it's further away than the interactor's pickup range.
        string hint = "";
        bool holding = _interactor != null && _interactor.HeldBody != null;
        if (!IsOpen && _cam != null && !holding)
        {
            RaycastHit hit;
            bool inRange = true, found;
            if (_interactor != null) found = _interactor.LookTarget(out hit, out inRange);
            else
            {
                var t = _cam.transform;
                found = Physics.Raycast(t.position, t.forward, out hit, _reach, ~0, QueryTriggerInteraction.Ignore);
            }
            if (found)
            {
                var p = hit.collider.GetComponentInParent<ItemPickup>();
                var f = hit.collider.GetComponentInParent<ShipGearFixture>();
                var g = hit.collider.GetComponentInParent<Grabbable>();
                var nvb = hit.collider.GetComponentInParent<NightVisionBattery>();
                if (nvb != null && !nvb.Taken)
                    hint = inRange ? $"{UIKit.Key("RMB")}  {nvb.Hint}" : "MOVE CLOSER TO TAKE THE BATTERY";
                else if (p != null && p.item != null)
                    hint = inRange ? $"{UIKit.Key("RMB")}  PICK UP  <color=#{UIKit.AccentHex}>{p.Label}</color>" : $"MOVE CLOSER TO PICK UP  {p.Label}";
                else if (f != null)
                    hint = inRange ? FormatHint(f.HintFor(inventory)) : "MOVE CLOSER";
                else if (g != null && _interactor != null && g.GetComponent<Rigidbody>().mass <= _interactor.maxGrabMass)
                    hint = inRange ? $"{UIKit.Key("RMB")}  PICK UP" : "MOVE CLOSER TO PICK UP";
            }
        }
        else if (holding && !IsOpen)
            hint = $"{UIKit.Key("LMB")} THROW   {UIKit.Key("RMB")} DROP   {UIKit.Key("R")} TURN";
        if (hint.Length > 0)
        {
            _hint.text = hint;
            _hintBox.sizeDelta = new Vector2(Mathf.Min(1200f, _hint.preferredWidth + 48f), 42f);
        }
        _hintFade.Show(hint.Length > 0);
    }

    // "Right-click: insert X" -> "[RMB]  INSERT X"
    static string FormatHint(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        const string rc = "Right-click: ";
        return s.StartsWith(rc) ? $"{UIKit.Key("RMB")}  {s.Substring(rc.Length).ToUpperInvariant()}" : s.ToUpperInvariant();
    }

    void SetOpen(bool open)
    {
        inventory.IsOpen = open;
        if (open) _panel.SetActive(true);
        _panelFade.Show(open, !open);
        if (!open) _panel.SetActive(false);
        _hotbarLabel.SetActive(open);
        _equippedName.gameObject.SetActive(!open);
        if (!open) OnSlotEndDrag();
        if (open)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (_inputs != null) { _inputs.cursorInputForLook = false; _inputs.look = Vector2.zero; _inputs.cursorLocked = false; }
        }
        else
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            if (_inputs != null) { _inputs.cursorInputForLook = true; _inputs.cursorLocked = true; }
        }
    }

    void ShowToast(string message)
    {
        _toast.text = message;
        _toastUntil = Time.time + 3.5f;
    }

    // ------------------------------------------------------------------ slot events
    public void OnSlotClick(int i)
    {
        if (IsOpen) inventory.ToggleEquip(i);
    }

    public void OnSlotBeginDrag(int i, PointerEventData e)
    {
        if (!IsOpen || !inventory.IsUnlocked(i) || inventory.hotbar[i] == null) return;
        _dragFrom = i;
        _ghost.sprite = IconFactory.For(inventory.hotbar[i]);
        _ghost.gameObject.SetActive(true);
        _slots[i].icon.color = new Color(1, 1, 1, 0.3f);
        OnSlotDrag(e);
    }

    public void OnSlotDrag(PointerEventData e)
    {
        if (_dragFrom < 0) return;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, e.position, null, out var local))
            _ghost.rectTransform.anchoredPosition = local;
    }

    public void OnSlotDrop(int i)
    {
        if (_dragFrom >= 0 && _dragFrom != i && inventory.IsUnlocked(i)) inventory.Swap(_dragFrom, i);
    }

    public void OnSlotEndDrag()
    {
        if (_dragFrom >= 0 && _dragFrom < _slots.Length) _slots[_dragFrom].icon.color = Color.white;
        _dragFrom = -1;
        if (_ghost != null) _ghost.gameObject.SetActive(false);
    }
}
