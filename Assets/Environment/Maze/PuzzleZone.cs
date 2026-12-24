using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

public class PuzzleZone : MonoBehaviour
{
    public int number;
    public int sector;
    public string sectorName;
    public string styleName;
    public float clearRadius = 3f;
    public Transform marker;
    public Renderer cube;
    public TMP_Text[] labels;
    public float spinSpeed = 18f;
    public float bobHeight = 0.03f;
    public float lockedGlow = 0.12f;
    public float completedGlow = 1.8f;
    public UnityEvent onCompleted;

    [SerializeField] bool locked;
    [SerializeField] bool completed;

    public bool IsLocked => locked;
    public bool IsCompleted => completed;
    public event Action<PuzzleZone> Completed;

    const int GizmoSegments = 48;
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    Vector3 _markerBase;
    MaterialPropertyBlock _block;
    Color _baseColor, _baseEmission;
    bool _haveBase;
    string _shownText;

    public static string LabelFor(int number, string sectorName, bool locked, bool completed)
    {
        string text = number.ToString();
        if (!string.IsNullOrEmpty(sectorName)) text += "\n<size=30%>" + sectorName.ToUpperInvariant() + "</size>";
        if (locked) text += "\n<size=30%><color=#FFB547>LOCKED</color></size>";
        else if (completed) text += "\n<size=30%><color=#7DFFB0>COMPLETE</color></size>";
        return text;
    }

    void Start()
    {
        if (marker != null) _markerBase = marker.localPosition;
        Refresh();
    }

    void Update()
    {
        if (marker == null) return;
        marker.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
        marker.localPosition = _markerBase + Vector3.up * (Mathf.Sin(Time.time * 0.8f + number) * bobHeight);
    }

    public void Complete()
    {
        if (completed) return;
        completed = true;
        Refresh();
        onCompleted?.Invoke();
        Completed?.Invoke(this);
    }

    public void SetLocked(bool value)
    {
        if (locked == value) return;
        locked = value;
        Refresh();
    }

    public void ResetZone()
    {
        if (!completed) return;
        completed = false;
        Refresh();
    }

    public void Refresh()
    {
        ApplyCube();
        ApplyLabels();
    }

    void ApplyCube()
    {
        if (cube == null) return;
        var mat = cube.sharedMaterial;
        if (mat == null || !mat.HasProperty(BaseColorId) || !mat.HasProperty(EmissionId)) return;
        if (!_haveBase)
        {
            _haveBase = true;
            _baseColor = mat.GetColor(BaseColorId);
            _baseEmission = mat.GetColor(EmissionId);
            _block = new MaterialPropertyBlock();
        }
        float glow = locked ? lockedGlow : completed ? completedGlow : 1f;
        float body = locked ? 0.45f : completed ? 1.25f : 1f;
        cube.GetPropertyBlock(_block);
        _block.SetColor(BaseColorId, new Color(_baseColor.r * body, _baseColor.g * body, _baseColor.b * body, _baseColor.a));
        _block.SetColor(EmissionId, new Color(_baseEmission.r * glow, _baseEmission.g * glow, _baseEmission.b * glow, 1f));
        cube.SetPropertyBlock(_block);
    }

    void ApplyLabels()
    {
        if (labels == null) return;
        string text = LabelFor(number, sectorName, locked, completed);
        if (text == _shownText) return;
        _shownText = text;
        for (int i = 0; i < labels.Length; i++)
            if (labels[i] != null) labels[i].text = text;
    }

    [ContextMenu("Mark Complete (test)")]
    void MenuComplete()
    {
        if (!Application.isPlaying) { Debug.LogWarning("PuzzleZone: enter Play mode to test completing a zone."); return; }
        Complete();
    }

    [ContextMenu("Mark Not Complete (test)")]
    void MenuReset()
    {
        if (!Application.isPlaying) { Debug.LogWarning("PuzzleZone: enter Play mode to test resetting a zone."); return; }
        ResetZone();
    }

    void OnDrawGizmos()
    {
        Gizmos.color = locked ? new Color(1f, 0.65f, 0.2f, 0.8f) : completed ? new Color(0.45f, 1f, 0.6f, 0.8f) : new Color(1f, 1f, 1f, 0.7f);
        Vector3 c = transform.position + Vector3.up * 0.02f;
        float r = Mathf.Max(0.1f, clearRadius);
        Vector3 prev = c + new Vector3(r, 0f, 0f);
        for (int i = 1; i <= GizmoSegments; i++)
        {
            float a = i / (float)GizmoSegments * Mathf.PI * 2f;
            Vector3 p = c + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            Gizmos.DrawLine(prev, p);
            prev = p;
        }
    }
}
