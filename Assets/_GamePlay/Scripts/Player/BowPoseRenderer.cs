using UnityEngine;

// Hình cung theo góc ngắm: Animator vẫn phát clip draw / shoot (nhịp + IsDone); mỗi LateUpdate component này NỘP hình
// đúng góc + lực kéo / tiến trình thả (BowPoseSet) cho CharacterSpriteLayers — không tự bật / tắt renderer nào.
// Đang đi trên đất lúc kéo dây: thân = thân đi bộ (không tay) theo nhịp bước, lớp phủ WeaponOverlay = tay + cung đặt ở vai
// của frame đó; đi lùi (ngắm một hướng, đi hướng kia) thì bước ngược. Hide / không Show => không nộp => Animator + lớp phủ trống.
[RequireComponent(typeof(CharacterSpriteLayers))]
public class BowPoseRenderer : MonoBehaviour
{
    public const int WeaponOverlay = 0; // chỉ số lớp phủ tay + vũ khí trong CharacterSpriteLayers

    [SerializeField] private BowPoseSet poses;

    private CharacterSpriteLayers layers;
    private bool active;
    private bool airborne;
    private bool releasing;
    private float angle;
    private float progress;
    private int walkDir;      // 0 đứng, +1 đi tới, -1 đi lùi (so với hướng mặt)
    private readonly WalkCycle cycle = new WalkCycle();

    public BowPoseSet Poses => poses;
    // Trên đất dùng thân đi bộ + lớp tay / cung xoay mượt quanh vai: khi đang đi, hoặc khi ngắm chúc xuống thấp hơn
    // frame thế đứng thấp nhất (thế đứng chỉ có -15..90, bậc 15°)
    public bool IsWalking => active && !airborne && poses != null && poses.HasWalk
                             && (walkDir != 0 || (poses.ground.angles.Length > 0 && angle < poses.ground.angles[0] - 1f));

    private void Awake() => layers = GetComponent<CharacterSpriteLayers>();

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
    }

    // Vai trước hiện tại (local) — điểm xuất phát mũi tên bám theo nhịp bước
    public Vector2 CurrentShoulder(bool inAir)
    {
        if (poses == null) return Vector2.zero;
        if (IsWalking) return poses.walk.body.shoulders[cycle.Frame];
        return poses.Get(inAir).shoulder;
    }

    private void OnDisable() => Hide();

    private void LateUpdate()
    {
        if (!active || poses == null) return;
        if (IsWalking)
        {
            WalkBodySet body = poses.walk.body;
            cycle.Advance(walkDir, body.fps, body.bodies.Length, Time.deltaTime);
            layers.SubmitBody(body.bodies[cycle.Frame]);
            layers.SubmitOverlay(WeaponOverlay, poses.WalkOverlay(releasing, angle, progress), body.shoulders[cycle.Frame],
                angle - poses.WalkOverlayAngle(angle));
            return;
        }
        BowPoseSet.Stance stance = poses.Get(airborne);
        layers.SubmitBody(releasing ? stance.Release(angle, progress) : stance.Draw(angle, progress));
    }
}
