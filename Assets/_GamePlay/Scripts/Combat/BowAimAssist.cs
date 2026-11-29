using UnityEngine;

// Hỗ trợ ngắm cung (mobile): mục tiêu còn sống, phe địch (không nhắm vật Neutral), phía trước mặt, trong tầm, không bị địa hình che, mà góc bắn
// trúng nó (tính cả trọng lực mũi tên — BowMath.SolveAngle) lệch hướng đang ngắm ≤ assistCone => nắn về góc đó.
// Gọi mỗi frame lúc kéo dây (vạch ngắm + tư thế theo góc đã nắn) và lúc thả.
public static class BowAimAssist
{
    private static readonly Collider2D[] buffer = new Collider2D[32];

    public static float Apply(Vector2 origin, float deg, int facing, float speed, float gravity, bool airborne, BowTuning t,
        LayerMask targets, LayerMask block, Team sourceTeam, out Collider2D target)
    {
        target = null;
        if (t.assistCone <= 0f || t.assistRange <= 0f) return deg;

        int count = Physics2D.OverlapCircleNonAlloc(origin, t.assistRange, buffer, targets);
        float bestGap = float.MaxValue;
        float bestDeg = deg;
        for (int i = 0; i < count; i++)
        {
            Collider2D col = buffer[i];
            var damageable = col.GetComponentInParent<Damageable>();
            // chỉ nhắm enemy: bỏ cùng phe và phe Neutral (thùng, hũ, bẫy)
            if (damageable == null || damageable.Team == sourceTeam || damageable.Team == Team.Neutral) continue;
            var health = damageable.GetComponent<Health>();
            if (health != null && !health.IsAlive) continue;

            Vector2 aimPoint = col.bounds.center;
            Vector2 delta = aimPoint - origin;
            float dx = delta.x * facing;
            if (dx <= 0.2f) continue;                                         // chỉ mục tiêu phía trước mặt
            if (!BowMath.SolveAngle(dx, delta.y, speed, gravity, out float a)) continue;
            if (!Mathf.Approximately(BowMath.ClampAngle(a, airborne, t), a)) continue; // góc ngoài tầm tư thế
            float gap = BowMath.AngleGap(a, deg);
            if (gap > t.assistCone || gap >= bestGap) continue;
            if (Physics2D.Linecast(origin, aimPoint, block).collider != null) continue;
            bestGap = gap;
            bestDeg = a;
            target = col;
        }
        return bestDeg;
    }
}
