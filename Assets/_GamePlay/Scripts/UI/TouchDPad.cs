using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.UI;

// D-pad cảm ứng 4 hướng: MỘT vùng chạm (lớn hơn hình) tính hướng theo góc so với tâm => ngón cái trượt giữa các
// hướng không cần nhấc tay, lệch khỏi hình vẫn bắt. Gửi vector số (-1/0/1) vào control giả lập (<Gamepad>/leftStick)
// => cùng action Move với bàn phím. Ưu tiên ngang: góc lệch khỏi phương ngang ≤ horizontalHalfAngle là trái / phải,
// còn lại là lên / xuống (leo thang). Mỗi D-pad chỉ theo 1 ngón (ngón khác chạm vào bị bỏ qua).
public class TouchDPad : OnScreenControl, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [InputControl(layout = "Vector2")]
    [SerializeField] private string m_ControlPath = "<Gamepad>/leftStick";

    [Tooltip("Tâm D-pad (hình nền). Vùng chạm là RectTransform của object này")]
    [SerializeField] private RectTransform center;
    [Tooltip("Bán kính vùng chết ở tâm (đơn vị UI, theo center) — chạm ở đây = không hướng")]
    [SerializeField] private float deadRadius = 30f;
    [Tooltip("Nửa góc (độ) của vùng trái / phải tính từ phương ngang. 45 = chia đều; lớn hơn = ưu tiên chạy ngang")]
    [SerializeField, Range(30f, 75f)] private float horizontalHalfAngle = 55f;

    [Header("Hiển thị (thứ tự: lên, xuống, trái, phải)")]
    [SerializeField] private Graphic[] arms = new Graphic[4];
    [SerializeField] private Graphic[] arrows = new Graphic[4];
    [SerializeField, Range(0f, 1f)] private float armPressedAlpha = 0.35f;
    [SerializeField, Range(0f, 1f)] private float arrowIdleAlpha = 0.75f;

    private int activePointer = NoPointer;
    private Vector2 current;
    private const int NoPointer = int.MinValue;

    protected override string controlPathInternal
    {
        get => m_ControlPath;
        set => m_ControlPath = value;
    }

    // Lượng tử hoá vị trí chạm (so với tâm) thành 1 trong 4 hướng hoặc 0
    public static Vector2 Quantize(Vector2 offset, float deadRadius, float horizontalHalfAngle)
    {
        if (offset.sqrMagnitude < deadRadius * deadRadius) return Vector2.zero;
        float fromHorizontal = Mathf.Atan2(Mathf.Abs(offset.y), Mathf.Abs(offset.x)) * Mathf.Rad2Deg;
        return fromHorizontal <= horizontalHalfAngle
            ? new Vector2(Mathf.Sign(offset.x), 0f)
            : new Vector2(0f, Mathf.Sign(offset.y));
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        Show(Vector2.zero);
    }

    protected override void OnDisable()
    {
        Release();
        base.OnDisable();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (activePointer != NoPointer) return;
        activePointer = eventData.pointerId;
        Track(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (eventData.pointerId == activePointer) Track(eventData);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.pointerId == activePointer) Release();
    }

    private void Track(PointerEventData eventData)
    {
        RectTransform c = center != null ? center : (RectTransform)transform;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(c, eventData.position, eventData.pressEventCamera, out Vector2 local))
            return;
        Set(Quantize(local, deadRadius, horizontalHalfAngle));
    }

    private void Release()
    {
        activePointer = NoPointer;
        Set(Vector2.zero);
    }

    private void Set(Vector2 dir)
    {
        if (dir == current) return;
        current = dir;
        if (isActiveAndEnabled) SendValueToControl(dir);
        Show(dir);
    }

    private void Show(Vector2 dir)
    {
        int pressed = dir.y > 0 ? 0 : dir.y < 0 ? 1 : dir.x < 0 ? 2 : dir.x > 0 ? 3 : -1;
        for (int i = 0; i < 4; i++)
        {
            if (arms != null && i < arms.Length && arms[i] != null)
                SetAlpha(arms[i], i == pressed ? armPressedAlpha : 0f);
            if (arrows != null && i < arrows.Length && arrows[i] != null)
                SetAlpha(arrows[i], i == pressed ? 1f : arrowIdleAlpha);
        }
    }

    private static void SetAlpha(Graphic g, float a)
    {
        Color col = g.color;
        col.a = a;
        g.color = col;
    }
}
