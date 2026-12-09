using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Đổi khung nút sang sprite "đang nhấn" khi giữ ngón tay (UiKit gắn). Không dùng Button SpriteSwap vì 2 sprite khác cỡ
// pixel => phải đổi cả pixelsPerUnitMultiplier để viền 9-slice giữ nguyên độ dày.
public class UiPressedSprite : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private Image image;
    private Selectable selectable;
    private Sprite normal, pressed;
    private float normalMultiplier, pressedMultiplier;
    private bool down;

    public static UiPressedSprite Attach(Image image, Sprite pressed)
    {
        if (image == null || pressed == null || image.sprite == null) return null;
        var c = image.gameObject.AddComponent<UiPressedSprite>();
        c.image = image;
        c.selectable = image.GetComponent<Selectable>();
        c.normal = image.sprite;
        c.normalMultiplier = image.pixelsPerUnitMultiplier;
        c.pressed = pressed;
        // cùng chiều cao hiển thị => hệ số theo tỉ lệ chiều cao 2 sprite
        c.pressedMultiplier = c.normalMultiplier * pressed.rect.height / Mathf.Max(1f, c.normal.rect.height);
        return c;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (selectable != null && !selectable.IsInteractable()) return;
        Set(true);
    }

    public void OnPointerUp(PointerEventData eventData) => Set(false);
    public void OnPointerExit(PointerEventData eventData) => Set(false);
    private void OnDisable() => Set(false);

    private void Set(bool isDown)
    {
        if (down == isDown || image == null) return;
        down = isDown;
        image.sprite = isDown ? pressed : normal;
        image.pixelsPerUnitMultiplier = isDown ? pressedMultiplier : normalMultiplier;
    }
}
