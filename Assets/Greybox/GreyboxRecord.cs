using UnityEngine;

[DisallowMultipleComponent]
public class GreyboxRecord : MonoBehaviour
{
    public bool rendererWasEnabled = true;
    [Tooltip("Set when only the material was swapped (Unity primitive with a textured material).")]
    public bool materialSwapOnly;
    public Material[] originalMaterials;
    public MeshCollider[] disabledColliders;
    public GameObject proxy;
}
