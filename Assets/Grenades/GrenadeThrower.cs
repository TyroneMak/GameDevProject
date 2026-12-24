using UnityEngine;
using UnityEngine.InputSystem;

public class GrenadeThrower : MonoBehaviour
{
    public string itemId = "grenade";
    public Camera aimCamera;

    [Header("Throw")]
    [Tooltip("Speed along the view direction (world units/s; the player is ~0.09 tall).")]
    public float throwSpeed = 3.2f;
    [Tooltip("Extra upward speed so the throw arcs.")]
    public float throwLift = 0.8f;
    [Tooltip("Spin given to the grenade (degrees/s).")]
    public float tumble = 720f;
    [Tooltip("Gravity on a thrown grenade compared with normal gravity. Below 1 = a slower arc that's easier to aim.")]
    public float gravityScale = 0.5f;

    [Header("Aim guide")]
    [Tooltip("While grenades are in your hand, show a dotted arc and a ring the size of the blast where it will land.")]
    public bool showAimGuide = true;
    public Color guideColor = new Color(1f, 0.71f, 0.28f, 0.9f);
    [Tooltip("Ring colour when a monster is inside the blast area.")]
    public Color guideHitColor = new Color(1f, 0.25f, 0.2f, 1f);

    [Header("Grenade")]
    [Tooltip("Seconds from release to explosion.")]
    public float fuseSeconds = 1.6f;
    [Tooltip("World size of a grenade.")]
    public float grenadeSize = 0.012f;
    [Tooltip("Anything inside this (world units) takes damage.")]
    public float blastRadius = 0.35f;
    [Tooltip("Inside this the monster takes the full Max Damage (enough to kill it).")]
    public float killRadius = 0.15f;
    [Tooltip("Damage at the centre (the monster has 100 HP).")]
    public float maxDamage = 150f;
    [Tooltip("Damage at the edge of the blast.")]
    public float minDamage = 25f;
    [Tooltip("Explode at once when it hits, or rolls next to, a live monster.")]
    public bool detonateNearMonster = true;
    [Tooltip("Damage to you when caught in your own blast (0 = your grenades can't hurt you).")]
    public float playerDamage = 0f;

    [Header("Look (empty = built-in materials)")]
    public Material bodyMaterial;
    public Material metalMaterial;
    public Material glowMaterial;
    public Material gloveMaterial;
    public Material sleeveMaterial;

    [Header("In hand (camera-local units)")]
    public Vector3 viewOffset = new Vector3(0.2f, -0.13f, 0.7f);
    public float heldSize = 0.045f;

    [Header("Animation (seconds)")]
    public float windUpTime = 0.22f;
    public float swingTime = 0.09f;
    public float followTime = 0.16f;
    public float drawTime = 0.25f;

    enum Phase { Idle, WindUp, Swing, Follow, Draw }

    Inventory _inv;
    ObjectInteractor _interactor;
    PlayerHealth _health;
    CharacterController _cc;
    Collider[] _own;
    Transform _arm, _held, _pin;
    Vector3 _pinRest;
    Phase _phase = Phase.Idle;
    float _phaseT;

    // Arm poses, as offsets from viewOffset (position) and a local rotation.
    static readonly Vector3 WindUpPos = new Vector3(-0.03f, 0.1f, -0.2f), WindUpRot = new Vector3(-40f, 12f, -20f);
    static readonly Vector3 ReleasePos = new Vector3(-0.15f, 0.08f, 0.2f), ReleaseRot = new Vector3(40f, -12f, 12f);
    static readonly Vector3 FollowPos = new Vector3(-0.24f, -0.26f, 0.05f), FollowRot = new Vector3(65f, -20f, 20f);
    static readonly Vector3 LoweredPos = new Vector3(0.05f, -0.28f, -0.1f), LoweredRot = new Vector3(20f, 0f, 0f);
    static readonly Vector3 IdleRot = new Vector3(-4f, -8f, 0f);

    public int Count => _inv != null ? _inv.CountOf(itemId) : 0;
    public bool IsThrowing => _phase != Phase.Idle && _phase != Phase.Draw;

