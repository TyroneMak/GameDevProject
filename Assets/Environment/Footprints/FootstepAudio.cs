using UnityEngine;

// Soft, muffled footsteps for walking on the soil. Plays on every step Footprints reports, so the sound
// and the print always come together, and never in the air, on the ladder, inside the ship or when stopped.
[RequireComponent(typeof(Footprints))]
public class FootstepAudio : MonoBehaviour
{
    [Tooltip("Steps played while walking or crouching.")]
    public AudioClip[] clips;
    [Tooltip("Steps played while sprinting. The walking clips are used when this is empty.")]
    public AudioClip[] sprintClips;
    [Range(0f, 1f)] public float volume = 0.2f;
    [Range(0f, 0.5f)] public float volumeVariation = 0.25f;
    [Tooltip("Below 1 makes the steps deeper and heavier, like soft ground.")]
    [Range(0.5f, 1.2f)] public float pitch = 0.86f;
    [Range(0f, 0.2f)] public float pitchVariation = 0.04f;
    [Tooltip("Low-pass cutoff in Hz. Lower is more muffled.")]
    public float cutoff = 1900f;
    [Header("Gait")]
    [Range(0f, 1f)] public float crouchVolume = 0.4f;
    public float sprintVolume = 1.3f;
    public float sprintPitch = 1.05f;

    Footprints _prints;
    AudioSource[] _sources;
    AudioLowPassFilter[] _filters;
    int _next, _lastWalk = -1, _lastRun = -1;

    void Awake()
    {
        _prints = GetComponent<Footprints>();
        _sources = new AudioSource[2];
        _filters = new AudioLowPassFilter[2];
        for (int i = 0; i < 2; i++)
        {
            var go = new GameObject(i == 0 ? "Footstep Left" : "Footstep Right");
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = false;
            s.spatialBlend = 0f;
            s.dopplerLevel = 0f;
            _sources[i] = s;
            var f = go.AddComponent<AudioLowPassFilter>();
            f.cutoffFrequency = cutoff;
            _filters[i] = f;
        }
    }

    void OnEnable()
    {
        if (_prints != null) _prints.StepTaken += OnStep;
    }

    void OnDisable()
    {
        if (_prints != null) _prints.StepTaken -= OnStep;
    }

    void OnStep(Vector3 at, bool crouching, float sprint01)
    {
        bool running = !crouching && sprint01 > 0.5f && sprintClips != null && sprintClips.Length > 0;
        AudioClip[] set = running ? sprintClips : clips;
        if (set == null || set.Length == 0) return;

        // Never the same clip twice in a row.
        int last = running ? _lastRun : _lastWalk;
        int n = set.Length;
        int pick = n > 1 && last >= 0 ? Random.Range(0, n - 1) : Random.Range(0, n);
        if (n > 1 && last >= 0 && pick >= last) pick++;
        if (running) _lastRun = pick; else _lastWalk = pick;
        AudioClip clip = set[pick];
        if (clip == null) return;

        float gait = crouching ? crouchVolume : Mathf.Lerp(1f, sprintVolume, sprint01);
        float vol = volume * gait * Random.Range(1f - volumeVariation, 1f);
        float p = pitch * (crouching ? 0.96f : Mathf.Lerp(1f, sprintPitch, sprint01)) + Random.Range(-pitchVariation, pitchVariation);

        int i = _next;
        _next = 1 - _next;
        _filters[i].cutoffFrequency = crouching ? cutoff * 0.75f : cutoff;
        var s = _sources[i];
        s.clip = clip;
        s.volume = vol;
        s.pitch = p;
        s.Play();
    }
}
