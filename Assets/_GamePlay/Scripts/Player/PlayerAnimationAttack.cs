using Kore.Utils.Core;
using UnityEngine;

// FighterAttack / SwordAttack / FighterAirAttack được gọi từ Animation Event — không đổi tên.
// Tham số int của event = bước đòn của clip: 0 = đòn trên không, 1..3 = bước combo (xem WeaponAttackManager).
// Súng: FireProjectile gọi từ code (xem chú thích bên dưới).
public class PlayerAnimationAttack : MonoBehaviour
{
    private PlayerController player;
    private PlayerFx fx;
    [Tooltip("Đầu nòng ở frame bắn của attack_Gun (đuôi viên đạn trùng đầu nòng)")]
    public Transform bulletSpawnPoint;
    [Tooltip("Đầu nòng ở frame bắn của airAttack_Gun — để trống => dùng bulletSpawnPoint")]
    public Transform airBulletSpawnPoint;

    // Đòn đặc biệt (dash attack, hất tung, đập...) phát lại clip combo có sẵn nhưng dùng data riêng:
    // AttackState / AirAttackState gán lúc ra đòn, xoá khi rời state. null = data theo bước đòn của clip.
    public AttackDataSO ActiveOverride { get; set; }

    [Header("Hitboxes")]
    public Hitbox fighterHitbox;
    public Hitbox fighterAirHitbox;
    public Hitbox swordHitbox;

    private void Awake()
    {
        player = GetComponentInParent<PlayerController>();
        fx = GetComponentInParent<PlayerFx>();
    }

    // Gọi từ code (GunAttackHandler / AirAttackState) ngay lúc phát animation bắn, KHÔNG qua animation event:
    // event ở đầu clip không chắc bắn lại khi phát lại cùng state => có lúc ra animation mà không ra đạn.
    // Animator cập nhật trong cùng frame trước khi render => đạn và frame giật súng hiện cùng lúc.
    public void FireProjectile(int attackStep)
    {
        if (!TryCreateAttackData(WeaponType.Gun, attackStep, out AttackData attackInfo)) return;

        WeaponDataSO weapon = player.WeaponAttackManager.GetWeaponData(WeaponType.Gun);
        Bullet prefab = weapon != null && weapon.projectile != null ? weapon.projectile : Service.Get<PrefabRegistrySO>().bullet;

        Transform muzzle = attackStep == WeaponAttackManager.AirAttackStep && airBulletSpawnPoint != null
            ? airBulletSpawnPoint
            : bulletSpawnPoint;
        // Spawn point là con của nhân vật (đã lật theo hướng mặt) => rotation khớp hướng sprite đạn;
        // hướng bay tính theo world, không phụ thuộc rotation
        Bullet bullet = ObjectPool.Spawn(prefab, muzzle.position, muzzle.rotation);
        bullet.Launch(Vector2.right * player.FacingDirection, attackInfo);
        if (fx != null) fx.PlayMuzzle(muzzle.position);
    }

    public void FighterAttack(int attackStep) => CheckHit(fighterHitbox, WeaponType.Fighter, attackStep);

    public void SwordAttack(int attackStep) => CheckHit(swordHitbox, WeaponType.Sword, attackStep);

    public void FighterAirAttack() => CheckHit(fighterAirHitbox, WeaponType.Fighter, WeaponAttackManager.AirAttackStep);

    private void CheckHit(Hitbox hitbox, WeaponType weaponType, int attackStep)
    {
        if (hitbox == null) return;
        if (!TryCreateAttackData(weaponType, attackStep, out AttackData attackInfo)) return;

        hitbox.CheckHit(attackInfo, player.FacingDirection);
        // Mốc trúng của bước combo => từ đây được ngắt phần thu đòn / ra đòn kế (đòn trên không không thuộc handler)
        if (attackStep != WeaponAttackManager.AirAttackStep) player.MeleeHandler.OnHitFrame();
        if (fx != null) fx.PlayAttack(weaponType, attackStep, player.WeaponAttackManager.GetComboStepCount(weaponType));
    }

    private bool TryCreateAttackData(WeaponType weaponType, int attackStep, out AttackData attackInfo)
    {
        AttackDataSO attackDataSO = ActiveOverride != null ? ActiveOverride : player.WeaponAttackManager.GetAttackData(weaponType, attackStep);
        if (attackDataSO == null)
        {
            Debug.LogWarning($"[PlayerAnimationAttack] Không có AttackData cho {weaponType} step {attackStep}", this);
            attackInfo = default;
            return false;
        }

        attackInfo = new AttackData(attackDataSO, player.transform.position);
        attackInfo.sourceTeam = player.Damageable != null ? player.Damageable.Team : Team.Player;
        return true;
    }
}
