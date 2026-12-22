using StarterAssets;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class ShipLadder : MonoBehaviour
{
    [Tooltip("Height of the platform's top above this object (world units; the player is 0.09 tall).")]
    public float height = 0.135f;
    [Tooltip("Distance in front of the ladder (local +Z) where the player is held while climbing.")]
    public float standOff = 0.034f;
    [Tooltip("How far behind the ladder (local -Z, onto the platform) the player steps off at the top.")]
    public float exitDistance = 0.045f;
    [Tooltip("Climbing speed in world units per second.")]
    public float climbSpeed = 0.11f;
    [Tooltip("How directly you must push toward (or away from) the ladder to grab it. 1 = straight at it.")]
    [Range(0f, 1f)] public float grabThreshold = 0.55f;
    [Tooltip("Shown once per session, the first time the player reaches a ladder.")]
    public string hint = "Ladder: walk into it to climb. W up, S down, Space to let go.";

    enum State { Free, Climbing, StepOffTop, StepOnTop }

    const float StepDuration = 0.3f;
    const float StepLift = 0.012f;   // clear the platform edge while stepping over it

    State _state;
    ThirdPersonController _tpc;
    CharacterController _cc;
    StarterAssetsInputs _input;
    Transform _cam;
    BoxCollider _zone;
    float _stepT;
    Vector3 _stepFrom;
    static bool _hintShown;

    public bool IsClimbing => _state != State.Free;

    void Awake()
    {
        _zone = GetComponent<BoxCollider>();
        _zone.isTrigger = true;
    }

    void FindPlayer()
    {
        _tpc = FindFirstObjectByType<ThirdPersonController>();
        if (_tpc == null) return;
        _cc = _tpc.GetComponent<CharacterController>();
        _input = _tpc.GetComponent<StarterAssetsInputs>();
        var cam = Camera.main;
        _cam = cam != null ? cam.transform : null;
    }

    void OnDisable()
    {
        if (_state != State.Free) Release();
    }

    void Update()
    {
        if (_tpc == null) { FindPlayer(); if (_tpc == null || _cc == null || _input == null) return; }
        if (Time.deltaTime <= 0f) return; // paused

        Vector3 p = transform.InverseTransformPoint(_tpc.transform.position);
        bool usable = _tpc.enabled && _cc.enabled && _tpc.gameObject.activeInHierarchy;

        switch (_state)
        {
            case State.Free:
                if (!usable || !InZone(p)) return;
                if (!_hintShown) ShowHint();
                float push = Push();
                bool atBottom = p.y < height * 0.5f && p.z > 0f;
                bool atTop = p.y > height - 0.02f && Mathf.Abs(p.x) < 0.03f;
                if (atBottom && push > grabThreshold) Grab(State.Climbing, p);
                else if (atTop && push < -grabThreshold) Grab(State.StepOnTop, p);
                return;

            case State.StepOffTop:
            case State.StepOnTop:
                if (!usable) { Release(); return; }
                Step(p);
                return;

            default:
                if (!usable) { Release(); return; }
                Climb(p);
                return;
        }
    }

    bool InZone(Vector3 p)
    {
        Vector3 d = p - _zone.center, h = _zone.size * 0.5f;
        return Mathf.Abs(d.x) <= h.x && Mathf.Abs(d.y) <= h.y && Mathf.Abs(d.z) <= h.z;
    }

    float Push()
    {
        Vector2 m = _input.move;
        if (m.sqrMagnitude < 0.01f) return 0f;
        float yaw = _cam != null ? _cam.eulerAngles.y : _tpc.transform.eulerAngles.y;
        Vector3 desired = Quaternion.Euler(0f, yaw, 0f) * new Vector3(m.x, 0f, m.y);
        if (desired.sqrMagnitude > 1f) desired.Normalize();
        return Vector3.Dot(desired, -transform.forward);
    }

    void Grab(State state, Vector3 p)
    {
        _state = state;
        _stepT = 0f;
        _stepFrom = p;
        _tpc.ExternalControl = true;
        _tpc.ClearVerticalVelocity();
        _input.jump = false;
    }

    void Release()
    {
        _state = State.Free;
        if (_tpc == null) return;
        _tpc.ExternalControl = false;
        _tpc.ClearVerticalVelocity();
    }

    void Climb(Vector3 p)
    {
        if (_input.jump)
        {
            _input.jump = false;
            Release();
            _cc.Move(transform.forward * 0.01f); // let go: lean back off the rungs
            return;
        }

        float v = Push();
        if (Mathf.Abs(v) < 0.2f) v = 0f;

        // Hold the player in front of the ladder and move up or down.
        Vector3 hold = new Vector3(-p.x, 0f, standOff - p.z) * Mathf.Min(1f, Time.deltaTime * 15f);
        Vector3 step = hold + Vector3.up * (v * climbSpeed * Time.deltaTime);

        if (v > 0f && p.y + step.y >= height)
        {
            _state = State.StepOffTop;
            _stepT = 0f;
            _stepFrom = p;
            return;
        }

        var flags = _cc.Move(transform.TransformVector(step));
        if (v < 0f && ((flags & CollisionFlags.Below) != 0 || p.y <= 0.002f)) Release();
    }

    // Two-part move over the platform edge: up then across (StepOffTop), or across then onto the ladder (StepOnTop).
    void Step(Vector3 p)
    {
        _stepT = Mathf.Min(1f, _stepT + Time.deltaTime / StepDuration);
        Vector3 goal;
        if (_state == State.StepOffTop)
        {
            Vector3 lifted = new Vector3(0f, height + StepLift, _stepFrom.z);
            Vector3 onDeck = new Vector3(0f, height + StepLift, -exitDistance);
            goal = _stepT < 0.4f ? Vector3.Lerp(_stepFrom, lifted, _stepT / 0.4f)
                                 : Vector3.Lerp(lifted, onDeck, (_stepT - 0.4f) / 0.6f);
        }
        else
        {
            Vector3 lifted = new Vector3(_stepFrom.x, height + StepLift, _stepFrom.z);
            Vector3 onLadder = new Vector3(0f, height + StepLift * 0.5f, standOff);
            goal = _stepT < 0.3f ? Vector3.Lerp(_stepFrom, lifted, _stepT / 0.3f)
                                 : Vector3.Lerp(lifted, onLadder, (_stepT - 0.3f) / 0.7f);
        }
        _cc.Move(transform.TransformVector(goal - p));

        if (_stepT < 1f) return;
        if (_state == State.StepOffTop) Release();
        else _state = State.Climbing;
    }

    void ShowHint()
    {
        _hintShown = true;
        var inv = _tpc.GetComponent<Inventory>();
        if (inv != null) inv.Notify(hint);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(new Vector3(0f, 0f, standOff), new Vector3(0f, height, standOff));
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(new Vector3(0f, height, -exitDistance), 0.01f);
        var bc = GetComponent<BoxCollider>();
        if (bc != null) { Gizmos.color = new Color(1f, 1f, 0f, 0.3f); Gizmos.DrawWireCube(bc.center, bc.size); }
    }
}
