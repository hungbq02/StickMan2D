using System;

// Chọn điểm hiện ra của đòn Teleport theo TeleportMode, kẹp trong [minX, maxX] (đấu trường đã trừ nửa thân).
// Không có đấu trường: minX / maxX = ±vô cực (EnemyController còn kẹp thêm theo tường / mép vực).
// Tách khỏi MonoBehaviour để test được (EditMode).
public static class EnemyBlink
{
    // distance: khoảng cách mong muốn tới mục tiêu. minGap: không hiện ra sát mục tiêu hơn khoảng này (tránh đè lên người).
    // random01: chỉ dùng cho RandomInArena.
    public static float ResolveX(TeleportMode mode, float selfX, float targetX, float distance,
                                 float minX, float maxX, float minGap, float random01)
    {
        if (minX > maxX) // đấu trường hẹp hơn thân => đứng giữa
            return (minX + maxX) * 0.5f;
        distance = Math.Max(distance, minGap);

        switch (mode)
        {
            case TeleportMode.AwayFromTarget:
                return Away(selfX, targetX, distance, minX, maxX);

            case TeleportMode.RandomInArena:
            {
                float lo = float.IsNegativeInfinity(minX) ? targetX - distance : minX;
                float hi = float.IsPositiveInfinity(maxX) ? targetX + distance : maxX;
                float leftLen = Math.Max(0f, Math.Min(hi, targetX - minGap) - lo);
                float rightLen = Math.Max(0f, hi - Math.Max(lo, targetX + minGap));
                float total = leftLen + rightLen;
                if (total <= 0f) return Away(selfX, targetX, distance, minX, maxX);
                float pick = Clamp01(random01) * total;
                return pick < leftLen ? lo + pick : Math.Max(lo, targetX + minGap) + (pick - leftLen);
            }

            default: // BehindTarget: sang phía bên kia mục tiêu; bị tường chặn sát quá thì hiện ra phía trước
            {
                float side = Side(targetX - selfX);
                float behind = Clamp(targetX + side * distance, minX, maxX);
                if (Math.Abs(behind - targetX) >= minGap) return behind;
                float front = Clamp(targetX - side * distance, minX, maxX);
                return Math.Abs(front - targetX) > Math.Abs(behind - targetX) ? front : behind;
            }
        }
    }

    // Ra xa mục tiêu: phía nào còn xa hơn sau khi kẹp; bằng nhau thì giữ phía đang đứng (không băng qua người)
    private static float Away(float selfX, float targetX, float distance, float minX, float maxX)
    {
        float ownSide = Side(selfX - targetX);
        float own = Clamp(targetX + ownSide * distance, minX, maxX);
        float other = Clamp(targetX - ownSide * distance, minX, maxX);
        return Math.Abs(other - targetX) > Math.Abs(own - targetX) + 0.01f ? other : own;
    }

    private static float Side(float dx) => dx < 0f ? -1f : 1f;
    private static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;
    private static float Clamp01(float v) => v < 0f ? 0f : v >= 1f ? 0.9999f : v;
}
