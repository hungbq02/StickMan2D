using UnityEngine;

// Lính tự nổ: mốc trúng của `fuseAttack` (sau telegraph châm ngòi) => nổ; bị giết trước đó cũng nổ.
// Damage phe Neutral => trúng cả enemy xung quanh (đánh chết nó giữa đám đông là chiến thuật).
[RequireComponent(typeof(EnemyController))]
public class SelfDestruct : MonoBehaviour, IEnemyAttackHandler
{
    [SerializeField] private EnemyAttackSO fuseAttack;
    [SerializeField] private AttackDataSO explosionDamage;
    [SerializeField] private float radius = 1.8f;
    [SerializeField] private LayerMask targets;
    [SerializeField] private HitFx explosionFx;
    [SerializeField] private float shake = 0.45f;

    private Health health;
    private bool exploded;
    private readonly HazardDamage hazard = new HazardDamage();

    private void Awake()
    {
        health = GetComponent<Health>();
        health.OnDeath += Explode;
    }

    private void OnEnable() { exploded = false; hazard.Clear(); }

    private void OnDestroy()
    {
        if (health != null) health.OnDeath -= Explode;
    }

    public void OnAttackHit(EnemyController enemy, EnemyAttackSO attack, int hitIndex)
    {
        if (attack != fuseAttack) return;
        Explode();
        if (health.IsAlive) health.TakeDamage(health.Current); // nổ xong thì chết (OnDeath => Explode đã chặn lặp)
    }

    private void Explode()
    {
        if (exploded) return;
        exploded = true;
        Vector2 c = (Vector2)transform.position + Vector2.up * 0.5f;
        if (explosionFx != null) ObjectPool.Spawn(explosionFx, c, Quaternion.identity).Init(1, radius);
        CameraShake.Add(shake);
        Sfx.Play(SfxId.Explosion, c);
        hazard.Circle(c, radius, targets, explosionDamage, c, 1f, transform);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.4f, 0.1f);
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.5f, radius);
    }
}
