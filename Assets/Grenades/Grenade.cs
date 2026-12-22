using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class Grenade : MonoBehaviour
{
    [Tooltip("Seconds from release to explosion.")]
    public float fuseSeconds = 1.6f;
    [Tooltip("Anything inside this (world units) takes damage.")]
    public float blastRadius = 0.35f;
    [Tooltip("Inside this the monster takes the full maxDamage.")]
    public float killRadius = 0.15f;
    [Tooltip("Damage at the centre (the monster has 100 HP).")]
    public float maxDamage = 150f;
    [Tooltip("Damage at the edge of the blast.")]
    public float minDamage = 25f;
    [Tooltip("Explode at once when touching, or rolling next to, a live monster.")]
    public bool detonateNearMonster = true;
    [Tooltip("How close (world units) it has to get to a live monster to go off early.")]
    public float proximityRadius = 0.05f;
    [Tooltip("Damage to the player caught in the blast at the centre (0 = grenades can't hurt you).")]
    public float playerDamage;
    [Tooltip("Gravity on the grenade compared with normal gravity. Below 1 gives a slower, easier to read arc " +
             "(the aim guide uses the same value). Only used when the Rigidbody's own gravity is off.")]
    public float gravityScale = 1f;

    static readonly Collider[] Near = new Collider[16];
    float _explodeAt;
    bool _done;
    Light _blink;
    Rigidbody _rb;

    void Start()
    {
        _rb = GetComponent<Rigidbody>();
        _explodeAt = Time.time + fuseSeconds;
        var go = new GameObject("Fuse Blink", typeof(Light));
        go.transform.SetParent(transform, false);
        _blink = go.GetComponent<Light>();
        _blink.type = LightType.Point; _blink.range = 0.12f; _blink.intensity = 0.06f;
        _blink.color = new Color(1f, 0.35f, 0.1f); _blink.shadows = LightShadows.None;
    }

    void Update()
    {
        if (_blink == null) return;
        // Blinks faster as the fuse runs out, so you can see where it landed in the dark.
        float left = Mathf.Clamp01((_explodeAt - Time.time) / Mathf.Max(0.01f, fuseSeconds));
        float rate = Mathf.Lerp(14f, 3f, left);
        _blink.enabled = Mathf.Repeat(Time.time * rate, 1f) < 0.5f;
    }

    void FixedUpdate()
    {
        if (_done) return;
        if (_rb != null && !_rb.useGravity && !_rb.isKinematic)
            _rb.AddForce(Physics.gravity * gravityScale, ForceMode.Acceleration);
        if (Time.time >= _explodeAt || (detonateNearMonster && NearLiveMonster())) Explode();
    }

    void OnCollisionEnter(Collision c)
    {
        if (!detonateNearMonster || _done) return;
        var m = c.collider.GetComponentInParent<MonsterAI>();
        if (m != null && !m.IsDead) Explode();
    }

    bool NearLiveMonster()
    {
        int n = Physics.OverlapSphereNonAlloc(transform.position, proximityRadius, Near, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < n; i++)
        {
            var m = Near[i].GetComponentInParent<MonsterAI>();
            if (m != null && !m.IsDead) return true;
        }
        return false;
    }

    public void Explode()
    {
        if (_done) return;
        _done = true;
        Vector3 c = transform.position;

        // Nearest distance from the blast to each monster (and the player) inside it.
        var monsters = new Dictionary<MonsterAI, float>();
        PlayerHealth player = null;
        float playerDist = float.MaxValue;
        foreach (var col in Physics.OverlapSphere(c, blastRadius, ~0, QueryTriggerInteraction.Collide))
        {
            var m = col.GetComponentInParent<MonsterAI>();
            if (m != null)
            {
                float d = DistanceTo(col, c);
                if (!monsters.TryGetValue(m, out float best) || d < best) monsters[m] = d;
                continue;
            }
            var ph = col.GetComponentInParent<PlayerHealth>();
            if (ph != null)
            {
                float d = DistanceTo(col, c);
                if (d < playerDist) { player = ph; playerDist = d; }
            }
        }

        foreach (var kv in monsters)
            if (!kv.Key.IsDead) kv.Key.TakeDamage(DamageAt(kv.Value, maxDamage, minDamage));

        if (player != null && playerDamage > 0f && playerDist <= blastRadius)
        {
            Vector3 away = player.transform.position - c; away.y = 0f;
            float k = 1f - Mathf.InverseLerp(killRadius, blastRadius, playerDist);
            player.TakeDamage(playerDamage * Mathf.Lerp(0.25f, 1f, k), away.sqrMagnitude > 1e-6f ? away.normalized * 0.6f : Vector3.zero);
        }

        GrenadeExplosion.Spawn(c, blastRadius);
        Destroy(gameObject);
    }

    float DamageAt(float distance, float max, float min)
    {
        if (distance <= killRadius) return max;
        return Mathf.Lerp(max, min, Mathf.InverseLerp(killRadius, blastRadius, distance));
    }

    // Exact distance for simple colliders; bounds for the rest (ClosestPoint doesn't support concave meshes).
    static float DistanceTo(Collider col, Vector3 p)
    {
        bool exact = col is BoxCollider || col is SphereCollider || col is CapsuleCollider || (col is MeshCollider mc && mc.convex);
        Vector3 q = exact ? col.ClosestPoint(p) : col.bounds.ClosestPoint(p);
        return Vector3.Distance(p, q);
    }
}
