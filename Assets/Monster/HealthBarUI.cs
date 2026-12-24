using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HealthBarUI : MonoBehaviour
{
    public PlayerHealth health;

    [Header("Colours")]
    public Color fillColor = new Color(1f, 0.34f, 0.3f);
    public Color lowColor = new Color(1f, 0.55f, 0.15f);
    [Tooltip("Tint while healing in the ship zone.")]
    public Color healColor = new Color(0.45f, 1f, 0.55f);

    Image _arc, _flash;
    TextMeshProUGUI _value;
    GameObject _death;
    UIFade _deathFade;
    float _shown = 1f;

    void Awake()
    {
        if (health == null) health = GetComponent<PlayerHealth>();
        Build();
    }

    void Build()
    {
        // Damage flash: red at the screen edges, behind the rest of the HUD.
        var flash = UIKit.Rect("Damage Flash", UIKit.Hud);
        UIKit.Stretch(flash);
        flash.SetAsFirstSibling();
        _flash = UIKit.Img(flash, UIKit.Vignette, new Color(0.85f, 0.02f, 0.02f, 0f));

        _arc = VitalsGauge.Arc("Health Arc", VitalsGauge.Diameter - 40f, 11f, fillColor);
        _value = VitalsGauge.Row(1, "HEALTH", fillColor, out _);

        _death = OxygenBarUI.BuildEndScreen(UIKit.Hud, "YOU DIED", DeathText,
            fillColor, out _deathFade);
    }

    static string DeathText => "The creatures hunt by your flashlight - switch it off " + KeyBindings.Hint(Bind.Flashlight) + " to hide.";

    void Update()
    {
        if (health == null) return;
        // The arc eases down so hits are readable.
        _shown = Mathf.MoveTowards(_shown, health.Normalized, Time.deltaTime * 1.5f);
        VitalsGauge.Fill(_arc, _shown);
        bool low = health.Normalized <= 0.3f;
        Color c = low ? Color.Lerp(fillColor, lowColor, 0.5f + 0.5f * Mathf.Sin(Time.time * 8f)) : fillColor;
        if (health.IsHealing) c = Color.Lerp(c, healColor, 0.5f + 0.3f * Mathf.Sin(Time.time * 6f));
        _arc.color = c;
        _value.text = health.IsHealing ? "+" + Mathf.CeilToInt(health.Current) : Mathf.CeilToInt(health.Current).ToString();
        _value.color = c;

        float since = Time.time - health.LastHitTime;
        float hurt = Mathf.Clamp01(0.75f - since * 1.2f);
        float lowPulse = low && !health.IsDead ? 0.18f + 0.1f * Mathf.Sin(Time.time * 4f) : 0f;
        _flash.color = new Color(0.85f, 0.02f, 0.02f, Mathf.Max(hurt, lowPulse));

        if (health.IsDead && !_death.activeSelf)
        {
            OxygenBarUI.SetEndSubtitle(_death, DeathText);
            _death.SetActive(true);
            _deathFade.Show(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
