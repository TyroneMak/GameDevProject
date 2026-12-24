using UnityEngine;

// Plays the machine and metal welding sound once, quietly, the first time the player walks out of the ship.
public class ShipWorkSounds : MonoBehaviour
{
    [Tooltip("The box zone inside the ship. The sound plays once the player has left it and gone down the ramp.")]
    public OxygenZone shipZone;
    public Transform player;
    [Tooltip("How far below the ship's floor the player's feet must be to count as outside (world units).")]
    public float dropBelowFloor = 0.08f;
    [Tooltip("Or how far from the ship zone the player must walk (world units).")]
    public float walkAway = 1.2f;

    public AudioClip clip;
    [Range(0f, 1f)] public float volume = 0.3f;
    [Tooltip("0 = heard the same everywhere, 1 = fully from the ship.")]
    [Range(0f, 1f)] public float spatialBlend = 0f;

    bool _checkedStart, _played;

    void Update()
    {
        if (_played || !WalkedOut()) return;
        _played = true;
        if (clip == null) return;
        var a = gameObject.AddComponent<AudioSource>();
        a.playOnAwake = false;
        a.spatialBlend = spatialBlend;
        a.rolloffMode = AudioRolloffMode.Linear;
        a.minDistance = 2f;
        a.maxDistance = 14f;
        a.dopplerLevel = 0f;
        a.clip = clip;
        a.volume = volume;
        a.Play();
    }

    bool WalkedOut()
    {
        if (player == null) return false;
        Vector3 p = player.position;
        if (shipZone == null) return true;
        bool inside = shipZone.Contains(p);
        if (!_checkedStart)
        {
            _checkedStart = true;
            // a player who starts outside the ship hears it straight away
            if (!inside) return true;
        }
        if (inside) return false;
        var z = shipZone.transform;
        float floor = z.TransformPoint(new Vector3(0f, -shipZone.boxSize.y * 0.5f, 0f)).y;
        Vector3 d = p - z.position; d.y = 0f;
        return p.y < floor - dropBelowFloor || d.magnitude > walkAway;
    }
}
