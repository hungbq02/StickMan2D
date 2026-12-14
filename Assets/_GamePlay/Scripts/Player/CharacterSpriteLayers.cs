using UnityEngine;
using UnityEngine.Rendering;

// Hình nhân vật nhiều lớp: thân (SpriteRenderer chính, Animator điều khiển) + các lớp phủ (tay / vũ khí...) vẽ trên thân.
// Là NƠI DUY NHẤT ghi SpriteRenderer.enabled của các lớp này — chạy cuối LateUpdate (sau Animator và các nguồn hình).
// Nguồn hình nộp mỗi frame (immediate mode): SubmitBody thay sprite thân, SubmitOverlay đặt sprite + vị trí lớp phủ.
// Frame nào không nộp thì thân giữ sprite của Animator, lớp phủ trống => không có trạng thái bật/tắt nào bị kẹt khi
// đổi state (bị đánh, đổi vũ khí, chết...). Nhấp nháy bất tử chỉ đặt Visible; lớp không có sprite không bao giờ hiện.
// Trang bị (EQ-02, `Gear`): áo choàng sau thân, giáp + mũ trước thân, đặt theo điểm neo của sprite thân CUỐI CÙNG
// (sau Animator và SubmitBody) tra trong GearLibrary; sprite thân không có neo => ẩn trang bị frame đó.
// Skin (EQ-03): bộ có frame AI vẽ lại => thay sprite thân bằng frame skin, không vẽ lớp trang bị; tra theo frame dùng SourceSprite.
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

    private GearSet gear;
    private GearLibrary gearLibrary;
    private SpriteRenderer gearCape, gearVest, gearHelm;
    private Sprite shownSkin, shownSource; // skin đang hiện thay cho frame gốc nào

    // Frame thân gốc (Animator / SubmitBody) — dùng thay Body.sprite khi tra bảng theo frame (thân có thể đang hiện skin)
    public Sprite SourceSprite => shownSkin != null && Body.sprite == shownSkin ? shownSource : Body.sprite;

    // Nhấp nháy bất tử (InvulnerabilityBlink) ẩn / hiện cả nhân vật
    public bool Visible { get; set; } = true;
    public SpriteRenderer Body => body != null ? body : body = GetComponent<SpriteRenderer>();
    public int OverlayCount => overlays.Length;
    public SpriteRenderer Overlay(int index) => overlays[index];

    // Bộ trang bị đang mặc (null = không). Lần đầu mặc mới tạo lớp + SortingGroup (không mặc => y như trước).
    public GearSet Gear
    {
        get => gear;
        set
        {
            gear = value;
            if (gear != null) EnsureGearLayers();
            Apply();
        }
    }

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
        if (r != null && (r == gearCape || r == gearVest || r == gearHelm)) return true;
        return false;
    }

    private void LateUpdate() => Apply();

    private void OnDisable()
    {
        for (int i = 0; i < overlays.Length; i++) overlaySprites[i] = null;
        bodyOverride = null;
    }

    // Thứ tự trong SortingGroup (cả nhân vật vẫn xếp với thế giới theo thứ tự của thân như cũ):
    // áo choàng (thân −1) < thân < giáp < mũ < lớp phủ vũ khí (đẩy lên +2: cung luôn đè lên người)
    private void EnsureGearLayers()
    {
        if (gearHelm != null) return;
        gearLibrary = GearLibrary.Load();
        int order = Body.sortingOrder;
        if (!TryGetComponent(out SortingGroup group)) group = gameObject.AddComponent<SortingGroup>();
        group.sortingLayerID = Body.sortingLayerID;
        group.sortingOrder = order;
        foreach (SpriteRenderer o in overlays) if (o != null) o.sortingOrder += 2;
        gearCape = CreateGearRenderer("GearCape", order - 1);
        gearVest = CreateGearRenderer("GearVest", order + 1);
        gearHelm = CreateGearRenderer("GearHelm", order + 2);
    }

    private SpriteRenderer CreateGearRenderer(string name, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sortingLayerID = Body.sortingLayerID;
        r.sortingOrder = order;
        r.sharedMaterial = Body.sharedMaterial;
        r.enabled = false;
        return r;
    }

    private void ApplyGear()
    {
        if (gearHelm == null) return;
        GearAnchor anchor = default;
        bool show = Visible && Body.enabled && gear != null && gearLibrary != null && shownSkin == null
                    && gearLibrary.TryGetAnchor(Body.sprite, out anchor);
        if (!show)
        {
            gearCape.enabled = gearVest.enabled = gearHelm.enabled = false;
            return;
        }
        float s = Mathf.Sqrt(anchor.headScale.x * anchor.headScale.y);
        Place(gearHelm, anchor.back ? gear.helmBack : gear.helm, anchor.head, anchor.tilt * gearLibrary.helmTiltFactor, anchor.headScale);
        // quay lưng: áo choàng phủ lên lưng (trước thân, lật), không thấy giáp
        gearCape.sortingOrder = Body.sortingOrder + (anchor.back ? 1 : -1);
        gearCape.flipX = anchor.back;
        Place(gearCape, gear.cape, anchor.neck, anchor.back ? 0f : anchor.tilt, new Vector2(s, s));
        Place(gearVest, anchor.back ? null : gear.vest, anchor.torso, anchor.tilt, new Vector2(s, s));
    }

    // Skin (EQ-03): thay frame thân gốc bằng frame AI vẽ lại mặc sẵn bộ đồ (cùng cỡ / pivot) => không cần lớp trang bị
    private void ApplySkin()
    {
        Sprite source = Body.sprite;
        Sprite skin = gear != null ? gear.SkinOf(source) : null;
        shownSkin = skin;
        shownSource = skin != null ? source : null;
        if (skin != null) Body.sprite = skin;
    }

    private static void Place(SpriteRenderer r, Sprite sprite, Vector2 position, float rotation, Vector2 scale)
    {
        r.sprite = sprite;
        r.enabled = sprite != null;
        if (sprite == null) return;
        r.transform.localPosition = position;
        r.transform.localRotation = Quaternion.Euler(0f, 0f, rotation);
        r.transform.localScale = new Vector3(scale.x, scale.y, 1f);
    }

    private void Apply()
    {
        if (bodyOverride != null) Body.sprite = bodyOverride;
        else if (shownSkin != null && Body.sprite == shownSkin) Body.sprite = shownSource; // Animator chưa ghi lại frame này
        ApplySkin();
        Body.enabled = Visible;
        for (int i = 0; i < overlays.Length; i++)
        {
            SpriteRenderer o = overlays[i];
            if (o == null) continue;
            Sprite s = overlaySprites != null ? overlaySprites[i] : null;
            Sprite skin = s != null && gear != null ? gear.SkinOf(s) : null; // lớp tay + vũ khí của bộ (EQ-03)
            o.sprite = skin != null ? skin : s;
            o.enabled = Visible && s != null;
            if (s != null)
            {
                o.transform.localPosition = overlayPositions[i];
                o.transform.localRotation = Quaternion.Euler(0f, 0f, overlayRotations[i]);
            }
        }
        ApplyGear();
        // nộp lại ở frame sau — không nộp = trống
        bodyOverride = null;
        if (overlaySprites != null)
            for (int i = 0; i < overlaySprites.Length; i++) overlaySprites[i] = null;
    }
}
