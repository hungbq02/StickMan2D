using UnityEngine;

// Bia / cơ quan: chỉ đòn từ đạn / mũi tên (AttackData.projectile) mới kích hoạt — đặt ngoài tầm cận chiến.
// Trúng => đổi sprite, mở các Gate được gán. Layer Enemy để mũi tên (Arrow.targetLayer) quét trúng.
[RequireComponent(typeof(Collider2D))]
public class BowTarget : MonoBehaviour, IDamageable
{
    [SerializeField] private SpriteRenderer body;
    [SerializeField] private Sprite idleSprite, hitSprite;
    [SerializeField] private Gate[] gates = new Gate[0];
    [SerializeField] private HitFx hitFx;

    public bool Triggered { get; private set; }

    public void TakeDamage(AttackData damageInfo)
    {
        if (Triggered || !damageInfo.projectile) return;
        Triggered = true;
        if (body != null) body.sprite = hitSprite;
        if (hitFx != null) ObjectPool.Spawn(hitFx, transform.position, Quaternion.identity).Init(1, 1f);
        CameraShake.Add(0.15f);
        foreach (var g in gates) if (g != null) g.Open();
    }
}
