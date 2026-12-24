using System;
using System.Collections.Generic;
using StarterAssets;
using UnityEngine;

// Soft-soil footprints behind the player. One print is stamped every stride of ground covered, left and
// right in turn, only while walking on the outdoor ground blocks. FootstepAudio listens to StepTaken, which
// fires on every few prints so the sound lands on a real print.
[DisallowMultipleComponent]
public class Footprints : MonoBehaviour
{
    [Header("Look")]
    public Material printMaterial;
    [Tooltip("Multiplies the print colour (alpha is the overall strength).")]
    public Color tint = Color.white;
    [Tooltip("Size of one print quad (width, length) in world units; the foot inside is about 58% of the length " +
             "(a foot of 0.032 x 0.014, bigger than life so it can be seen from eye height at 0.09). Keep in step with the Quad size in FootprintBuilder.")]
    public Vector2 printSize = new Vector2(0.0275f, 0.055f);
    [Tooltip("How far the quad floats above the ground collider. The ground mesh sits 0.0004 higher than its collider, so this clears it by 0.0006.")]
    public float lift = 0.001f;

    [Header("Pool")]
    public int maxPrints = 80;
    [Tooltip("Seconds until a print is gone.")]
    public float life = 25f;
    [Tooltip("Seconds of fading at the end of the life.")]
    public float fadeOut = 6f;
    public float fadeIn = 0.12f;

    [Header("Stride (ground covered between one print and the next, world units)")]
    [Tooltip("Walking is about 0.64 units/s and sprinting about 0.96. The prints are drawn bigger than life so they show up from eye height, " +
             "and a natural step is about 2.8 foot lengths, so 0.09 for walking and 0.125 for sprinting.")]
    public float walkStride = 0.09f;
    public float sprintStride = 0.125f;
    [Range(0.3f, 1f)] public float crouchStrideScale = 0.72f;
    [Header("Step sounds")]
    [Tooltip("A step sound is played on every Nth print. At 0.64 units/s a print every 0.09 is 7 a second, far too fast to hear as steps, " +
             "so walking sounds every 3rd print (about 2.4 a second) and sprinting every 2nd (about 3.8 a second).")]
    [Range(1, 6)] public int soundEveryWalking = 3;
    [Range(1, 6)] public int soundEverySprinting = 2;
    [Tooltip("Share of a stride that counts as already walked when you start moving, so the first step comes quickly.")]
    [Range(0f, 0.9f)] public float firstStepFraction = 0.55f;
    [Tooltip("Slower than this (units/s) counts as standing still.")]
    public float minSpeed = 0.08f;
    [Tooltip("A jump of more than this in one frame is a teleport, not walking.")]
    public float maxFrameDistance = 0.5f;

    [Header("Foot placement")]
    [Tooltip("How far each foot sits to the side of the walking line.")]
    public float sideOffset = 0.011f;
    [Tooltip("Degrees the toes point outward.")]
    public float toeOut = 7f;
    public float yawJitter = 4f;
    public float positionJitter = 0.0012f;
    [Range(0.3f, 1f)] public float crouchPrintScale = 0.9f;

    [Header("Ground")]
    [Tooltip("Only colliders on objects with this name prefix, directly under the root below, take prints.")]
    public string groundBlockPrefix = "Alien Ground Block";
    public string groundRootName = "Alien Ground";
    public float probeUp = 0.05f;
    public float probeDown = 0.08f;
    [Range(0.5f, 1f)] public float minNormalY = 0.85f;

    // Raised on the prints that also get a footstep sound (position, crouching, sprint 0..1).
    public event Action<Vector3, bool, float> StepTaken;

