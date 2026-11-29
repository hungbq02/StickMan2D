using System.Collections.Generic;
using UnityEngine;

// Damage của bẫy / vật trong màn (gai, rìu con lắc, thùng nổ...): quét mọi IDamageable chạm vùng, mỗi mục tiêu 1 lần mỗi `cooldown` giây.
// Phe Neutral => trúng cả player lẫn enemy. Knockback đẩy từ `source` (hoặc thẳng lên với launchUp của data).
public class HazardDamage
{
    private static readonly Collider2D[] buffer = new Collider2D[32];
    private readonly Dictionary<IDamageable, float> lastHit = new Dictionary<IDamageable, float>();

    public int Box(Vector2 center, Vector2 size, float angle, LayerMask mask, AttackDataSO data, Vector2 source, float cooldown, Transform ignore = null)
    {
        int n = Physics2D.OverlapBoxNonAlloc(center, size, angle, buffer, mask);
        return Apply(n, data, source, cooldown, ignore);
    }

    public int Circle(Vector2 center, float radius, LayerMask mask, AttackDataSO data, Vector2 source, float cooldown, Transform ignore = null)
    {
        int n = Physics2D.OverlapCircleNonAlloc(center, radius, buffer, mask);
        return Apply(n, data, source, cooldown, ignore);
    }

    private int Apply(int count, AttackDataSO data, Vector2 source, float cooldown, Transform ignore)
    {
        if (data == null) return 0;
        int hits = 0;
        for (int i = 0; i < count; i++)
        {
            Collider2D col = buffer[i];
            if (ignore != null && col.transform.IsChildOf(ignore)) continue;
            var target = col.GetComponentInParent<IDamageable>();
            if (target == null) continue;
            if (lastHit.TryGetValue(target, out float t) && Time.time - t < cooldown) continue;
            lastHit[target] = Time.time;
            var attack = new AttackData(data, source) { sourceTeam = Team.Neutral };
            target.TakeDamage(attack);
            hits++;
        }
        return hits;
    }

    public void Clear() => lastHit.Clear();
}
