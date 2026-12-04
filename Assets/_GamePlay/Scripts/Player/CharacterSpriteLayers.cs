using UnityEngine;

// Hình nhân vật nhiều lớp: thân (SpriteRenderer chính, Animator điều khiển) + các lớp phủ (tay / vũ khí...) vẽ trên thân.
// Là NƠI DUY NHẤT ghi SpriteRenderer.enabled của các lớp này — chạy cuối LateUpdate (sau Animator và các nguồn hình).
// Nguồn hình nộp mỗi frame (immediate mode): SubmitBody thay sprite thân, SubmitOverlay đặt sprite + vị trí lớp phủ.
// Frame nào không nộp thì thân giữ sprite của Animator, lớp phủ trống => không có trạng thái bật/tắt nào bị kẹt khi
// đổi state (bị đánh, đổi vũ khí, chết...). Nhấp nháy bất tử chỉ đặt Visible; lớp không có sprite không bao giờ hiện.
[DefaultExecutionOrder(1000)]
[RequireComponent(typeof(SpriteRenderer))]
public class CharacterSpriteLayers : MonoBehaviour
{
    [Tooltip("Lớp phủ theo thứ tự (sortingOrder cao hơn thân)")]
    [SerializeField] private SpriteRenderer[] overlays = new SpriteRenderer[0];

    private SpriteRenderer body;
    private Sprite bodyOverride;
    private Sprite[] overlaySprites;
    private Vector2[] overlayPositions;
    private float[] overlayRotations;

    // Nhấp nháy bất tử (InvulnerabilityBlink) ẩn / hiện cả nhân vật
    public bool Visible { get; set; } = true;
    public SpriteRenderer Body => body != null ? body : body = GetComponent<SpriteRenderer>();
    public int OverlayCount => overlays.Length;
    public SpriteRenderer Overlay(int index) => overlays[index];

    private void Awake()
    {
        body = GetComponent<SpriteRenderer>();
        overlaySprites = new Sprite[overlays.Length];
        overlayPositions = new Vector2[overlays.Length];
        overlayRotations = new float[overlays.Length];
        Apply();
    }

    // Thay sprite thân cho frame này (sau Animator)
    public void SubmitBody(Sprite sprite) => bodyOverride = sprite;

    // Đặt lớp phủ cho frame này: sprite + vị trí local (tâm sprite)
    // rotation: độ, quay quanh pivot của sprite lớp phủ (vd tay + cung quay quanh vai theo phần lẻ của góc ngắm)
    public void SubmitOverlay(int index, Sprite sprite, Vector2 localPosition, float rotation = 0f)
    {
        if (index < 0 || index >= overlays.Length) return;
        overlaySprites[index] = sprite;
        overlayPositions[index] = localPosition;
        overlayRotations[index] = rotation;
    }

    public bool IsRenderer(SpriteRenderer r)
    {
        if (r == Body) return true;
        foreach (var o in overlays) if (o == r) return true;
        return false;
    }

    private void LateUpdate() => Apply();

    private void OnDisable()
    {
        for (int i = 0; i < overlays.Length; i++) overlaySprites[i] = null;
        bodyOverride = null;
    }

    private void Apply()
    {
        if (bodyOverride != null) Body.sprite = bodyOverride;
        Body.enabled = Visible;
        for (int i = 0; i < overlays.Length; i++)
        {
            SpriteRenderer o = overlays[i];
            if (o == null) continue;
            Sprite s = overlaySprites != null ? overlaySprites[i] : null;
            o.sprite = s;
            o.enabled = Visible && s != null;
            if (s != null)
            {
                o.transform.localPosition = overlayPositions[i];
                o.transform.localRotation = Quaternion.Euler(0f, 0f, overlayRotations[i]);
            }
        }
        // nộp lại ở frame sau — không nộp = trống
        bodyOverride = null;
        if (overlaySprites != null)
            for (int i = 0; i < overlaySprites.Length; i++) overlaySprites[i] = null;
    }
}
