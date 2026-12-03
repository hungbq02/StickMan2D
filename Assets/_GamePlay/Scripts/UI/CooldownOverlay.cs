using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Vòng tối hồi chiêu trên 1 nút cảm ứng (dựng lúc chạy, không sửa prefab HUD): Image Filled Radial360 dùng lại sprite
// của nút (cùng hình), phần tối thu dần theo chiều kim đồng hồ + số giây còn lại (làm tròn lên, chỉ hiện khi ≥ 1s).
// Không chặn chạm (raycastTarget tắt). Chỉ ghi vào Image / TMP khi giá trị đổi => không cấp phát mỗi frame.
public class CooldownOverlay : MonoBehaviour
{
    private Image fill;
    private TextMeshProUGUI label;
    private float shownFill = -1f;
    private int shownSeconds = -1;

    // full = phủ cả nút; không thì là chấm nhỏ ở góc trên phải (pip) với cỡ = sizeRatio × nút
    public static CooldownOverlay Create(RectTransform button, bool full, float sizeRatio, Color color)
    {
        var source = button.GetComponent<Image>();
        var go = new GameObject("CooldownOverlay", typeof(RectTransform));
        go.layer = button.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(button, false);
        if (full)
        {
            rt.SetAsFirstSibling(); // dưới các con có sẵn (vd núm ngắm của nút đánh)
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
        else
        {
            rt.SetAsLastSibling();
            rt.anchorMin = rt.anchorMax = new Vector2(0.88f, 0.88f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            float side = Mathf.Min(button.rect.width, button.rect.height) * sizeRatio;
            rt.sizeDelta = new Vector2(side, side);
            rt.anchoredPosition = Vector2.zero;
        }

        var overlay = go.AddComponent<CooldownOverlay>();
        overlay.fill = go.AddComponent<Image>();
        overlay.fill.raycastTarget = false;
        overlay.fill.sprite = source != null ? source.sprite : null;
        overlay.fill.preserveAspect = source == null || source.preserveAspect;
        overlay.fill.color = color;
        overlay.fill.type = Image.Type.Filled;
        overlay.fill.fillMethod = Image.FillMethod.Radial360;
        overlay.fill.fillOrigin = (int)Image.Origin360.Top;
        overlay.fill.fillClockwise = false; // phần tối lùi dần theo chiều kim đồng hồ từ đỉnh
        overlay.fill.fillAmount = 0f;
        overlay.fill.enabled = false;

        var textGo = new GameObject("Seconds", typeof(RectTransform));
        textGo.layer = go.layer;
        var trt = (RectTransform)textGo.transform;
        trt.SetParent(rt, false);
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero;
        trt.offsetMax = Vector2.zero;
        overlay.label = textGo.AddComponent<TextMeshProUGUI>();
        overlay.label.raycastTarget = false;
        overlay.label.alignment = TextAlignmentOptions.Center;
        overlay.label.fontStyle = FontStyles.Bold;
        overlay.label.color = Color.white;
        float h = full ? Mathf.Min(button.rect.width, button.rect.height) : Mathf.Min(rt.sizeDelta.x, rt.sizeDelta.y);
        overlay.label.fontSize = Mathf.Max(12f, h * 0.42f);
        overlay.label.enableWordWrapping = false;
        overlay.label.text = string.Empty;
        overlay.label.enabled = false;
        return overlay;
    }

    // fraction: 1 = vừa dùng .. 0 = sẵn sàng (ẩn); remaining: giây còn lại
    public void Set(float fraction, float remaining)
    {
        if (fill == null) return;
        if (fraction <= 0f)
        {
            if (shownFill != 0f)
            {
                shownFill = 0f;
                fill.enabled = false;
                label.enabled = false;
                shownSeconds = -1;
            }
            return;
        }

        if (!Mathf.Approximately(fraction, shownFill))
        {
            shownFill = fraction;
            fill.fillAmount = fraction;
            if (!fill.enabled) fill.enabled = true;
        }

        int seconds = remaining >= 1f ? Mathf.CeilToInt(remaining) : 0; // dưới 1s chỉ còn vòng tối (dash / slide)
        if (seconds == shownSeconds) return;
        shownSeconds = seconds;
        label.enabled = seconds > 0;
        if (seconds > 0) label.SetText("{0}", seconds);
    }

    public void Hide() => Set(0f, 0f);
}