    public int LivePrints
    {
        get
        {
            int n = 0;
            for (int i = 0; i < _count; i++) if (_live[i]) n++;
            return n;
        }
    }

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    Transform _root;
    Mesh _mesh;
    Transform[] _t;
    MeshRenderer[] _r;
    float[] _birth;
    float[] _alpha;
    bool[] _live;
    int _count, _next;
    MaterialPropertyBlock _mpb;
    readonly RaycastHit[] _hits = new RaycastHit[8];
    readonly Collider[] _overlap = new Collider[8];
    readonly Dictionary<Collider, bool> _groundCache = new Dictionary<Collider, bool>();
    readonly Dictionary<Collider, bool> _plateCache = new Dictionary<Collider, bool>();

    ThirdPersonController _tpc;
    StarterAssetsInputs _input;
    PlayerCrouch _crouch;

    Vector3 _last, _dir;
    bool _hasLast, _hasDir, _moving, _left;
    float _acc, _speed, _airTime;
    int _sinceSound;

    void Awake()
    {
        _tpc = GetComponent<ThirdPersonController>();
        _input = GetComponent<StarterAssetsInputs>();
        _crouch = GetComponent<PlayerCrouch>();
        if (printMaterial == null) Debug.LogWarning("Footprints: no print material assigned, so no prints will appear.", this);
    }

    void OnDestroy()
    {
        Clear();
    }

    public void Clear()
    {
        if (_root != null)
        {
            if (Application.isPlaying) Destroy(_root.gameObject);
            else DestroyImmediate(_root.gameObject);
        }
        if (_mesh != null)
        {
            if (Application.isPlaying) Destroy(_mesh);
            else DestroyImmediate(_mesh);
        }
        _root = null; _mesh = null;
        _t = null; _r = null; _birth = null; _alpha = null; _live = null;
        _count = 0; _next = 0;
    }

    void LateUpdate()
    {
        if (Time.timeScale <= 0f || Time.deltaTime <= 0f) return; // paused: nothing ages, nothing steps
        FadePrints();
        if (_tpc == null) return;
        Walk(Time.deltaTime);
    }

    void Walk(float dt)
    {
        Vector3 pos = transform.position;
        if (!_hasLast) { _last = pos; _hasLast = true; return; }
        Vector3 d = pos - _last;
        _last = pos;
        d.y = 0f;
        float dist = d.magnitude;

        bool paused = PauseMenu.IsPaused;
        bool alive = _tpc.enabled;
        bool climbing = _tpc.ExternalControl;
        bool hasInput = _input == null || _input.move != Vector2.zero;

        if (!alive || paused) { _moving = false; _speed = 0f; return; }
        if (climbing || !_tpc.Grounded)
        {
            // In the air or on the ladder: no steps, and the distance doesn't count. A very short hop
            // over a bump keeps the rhythm; a real jump starts it again on landing.
            _airTime += dt;
            if (_airTime > 0.1f) { _moving = false; _speed = 0f; }
            return;
        }

        if (dist > maxFrameDistance) { _moving = false; return; } // teleport or respawn

        float speed = dist / dt;
        if (!hasInput || speed < minSpeed)
        {
            _moving = false;
            _speed = Mathf.Lerp(_speed, 0f, 1f - Mathf.Exp(-12f * dt));
            _airTime = 0f;
            return;
        }

        _speed = _moving ? Mathf.Lerp(_speed, speed, 1f - Mathf.Exp(-8f * dt)) : speed;
        Vector3 now = d / dist;
        if (!_hasDir || !_moving) _dir = now;
        else
        {
            _dir = Vector3.Slerp(_dir, now, 1f - Mathf.Exp(-14f * dt));
            _dir.y = 0f;
            if (_dir.sqrMagnitude < 1e-6f) _dir = now; else _dir.Normalize();
        }
        _hasDir = true;

        bool crouching = _crouch != null && _crouch.IsCrouching;
        float sprint01 = Sprint01();
        float stride = Mathf.Lerp(walkStride, sprintStride, sprint01) * (crouching ? crouchStrideScale : 1f);
        stride = Mathf.Max(0.02f, stride);

        if (!_moving)
        {
            // First frame of walking, or the first one after landing: count part of a stride already.
            _acc = stride * firstStepFraction;
            if (_airTime > 0.2f) _acc = Mathf.Max(_acc, stride * 0.85f);
            _sinceSound = 99; // the first step on the ground always sounds
            _moving = true;
        }
        _airTime = 0f;

        _acc += dist;
        int guard = 0;
        while (_acc >= stride && guard++ < 3)
        {
            _acc -= stride;
            // The step really happened _acc ago along this frame's path.
            Vector3 at = pos - d * Mathf.Clamp01(_acc / dist);
            Step(at, _dir, crouching, sprint01);
        }
        if (_acc >= stride) _acc = 0f;
    }