    void Awake()
    {
        _inv = GetComponent<Inventory>();
        _interactor = GetComponent<ObjectInteractor>();
        _health = GetComponent<PlayerHealth>();
        _cc = GetComponent<CharacterController>();
        if (aimCamera == null) aimCamera = GetComponentInChildren<Camera>();
        _own = GetComponentsInChildren<Collider>(true);
        BuildArm();
        BuildGuide();
    }

    void BuildArm()
    {
        _arm = new GameObject("Grenade Arm (held)").transform;
        _arm.SetParent(PlayerView.ViewModelRoot(aimCamera), false);

        var glove = gloveMaterial != null ? gloveMaterial : MakeLit("Glove", new Color(0.2f, 0.21f, 0.24f), 0.35f);
        var sleeve = sleeveMaterial != null ? sleeveMaterial : MakeLit("Sleeve", new Color(0.72f, 0.74f, 0.78f), 0.3f);

        // Forearm reaching back towards the elbow (down, right and towards the camera), glove at the hand.
        Vector3 toElbow = new Vector3(0.5f, -0.66f, -0.56f).normalized * 0.34f;
        var fore = Part(PrimitiveType.Capsule, "Forearm", sleeve);
        fore.localPosition = toElbow * 0.55f;
        fore.localRotation = Quaternion.FromToRotation(Vector3.up, toElbow);
        fore.localScale = new Vector3(0.05f, toElbow.magnitude * 0.55f, 0.05f);
        var hand = Part(PrimitiveType.Sphere, "Glove", glove);
        hand.localPosition = new Vector3(0f, -0.012f, 0f);
        hand.localScale = new Vector3(0.058f, 0.046f, 0.062f);

        _held = new GameObject("Held Grenade").transform;
        _held.SetParent(_arm, false);
        _held.localPosition = new Vector3(-0.004f, heldSize * 0.55f, 0.006f);
        _held.localRotation = Quaternion.Euler(0f, 90f, 0f); // lever towards the palm, pin ring facing you
        GrenadeModel.Create(_held, heldSize, out _pin, bodyMaterial, metalMaterial, glowMaterial);
        _pinRest = _pin.localPosition;

        SetPose(Vector3.zero, IdleRot);
        _arm.gameObject.SetActive(false);
    }

    bool Equipped => _inv != null && _inv.Equipped != null && _inv.Equipped.id == itemId;

