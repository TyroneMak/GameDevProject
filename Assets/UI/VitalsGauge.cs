using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class VitalsGauge
{
    public const float Diameter = 236f;
    public const float Sweep = 240f;

    static RectTransform _root, _legend;

    public static RectTransform Root
    {
        get
        {
            if (_root == null)
            {
                _root = UIKit.Rect("Vitals Gauge", UIKit.Hud, Vector2.zero, new Vector2(42f, 38f), new Vector2(Diameter, Diameter));
                // Soft dark disc behind the rings so they read against bright ground.
                var shade = UIKit.Rect("Shade", _root);
                UIKit.Stretch(shade, -40f);
                UIKit.Img(shade, UIKit.Glow, new Color(0f, 0.01f, 0.02f, 0.55f));
                _legend = UIKit.Rect("Legend", UIKit.Hud, Vector2.zero, new Vector2(42f + Diameter + 14f, 38f + 46f), new Vector2(330f, 150f));
            }
            return _root;
        }
    }

    public static Image Arc(string name, float diameter, float thickness, Color color)
    {
        var root = Root;
        var sprite = UIKit.Ring(Mathf.Round(thickness / diameter * 512f));
        var track = UIKit.Rect(name + " Track", root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(diameter, diameter));
        var t = UIKit.Img(track, sprite, new Color(1f, 1f, 1f, 0.13f));
        SetupRadial(t);
        t.fillAmount = Sweep / 360f;
        var fill = UIKit.Rect(name, root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(diameter, diameter));
        var f = UIKit.Img(fill, sprite, color);
        SetupRadial(f);
        f.fillAmount = Sweep / 360f;
        return f;
    }

    static void SetupRadial(Image img)
    {
        img.type = Image.Type.Filled;
        img.fillMethod = Image.FillMethod.Radial360;
        img.fillOrigin = (int)Image.Origin360.Bottom;
        img.fillClockwise = true;
        // Start at 8 o'clock and run clockwise over the top to 4 o'clock.
        img.rectTransform.localEulerAngles = new Vector3(0f, 0f, -(360f - Sweep) * 0.5f);
    }

    public static void Fill(Image arc, float value) => arc.fillAmount = Mathf.Clamp01(value) * Sweep / 360f;

    public static TextMeshProUGUI Row(int index, string label, Color color, out TextMeshProUGUI labelText)
    {
        var _ = Root;
        var row = UIKit.Rect(label + " Row", _legend, new Vector2(0f, 1f), new Vector2(0f, -index * 36f), new Vector2(330f, 32f));
        var tick = UIKit.Rect("Tick", row, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(4f, 20f));
        UIKit.Img(tick, UIKit.Pill, color, true, 8f);
        labelText = UIKit.Text(row, "Label", label, 19f, UIKit.InkDim, new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(170f, 30f), TextAlignmentOptions.Left, true);
        labelText.characterSpacing = 5f;
        var value = UIKit.Text(row, "Value", "", 22f, color, new Vector2(0f, 0.5f), new Vector2(186f, 0f), new Vector2(140f, 30f), TextAlignmentOptions.Left, true);
        return value;
    }
}
