using UnityEngine;

[RequireComponent(typeof(Damageable))]
[RequireComponent(typeof(Rigidbody2D))]
public class KnockbackEffect : MonoBehaviour
{
    [Tooltip("Hệ số nhận đòn hất tung (AttackData.launchUp): 1 = đủ, 0 = không bị hất (boss to)")]
    [SerializeField, Range(0f, 1f)] private float launchMultiplier = 1f;

    private Rigidbody2D rb;
    private Damageable damageable;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        damageable = GetComponent<Damageable>();
        damageable.OnDamaged += OnDamaged;
    }

    private void OnDestroy()
    {
        damageable.OnDamaged -= OnDamaged;
    }

    private void OnDamaged(int damage, AttackData data)
    {
        float launch = data.launchUp * launchMultiplier;
        if (launch > 0f)
        {
            // hất tung: đẩy lùi theo phương ngang + vận tốc dọc cố định (không phụ thuộc chênh độ cao)
            float side = Mathf.Sign(transform.position.x - data.attackerPosition.x);
            rb.velocity = new Vector2(side * data.knockbackForce, launch);
            return;
        }
        if (data.knockbackForce <= 0f) return;

        Vector2 dir = ((Vector2)transform.position - data.attackerPosition).normalized;
        rb.velocity = dir * data.knockbackForce;
    }
}
