using System;
using UnityEngine;

// Thông số cung (WeaponDataSO.bow). Kéo dây 0..fullDrawTime => lực 0..1 quyết định tốc độ, trọng lực, damage.
// Góc ngắm tính bằng độ so với hướng mặt (+ = lên): rê ngón cái trên nút đánh (AimDragButton) hoặc D-pad lên / xuống.
[Serializable]
public class BowTuning
{
    [Header("Kéo dây")]
    [Tooltip("Giữ bao lâu (giây) thì kéo đầy dây")]
    public float fullDrawTime = 0.55f;

    [Header("Ngắm")]
    [Tooltip("Rê ngón cái trên nút đánh quá khoảng này (đơn vị canvas) mới tính là ngắm")]
    public float dragDeadZone = 40f;
    [Tooltip("Góc khi ngắm bằng D-pad / bàn phím (giữ lên = +góc, trên không giữ xuống = -góc)")]
    public float keyAimAngle = 45f;
    [Tooltip("Góc thấp nhất khi đứng trên đất / trên không (độ, âm = chúc xuống). Cao nhất 90 = thẳng lên")]
    public float minGroundAngle = -15f;
    public float minAirAngle = -75f;

    [Header("Đi lúc kéo dây (trên đất)")]
    [Tooltip("Tốc độ đi khi đang kéo dây / vừa bắn = tỉ lệ này × moveSpeed (0 = đứng yên)")]
    [Range(0f, 1f)] public float drawMoveSpeedRatio = 0.4f;

    [Header("Hỗ trợ ngắm")]
    [Tooltip("Mục tiêu lệch hướng ngắm không quá góc này (độ) thì mũi tên nắn về phía nó (0 = tắt)")]
    public float assistCone = 15f;
    [Tooltip("Tầm tìm mục tiêu (unit)")]
    public float assistRange = 14f;

    [Header("Mũi tên")]
    [Tooltip("Tốc độ bay lúc chưa kéo (bắn nhanh) / kéo đầy (unit/s)")]
    public float minSpeed = 15f;
    public float maxSpeed = 30f;
    [Tooltip("Trọng lực kéo mũi tên (unit/s²) lúc chưa kéo — kéo càng đầy càng giảm, đầy dây = bay thẳng")]
    public float maxGravity = 22f;
    [Tooltip("Mũi kéo đầy xuyên qua tối đa bao nhiêu mục tiêu")]
    public int fullPierce = 3;

    [Header("Mũi kéo đầy cắm tường => bậc đứng tạm (one-way)")]
    public bool stickToWalls = true;
    [Tooltip("Mũi cắm tường tồn tại bao lâu (giây)")]
    public float stuckLifetime = 6f;
    [Tooltip("Số mũi cắm cùng lúc tối đa — mũi cũ nhất biến mất")]
    public int maxStuckArrows = 3;

    [Header("Kéo dây trên không: rơi chậm để ngắm")]
    [Tooltip("Tổng thời gian (giây) được rơi chậm mỗi lần rời đất")]
    public float airHangTime = 0.7f;
    [Tooltip("Tốc độ rơi tối đa khi đang rơi chậm (unit/s)")]
    public float airHangFallSpeed = 1.5f;

    [Header("Cảm giác")]
    [Tooltip("Biên độ rung nhân vật khi giữ đầy dây (unit)")]
    public float fullDrawShake = 0.015f;
}

// Phép tính thuần của cung — tách riêng để test
public static class BowMath
{
    public const float MaxAngle = 90f;

    // Lực kéo 0..1 theo thời gian giữ
    public static float Charge(float heldTime, float fullDrawTime)
    {
        if (fullDrawTime <= 0f) return 1f;
        return Mathf.Clamp01(heldTime / fullDrawTime);
    }

    public static bool IsFull(float charge) => charge >= 1f;

    public static float ClampAngle(float deg, bool airborne, BowTuning t)
    {
        return Mathf.Clamp(deg, airborne ? t.minAirAngle : t.minGroundAngle, MaxAngle);
    }

    // Ngắm bằng D-pad / bàn phím: lên => +keyAimAngle; xuống chỉ khi trên không => -keyAimAngle; còn lại ngang
    public static float AngleFromKeys(int moveDirectionY, bool airborne, BowTuning t)
    {
        if (moveDirectionY > 0) return t.keyAimAngle;
        if (moveDirectionY < 0 && airborne) return ClampAngle(-t.keyAimAngle, true, t);
        return 0f;
    }

    // Ngắm bằng rê ngón cái (vector kéo, đơn vị canvas, y lên): chỉ hướng => góc so với hướng mặt mới.
    // false = kéo chưa quá dead zone (không ngắm bằng kéo). facing: hướng mặt theo phía kéo (giữ nguyên nếu kéo gần thẳng đứng).
    public static bool AngleFromDrag(Vector2 drag, bool airborne, BowTuning t, int currentFacing, out float deg, out int facing)
    {
        facing = currentFacing;
        deg = 0f;
        if (drag.magnitude < t.dragDeadZone) return false;
        if (Mathf.Abs(drag.x) > t.dragDeadZone * 0.35f) facing = drag.x > 0f ? 1 : -1;
        deg = ClampAngle(Mathf.Atan2(drag.y, Mathf.Abs(drag.x)) * Mathf.Rad2Deg, airborne, t);
        return true;
    }

    // Vector hướng bay (đã chuẩn hoá) theo góc (độ, + = lên) và hướng mặt
    public static Vector2 Direction(float deg, int facing)
    {
        float rad = deg * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(rad) * facing, Mathf.Sin(rad));
    }

    public static float Speed(float charge, BowTuning t) => Mathf.Lerp(t.minSpeed, t.maxSpeed, charge);

    // Đầy dây = 0 (bay thẳng); bắn nhanh = maxGravity (cầu vồng)
    public static float Gravity(float charge, BowTuning t) => IsFull(charge) ? 0f : Mathf.Lerp(t.maxGravity, t.maxGravity * 0.15f, charge);

    // Số mục tiêu mũi tên trúng được: đầy dây = fullPierce, còn lại 1
    public static int Pierce(float charge, BowTuning t) => IsFull(charge) ? Mathf.Max(1, t.fullPierce) : 1;

    // Vị trí sau thời gian time (quỹ đạo parabol) — dùng cho vạch ngắm
    public static Vector2 PointAt(Vector2 origin, Vector2 velocity, float gravity, float time)
    {
        return origin + velocity * time + 0.5f * gravity * time * time * Vector2.down;
    }

    // Góc bắn (độ, so với phương ngang về phía mục tiêu) để trúng điểm lệch (dx > 0 về phía mặt, dy lên) với tốc độ / trọng lực đã cho.
    // Chọn quỹ đạo thấp. false = ngoài tầm với.
    public static bool SolveAngle(float dx, float dy, float speed, float gravity, out float deg)
    {
        deg = 0f;
        if (dx <= 0.0001f || speed <= 0f) return false;
        if (gravity <= 0.0001f)
        {
            deg = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
            return true;
        }
        float v2 = speed * speed;
        float disc = v2 * v2 - gravity * (gravity * dx * dx + 2f * dy * v2);
        if (disc < 0f) return false;
        deg = Mathf.Atan((v2 - Mathf.Sqrt(disc)) / (gravity * dx)) * Mathf.Rad2Deg;
        return true;
    }

    // Chênh lệch nhỏ nhất giữa 2 góc (độ)
    public static float AngleGap(float a, float b) => Mathf.Abs(Mathf.DeltaAngle(a, b));
}
