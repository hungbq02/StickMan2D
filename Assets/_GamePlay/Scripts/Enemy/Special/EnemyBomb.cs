using UnityEngine;

// Bom ném vòng cầu (EnemyBombThrower): bay theo trọng lực, xoay; chạm địa hình / mục tiêu => nổ (damage vùng, phe người ném)
// + để lại vũng lửa (FirePool) trên mặt đất bên dưới.
public class EnemyBomb : MonoBehaviour
{
    [SerializeField] private float gravity = 20f;
    [SerializeField] private float lifetime = 4f;
    [SerializeField] private float radius = 1.1f;
    [SerializeField] private LayerMask groundLayer;
    [SerializeField] private LayerMask targetLayer;
    [SerializeField] private HitFx explosionFx;
    [SerializeField] private FirePool firePool;
    [SerializeField] private float shake = 0.25f;

    private Vector2 velocity;
    private AttackData data;
    private AttackData fireData;
    private bool hasFire;
    private float age;

    public void Launch(Vector2 launchVelocity, AttackData explosion, AttackData? fire)
    {
        velocity = launchVelocity;
        data = explosion;
        hasFire = fire.HasValue;
        if (hasFire) fireData = fire.Value;
        age = 0f;
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age > lifetime) { ObjectPool.Recycle(gameObject); return; }
        velocity += Vector2.down * gravity * Time.deltaTime;
        Vector2 from = transform.position;
        Vector2 step = velocity * Time.deltaTime;
        var hit = Physics2D.CircleCast(from, 0.15f, step.normalized, step.magnitude, groundLayer | targetLayer);
        if (hit.collider != null)
        {
            transform.position = hit.point;
            Explode();
            return;
        }
        transform.position = from + step;
        transform.Rotate(0f, 0f, -360f * Time.deltaTime);
    }

    private void Explode()
    {
        Vector2 c = transform.position;
        if (explosionFx != null) ObjectPool.Spawn(explosionFx, c, Quaternion.identity).Init(1, radius);
        CameraShake.Add(shake);
        Sfx.Play(SfxId.Explosion, c);
        foreach (var col in Physics2D.OverlapCircleAll(c, radius, targetLayer))
        {
            var t = col.GetComponentInParent<IDamageable>();
            if (t == null) continue;
            AttackData d = data;
            d.attackerPosition = c;
            t.TakeDamage(d);
        }
        if (hasFire && firePool != null)
        {
            var ground = Physics2D.Raycast(c + Vector2.up * 0.3f, Vector2.down, 3f, groundLayer);
            Vector2 at = ground.collider != null ? ground.point : c;
            ObjectPool.Spawn(firePool, at, Quaternion.identity).Arm(fireData);
        }
        ObjectPool.Recycle(gameObject);
    }
}
