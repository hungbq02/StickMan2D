using System.Collections.Generic;
using UnityEngine;

public enum HitboxType
{
    OverlapCircle,
    CircleCast
}

public class Hitbox : MonoBehaviour
{
    [SerializeField] private HitboxType hitboxType = HitboxType.OverlapCircle;
    [SerializeField] private float radius = 0.5f;
    [SerializeField] private LayerMask targetLayer;

    [Header("Only for CircleCast")]
    [SerializeField] private Vector2 castDirection = new Vector2(1f, -0.3f);
    [SerializeField] private float castDistance = 2f;

    // Buffer tái sử dụng => không cấp phát mảng mới mỗi đòn
    private readonly List<Collider2D> overlapResults = new List<Collider2D>();
    private readonly List<RaycastHit2D> castResults = new List<RaycastHit2D>();
    // Mỗi IDamageable chỉ nhận damage 1 lần / đòn, kể cả khi có nhiều collider bị trúng
    private readonly HashSet<IDamageable> hitTargets = new HashSet<IDamageable>();

    public void CheckHit(AttackData attackData, int facingDirection = 1)
    {
        hitTargets.Clear();
        CheckHit(attackData, facingDirection, hitTargets);
    }

    // Kiểm trúng với tập "đã trúng" do bên gọi giữ (đòn kiểm nhiều lần như cú đá chéo: mỗi mục tiêu 1 lần / cả đòn).
    // Trả về số mục tiêu MỚI trúng lần này.
    public int CheckHit(AttackData attackData, int facingDirection, HashSet<IDamageable> alreadyHit)
    {
        int hits = 0;
        ContactFilter2D filter = CreateFilter();

        if (hitboxType == HitboxType.OverlapCircle)
        {
            Physics2D.OverlapCircle(transform.position, radius, filter, overlapResults);
            foreach (Collider2D collider in overlapResults)
            {
                if (TryHit(collider, attackData, alreadyHit)) hits++;
            }
        }
        else if (hitboxType == HitboxType.CircleCast)
        {
            Physics2D.CircleCast(transform.position, radius, GetCastDirection(facingDirection), filter, castResults, castDistance);
            foreach (RaycastHit2D hit in castResults)
            {
                if (TryHit(hit.collider, attackData, alreadyHit)) hits++;
            }
        }
        return hits;
    }

    private ContactFilter2D CreateFilter()
    {
        var filter = new ContactFilter2D();
        filter.SetLayerMask(targetLayer);
        filter.useTriggers = Physics2D.queriesHitTriggers; // giữ hành vi như OverlapCircleAll/CircleCastAll
        return filter;
    }

    // Điều chỉnh hướng cast theo hướng mặt của Player
    private Vector2 GetCastDirection(int facingDirection)
    {
        return new Vector2(facingDirection, castDirection.y).normalized;
    }

    private static bool TryHit(Collider2D collider, AttackData attackData, HashSet<IDamageable> alreadyHit)
    {
        IDamageable iDamageable = collider.GetComponent<IDamageable>();
        if (iDamageable == null || !alreadyHit.Add(iDamageable)) return false;
        iDamageable.TakeDamage(attackData);
        return true;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, radius);

        if (hitboxType == HitboxType.CircleCast)
        {
            int facing = transform.right.x >= 0 ? 1 : -1;
            Vector3 castEnd = transform.position + (Vector3)(GetCastDirection(facing) * castDistance);
            Gizmos.DrawLine(transform.position, castEnd);
            Gizmos.DrawWireSphere(castEnd, radius);
        }
    }
}