    void Update()
    {
        bool equipped = Equipped;
        // Put away before the release: nothing is thrown. Right after a release the follow-through still finishes.
        if (!equipped && _phase != Phase.Follow)
        {
            if (_phase != Phase.Idle) { _phase = Phase.Idle; ResetHeld(); }
            if (_arm.gameObject.activeSelf) _arm.gameObject.SetActive(false);
            UpdateGuide(false);
            return;
        }

        // Equipped but none left (e.g. put in the hotbar by hand in the Inspector): clear it out.
        if (equipped && _phase == Phase.Idle && Count <= 0) { RunOut(); UpdateGuide(false); return; }

        if (!_arm.gameObject.activeSelf) { _arm.gameObject.SetActive(true); ResetHeld(); }
        Animate();

        // left click drops the held object, picks something up or drags instead
        bool holdingObject = _interactor != null && (_interactor.HeldBody != null || _interactor.DraggedBody != null || _interactor.ClickUsedThisFrame);
        bool dead = _health != null && _health.IsDead;
        bool canThrow = equipped && Count > 0 && !_inv.IsOpen && !PauseMenu.IsPaused && !holdingObject && !dead;
        UpdateGuide(showAimGuide && canThrow && (_phase == Phase.Idle || _phase == Phase.Draw || _phase == Phase.WindUp));

        if (_phase != Phase.Idle || !canThrow) return;
        var mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame) StartThrow();
    }

    // ------------------------------------------------------------------ aim guide
    LineRenderer _arc, _ring;
    readonly Vector3[] _pts = new Vector3[120];
    static readonly RaycastHit[] Hits = new RaycastHit[16];
    static readonly Collider[] Near = new Collider[16];
    const int RingPoints = 48;

    void BuildGuide()
    {
        var root = new GameObject("Grenade Aim Guide").transform;
        _arc = NewLine(root, "Arc", DotMaterial(), 0.007f);
        _arc.textureMode = LineTextureMode.Tile;
        _arc.textureScale = new Vector2(1f / 0.04f, 1f); // a dot every 0.04 units
        _ring = NewLine(root, "Landing Ring", PlainMaterial(), 0.005f);
        _ring.loop = true;
        _ring.positionCount = RingPoints;
        UpdateGuide(false);
    }

    static LineRenderer NewLine(Transform parent, string name, Material m, float width)
    {
        var go = new GameObject(name, typeof(LineRenderer));
        go.transform.SetParent(parent, false);
        var lr = go.GetComponent<LineRenderer>();
        lr.sharedMaterial = m;
        lr.useWorldSpace = true;
        lr.widthMultiplier = width;
        lr.numCapVertices = 2;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.alignment = LineAlignment.View;
        return lr;
    }

    void UpdateGuide(bool show)
    {
        if (_arc == null) return;
        if (!show)
        {
            if (_arc.enabled) { _arc.enabled = false; _ring.enabled = false; }
            return;
        }

        // Step the same flight the real grenade will take (same speed, lift, carry and gravity).
        var cam = aimCamera.transform;
        float r = grenadeSize * 0.5f;
        Vector3 p = SpawnPoint(r);
        Vector3 v = cam.forward * throwSpeed + Vector3.up * throwLift + (_cc != null ? _cc.velocity : Vector3.zero);
        Vector3 g = Physics.gravity * gravityScale;
        const float step = 1f / 60f;
        int n = 0;
        _pts[n++] = p;
        bool landed = false;
        Vector3 landPoint = p, landNormal = Vector3.up;
        float t = 0f;
        while (n < _pts.Length)
        {
            Vector3 next = p + v * step + 0.5f * step * step * g;
            v += g * step;
            t += step;
            if (CastNearest(p, next, r, out var hit))
            {
                landPoint = hit.point; landNormal = hit.normal;
                _pts[n++] = hit.point + hit.normal * r;
                landed = true;
                break;
            }
            _pts[n++] = next;
            p = next;
            if (t >= fuseSeconds) { landPoint = next; landed = true; break; } // goes off in the air
        }

        // Don't draw the part right in front of the lens (it smears into a thick band at this scale).
        int first = 0;
        while (first < n - 2 && (_pts[first] - cam.position).sqrMagnitude < 0.2f * 0.2f) first++;
        _arc.enabled = true;
        _arc.positionCount = n - first;
        for (int i = first; i < n; i++) _arc.SetPosition(i - first, _pts[i]);

        // Hitting a wall or a rock face: the grenade drops down it, so show the ring on the ground below.
        if (landed && landNormal.y < 0.6f)
        {
            Vector3 from = landPoint + landNormal * (r * 2f);
            if (Physics.Raycast(from, Vector3.down, out var ground, 1.5f, ~0, QueryTriggerInteraction.Ignore) && ground.normal.y > 0.6f)
            {
                landPoint = ground.point;
                landNormal = ground.normal;
            }
            else landNormal = Vector3.up;
        }

        _ring.enabled = landed;
        if (!landed) { _arc.startColor = _arc.endColor = guideColor; return; }
        bool monster = MonsterInBlast(landPoint);
        Color c = monster ? guideHitColor : guideColor;
        _arc.startColor = new Color(c.r, c.g, c.b, c.a * 0.35f);
        _arc.endColor = c;
        _ring.startColor = _ring.endColor = c;
        Vector3 a = Vector3.Cross(landNormal, Vector3.forward);
        if (a.sqrMagnitude < 0.01f) a = Vector3.Cross(landNormal, Vector3.right);
        a.Normalize();
        Vector3 b = Vector3.Cross(landNormal, a);
        Vector3 centre = landPoint + landNormal * 0.004f;
        for (int i = 0; i < RingPoints; i++)
        {
            float ang = i / (float)RingPoints * Mathf.PI * 2f;
            _ring.SetPosition(i, centre + (a * Mathf.Cos(ang) + b * Mathf.Sin(ang)) * blastRadius);
        }
    }

    bool CastNearest(Vector3 from, Vector3 to, float radius, out RaycastHit best)
    {
        best = default;
        Vector3 d = to - from;
        float len = d.magnitude;
        if (len < 1e-6f) return false;
        int count = Physics.SphereCastNonAlloc(from, radius, d / len, Hits, len, ~0, QueryTriggerInteraction.Ignore);
        float bestDist = float.MaxValue;
        bool found = false;
        for (int i = 0; i < count; i++)
        {
            var h = Hits[i];
            if (h.distance <= 0f || System.Array.IndexOf(_own, h.collider) >= 0) continue;
            if (_interactor != null && _interactor.HeldBody != null && h.rigidbody == _interactor.HeldBody) continue;
            if (h.distance < bestDist) { bestDist = h.distance; best = h; found = true; }
        }
        return found;
    }

    bool MonsterInBlast(Vector3 point)
    {
        int n = Physics.OverlapSphereNonAlloc(point, blastRadius, Near, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < n; i++)
        {
            var m = Near[i].GetComponentInParent<MonsterAI>();
            if (m != null && !m.IsDead) return true;
        }
        return false;
    }

    static Material _dotMat, _plainMat;

    static Shader GuideShader()
    {
        var s = Shader.Find("Sprites/Default");
        return s != null ? s : Shader.Find("Universal Render Pipeline/Unlit");
    }

    static Material DotMaterial()
    {
        if (_dotMat != null) return _dotMat;
        const int w = 32, h = 32;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(8f, 16f));
                px[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(7.5f - d) * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply(true, true);
        _dotMat = new Material(GuideShader()) { name = "Grenade Aim Dots", mainTexture = tex };
        return _dotMat;
    }

    static Material PlainMaterial()
    {
        if (_plainMat == null) _plainMat = new Material(GuideShader()) { name = "Grenade Aim Ring" };
        return _plainMat;
    }

    void StartThrow()
    {
        _phase = Phase.WindUp;
        _phaseT = 0f;
    }

    void Animate()
    {
        _phaseT += Time.deltaTime;
        switch (_phase)
        {
            case Phase.Idle:
                SetPose(Vector3.zero, IdleRot);
                break;
            case Phase.WindUp:
            {
                float k = Smooth(_phaseT / windUpTime);
                SetPose(Vector3.Lerp(Vector3.zero, WindUpPos, k), Vector3.Lerp(IdleRot, WindUpRot, k));
                // Pull the pin in the first half of the wind-up.
                float pin = Mathf.Clamp01(_phaseT / (windUpTime * 0.5f));
                _pin.localPosition = _pinRest + new Vector3(-heldSize * 0.6f, heldSize * 0.3f, 0f) * pin;
                _pin.gameObject.SetActive(pin < 1f);
                if (_phaseT >= windUpTime) Next(Phase.Swing);
                break;
            }
            case Phase.Swing:
            {
                float k = Mathf.Clamp01(_phaseT / swingTime);
                k *= k; // accelerates into the release
                SetPose(Vector3.Lerp(WindUpPos, ReleasePos, k), Vector3.Lerp(WindUpRot, ReleaseRot, k));
                if (_phaseT >= swingTime) { Release(); Next(Phase.Follow); }
                break;
            }
            case Phase.Follow:
            {
                float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(_phaseT / followTime), 2f);
                SetPose(Vector3.Lerp(ReleasePos, FollowPos, k), Vector3.Lerp(ReleaseRot, FollowRot, k));
                if (_phaseT >= followTime)
                {
                    if (Count > 0 && Equipped) { ResetHeld(); Next(Phase.Draw); }
                    else if (Count <= 0) { Next(Phase.Idle); RunOut(); }
                    else Next(Phase.Idle);
                }
                break;
            }
            case Phase.Draw:
            {
                float k = Smooth(_phaseT / drawTime);
                SetPose(Vector3.Lerp(LoweredPos, Vector3.zero, k), Vector3.Lerp(LoweredRot, IdleRot, k));
                if (_phaseT >= drawTime) Next(Phase.Idle);
                break;
            }
        }
    }

    void Next(Phase p) { _phase = p; _phaseT = 0f; }

    void SetPose(Vector3 offset, Vector3 euler)
    {
        _arm.localPosition = viewOffset + offset;
        _arm.localRotation = Quaternion.Euler(euler);
    }

    void ResetHeld()
    {
        _held.gameObject.SetActive(true);
        _pin.gameObject.SetActive(true);
        _pin.localPosition = _pinRest;
    }

    void Release()
    {
        if (_inv == null || !_inv.UseOne(itemId, removeWhenEmpty: false)) return;
        _held.gameObject.SetActive(false);

        var cam = aimCamera.transform;
        float r = grenadeSize * 0.5f;
        Vector3 spawn = SpawnPoint(r);

        var go = new GameObject("Grenade (thrown)");
        go.transform.SetPositionAndRotation(spawn, cam.rotation);
        GrenadeModel.Create(go.transform, grenadeSize, out var pinOut, bodyMaterial, metalMaterial, glowMaterial);
        pinOut.gameObject.SetActive(false); // the pin stayed in your hand
        var col = go.AddComponent<SphereCollider>();
        col.radius = r;
        col.contactOffset = Mathf.Min(0.002f, r * 0.25f);
        col.sharedMaterial = BounceMaterial();
        foreach (var c in _own) if (c != null) Physics.IgnoreCollision(col, c);

        var rb = go.AddComponent<Rigidbody>();
        rb.useGravity = false; // the Grenade applies its own (lighter) gravity, matching the aim guide
        rb.mass = 0.05f;
        rb.linearDamping = 0.05f;
        rb.angularDamping = 1.5f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        Vector3 carry = _cc != null ? _cc.velocity : Vector3.zero;
        rb.linearVelocity = cam.forward * throwSpeed + Vector3.up * throwLift + carry;
        rb.angularVelocity = cam.right * (tumble * Mathf.Deg2Rad);

        var g = go.AddComponent<Grenade>();
        g.fuseSeconds = fuseSeconds;
        g.blastRadius = blastRadius;
        g.killRadius = killRadius;
        g.maxDamage = maxDamage;
        g.minDamage = minDamage;
        g.detonateNearMonster = detonateNearMonster;
        g.playerDamage = playerDamage;
        g.gravityScale = gravityScale;
    }

    // Where a grenade leaves your hand: at the hand, but never on the far side of a wall right in front of you.
    Vector3 SpawnPoint(float r)
    {
        Vector3 from = aimCamera.transform.position, spawn = _held.position;
        Vector3 dir = spawn - from;
        float dist = dir.magnitude;
        if (dist <= 1e-5f) return spawn;
        dir /= dist;
        int count = Physics.SphereCastNonAlloc(from, r, dir, Hits, dist, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var h = Hits[i];
            if (System.Array.IndexOf(_own, h.collider) < 0 && h.distance < dist)
                spawn = from + dir * Mathf.Max(0f, h.distance - r);
        }
        return spawn;
    }

    void RunOut()
    {
        _inv.RemoveFromHotbar(itemId);
        _inv.Notify("Out of grenades - find more");
        _arm.gameObject.SetActive(false);
    }

    static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

    Transform Part(PrimitiveType type, string name, Material m)
    {
        var p = GameObject.CreatePrimitive(type);
        p.name = name;
        DestroyImmediate(p.GetComponent<Collider>());
        p.transform.SetParent(_arm, false);
        var rend = p.GetComponent<Renderer>();
        rend.sharedMaterial = m;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return p.transform;
    }

    static Material MakeLit(string name, Color c, float smooth)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smooth);
        return m;
    }

    static PhysicsMaterial _bounce;
    static PhysicsMaterial BounceMaterial()
    {
        if (_bounce == null)
            _bounce = new PhysicsMaterial("Grenade")
            {
                bounciness = 0.3f, dynamicFriction = 0.5f, staticFriction = 0.6f,
                bounceCombine = PhysicsMaterialCombine.Average, frictionCombine = PhysicsMaterialCombine.Average
            };
        return _bounce;
    }
}