    float Sprint01()
    {
        float mult = Mathf.Max(0.05f, _tpc.SpeedMultiplier);
        float s = _speed / mult;
        return Mathf.InverseLerp(_tpc.MoveSpeed * 1.12f, _tpc.SprintSpeed * 0.95f, s);
    }

    void Step(Vector3 at, Vector3 dir, bool crouching, float sprint01)
    {
        _left = !_left;
        if (!Stamp(at, dir, _left, crouching ? crouchPrintScale : 1f)) { _sinceSound = 99; return; }
        int every = !crouching && sprint01 > 0.5f ? soundEverySprinting : soundEveryWalking;
        if (++_sinceSound < every) return;
        _sinceSound = 0;
        if (StepTaken != null) StepTaken(at, crouching, sprint01);
    }

    // Stamps one print. position is on the walking line (the body), direction is the way you are going.
    // Returns false when there is no outdoor ground right below, so nothing was placed.
    public bool Stamp(Vector3 position, Vector3 direction, bool leftFoot, float sizeScale = 1f)
    {
        if (printMaterial == null) return false;
        direction.y = 0f;
        if (direction.sqrMagnitude < 1e-6f) return false;
        direction.Normalize();

        Vector3 side = new Vector3(direction.z, 0f, -direction.x); // to the right of the walking direction
        Vector3 foot = position + side * ((leftFoot ? -sideOffset : sideOffset) * sizeScale);
        foot += direction * UnityEngine.Random.Range(-positionJitter, positionJitter);
        foot += side * UnityEngine.Random.Range(-positionJitter, positionJitter);

        RaycastHit hit;
        if (!FindGround(foot, out hit)) return false;

        Vector3 n = hit.normal;
        Vector3 fwd = Vector3.ProjectOnPlane(direction, n);
        if (fwd.sqrMagnitude < 1e-6f) return false;
        fwd.Normalize();
        float yaw = (leftFoot ? -toeOut : toeOut) + UnityEngine.Random.Range(-yawJitter, yawJitter);
        Quaternion rot = Quaternion.AngleAxis(yaw, n) * Quaternion.LookRotation(fwd, n);

        int i = TakeSlot();
        if (i < 0) return false;
        Transform t = _t[i];
        t.SetPositionAndRotation(hit.point + n * lift, rot);
        t.localScale = new Vector3(leftFoot ? -sizeScale : sizeScale, 1f, sizeScale); // the left foot is the mirror image
        _birth[i] = Time.time;
        _alpha[i] = -1f;
        _live[i] = true;
        SetAlpha(i, fadeIn > 0f && Application.isPlaying ? 0f : 1f);
        _r[i].enabled = true;
        return true;
    }

    bool FindGround(Vector3 p, out RaycastHit best)
    {
        best = default(RaycastHit);
        Vector3 origin = p + Vector3.up * probeUp;
        int n = Physics.RaycastNonAlloc(origin, Vector3.down, _hits, probeUp + probeDown, ~0, QueryTriggerInteraction.Ignore);
        float nearest = float.MaxValue;
        bool found = false;
        for (int i = 0; i < n; i++)
        {
            RaycastHit h = _hits[i];
            if (h.collider == null || h.collider.transform.IsChildOf(transform)) continue; // not our own body
            if (h.distance < nearest) { nearest = h.distance; best = h; found = true; }
        }
        // The first thing under the foot decides: a rock, a puzzle block or the ship floor means no print.
        if (!found) return false;
        if (best.normal.y < minNormalY) return false;
        if (!IsOutdoorGround(best.collider)) return false;
        return !OnPressurePlate(best.point);
    }

