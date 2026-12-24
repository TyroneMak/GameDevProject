using UnityEngine;

public class ZoneBarrier : MonoBehaviour
{
    public int zoneA;
    public int zoneB;
    public BoxCollider blocker;
    public Renderer[] fields;
    public Light glowLight;
    public float fadeSeconds = 1.5f;

    static readonly int FadeId = Shader.PropertyToID("_Fade");

    MaterialPropertyBlock _block;
    float _fade = 1f;
    float _lightFull;
    bool _ready;

    public bool IsOpen { get; private set; }

    void Awake()
    {
        Prepare();
        enabled = false;
    }

    void Prepare()
    {
        if (_ready) return;
        _ready = true;
        _block = new MaterialPropertyBlock();
        if (glowLight != null) _lightFull = glowLight.intensity;
    }

    public void Open()
    {
        if (IsOpen) return;
        Prepare();
        IsOpen = true;
        if (!gameObject.activeInHierarchy || fadeSeconds <= 0f) { Finish(); return; }
        enabled = true;
    }

    public void OpenInstant()
    {
        Prepare();
        IsOpen = true;
        Finish();
    }

    public void Close()
    {
        Prepare();
        IsOpen = false;
        _fade = 1f;
        if (blocker != null) blocker.enabled = true;
        if (fields != null)
            for (int i = 0; i < fields.Length; i++)
            {
                if (fields[i] == null) continue;
                fields[i].SetPropertyBlock(null);
                fields[i].enabled = true;
            }
        if (glowLight != null)
        {
            glowLight.intensity = _lightFull;
            glowLight.enabled = true;
        }
        enabled = false;
    }

    void Update()
    {
        if (!IsOpen) { enabled = false; return; }
        _fade = Mathf.MoveTowards(_fade, 0f, Time.deltaTime / fadeSeconds);
        _block.SetFloat(FadeId, _fade);
        if (fields != null)
            for (int i = 0; i < fields.Length; i++)
                if (fields[i] != null) fields[i].SetPropertyBlock(_block);
        if (glowLight != null) glowLight.intensity = _lightFull * _fade;
        if (_fade <= 0f) Finish();
    }

    void Finish()
    {
        _fade = 0f;
        if (blocker != null) blocker.enabled = false;
        if (fields != null)
            for (int i = 0; i < fields.Length; i++)
                if (fields[i] != null) fields[i].enabled = false;
        if (glowLight != null) glowLight.enabled = false;
        enabled = false;
    }

    [ContextMenu("Open (test)")]
    void MenuOpen()
    {
        if (!Application.isPlaying) { Debug.LogWarning("ZoneBarrier: enter Play mode to test opening a barrier."); return; }
        Open();
    }

    [ContextMenu("Close (test)")]
    void MenuClose()
    {
        if (!Application.isPlaying) { Debug.LogWarning("ZoneBarrier: enter Play mode to test closing a barrier."); return; }
        Close();
    }

    void OnDrawGizmos()
    {
        if (blocker == null) return;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = IsOpen ? new Color(0.45f, 1f, 0.6f, 0.4f) : new Color(1f, 0.6f, 0.15f, 0.9f);
        Gizmos.DrawWireCube(blocker.center, blocker.size);
    }
}
