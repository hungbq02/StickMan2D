using UnityEngine;
using UnityEngine.EventSystems;

// Gắn cùng object với OnScreenButton của nút đánh: nhấn = vẫn là nút đánh (cung: kéo dây), rê ngón cái = hướng ngắm
// (chỉ về phía muốn bắn), nhả = bắn. Vector kéo tính theo đơn vị canvas (không phụ thuộc DPI). Một ngón mỗi lúc.
// Núm (tuỳ chọn) chạy theo ngón trong bán kính knobRadius để thấy đang ngắm hướng nào.
public class AimDragButton : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, IInitializePotentialDragHandler
{
    [Tooltip("Núm chỉ hướng (con của nút) — để trống nếu không cần")]
    [SerializeField] private RectTransform knob;
    [SerializeField] private float knobRadius = 70f;

    // Trạng thái dùng chung (một người chơi): PlayerInputHandler đọc
    public static Vector2 Drag { get; private set; }
    public static bool Active { get; private set; }

    private int pointerId = int.MinValue;
    private Vector2 start;
    private Canvas canvas;

    private void Awake()
    {
        canvas = GetComponentInParent<Canvas>();
        ResetKnob();
    }

    private void OnDisable()
    {
        Release();
    }

    public void OnInitializePotentialDrag(PointerEventData eventData) => eventData.useDragThreshold = false;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (Active) return;
        pointerId = eventData.pointerId;
        start = eventData.position;
        Active = true;
        Drag = Vector2.zero;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!Active || eventData.pointerId != pointerId) return;
        float scale = canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
        Drag = (eventData.position - start) / scale;
        if (knob != null) knob.anchoredPosition = Vector2.ClampMagnitude(Drag, knobRadius);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.pointerId != pointerId) return;
        Release();
    }

    private void Release()
    {
        Active = false;
        Drag = Vector2.zero;
        pointerId = int.MinValue;
        ResetKnob();
    }

    private void ResetKnob()
    {
        if (knob != null) knob.anchoredPosition = Vector2.zero;
    }
}