    // The pressure plates have no solid collider of their own (boxes slide over them), only a trigger above
    // the plate, so the ray goes through to the ground underneath. Look for that trigger.
    bool OnPressurePlate(Vector3 groundPoint)
    {
        int n = Physics.OverlapSphereNonAlloc(groundPoint + Vector3.up * 0.01f, 0.004f, _overlap, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < n; i++)
        {
            Collider c = _overlap[i];
            if (c == null || !c.isTrigger) continue;
            bool plate;
            if (!_plateCache.TryGetValue(c, out plate))
            {
                plate = c.GetComponentInParent<PressurePlate>() != null;
                _plateCache[c] = plate;
            }
            if (plate) return true;
        }
        return false;
    }

    bool IsOutdoorGround(Collider c)
    {
        bool ok;
        if (_groundCache.TryGetValue(c, out ok)) return ok;
        Transform t = c.transform;
        ok = t.name.StartsWith(groundBlockPrefix, StringComparison.Ordinal)
             && t.parent != null && t.parent.name == groundRootName;
        _groundCache[c] = ok;
        return ok;
    }

    int TakeSlot()
    {
        if (maxPrints < 1) return -1;
        if (_root == null) Init();
        int i = _next;
        if (i >= _count) { Create(i); _count = i + 1; }
        _next = (i + 1) % maxPrints;
        return i;
    }

    void Init()
    {
        var go = new GameObject("Footprints (pool)");
        _root = go.transform;
        _mpb = new MaterialPropertyBlock();
        _t = new Transform[maxPrints];
        _r = new MeshRenderer[maxPrints];
        _birth = new float[maxPrints];
        _alpha = new float[maxPrints];
        _live = new bool[maxPrints];
        _count = 0; _next = 0;

        // One quad lying flat, +Y up, texture V pointing the way the toes point.
        float hx = printSize.x * 0.5f, hz = printSize.y * 0.5f;
        _mesh = new Mesh { name = "Footprint Quad" };
        _mesh.vertices = new[] { new Vector3(-hx, 0f, -hz), new Vector3(-hx, 0f, hz), new Vector3(hx, 0f, hz), new Vector3(hx, 0f, -hz) };
        _mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
        _mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
        var tan = new Vector4(1f, 0f, 0f, -1f);
        _mesh.tangents = new[] { tan, tan, tan, tan };
        _mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        _mesh.RecalculateBounds();
    }

    void Create(int i)
    {
        var go = new GameObject("Footprint");
        go.transform.SetParent(_root, false);
        go.AddComponent<MeshFilter>().sharedMesh = _mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = printMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = true;
        r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        r.enabled = false;
        _t[i] = go.transform;
        _r[i] = r;
    }

    void FadePrints()
    {
        float now = Time.time;
        for (int i = 0; i < _count; i++)
        {
            if (!_live[i]) continue;
            float age = now - _birth[i];
            if (age >= life) { _live[i] = false; _r[i].enabled = false; continue; }
            float a = 1f;
            if (age < fadeIn) a = Mathf.SmoothStep(0f, 1f, age / fadeIn);
            else if (age > life - fadeOut) a = Mathf.SmoothStep(0f, 1f, (life - age) / fadeOut);
            if (Mathf.Abs(a - _alpha[i]) > 0.004f) SetAlpha(i, a);
        }
    }

    void SetAlpha(int i, float a)
    {
        _alpha[i] = a;
        _mpb.SetColor(BaseColorId, new Color(tint.r, tint.g, tint.b, tint.a * a));
        _r[i].SetPropertyBlock(_mpb);
    }
}
