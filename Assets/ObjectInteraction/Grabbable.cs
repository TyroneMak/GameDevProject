using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class Grabbable : MonoBehaviour
{
    [Tooltip("Multiplies the player's throw speed for this object (lighter things can fly further).")]
    public float throwMultiplier = 1f;
}
