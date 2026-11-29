using UnityEngine;

// Hình cung theo góc ngắm: Animator vẫn phát clip draw / shoot (nhịp + IsDone), component này thay sprite ở LateUpdate
// (sau Animator) bằng frame đúng góc + lực kéo / tiến trình thả lấy từ BowPoseSet. Đặt cùng object với SpriteRenderer nhân vật.
// Đang đi trên đất lúc kéo dây: sprite chính = thân đi bộ (không tay) theo nhịp bước, lớp tay + cung (overlay, vẽ trên thân)
// đặt ở vai của frame đó; đi lùi (ngắm một hướng, đi hướng kia) thì bước ngược.
[RequireComponent(typeof(SpriteRenderer))]
public class BowPoseRenderer : MonoBehaviour
{
    [SerializeField] private BowPoseSet poses;
    [Tooltip("SpriteRenderer con vẽ lớp tay + cung lúc đi (sortingOrder cao hơn nhân vật)")]
    [SerializeField] private SpriteRenderer overlay;

    private SpriteRenderer spriteRenderer;
    private bool active;
    private bool airborne;
    private bool releasing;
    private float angle;
    private float progress;
    private int walkDir;      // 0 đứng, +1 đi tới, -1 đi lùi (so với hướng mặt)
    private float walkTime;
    private int walkFrame;

    public BowPoseSet Poses => poses;
    public bool IsWalking => active && !airborne && walkDir != 0 && poses != null && poses.HasWalk && overlay != null;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        HideOverlay();
    }

    // releasing = false: progress = lực kéo; true: progress = tiến trình clip thả dây 0..1. walk: -1 / 0 / +1 so với hướng mặt
    public void Show(bool inAir, float deg, bool release, float t, int walk = 0)
    {
        active = true;
        airborne = inAir;
        angle = deg;
        releasing = release;
        progress = t;
        walkDir = walk;
    }

    public void Hide()
    {
        active = false;
        walkDir = 0;
        HideOverlay();
    }

    // Vai trước hiện tại (local) — điểm xuất phát mũi tên bám theo nhịp bước
    public Vector2 CurrentShoulder(bool inAir)
    {
        if (poses == null) return Vector2.zero;
        if (IsWalking) return poses.walk.shoulders[walkFrame];
        return poses.Get(inAir).shoulder;
    }

    private void OnDisable() => Hide();

    private void LateUpdate()
    {
        if (!active || poses == null) return;
        if (IsWalking)
        {
            int n = poses.walk.bodies.Length;
            walkTime += Time.deltaTime * walkDir * poses.walk.fps;
            walkFrame = ((Mathf.FloorToInt(walkTime) % n) + n) % n;
            spriteRenderer.sprite = poses.walk.bodies[walkFrame];
            overlay.enabled = true;
            overlay.sprite = poses.WalkOverlay(releasing, angle, progress);
            overlay.transform.localPosition = poses.walk.shoulders[walkFrame];
            return;
        }
        HideOverlay();
        BowPoseSet.Stance stance = poses.Get(airborne);
        Sprite s = releasing ? stance.Release(angle, progress) : stance.Draw(angle, progress);
        if (s != null) spriteRenderer.sprite = s;
    }

    private void HideOverlay()
    {
        if (overlay != null) overlay.enabled = false;
    }
}
