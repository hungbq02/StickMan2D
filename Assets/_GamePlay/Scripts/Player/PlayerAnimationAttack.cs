using System.Collections.Generic;
using UnityEngine;

// FighterAttack / SwordAttack / FighterAirAttack được gọi từ Animation Event — không đổi tên.
// Tham số int của event = bước đòn của clip: 0 = đòn trên không, 1..3 = bước combo (xem WeaponAttackManager).
// Cung: FireArrow gọi từ code (BowAttackHandler lúc thả dây), không qua animation event.
public class PlayerAnimationAttack : MonoBehaviour
{
    private PlayerController player;
    private PlayerFx fx;
    [Tooltip("Mũi tên xuất phát cách tay cầm cung bao nhiêu theo hướng ngắm (unit)")]
    [SerializeField] private float arrowSpawnReach = 0.1f;
    private BowPoseRenderer bowPose;

    // Đòn đặc biệt (dash attack, hất tung, đập...) phát lại clip combo có sẵn nhưng dùng data riêng:
    // AttackState / AirAttackState gán lúc ra đòn, xoá khi rời state. null = data theo bước đòn của clip.
    public AttackDataSO ActiveOverride { get; set; }
    // Đang đá chéo / đập (AirAttackState kiểm trúng liên tục) => bỏ qua animation event đòn trên không để không trúng 2 lần
    public bool DiveActive { get; set; }
    // Tăng mỗi lần animation event ra đòn cận chiến (trúng hay trượt) — chuỗi trên không (AirAttackState) biết mốc ra đòn của bước
    public int SwingSerial { get; private set; }

    // Tập mục tiêu trúng của lần kiểm gần nhất (dùng lại, không cấp phát) — PlayerFx loé / juice đúng các mục tiêu này
    private readonly HashSet<IDamageable> swingHits = new HashSet<IDamageable>();
    private readonly HashSet<IDamageable> hitsBefore = new HashSet<IDamageable>();
    private readonly List<IDamageable> newHits = new List<IDamageable>();

    [Header("Hitboxes")]
    public Hitbox fighterHitbox;
    public Hitbox fighterAirHitbox;
    public Hitbox swordHitbox;

    private void Awake()
    {
        player = GetComponentInParent<PlayerController>();
        fx = GetComponentInParent<PlayerFx>();
        bowPose = GetComponent<BowPoseRenderer>();
    }

    // Điểm xuất phát mũi tên = tay cầm cung trong hình tư thế đúng góc: vai (BowPoseSet) + hướng ngắm × độ dài tay
    // (hình xoay tay quanh vai) — vạch ngắm, hỗ trợ ngắm, FX dùng chung
    public Vector2 ArrowOrigin(bool airborne, float aimDeg)
    {
        Vector2 dir = BowMath.Direction(aimDeg, player.FacingDirection);
        BowPoseSet poses = bowPose != null ? bowPose.Poses : null;
        if (poses == null) return (Vector2)transform.position + dir * arrowSpawnReach;
        BowPoseSet.Stance stance = poses.Get(airborne);
        // vai theo frame đang hiện (đi lúc kéo dây: vai bám nhịp bước); nhân vật lật bằng xoay 180° => TransformPoint tự lật
        Vector2 shoulder = transform.TransformPoint(bowPose.CurrentShoulder(airborne));
        return shoulder + dir * (stance.armLength + arrowSpawnReach);
    }

    // Thả dây (BowAttackHandler): lực kéo 0..1 => tốc độ, trọng lực, số mục tiêu xuyên; damage / knockback nội suy
    // giữa mũi bắn nhanh (comboSteps[0]) và mũi kéo đầy (chargedShot); đầy dây dùng hẳn data chargedShot.
    public void FireArrow(Vector2 origin, Vector2 direction, float charge)
    {
        WeaponDataSO weapon = player.WeaponAttackManager.GetWeaponData(WeaponType.Bow);
        if (weapon == null || weapon.projectile == null)
        {
            Debug.LogWarning("[PlayerAnimationAttack] Cung chưa có WeaponDataSO / prefab mũi tên", this);
            return;
        }
        AttackDataSO quick = player.WeaponAttackManager.GetAttackData(WeaponType.Bow, 1);
        bool full = BowMath.IsFull(charge);
        AttackDataSO charged = weapon.chargedShot;
        AttackDataSO source = full && charged != null ? charged : quick;
        if (source == null)
        {
            Debug.LogWarning("[PlayerAnimationAttack] Cung chưa có AttackData (comboSteps[0])", this);
            return;
        }

        AttackData attack = new AttackData(source, player.transform.position);
        if (!full && charged != null && quick != null)
        {
            attack.damage = Mathf.RoundToInt(Mathf.Lerp(quick.damage, charged.damage, charge));
            attack.knockbackForce = Mathf.Lerp(quick.knockbackForce, charged.knockbackForce, charge);
        }
        attack.sourceTeam = player.Damageable != null ? player.Damageable.Team : Team.Player;
        attack.damage = player.ModifyDamage(attack.damage); // nâng cấp + bùa sức mạnh
        GearCombat.ApplyTo(ref attack); // chí mạng / Burn của bộ trang bị (EQ-04)

        BowTuning t = weapon.bow;
        Vector2 velocity = direction.normalized * BowMath.Speed(charge, t);
        Arrow arrow = ObjectPool.Spawn(weapon.projectile, origin, Quaternion.identity);
        arrow.ApplySkin(GearSelection.Current);
        arrow.Launch(velocity, BowMath.Gravity(charge, t), attack, BowMath.Pierce(charge, t), full, t);
        if (fx != null) fx.PlayBowRelease(origin, full, direction);
    }

