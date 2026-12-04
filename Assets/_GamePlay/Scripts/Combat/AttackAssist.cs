using System.Collections.Generic;
using UnityEngine;

// Trợ lực ra đòn cận chiến (CB-18): mỗi bước đòn tìm enemy gần nhất trong tầm (ưu tiên hướng đang giữ), quay mặt về nó
// và nối dài bước lao tới sát nó — đánh trúng dễ hơn, không phải căn khoảng cách từng chút. Phần tính thuần có EditMode test.
public static class AttackAssist
{
    private const int EnemyLayerMask = 1 << 7; // layer 7 Enemy
    private static readonly Collider2D[] Buffer = new Collider2D[16];

    /// <summary>Chỉ số mục tiêu gần nhất theo trục ngang: |dx| ≤ range, |dy| ≤ maxDy, cùng phía heldDir (0 = cả 2 phía). -1 = không có.</summary>
    public static int Pick(Vector2 self, IReadOnlyList<Vector2> targets, float range, float maxDy, int heldDir)
    {
        int best = -1;
        float bestDx = float.MaxValue;
        for (int i = 0; i < targets.Count; i++)
        {
            Vector2 d = targets[i] - self;
            float adx = Mathf.Abs(d.x);
            if (adx > range || Mathf.Abs(d.y) > maxDy) continue;
            if (heldDir != 0 && d.x * heldDir < 0f) continue;
            if (adx < bestDx)
            {
                bestDx = adx;
                best = i;
            }
        }
        return best;
    }

    /// <summary>Quãng lao: tới cách mục tiêu stopDistance (gap = khoảng trống tới mép mục tiêu), không ngắn hơn bước gốc, nối dài tối đa maxExtra.</summary>
    public static float Lunge(float gap, float baseDistance, float stopDistance, float maxExtra)
    {
        return Mathf.Clamp(gap - stopDistance, baseDistance, baseDistance + maxExtra);
    }

    /// <summary>Tìm enemy còn sống gần nhất (theo tâm collider). gap = khoảng trống ngang từ tâm self tới mép mục tiêu.</summary>
    public static bool TryFind(Vector2 self, float range, float maxDy, int heldDir, out float targetX, out float gap)
    {
        targetX = 0f;
        gap = 0f;
        int n = Physics2D.OverlapCircleNonAlloc(self, range + 1f, Buffer, EnemyLayerMask);
        var centers = new List<Vector2>(n);
        var widths = new List<float>(n);
        for (int i = 0; i < n; i++)
        {
            var dmg = Buffer[i].GetComponentInParent<Damageable>();
            if (dmg == null || dmg.Team != Team.Enemy || dmg.IsInvulnerable) continue;
            var health = dmg.GetComponent<Health>();
            if (health != null && !health.IsAlive) continue;
            Bounds b = Buffer[i].bounds;
            centers.Add(b.center);
            widths.Add(b.extents.x);
        }
        int pick = Pick(self, centers, range, maxDy, heldDir);
        if (pick < 0) return false;
        targetX = centers[pick].x;
        gap = Mathf.Max(0f, Mathf.Abs(targetX - self.x) - widths[pick]);
        return true;
    }
}
