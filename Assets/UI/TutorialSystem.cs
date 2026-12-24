using System;
using System.Collections.Generic;
using StarterAssets;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TutorialSystem : MonoBehaviour
{
    public bool runAtStart = true;
    [Tooltip("Seconds after the game starts before the first step shows.")]
    public float startDelay = 1.2f;
    [Tooltip("Show a marker on screen at the current objective.")]
    public bool showObjectiveMarker = true;
    [Tooltip("World units to in-game metres for the marker distance (the player is 0.1 units tall, about 1.8 m).")]
    public float metresPerUnit = 18f;
    [Tooltip("Seconds the objective card stays up after the objective changes.")]
    public float objectiveShowSeconds = 10f;

    static bool _doneThisSession;
    // Set once the tutorial has been finished (or was never going to run). Replaying it from the pause menu
    // doesn't lock the ship door again.
    static bool _shipUnlocked;
    static readonly HashSet<string> TipsShown = new HashSet<string>();

    // ------------------------------------------------------------------ player bits
    StarterAssetsInputs _inputs;
    ThirdPersonController _tpc;
    CharacterController _cc;
    StaminaSystem _stamina;
    PlayerFlashlight _flashlight;
    NightVision _nv;
    Inventory _inv;
    InventoryUI _invUI;
    OxygenSystem _oxygen;
    PlayerHealth _health;
    ObjectInteractor _interactor;
    Camera _cam;
    ShipGearFixture _fixture;
    Lightwell _lightwell;
    MonsterTerritory[] _territories;
    MonsterAI[] _monsters;
    readonly List<SlidingDoor> _shipDoors = new List<SlidingDoor>();
    NightProgression _night;
    PlateGroup _plates;
    WalkInShipColliders _ship;
    ExplorationMap _map;

    // ------------------------------------------------------------------ steps
    class Step
    {
        public string text;
        public Func<bool> done;
        public Func<RectTransform> pointAt;
        public float minSeconds;
        public float autoSeconds; // > 0: completes on its own after this long
    }

    readonly List<Step> _steps = new List<Step>();
    int _index = -1;
    float _stepTime, _completedAt = -1f, _started;
    float _lookAcc, _lastYaw, _moveAcc, _sprintTime, _nvOnTime;
    Vector3 _lastPos;
    int _flashToggles, _nvToggles;
    bool _lastFlash, _lastNv, _invWasOpen, _invClosedAfterOpen;

    // ------------------------------------------------------------------ ui
    RectTransform _canvas, _card, _progress, _arrow, _tip, _marker;
    TextMeshProUGUI _cardHead, _cardText, _cardFoot, _tipText, _markerText;
    Image _cardEdge, _arrowImg;
    UIFade _cardFade, _arrowFade, _tipFade, _markerFade;
    readonly Queue<string> _tipQueue = new Queue<string>();
    float _tipUntil;
    Canvas _canvasComp;
    CanvasGroup _group;
    string _fittedCard, _shownObjective;
    float _objectiveUntil, _objectiveAt;

    bool InTutorial => _index >= 0 && _index < _steps.Count;

    void Awake()
    {
        _inputs = GetComponent<StarterAssetsInputs>();
        _tpc = GetComponent<ThirdPersonController>();
        _cc = GetComponent<CharacterController>();
        _stamina = GetComponent<StaminaSystem>();
        _flashlight = GetComponent<PlayerFlashlight>();
        _nv = GetComponent<NightVision>();
        _inv = GetComponent<Inventory>();
        _invUI = GetComponent<InventoryUI>();
        _oxygen = GetComponent<OxygenSystem>();
        _health = GetComponent<PlayerHealth>();
        _interactor = GetComponent<ObjectInteractor>();
        _cam = GetComponentInChildren<Camera>();
        BuildUI();
        DefineSteps();
        KeyBindings.Changed += RedefineSteps;
    }

    void OnDestroy() => KeyBindings.Changed -= RedefineSteps;

    // The step texts name the keys, so they are written again when a key is changed in the pause menu.
    void RedefineSteps()
    {
        _steps.Clear();
        DefineSteps();
    }

    void Start()
    {
        // The ship has two sockets (gear, power source): the objectives follow the gear's.
        foreach (var f in FindObjectsByType<ShipGearFixture>(FindObjectsSortMode.None))
            if (f.requiredItemId == "ship_gear") _fixture = f;
        _lightwell = FindFirstObjectByType<Lightwell>();
        _territories = FindObjectsByType<MonsterTerritory>(FindObjectsSortMode.None);
        _monsters = FindObjectsByType<MonsterAI>(FindObjectsSortMode.None);
        _night = FindFirstObjectByType<NightProgression>();
        _plates = FindFirstObjectByType<PlateGroup>();
        _ship = FindFirstObjectByType<WalkInShipColliders>();
        _map = GetComponent<ExplorationMap>();
        _started = Time.time;
        if (!runAtStart || _doneThisSession) { _index = _steps.Count; _shipUnlocked = true; } // straight to the objective
        else _index = -1; // starts after the delay

        // The ship door stays shut until the tutorial is done, so it all happens inside the ship.
        Transform ship = _fixture != null ? _fixture.transform.root : null;
        foreach (var d in FindObjectsByType<SlidingDoor>(FindObjectsSortMode.None))
            if (ship == null || d.transform.root == ship) _shipDoors.Add(d);
        SetDoorsLocked(!_shipUnlocked);
    }

    void SetDoorsLocked(bool locked)
    {
        foreach (var d in _shipDoors) if (d != null) d.Locked = locked;
    }

    public string CurrentObjective => Objective(out _, out _);

    bool GearInstalled => _fixture != null && _fixture.Installed;
    bool HaveGear => GearInstalled || (_inv != null && _inv.Has("ship_gear"));
    bool HaveBlaster => _inv != null && _inv.Has("blaster");

    public void Replay()
    {
        _doneThisSession = false;
        StartStep(0);
    }

    // ------------------------------------------------------------------ step list
    void DefineSteps()
    {
        string K(string k) => UIKit.Key(k);
        _steps.Add(new Step
        {
            text = $"Move the {K("Mouse")} to look around and walk with {KeyBindings.Hint(Bind.Forward)} {KeyBindings.Hint(Bind.Left)} {KeyBindings.Hint(Bind.Back)} {KeyBindings.Hint(Bind.Right)}.",
            done = () => _lookAcc > 45f && _moveAcc > 0.15f
        });
        _steps.Add(new Step
        {
            text = $"Hold {KeyBindings.Hint(Bind.Sprint)} while walking to sprint. It uses stamina (the inner yellow ring).",
            done = () => _sprintTime > 0.4f, pointAt = () => VitalsGauge.Root
        });
        _steps.Add(new Step { text = $"Press {KeyBindings.Hint(Bind.Jump)} to jump. {KeyBindings.Hint(Bind.Crouch)} crouches under low things.", done = () => _tpc != null ? !_tpc.Grounded && _cc != null && _cc.velocity.y > 0.05f : _inputs != null && _inputs.jump });
        _steps.Add(new Step
        {
            text = $"Press {KeyBindings.Hint(Bind.Flashlight)} twice to switch your flashlight off and on. <color=#FF7A5C>The creatures hunt by your light</color> - turn it off to hide.",
            done = () => _flashToggles >= 2 || _flashlight == null
        });
        _steps.Add(new Step
        {
            text = $"Press {KeyBindings.Hint(Bind.NightVision)} for night vision: see in the dark without your light. It runs on a battery.",
            done = () => _nvToggles >= 1 || _nv == null, pointAt = NightVisionRow
        });
        _steps.Add(new Step
        {
            text = $"Press {KeyBindings.Hint(Bind.Inventory)} to open your inventory and map, then {KeyBindings.Hint(Bind.Inventory)} to close it. Tools go on the hotbar: {KeyBindings.Hint(Bind.Slot1)} {KeyBindings.Hint(Bind.Slot2)} {KeyBindings.Hint(Bind.Slot3)}.",
            done = () => _invClosedAfterOpen || _inv == null, pointAt = () => _invUI != null ? _invUI.HotbarRect : null
        });
        _steps.Add(new Step
        {
            text = "Bottom-left: <color=#52CCFF>OXYGEN</color>, <color=#FF5750>HEALTH</color> and <color=#FAEDA8>STAMINA</color>. " +
                   "Oxygen lasts 5 minutes outside - come back <color=#52CCFF>inside the ship</color> to refill.",
            pointAt = () => VitalsGauge.Root, autoSeconds = 5f
        });
        _steps.Add(new Step
        {
            text = "That's the basics. The ship door is open now - head outside.",
            autoSeconds = 5f
        });
    }

    RectTransform NightVisionRow()
    {
        var root = VitalsGauge.Root; // makes sure the legend exists
        var legend = root.parent.Find("Legend");
        return legend != null ? legend.Find("NIGHT VISION Row") as RectTransform : root;
    }

    void StartStep(int i)
    {
        _index = i;
        _stepTime = 0f;
        _completedAt = -1f;
        _lookAcc = _moveAcc = _sprintTime = _nvOnTime = 0f;
        _flashToggles = _nvToggles = 0;
        _invWasOpen = _invClosedAfterOpen = false;
        if (_cam != null) _lastYaw = _cam.transform.eulerAngles.y;
        _lastPos = transform.position;
        if (_flashlight != null) _lastFlash = _flashlight.IsOn;
        if (_nv != null) _lastNv = _nv.IsOn;
        if (i >= _steps.Count - 1 && !_shipUnlocked) { _shipUnlocked = true; SetDoorsLocked(false); } // last card: the door opens
        if (i >= _steps.Count) { _doneThisSession = true; _shownObjective = null; return; }
        _cardFade.Show(true);
    }

    // ------------------------------------------------------------------ update
    void Update()
    {
        bool over = (_health != null && _health.IsDead) || (_oxygen != null && _oxygen.IsDepleted);
        _canvasComp.enabled = !over;
        UIKit.LeftColumnInUse = !over && (_cardFade.Shown || _tipFade.Shown);
        if (over) return;
        // Step aside while the inventory or pause menu is open (they sit in the same space).
        bool covered = (_inv != null && _inv.IsOpen) || PauseMenu.IsPaused;
        _group.alpha = Mathf.MoveTowards(_group.alpha, covered ? 0f : 1f, Time.unscaledDeltaTime * 8f);

        if (_index < 0)
        {
            if (Time.time - _started >= startDelay) StartStep(0);
            else return;
        }

        if (InTutorial) UpdateTutorial();
        else UpdateObjective();
        FitCard();
        UpdateTips();

        // The tip sits under the card, or takes its place while the card is hidden.
        float tipY = _cardFade.Shown ? -40f - _card.sizeDelta.y - 14f : -40f;
        var tp = _tip.anchoredPosition;
        tp.y = _tipFade.Alpha < 0.01f ? tipY : Mathf.MoveTowards(tp.y, tipY, Time.unscaledDeltaTime * 900f);
        _tip.anchoredPosition = tp;
    }

    // The card and the tip grow to fit their text, and the tip sits under the card.
    void FitCard()
    {
        if (_cardText.text == _fittedCard) return;
        _fittedCard = _cardText.text;
        float h = _cardText.GetPreferredValues(_cardText.text, 512f, 0f).y;
        _cardText.rectTransform.sizeDelta = new Vector2(512f, h + 4f);
        _card.sizeDelta = new Vector2(560f, Mathf.Max(168f, 56f + h + 50f));
    }

    void FitTip()
    {
        float h = _tipText.GetPreferredValues(_tipText.text, 512f, 0f).y;
        _tipText.rectTransform.sizeDelta = new Vector2(512f, h + 4f);
        _tip.sizeDelta = new Vector2(560f, Mathf.Max(104f, 38f + h + 22f));
    }

    void Track()
    {
        float dt = Time.deltaTime;
        if (_cam != null)
        {
            float yaw = _cam.transform.eulerAngles.y;
            _lookAcc += Mathf.Abs(Mathf.DeltaAngle(_lastYaw, yaw));
            _lastYaw = yaw;
        }
        Vector3 p = transform.position, d = p - _lastPos;
        d.y = 0f;
        if (d.magnitude < 0.5f) _moveAcc += d.magnitude; // ignore teleports
        _lastPos = p;
        bool sprinting = _stamina != null ? _stamina.IsSprinting : (_inputs != null && _inputs.sprint && _inputs.move != Vector2.zero);
        if (sprinting) _sprintTime += dt;
        if (_flashlight != null && _flashlight.IsOn != _lastFlash) { _flashToggles++; _lastFlash = _flashlight.IsOn; }
        if (_nv != null)
        {
            if (_nv.IsOn != _lastNv) { _nvToggles++; _lastNv = _nv.IsOn; }
            if (_nv.IsOn) _nvOnTime += dt;
        }
        if (_inv != null)
        {
            if (_inv.IsOpen) _invWasOpen = true;
            else if (_invWasOpen) _invClosedAfterOpen = true;
        }
    }

    void UpdateTutorial()
    {
        var step = _steps[_index];
        _stepTime += Time.deltaTime;
        Track();

        _cardHead.text = $"TUTORIAL   <color=#FFFFFF66>{_index + 1} / {_steps.Count}</color>";
        _cardText.text = step.text;
        _cardFoot.text = "";
        _progress.anchorMax = new Vector2((_index + (_completedAt >= 0f ? 1f : 0f)) / _steps.Count, 1f);

        if (_completedAt < 0f)
        {
            bool done = (step.done != null && step.done() && _stepTime >= step.minSeconds) || (step.autoSeconds > 0f && _stepTime >= step.autoSeconds);
            if (done) _completedAt = Time.time;
            _cardEdge.color = UIKit.Edge;
        }
        else
        {
            // Flash green, then move on.
            _cardEdge.color = Color.Lerp(UIKit.Good, UIKit.Edge, (Time.time - _completedAt) / 0.85f);
            _cardHead.text = "<color=#6BFFAD>DONE</color>";
            if (Time.time - _completedAt > 0.85f) StartStep(_index + 1);
        }

        PointArrow(step.pointAt != null ? step.pointAt() : null);
        _markerFade.Show(false);
    }

    void UpdateObjective()
    {
        string text = Objective(out Vector3? target, out string targetName);
        if (InShip(transform.position))
        {
            _cardFade.Show(false);
            PointArrow(null);
            _markerFade.Show(false);
            return;
        }
        // Show the card for a while each time the objective changes, then get out of the way.
        if (text != _shownObjective)
        {
            _cardHead.text = _shownObjective == null ? "OBJECTIVE" : "NEW OBJECTIVE";
            _shownObjective = text;
            _objectiveAt = Time.time;
            _objectiveUntil = Time.time + objectiveShowSeconds;
        }
        _cardText.text = text;
        _cardFoot.text = "";
        _progress.anchorMax = new Vector2(0f, 1f);
        _cardEdge.color = Color.Lerp(UIKit.Accent, UIKit.Edge, (Time.time - _objectiveAt) / 1.5f);
        _cardFade.Show(Time.time < _objectiveUntil);
        PointArrow(null);
        UpdateMarker(target, targetName);
    }

    // Mission 1: Weighing Gate -> Power Gear -> ship. Mission 2: Lightwell -> blaster.
    string Objective(out Vector3? target, out string name)
    {
        target = null; name = "";
        if (GearInstalled)
        {
            if (HaveBlaster || _lightwell == null)
                return "Ship lights restored and you're armed. Explore and survive the night.";
            target = GatePosition(_lightwell); name = "LIGHTWELL";
            if (_lightwell.Solved) return "The Lightwell is open - grab the <b>blaster</b> inside it.";
            return $"Ship lights restored! Next, open the <b>Lightwell</b>{InZone(target.Value)}: bounce the light beam onto its receiver. There's a <b>blaster</b> inside.";
        }
        if (HaveGear)
        {
            if (_fixture != null) { target = _fixture.transform.position; name = "SHIP"; }
            return $"Take the <color=#FFB547>Power Gear</color> back to the ship and fit it in the socket on the back wall {UIKit.Key("LMB")}.";
        }
        string where = "";
        if (_plates != null)
        {
            target = GatePosition(_plates); name = "WEIGHING GATE";
            if (_plates.Solved) return "The Weighing Gate is open - grab the <color=#FFB547>Power Gear</color> inside it.";
            where = InZone(target.Value);
        }
        return $"Find the ship's <color=#FFB547>Power Gear</color>: it's locked in the <b>Weighing Gate</b>{where}. Put the right weight on each pressure plate to open it.";
    }

    static Vector3 GatePosition(Component puzzle)
    {
        var gate = puzzle.GetComponentInChildren<PuzzleGate>(true);
        return gate != null ? gate.transform.position : puzzle.transform.position;
    }

    string InZone(Vector3 p)
    {
        if (_map == null) _map = GetComponent<ExplorationMap>();
        int zone = _map != null ? _map.ZoneAt(p) : ExplorationMap.Outside;
        return zone >= 1 && zone <= 15 ? $" in <b>Zone {zone}</b>" : "";
    }

    bool InShip(Vector3 world)
    {
        if (_ship == null) return false;
        Vector3 p = _ship.transform.InverseTransformPoint(world);
        return InBox(p, _ship.innerMin, _ship.innerMax) || (_ship.addEntryCorridor && InBox(p, _ship.corridorMin, _ship.corridorMax));
    }

    static bool InBox(Vector3 p, Vector3 min, Vector3 max)
    {
        const float pad = 0.05f;
        return p.x >= min.x - pad && p.x <= max.x + pad && p.y >= min.y - pad && p.y <= max.y + pad && p.z >= min.z - pad && p.z <= max.z + pad;
    }

    // ------------------------------------------------------------------ tips
    void UpdateTips()
    {
        // No tips while the tutorial runs: the ones that come up wait until it's finished.
        if (InTutorial) { _tipFade.Show(false); return; }

        if (_inv != null)
        {
            var eq = _inv.Equipped;
            if (eq != null && eq.id == "grenade")
                TipOnce("grenade", $"<b>GRENADES</b>  The dotted arc shows where it will land and the ring shows the blast - it turns red when a creature is inside. {UIKit.Key("LMB")} throw.");
            if (eq != null && eq.id == "blaster")
                TipOnce("blaster", $"<b>BLASTER</b>  {UIKit.Key("LMB")} fire. Every hit stuns a creature for a moment.");
            if (_inv.Canisters > 0)
                TipOnce("canister", $"Oxygen canisters don't need a hotbar slot. Press {KeyBindings.Hint(Bind.Canister)} when you need one (you can carry {_inv.maxCanisters}).");
            if (_inv.Has("ship_gear"))
                TipOnce("gear", $"You have the <color=#FFB547>Power Gear</color>! Follow the marker back to the ship and press {UIKit.Key("LMB")} on the socket on the back wall.");
        }
        if (_interactor != null && _interactor.HeldBody != null)
            TipOnce("holding", $"{UIKit.Key("RMB")} throw it   {UIKit.Key("LMB")} drop it   {KeyBindings.Hint(Bind.Turn)} turn it 45°");
        if (_oxygen != null && _oxygen.Normalized < 0.4f && !_oxygen.IsRefilling && _oxygen.BoostRemaining <= 0f)
            TipOnce("oxygen", $"Oxygen below 40%. Go back <color=#52CCFF>inside your ship</color> to refill, or press {KeyBindings.Hint(Bind.Canister)} to use a canister.");
        if (_stamina != null && _stamina.IsExhausted)
            TipOnce("breath", "Out of breath - stamina comes back once you stop sprinting.");
        if (_nv != null && _nv.IsFlat)
            TipOnce("nvflat", _nv.rechargeWhenOff
                ? $"Night vision is flat - it recharges while it's off. Each spare battery on the left wall of the ship's entrance is another full charge ({UIKit.Key("LMB")} to take one)."
                : $"Night vision is flat, and batteries don't charge back up. Each spare battery on the left wall of the ship's entrance is another full charge ({UIKit.Key("LMB")} to take one).");
        if (_night != null && _night.Progress > 0.55f)
            TipOnce("dark", $"The night is getting darker. Night vision {KeyBindings.Hint(Bind.NightVision)} lets you see further without your light.");

        if (_territories != null)
            foreach (var t in _territories)
                if (t != null && t.Contains(transform.position))
                {
                    TipOnce("territory", $"<color=#FF7A5C>DANGER ZONE</color>  Creatures live here and hunt by your flashlight: {KeyBindings.Hint(Bind.Flashlight)} off to hide, {KeyBindings.Hint(Bind.NightVision)} to see in the dark.");
                    break;
                }

        if (_monsters != null && _cam != null)
            foreach (var m in _monsters)
            {
                if (m == null || m.IsDead) continue;
                Vector3 to = m.transform.position - _cam.transform.position;
                if (to.magnitude > 2.2f || Vector3.Dot(to.normalized, _cam.transform.forward) < 0.6f) continue;
                switch (m.kind)
                {
                    case MonsterAI.Kind.Stalker:
                        TipOnce("stalker", "<color=#FF5750><b>STALKER</b></color>  Faster than walking, slower than sprinting. Loses you a few seconds after your light goes off. Four blaster hits or one close grenade.");
                        break;
                    case MonsterAI.Kind.Skitter:
                        TipOnce("skitter", "<color=#D8FF4D><b>SKITTERS</b></color>  Small, fast and in pairs. They bite and dart away, then come back. Weak - one blaster hit or any grenade.");
                        break;
                    case MonsterAI.Kind.Brute:
                        TipOnce("brute", "<color=#C77DFF><b>BRUTE</b></color>  Slow but tough, and it can sense you up close even in the dark. When it glows bright it's about to charge - sprint sideways!");
                        break;
                }
            }

        // Show queued tips one at a time.
        if (Time.time > _tipUntil && _tipQueue.Count > 0)
        {
            _tipText.text = _tipQueue.Dequeue();
            FitTip();
            _tipUntil = Time.time + 7f;
        }
        _tipFade.Show(Time.time < _tipUntil);
    }

    void TipOnce(string id, string text)
    {
        if (!TipsShown.Add(id)) return;
        ShowTip(text);
    }

    void ShowTip(string text) => _tipQueue.Enqueue(text);

    // ------------------------------------------------------------------ pointer arrow & marker
    void PointArrow(RectTransform target)
    {
        if (target == null) { _arrowFade.Show(false); return; }
        _arrowFade.Show(true);
        // Aim at the target from above-right (or above, for things at the bottom centre).
        Vector3[] c = new Vector3[4];
        target.GetWorldCorners(c);
        Vector3 centre = (c[0] + c[2]) * 0.5f;
        float scale = _canvasComp.scaleFactor;
        bool bottomCentre = centre.x > Screen.width * 0.3f && centre.x < Screen.width * 0.7f;
        Vector3 dir = bottomCentre ? new Vector3(0f, -1f, 0f) : new Vector3(-0.7f, -0.7f, 0f).normalized;
        float reach = (bottomCentre ? (c[2].y - c[0].y) * 0.5f : (c[2].x - c[0].x) * 0.45f) + 30f * scale;
        float bob = Mathf.Sin(Time.unscaledTime * 5f) * 10f * scale;
        _arrow.position = centre - dir * (reach + 50f * scale + bob);
        _arrow.localRotation = Quaternion.FromToRotation(Vector3.right, dir);
    }

    void UpdateMarker(Vector3? target, string name)
    {
        if (!showObjectiveMarker || target == null || _cam == null || (_inv != null && _inv.IsOpen)) { _markerFade.Show(false); return; }
        Vector3 world = target.Value + Vector3.up * 0.25f;
        Vector3 sp = _cam.WorldToScreenPoint(world);
        bool behind = sp.z < 0f;
        if (behind) { sp.x = Screen.width - sp.x; sp.y = Screen.height - sp.y; }
        float margin = 60f * _canvasComp.scaleFactor;
        bool off = behind || sp.x < margin || sp.x > Screen.width - margin || sp.y < margin || sp.y > Screen.height - margin;
        if (behind) sp.y = margin; // behind you: show it at the bottom edge
        sp.x = Mathf.Clamp(sp.x, margin, Screen.width - margin);
        sp.y = Mathf.Clamp(sp.y, margin, Screen.height - margin);
        _marker.position = new Vector3(sp.x, sp.y, 0f);
        float metres = Vector3.Distance(transform.position, target.Value) * metresPerUnit;
        _markerText.text = metres < 25f ? name : $"{name}\n<size=80%>{metres:0} m</size>";
        _markerFade.Show(metres > 6f);
        _marker.localScale = Vector3.one * (off ? 0.8f : 1f);
    }

    // ------------------------------------------------------------------ build
    void BuildUI()
    {
        _canvas = UIKit.Canvas("TutorialCanvas", 120);
        _canvasComp = _canvas.GetComponent<Canvas>();
        _group = _canvas.gameObject.AddComponent<CanvasGroup>();
        _group.interactable = false;
        _group.blocksRaycasts = false;

        // Card (top-left).
        _card = UIKit.Rect("Tutorial Card", _canvas, new Vector2(0f, 1f), new Vector2(40f, -40f), new Vector2(560f, 168f));
        _card.gameObject.AddComponent<CanvasGroup>();
        _cardFade = _card.gameObject.AddComponent<UIFade>();
        UIKit.Img(_card, UIKit.Rounded, UIKit.PanelFill, true);
        var edge = UIKit.Rect("Edge", _card); UIKit.Stretch(edge);
        _cardEdge = UIKit.Img(edge, UIKit.RoundedLine, UIKit.Edge, true);
        var bar = UIKit.Rect("Accent", _card, new Vector2(0f, 1f), new Vector2(22f, -24f), new Vector2(4f, 22f));
        UIKit.Img(bar, UIKit.Pill, UIKit.Accent, true, 8f);
        _cardHead = UIKit.Text(_card, "Head", "", 19f, UIKit.Accent, new Vector2(0f, 1f), new Vector2(36f, -22f), new Vector2(500f, 26f), TextAlignmentOptions.TopLeft, true);
        _cardHead.characterSpacing = 8f;
        _cardText = UIKit.Text(_card, "Text", "", 24f, UIKit.Ink, new Vector2(0f, 1f), new Vector2(24f, -56f), new Vector2(512f, 80f), TextAlignmentOptions.TopLeft);
        _cardText.textWrappingMode = TextWrappingModes.Normal;
        _cardText.lineSpacing = -6f;
        _cardFoot = UIKit.Text(_card, "Foot", "", 16f, UIKit.InkFaint, new Vector2(0f, 0f), new Vector2(24f, 12f), new Vector2(512f, 22f), TextAlignmentOptions.BottomLeft);
        var track = UIKit.Rect("Progress Track", _card);
        track.anchorMin = new Vector2(0f, 0f); track.anchorMax = new Vector2(1f, 0f);
        track.pivot = new Vector2(0.5f, 0f); track.sizeDelta = new Vector2(-40f, 3f); track.anchoredPosition = new Vector2(0f, 4f);
        UIKit.Img(track, null, new Color(1f, 1f, 1f, 0.08f));
        _progress = UIKit.Rect("Progress", track);
        _progress.anchorMin = Vector2.zero; _progress.anchorMax = new Vector2(0f, 1f);
        _progress.offsetMin = _progress.offsetMax = Vector2.zero;
        UIKit.Img(_progress, null, UIKit.Accent);
        _cardFade.Show(false, true);

        // Tip (under the card).
        _tip = UIKit.Rect("Tip", _canvas, new Vector2(0f, 1f), new Vector2(40f, -222f), new Vector2(560f, 104f));
        _tip.gameObject.AddComponent<CanvasGroup>();
        _tipFade = _tip.gameObject.AddComponent<UIFade>();
        _tipFade.speed = 4f;
        UIKit.Panel(_tip, new Color(0.03f, 0.05f, 0.07f, 0.85f), true, new Color(0.32f, 0.8f, 1f, 0.45f));
        UIKit.Text(_tip, "Label", "TIP", 16f, UIKit.Oxygen, new Vector2(0f, 1f), new Vector2(24f, -14f), new Vector2(80f, 22f), TextAlignmentOptions.TopLeft, true).characterSpacing = 8f;
        _tipText = UIKit.Text(_tip, "Text", "", 20f, UIKit.Ink, new Vector2(0f, 1f), new Vector2(24f, -38f), new Vector2(512f, 64f), TextAlignmentOptions.TopLeft);
        _tipText.textWrappingMode = TextWrappingModes.Normal;
        _tipText.lineSpacing = -6f;
        _tipFade.Show(false, true);

        // Pointer arrow.
        _arrow = UIKit.Rect("Pointer", _canvas, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(84f, 84f));
        _arrow.gameObject.AddComponent<CanvasGroup>();
        _arrowFade = _arrow.gameObject.AddComponent<UIFade>();
        var glow = UIKit.Rect("Glow", _arrow); UIKit.Stretch(glow, -24f);
        UIKit.Img(glow, UIKit.Glow, new Color(0f, 0f, 0f, 0.5f));
        _arrowImg = UIKit.Img(_arrow, UIKit.Arrow, UIKit.Accent);
        _arrowFade.Show(false, true);

        // Objective marker.
        _marker = UIKit.Rect("Objective Marker", _canvas, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f));
        _marker.gameObject.AddComponent<CanvasGroup>();
        _markerFade = _marker.gameObject.AddComponent<UIFade>();
        UIKit.Img(_marker, UIKit.Diamond, new Color(1f, 0.71f, 0.28f, 0.35f));
        var ring = UIKit.Rect("Outline", _marker); UIKit.Stretch(ring, -6f);
        UIKit.Img(ring, UIKit.DiamondLine, UIKit.Accent);
        _markerText = UIKit.Text(_marker, "Label", "", 18f, UIKit.Ink, new Vector2(0.5f, 0f), new Vector2(0f, -58f), new Vector2(240f, 48f), TextAlignmentOptions.Top, true);
        _markerText.characterSpacing = 4f;
        _markerText.lineSpacing = -10f;
        _markerFade.Show(false, true);
    }
}
