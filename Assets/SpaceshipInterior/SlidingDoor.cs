using System.Collections.Generic;
using UnityEngine;

public class SlidingDoor : MonoBehaviour
{
    [System.Serializable]
    public class Panel
    {
        public Transform transform;
        [Tooltip("Local-space offset (relative to the panel's parent) when fully open.")]
        public Vector3 openOffset = new Vector3(1.2f, 0f, 0f);
        [HideInInspector] public Vector3 closedPos;
    }

    public Panel[] panels;
    [Tooltip("Units per second. Only used when Open Time is 0 (the old constant-speed movement).")]
    public float speed = 3f;
    [Tooltip("Seconds to open or close fully, easing in and out. 0 = move at a constant Speed instead.")]
    public float openTime = 0f;
    [Tooltip("Seconds the door stays open after the player has left.")]
    public float closeDelay = 0f;

    [Header("Status lamps (optional)")]
    public Renderer[] statusLamps;
    public Material lampClosed, lampOpen;

    [Header("Sound (optional)")]
    public AudioSource audioSource;
    public AudioClip openClip, closeClip;
    [Tooltip("When the clips are empty, make a short pneumatic hiss in code.")]
    public bool synthesizeSound;

    readonly HashSet<Collider> _inside = new HashSet<Collider>();
    Collider _zone;
    bool _open;
    float _t;              // 0 = closed, 1 = open
    float _closeAt = -1f;

    public bool IsOpen => _open;

    // A locked door stays shut (lamps on the closed colour) and opens as soon as it is unlocked
    // if the player is still standing at it.
    public bool Locked
    {
        get => _locked;
        set
        {
            _locked = value;
            if (_locked) { _closeAt = -1f; SetOpen(false); }
            else if (_inside.Count > 0) SetOpen(true);
        }
    }
    bool _locked;

    public bool PlayerWaiting => _locked && _inside.Count > 0;

    // Start (not Awake) so panels assigned right after AddComponent are picked up.
    void Start()
    {
        _zone = GetComponent<Collider>();
        foreach (var p in panels) if (p.transform != null) p.closedPos = p.transform.localPosition;
        if (synthesizeSound && audioSource != null)
        {
            if (openClip == null) openClip = MakeHiss("Door Open", 0.55f, 1f);
            if (closeClip == null) closeClip = MakeHiss("Door Close", 0.5f, 0.7f);
        }
        UpdateLamps();
    }

    void OnTriggerEnter(Collider other)
    {
        if (!IsPlayer(other)) return;
        _inside.Add(other);
        _closeAt = -1f;
        if (!_locked) SetOpen(true);
    }

    // Catches a player who was already standing in the doorway (spawn, restart).
    void OnTriggerStay(Collider other)
    {
        if (_open || !IsPlayer(other)) return;
        _inside.Add(other);
        _closeAt = -1f;
        if (!_locked) SetOpen(true);
    }

    void OnTriggerExit(Collider other)
    {
        if (!_inside.Remove(other)) return;
        if (_inside.Count == 0) ScheduleClose();
    }

    static bool IsPlayer(Collider c) => c.GetComponentInParent<CharacterController>() != null;

    bool Gone(Collider c)
    {
        if (c == null || !c.enabled || !c.gameObject.activeInHierarchy) return true;
        if (_zone == null) return false;
        Vector3 p = c.bounds.center;
        return (_zone.ClosestPoint(p) - p).sqrMagnitude > c.bounds.extents.sqrMagnitude;
    }

    void ScheduleClose()
    {
        if (closeDelay > 0f) _closeAt = Time.time + closeDelay;
        else SetOpen(false);
    }

    void SetOpen(bool open)
    {
        if (_open == open) return;
        _open = open;
        var clip = open ? openClip : closeClip;
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
        UpdateLamps();
    }

    void UpdateLamps()
    {
        if (statusLamps == null) return;
        var m = _open ? lampOpen : lampClosed;
        if (m == null) return;
        foreach (var r in statusLamps) if (r != null) r.sharedMaterial = m;
    }

    void Update()
    {
        // A collider that was switched off inside the trigger, or moved out of it with its collider briefly off
        // (a teleport or respawn), never sends OnTriggerExit.
        if (_inside.Count > 0 && _inside.RemoveWhere(Gone) > 0 && _inside.Count == 0) ScheduleClose();
        if (_closeAt > 0f && Time.time >= _closeAt)
        {
            _closeAt = -1f;
            if (_inside.Count == 0) SetOpen(false);
        }

        if (openTime > 0f)
        {
            _t = Mathf.MoveTowards(_t, _open ? 1f : 0f, Time.deltaTime / openTime);
            float e = _t * _t * (3f - 2f * _t); // ease in and out
            foreach (var p in panels)
                if (p.transform != null) p.transform.localPosition = p.closedPos + p.openOffset * e;
            return;
        }

        foreach (var p in panels)
        {
            if (p.transform == null) continue;
            Vector3 target = p.closedPos + (_open ? p.openOffset : Vector3.zero);
            p.transform.localPosition = Vector3.MoveTowards(p.transform.localPosition, target, speed * Time.deltaTime);
        }
    }

    static AudioClip MakeHiss(string name, float seconds, float pitch)
    {
        const int rate = 22050;
        int n = Mathf.CeilToInt(rate * seconds);
        var data = new float[n];
        var rng = new System.Random(name.Length * 7919);
        float low = 0f, phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            low += (white - low) * 0.3f;                                   // take the harsh top off the noise
            float env = Mathf.Clamp01(t / 0.03f) * Mathf.Pow(1f - t, 1.8f);
            phase += 2f * Mathf.PI * (60f + 70f * pitch * (1f - t)) / rate;
            float hum = Mathf.Sin(phase) * 0.25f * Mathf.Clamp01(1f - t * 1.3f);
            data[i] = (low * 0.7f + hum) * env * 0.5f;                     // kept soft: it plays every time you pass
        }
        var clip = AudioClip.Create(name, n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
