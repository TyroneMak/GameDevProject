using TMPro;
using UnityEngine;

[RequireComponent(typeof(Renderer))]
public class RackSlotLamp : MonoBehaviour
{
    [Tooltip("What sits in the slot. Once it's gone (destroyed or inactive) the lamp shows Empty.")]
    public GameObject item;
    public Material empty;
    [Tooltip("Optional sign over the rack: switched to the game's UI font when the game starts.")]
    public TMP_Text label;

    Renderer _renderer;
    MaterialPropertyBlock _mpb;
    Color _color;
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    void Awake()
    {
        _renderer = GetComponent<Renderer>();
        if (label != null && UIKit.Bold != null) label.font = UIKit.Bold;
        var m = _renderer.sharedMaterial;
        if (m != null && m.HasProperty(BaseColor))
        {
            _color = m.GetColor(BaseColor);
            _mpb = new MaterialPropertyBlock();
        }
    }

    void Update()
    {
        if (item == null || !item.activeInHierarchy)
        {
            _renderer.SetPropertyBlock(null);
            if (empty != null) _renderer.sharedMaterial = empty;
            enabled = false;
            return;
        }
        if (_mpb == null) return;
        // A slow breathing glow, offset per slot so a rack doesn't pulse in step.
        Vector3 p = transform.position;
        float k = 0.55f + 0.45f * Mathf.Sin(Time.time * 2.2f + (p.x + p.z) * 40f);
        _mpb.SetColor(BaseColor, _color * k);
        _renderer.SetPropertyBlock(_mpb);
    }
}
