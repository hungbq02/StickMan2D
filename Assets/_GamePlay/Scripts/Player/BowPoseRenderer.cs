using UnityEngine;

// Hình cung theo góc ngắm: Animator vẫn phát clip draw / shoot (nhịp + IsDone), component này thay sprite ở LateUpdate
// (sau Animator) bằng frame đúng góc + lực kéo / tiến trình thả lấy từ BowPoseSet. Đặt cùng object với SpriteRenderer nhân vật.
[RequireComponent(typeof(SpriteRenderer))]
public class BowPoseRenderer : MonoBehaviour
{
    [SerializeField] private BowPoseSet poses;

    private SpriteRenderer spriteRenderer;
    private bool active;
    private bool airborne;
    private bool releasing;
    private float angle;
    private float progress;

    public BowPoseSet Poses => poses;

    private void Awake() => spriteRenderer = GetComponent<SpriteRenderer>();

    // releasing = false: progress = lực kéo; true: progress = tiến trình clip thả dây 0..1
    public void Show(bool inAir, float deg, bool release, float t)
    {
        active = true;
        airborne = inAir;
        angle = deg;
        releasing = release;
        progress = t;
    }

    public void Hide() => active = false;

    private void OnDisable() => active = false;

    private void LateUpdate()
    {
        if (!active || poses == null) return;
        BowPoseSet.Stance stance = poses.Get(airborne);
        Sprite s = releasing ? stance.Release(angle, progress) : stance.Draw(angle, progress);
        if (s != null) spriteRenderer.sprite = s;
    }
}