    public void FighterAttack(int attackStep) => CheckHit(fighterHitbox, WeaponType.Fighter, attackStep);

    public void SwordAttack(int attackStep) => CheckHit(swordHitbox, WeaponType.Sword, attackStep);

    public void FighterAirAttack() => CheckHit(fighterAirHitbox, WeaponType.Fighter, WeaponAttackManager.AirAttackStep);

    // Đá chéo / đập: hitbox chân (fighterAirHitbox) kiểm mỗi frame, mỗi mục tiêu 1 lần cả cú lao. Trả số mục tiêu mới trúng.
    public int CheckDiveHit(WeaponType weaponType, HashSet<IDamageable> alreadyHit)
    {
        if (fighterAirHitbox == null) return 0;
        if (!TryCreateAttackData(weaponType, WeaponAttackManager.AirAttackStep, out AttackData attackInfo)) return 0;
        hitsBefore.Clear();
        hitsBefore.UnionWith(alreadyHit);
        int hits = fighterAirHitbox.CheckHit(attackInfo, player.FacingDirection, alreadyHit);
        if (hits > 0 && fx != null)
        {
            fx.PlayAttack(weaponType, WeaponAttackManager.AirAttackStep, player.WeaponAttackManager.GetComboStepCount(weaponType));
            newHits.Clear();
            foreach (IDamageable t in alreadyHit)
                if (!hitsBefore.Contains(t)) newHits.Add(t);
            fx.PlaySpecial(CurrentSpecial(weaponType), newHits);
        }
        return hits;
    }

    // Đập chạm đất: sóng chấn quanh chân, trúng mọi mục tiêu chưa trúng trong lúc lao (data = đòn đập đang đè)
    public int SlamImpact(WeaponType weaponType, float radius, HashSet<IDamageable> alreadyHit)
    {
        if (!TryCreateAttackData(weaponType, WeaponAttackManager.AirAttackStep, out AttackData attackInfo)) return 0;
        Vector2 feet = player.GroundCheck.FeetPosition;
        int hits = 0;
        newHits.Clear();
        var cols = Physics2D.OverlapCircleAll(feet + Vector2.up * 0.3f, radius);
        foreach (Collider2D col in cols)
        {
            IDamageable target = col.GetComponent<IDamageable>();
            if (target == null || col.transform.IsChildOf(player.transform) || !alreadyHit.Add(target)) continue;
            target.TakeDamage(attackInfo);
            newHits.Add(target);
            hits++;
        }
        if (fx != null) fx.PlaySlamImpact(feet, radius, newHits);
        return hits;
    }

    private void CheckHit(Hitbox hitbox, WeaponType weaponType, int attackStep)
    {
        if (hitbox == null) return;
        if (DiveActive && attackStep == WeaponAttackManager.AirAttackStep) return;
        if (!TryCreateAttackData(weaponType, attackStep, out AttackData attackInfo)) return;

        swingHits.Clear();
        SwingSerial++;
        hitbox.CheckHit(attackInfo, player.FacingDirection, swingHits);
        // Mốc trúng của bước combo => từ đây được ngắt phần thu đòn / ra đòn kế (đòn trên không không thuộc handler)
        if (attackStep != WeaponAttackManager.AirAttackStep) player.MeleeHandler.OnHitFrame();
        if (fx == null) return;
        int comboSteps = player.WeaponAttackManager.GetComboStepCount(weaponType);
        fx.PlayAttack(weaponType, attackStep, comboSteps);
        SpecialKind kind = CurrentSpecial(weaponType);
        if (kind == SpecialKind.Launcher && swingHits.Count > 0) player.AirCombo.Open(Time.time, player.stats.airComboWindow);
        if (kind == SpecialKind.None && attackStep > 0 && attackStep >= comboSteps) kind = SpecialKind.Finisher;
        fx.PlaySpecial(kind, swingHits);
    }

    // Đòn đặc biệt đang ra: so data đang đè với các ô đòn đặc biệt của vũ khí; lao không data đè = đá chéo
    public SpecialKind CurrentSpecial(WeaponType weaponType)
    {
        if (ActiveOverride == null) return DiveActive ? SpecialKind.Dive : SpecialKind.None;
        WeaponDataSO weapon = player.WeaponAttackManager.GetWeaponData(weaponType);
        if (weapon == null) return SpecialKind.None;
        if (weapon.slam.data == ActiveOverride) return SpecialKind.Slam;
        if (weapon.dashAttack.data == ActiveOverride) return SpecialKind.DashAttack;
        if (weapon.slideAttack.data == ActiveOverride) return SpecialKind.SlideAttack;
        if (weapon.launcher.data == ActiveOverride) return SpecialKind.Launcher;
        if (weapon.heavyAttack.data == ActiveOverride) return SpecialKind.Heavy;
        if (weapon.airCombo.data == ActiveOverride) return SpecialKind.AirCombo;
        return SpecialKind.None;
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
        attackInfo.damage = player.ModifyDamage(attackInfo.damage); // nâng cấp + bùa sức mạnh
        GearCombat.ApplyTo(ref attackInfo); // chí mạng / Burn của bộ trang bị (EQ-04)
        return true;
    }
}
