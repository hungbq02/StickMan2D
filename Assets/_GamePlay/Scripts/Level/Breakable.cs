using Kore.Utils.Core;
using UnityEngine;

// Thùng / hũ / thùng nổ: Damageable (phe Neutral — trúng đòn mọi phe) + Health. Hết máu => vỡ: văng mảnh (DebrisPiece),
// có thể rơi bình máu (HealthPickup, PrefabRegistrySO.healthPickup), thùng nổ thì nổ lan (HazardDamage, phá cả thùng bên cạnh).
// Đặt layer Enemy để hitbox / mũi tên của player trúng (Hitbox / Arrow lọc theo layer).
[RequireComponent(typeof(Damageable), typeof(Health))]
public class Breakable : MonoBehaviour
{
    [SerializeField] private Sprite[] debris = new Sprite[0];
    [SerializeField] private float debrisSpeed = 4f;
    [Tooltip("Tỉ lệ rơi bình máu")]
    [SerializeField, Range(0f, 1f)] private float dropChance = 0.3f;

    [Header("Nổ (thùng thuốc nổ) — bán kính 0 = không nổ")]
    [SerializeField] private float explodeRadius;
    [SerializeField] private AttackDataSO explosionDamage;
    [SerializeField] private LayerMask explosionMask;
    [SerializeField] private float explodeDelay = 0.12f; // nổ lan nối tiếp, không cùng một frame
    [SerializeField] private HitFx explosionFx;
    [SerializeField] private float explosionShake = 0.4f;

    private Health health;
    private readonly HazardDamage hazard = new HazardDamage();
    private bool broken;

    private void Awake()
    {
        health = GetComponent<Health>();
        health.OnDeath += HandleDeath;
    }

    private void OnDestroy()
    {
        if (health != null) health.OnDeath -= HandleDeath;
    }

    private void HandleDeath()
    {
        if (broken) return;
        broken = true;
        if (explodeRadius > 0f) Invoke(nameof(Explode), explodeDelay);
        else Break();
    }

    private void Explode()
    {
        Vector2 c = transform.position;
        if (explosionFx != null) ObjectPool.Spawn(explosionFx, c, Quaternion.identity).Init(1, explodeRadius);
        CameraShake.Add(explosionShake);
        Sfx.Play(SfxId.Explosion, c);
        hazard.Circle(c, explodeRadius, explosionMask, explosionDamage, c, 1f, transform);
        Break();
    }

    private void Break()
    {
        if (explodeRadius <= 0f) Sfx.Play(name.Contains("Pot") ? SfxId.PotBreak : SfxId.CrateBreak, transform.position);
        var registry = Service.Get<PrefabRegistrySO>();
        if (registry != null && registry.debris != null)
            foreach (Sprite s in debris)
            {
                Vector2 v = new Vector2(Random.Range(-1f, 1f), Random.Range(0.6f, 1.4f)) * debrisSpeed;
                ObjectPool.Spawn(registry.debris, transform.position, Quaternion.identity).Launch(s, v);
            }
        if (registry != null && registry.healthPickup != null && Random.value < dropChance)
            ObjectPool.Spawn(registry.healthPickup, transform.position + Vector3.up * 0.3f, Quaternion.identity);
        gameObject.SetActive(false);
    }

    private void OnDrawGizmosSelected()
    {
        if (explodeRadius <= 0f) return;
        Gizmos.color = new Color(1f, 0.4f, 0.1f);
        Gizmos.DrawWireSphere(transform.position, explodeRadius);
    }
}
