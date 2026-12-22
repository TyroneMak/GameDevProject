using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class Pushable : MonoBehaviour
{
    [Tooltip("Scales how strongly walking into this object shoves it.")]
    public float walkPushMultiplier = 1f;
}
