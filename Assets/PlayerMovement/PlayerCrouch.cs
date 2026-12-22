using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-50)]
public class PlayerCrouch : MonoBehaviour
{
    public Key key = Key.C;
    [Tooltip("Capsule height while crouched, as a fraction of the standing height.")]
    [Range(0.45f, 0.9f)] public float crouchHeight = 0.6f;
    [Tooltip("Move speed while crouched, as a fraction of the normal speed.")]
    [Range(0.2f, 1f)] public float crouchSpeed = 0.5f;
    [Tooltip("Seconds to go fully down or up.")]
    public float transitionTime = 0.18f;

    public bool IsCrouching { get; private set; }

    ThirdPersonController _tpc;
    StarterAssetsInputs _input;
    CharacterController _cc;
    Inventory _inv;
    ObjectInteractor _interactor;
    Transform _camRoot, _body;
    float _standHeight, _bottom, _camY, _bodyY, _bodyScaleY;
    float _k = 1f, _applied = -1f; // 1 = standing, crouchHeight = fully crouched
    readonly Collider[] _hits = new Collider[16];

    void Awake()
    {
        _tpc = GetComponent<ThirdPersonController>();
        _input = GetComponent<StarterAssetsInputs>();
        _cc = GetComponent<CharacterController>();
        _inv = GetComponent<Inventory>();
        _interactor = GetComponent<ObjectInteractor>();
        if (_cc == null) { enabled = false; return; }
        _standHeight = _cc.height;
        _bottom = _cc.center.y - _cc.height * 0.5f; // feet stay here while the capsule shrinks
        if (_tpc != null && _tpc.CinemachineCameraTarget != null)
        {
            _camRoot = _tpc.CinemachineCameraTarget.transform;
            _camY = _camRoot.localPosition.y;
        }
        _body = transform.Find("Capsule"); // the body mesh (casts the player's shadow)
        if (_body != null) { _bodyY = _body.localPosition.y; _bodyScaleY = _body.localScale.y; }
    }

    void Update()
    {
        if (_tpc == null || _input == null || !_tpc.enabled) return; // the controller is switched off when you die
        bool menu = PauseMenu.IsPaused || (_inv != null && _inv.IsOpen);
        bool climbing = _tpc.ExternalControl;
        var kb = Keyboard.current;

        if (!menu && !climbing && kb != null && kb[key].wasPressedThisFrame)
        {
            if (IsCrouching) TryStand();
            else if (_tpc.Grounded) IsCrouching = true;
        }

        if (IsCrouching)
        {
            // Jump or sprint gets you up when there's room. A jump press is used up either way (no jumping
            // out of a crouch), and sprint does nothing while you're still down.
            if (_input.jump) { TryStand(); _input.jump = false; }
            if (IsCrouching && _input.sprint && _input.move != Vector2.zero) TryStand();
            if (IsCrouching && climbing) TryStand();
            if (IsCrouching) _input.sprint = false;
        }

        float target = IsCrouching ? crouchHeight : 1f;
        _k = Mathf.MoveTowards(_k, target, Time.deltaTime * (1f - crouchHeight) / Mathf.Max(0.01f, transitionTime));
        if (!Mathf.Approximately(_k, _applied)) Apply(_k);
        _tpc.SpeedMultiplier = IsCrouching ? crouchSpeed : 1f;
    }

    void OnDisable()
    {
        IsCrouching = false;
        _k = 1f;
        if (_cc != null) Apply(1f);
        if (_tpc != null) _tpc.SpeedMultiplier = 1f;
    }

    bool TryStand()
    {
        if (!RoomToStand()) return false;
        IsCrouching = false;
        return true;
    }

    bool RoomToStand()
    {
        float sy = transform.lossyScale.y;
        float r = _cc.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.z) * 0.9f;
        Vector3 feet = transform.position + Vector3.up * (_bottom * sy);
        Vector3 from = feet + Vector3.up * Mathf.Max(r, _cc.height * sy - r);
        Vector3 to = feet + Vector3.up * (_standHeight * sy - r);
        if (to.y <= from.y) return true;
        var held = _interactor != null ? _interactor.HeldBody : null;
        int n = Physics.OverlapCapsuleNonAlloc(from, to, r, _hits, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = _hits[i];
            if (c.transform.IsChildOf(transform)) continue;          // our own capsule and body
            if (held != null && c.attachedRigidbody == held) continue; // what we're carrying
            return false;
        }
        return true;
    }

    void Apply(float k)
    {
        _applied = k;
        float h = _standHeight * k;
        _cc.height = h;
        var c = _cc.center;
        _cc.center = new Vector3(c.x, _bottom + h * 0.5f, c.z);
        if (_camRoot != null)
        {
            var p = _camRoot.localPosition;
            p.y = _camY - _standHeight * (1f - k); // eyes stay the same distance below the top of the head
            _camRoot.localPosition = p;
        }
        if (_body != null)
        {
            var p = _body.localPosition; p.y = _bodyY * k; _body.localPosition = p;
            var s = _body.localScale; s.y = _bodyScaleY * k; _body.localScale = s;
        }
    }
}
