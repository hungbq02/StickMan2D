using System;
using UnityEngine;

// Hướng ngắm cung: trên đất Forward / Up, trên không thêm Down (giữ hướng D-pad lúc kéo dây)
public enum BowAim { Forward, Up, Down }

// Thông số cung (WeaponDataSO.bow). Kéo dây 0..fullDrawTime => lực 0..1 quyết định tốc độ, trọng lực, damage.
[Serializable]
public class BowTuning
{
    [Header("Kéo dây")]
    [Tooltip("Giữ bao lâu (giây) thì kéo đầy dây")]
    public float fullDrawTime = 0.55f;
    [Tooltip("Góc ngắm lên / xuống so với phương ngang (độ)")]
    public float aimUpAngle = 40f;
    public float aimDownAngle = 40f;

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
    // Lực kéo 0..1 theo thời gian giữ
    public static float Charge(float heldTime, float fullDrawTime)
    {
        if (fullDrawTime <= 0f) return 1f;
        return Mathf.Clamp01(heldTime / fullDrawTime);
    }

    public static bool IsFull(float charge) => charge >= 1f;

    // Hướng ngắm từ hướng D-pad: lên => Up; xuống chỉ khi trên không => Down; còn lại Forward
    public static BowAim AimFromInput(int moveDirectionY, bool airborne)
    {
        if (moveDirectionY > 0) return BowAim.Up;
        if (moveDirectionY < 0 && airborne) return BowAim.Down;
        return BowAim.Forward;
    }

    // Vector hướng bay (đã chuẩn hoá) theo hướng mặt
    public static Vector2 Direction(BowAim aim, int facing, BowTuning t)
    {
        float deg = aim == BowAim.Up ? t.aimUpAngle : aim == BowAim.Down ? -t.aimDownAngle : 0f;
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
}
