using UnityEngine;
using UnityEngine.UI;

// Cảnh báo máu thấp (FL-04, PlayerHUD dựng): viền đỏ quanh màn nhấp nháy khi máu ≤ threshold, nhanh dần khi gần chết.
// Texture viền tạo bằng code (không cần asset). Không chặn chạm.
public class LowHealthVignette : MonoBehaviour
{
    public const float Threshold = 0.25f;
    private Health health;
    private Image image;

    public float Strength { get; private set; }

    public static LowHealthVignette Create(RectTransform parent, Health health)
    {
        var img = UiKit.Image(parent, "LowHealthVignette", new Color(0.85f, 0f, 0f, 0f));
        UiKit.Stretch(img.rectTransform);
        img.raycastTarget = false;
        img.sprite = MakeSprite();
        img.type = Image.Type.Simple;
        var v = img.gameObject.AddComponent<LowHealthVignette>();
        v.health = health;
        v.image = img;
        img.rectTransform.SetAsFirstSibling(); // dưới mọi nút / HUD
        return v;
    }

    private static Sprite MakeSprite()
    {
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
            float d = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) * 0.6f + new Vector2(dx, dy).magnitude * 0.4f;
            float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1.05f, d));
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
    }

    private void Update()
    {
        float frac = health != null && health.Max > 0 ? (float)health.Current / health.Max : 1f;
        bool on = health != null && health.IsAlive && frac <= Threshold;
        float urgency = on ? 1f - frac / Threshold : 0f; // 0 ở ngưỡng .. 1 sát chết
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.Lerp(4f, 9f, urgency));
        float target = on ? Mathf.Lerp(0.25f, 0.55f, urgency) * Mathf.Lerp(0.6f, 1f, pulse) : 0f;
        Strength = Mathf.MoveTowards(Strength, target, Time.unscaledDeltaTime * 2f);
        var c = image.color;
        c.a = Strength;
        image.color = c;
    }
}
