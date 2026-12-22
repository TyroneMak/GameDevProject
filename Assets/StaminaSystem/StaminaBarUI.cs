using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class StaminaBarUI : MonoBehaviour
{
    public StaminaSystem stamina;
    public Color color = new Color(0.98f, 0.93f, 0.66f);
    [Tooltip("Opacity of the arc while sprinting is locked out.")]
    [Range(0f, 1f)] public float exhaustedAlpha = 0.4f;

    Image _arc;
    TextMeshProUGUI _value, _label;

    void Awake()
    {
        if (stamina == null) stamina = GetComponent<StaminaSystem>();
        _arc = VitalsGauge.Arc("Stamina Arc", VitalsGauge.Diameter - 74f, 7f, color);
        _value = VitalsGauge.Row(2, "STAMINA", color, out _label);
    }

    void Update()
    {
        if (stamina == null) return;
        VitalsGauge.Fill(_arc, stamina.Normalized);
        var c = color;
        if (stamina.IsExhausted) c.a *= exhaustedAlpha + (1f - exhaustedAlpha) * 0.5f * (1f + Mathf.Sin(Time.time * 6f)) * 0.3f;
        _arc.color = c;
        _value.text = stamina.IsExhausted ? "OUT OF BREATH" : Mathf.RoundToInt(stamina.Normalized * 100f).ToString();
        _value.color = c;
    }
}
