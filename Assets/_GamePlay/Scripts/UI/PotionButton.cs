using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Nút bình máu (dựng lúc chạy bởi PlayerHUD): nền = vòng tròn trơn cùng kiểu nút cảm ứng, icon = sprite bình máu,
// số bình ở góc, vòng tối hồi giữa 2 lần uống (CooldownOverlay). Chạm (hoặc phím H trên PC) => PlayerController.TryUsePotion.
// Hết bình => mờ đi. Là UI Image thường (không phải OnScreenButton) nên hiện cả trên PC mà không giành control scheme bàn phím.
public class PotionButton : MonoBehaviour, IPointerDownHandler
{
    private const float EmptyAlpha = 0.4f;

    private PlayerController player;
    private Image background, icon;
    private TextMeshProUGUI countLabel;
    private CooldownOverlay overlay;
    private int shownCount = -1;
    private Color backgroundColor;

    public static PotionButton Create(RectTransform parent, PlayerController player, Sprite backgroundSprite, Color backgroundColor,
                                      Sprite iconSprite,
                                      TMP_FontAsset font, Vector2 anchoredPosition, float size)
    {
        var go = new GameObject("BtnPotion", typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f); // cùng neo góc phải dưới với cụm nút cảm ứng
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(size, size);
        rt.anchoredPosition = anchoredPosition;

        var button = go.AddComponent<PotionButton>();
        button.player = player;
        button.background = go.AddComponent<Image>();
        button.background.sprite = backgroundSprite;
        button.background.color = backgroundColor;
        button.background.preserveAspect = true;
        button.backgroundColor = button.background.color;

        button.icon = NewChild<Image>(rt, "Icon", new Vector2(0.2f, 0.2f), new Vector2(0.8f, 0.8f));
        button.icon.sprite = iconSprite;
        button.icon.preserveAspect = true;
        button.icon.raycastTarget = false;

        button.overlay = CooldownOverlay.Create(rt, true, 1f, new Color(0f, 0f, 0f, 0.6f));
        button.overlay.transform.SetAsLastSibling(); // phủ lên icon (Create đặt dưới cùng)

        button.countLabel = NewChild<TextMeshProUGUI>(rt, "Count", new Vector2(0.5f, 0f), new Vector2(1.05f, 0.42f));
        if (font != null) button.countLabel.font = font;
        button.countLabel.raycastTarget = false;
        button.countLabel.alignment = TextAlignmentOptions.BottomRight;
        button.countLabel.fontStyle = FontStyles.Bold;
        button.countLabel.fontSize = size * 0.3f;
        button.countLabel.enableWordWrapping = false;
        button.countLabel.outlineWidth = 0.25f;
        button.countLabel.outlineColor = Color.black;

        if (player != null && player.Potions != null) player.Potions.Changed += button.Refresh;
        button.Refresh(player != null && player.Potions != null ? player.Potions.Count : 0);
        return button;
    }

    private static T NewChild<T>(RectTransform parent, string name, Vector2 anchorMin, Vector2 anchorMax) where T : Component
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return go.AddComponent<T>();
    }

    private void OnDestroy()
    {
        if (player != null && player.Potions != null) player.Potions.Changed -= Refresh;
    }

    public void OnPointerDown(PointerEventData eventData) => Use();

    private void Use()
    {
        if (player != null) player.TryUsePotion();
    }

    private void Update()
    {
        if (player == null || player.Potions == null) return;
        if (Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame) Use();
        float now = Time.time;
        overlay.Set(player.Potions.RemainingFraction(now), player.Potions.RemainingCooldown(now));
    }

    private void Refresh(int count)
    {
        if (count == shownCount) return;
        shownCount = count;
        countLabel.SetText("{0}", count);
        float a = count > 0 ? 1f : EmptyAlpha;
        background.color = new Color(backgroundColor.r, backgroundColor.g, backgroundColor.b, backgroundColor.a * a);
        icon.color = new Color(1f, 1f, 1f, a);
    }
}
