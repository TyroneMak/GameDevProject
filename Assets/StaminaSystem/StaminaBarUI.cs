using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Builds its own screen-space UI at runtime: a thin white line along the bottom of the screen,
/// just below the inventory hotbar, that shrinks toward the centre as stamina drops. No Canvas or Image setup needed.
/// </summary>
public class StaminaBarUI : MonoBehaviour
{
    public StaminaSystem stamina;
    [Tooltip("Line thickness (in 1920x1080 units; scales with the screen like the rest of the HUD).")]
    public float thickness = 6f;
    [Tooltip("Fraction of the screen width the line spans when stamina is full.")]
    [Range(0.1f, 1f)] public float maxWidth = 0.4f;
    [Tooltip("Gap between the line and the bottom edge (in 1920x1080 units). " +
             "Keep it below the inventory hotbar's Bottom Margin (46) so the line sits under the hotbar.")]
    public float bottomMargin = 20f;
    public Color color = Color.white;
    [Tooltip("Opacity of the line while sprinting is locked out.")]
    [Range(0f, 1f)] public float exhaustedAlpha = 0.4f;
    [Tooltip("Hide the line while stamina is full.")]
    public bool hideWhenFull = true;

    RectTransform _fill;
    Image _image;
    CanvasGroup _group;

    void Awake()
    {
        if (stamina == null) stamina = GetComponent<StaminaSystem>();

        var canvasGo = new GameObject("StaminaCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        // Same scaling as the inventory/oxygen/health HUD, so the line stays below the hotbar at any window size.
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1f;
        _group = canvasGo.GetComponent<CanvasGroup>();
        _group.interactable = false;
        _group.blocksRaycasts = false;

        var lineGo = new GameObject("StaminaLine", typeof(RectTransform), typeof(Image));
        lineGo.transform.SetParent(canvasGo.transform, false);
        _image = lineGo.GetComponent<Image>();
        _image.raycastTarget = false;
        _fill = lineGo.GetComponent<RectTransform>();
        _fill.pivot = new Vector2(0.5f, 0f);
        _fill.anchoredPosition = new Vector2(0f, bottomMargin);
        _fill.sizeDelta = new Vector2(0f, thickness);
    }

    void Update()
    {
        if (stamina == null) return;

        float half = maxWidth * 0.5f * stamina.Normalized;
        _fill.anchorMin = new Vector2(0.5f - half, 0f);
        _fill.anchorMax = new Vector2(0.5f + half, 0f);
        _fill.offsetMin = new Vector2(0f, bottomMargin);
        _fill.offsetMax = new Vector2(0f, bottomMargin + thickness);

        var c = color;
        if (stamina.IsExhausted) c.a *= exhaustedAlpha;
        _image.color = c;

        float target = hideWhenFull && stamina.Normalized >= 0.999f ? 0f : 1f;
        _group.alpha = Mathf.MoveTowards(_group.alpha, target, Time.deltaTime * 4f);
    }
}
