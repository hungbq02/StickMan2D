using System.Collections.Generic;
using Kore.Utils.Core;
using UnityEngine;

// Hiệu ứng chuyển động của player: bụi (nhảy / tiếp đất / chạy / dash / slide), tia trượt tường, vệt đòn, cung (đầy dây / thả dây).
// Bụi + tia: theo dõi state hiện tại (không sửa state). Vệt đòn / cung: PlayerAnimationAttack / BowAttackHandler gọi lúc ra đòn.
// Prefab dùng HitFx (pool, phát 1 lần rồi tự Recycle); sprite vẽ hướng +x, bụi có pivot ở chân.
// Âm thanh (Sfx) phát cùng chỗ với hiệu ứng; player bị đánh / chết nghe Damageable / Health của chính player.
// Đòn đặc biệt (dash / slide attack, hất tung, đập, đá chéo, đòn cuối combo, mũi kéo đầy): juice bằng code qua ComboFx.
[RequireComponent(typeof(PlayerController))]
public class PlayerFx : MonoBehaviour
{
    [Header("Bụi (pivot = chân)")]
    [SerializeField] private HitFx jumpDust;
    [SerializeField] private HitFx landDust;
    [SerializeField] private HitFx runDust;
    [SerializeField] private HitFx dashBurst;
    [SerializeField] private HitFx slideDust;
    [Tooltip("Pivot = điểm chạm tường")]
    [SerializeField] private HitFx wallSparks;

    [Header("Đòn (pivot giữa)")]
    [SerializeField] private HitFx fistSwoosh;
    [Tooltip("Theo bước combo 1..N")]
    [SerializeField] private HitFx[] swordSlashes;
    [SerializeField] private HitFx swordAir;
    [Header("Cung (pivot giữa)")]
    [Tooltip("Loé sáng ở tay cầm cung lúc vừa kéo đầy dây")]
    [SerializeField] private HitFx bowFullDraw;
    [Tooltip("Bật dây lúc thả (mũi kéo đầy to hơn)")]
    [SerializeField] private HitFx bowRelease;
    [SerializeField] private float bowFullReleaseScale = 1.5f;
    [Tooltip("Tâm vệt đòn so với tâm collider (x theo hướng mặt)")]
    [SerializeField] private Vector2 attackOffset = new Vector2(0.55f, 0.1f);
    [Tooltip("Cỡ vệt ở bước combo cuối")]
    [SerializeField] private float finisherScale = 1.25f;

    [Header("Nhịp lặp")]
    [SerializeField] private float runDustInterval = 0.28f;
    [SerializeField] private float wallSparkInterval = 0.12f;

    private PlayerController player;
    private PlayerStateMachine stateMachine;
    private State lastState;
    private float repeatTimer;
    private Damageable damageable;
    private Health health;
    private bool wasDrawing;

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        stateMachine = GetComponent<PlayerStateMachine>();
        damageable = GetComponent<Damageable>();
        health = GetComponent<Health>();
        if (damageable != null) damageable.OnDamaged += HandleDamaged;
        if (health != null) health.OnDeath += HandleDeath;
    }

    private void OnDestroy()
    {
        if (damageable != null) damageable.OnDamaged -= HandleDamaged;
        if (health != null) health.OnDeath -= HandleDeath;
    }

    private void HandleDamaged(int damage, AttackData data)
    {
        if (health == null || health.IsAlive) Sfx.Play(SfxId.PlayerHurt, transform.position);
    }

    private void HandleDeath() => Sfx.Play(SfxId.PlayerDeath, transform.position);

    private void LateUpdate()
    {
        State current = stateMachine.CurrentState;
        if (current != lastState)
        {
            lastState = current;
            repeatTimer = 0f;
            if (current != null) OnEnter(current.StateType);
        }
        if (current == null) return;

        // bắt đầu kéo dây (trên đất / trên không) => tiếng dây căng
        bool drawing = player.BowHandler != null && player.BowHandler.IsDrawing;
        if (drawing && !wasDrawing) Sfx.Play(SfxId.BowDraw, transform.position);
        wasDrawing = drawing;

        // lặp trong lúc chạy / trượt tường
        if (current.StateType == PlayerStateType.run && player.GroundCheck.IsGrounded)
        {
            if (Repeat(runDustInterval, runDust, Feet())) Sfx.Play(SfxId.Footstep, Feet());
        }
        else if (current.StateType == PlayerStateType.wallSlide)
            Repeat(wallSparkInterval, wallSparks, WallPoint());
    }

    private void OnEnter(PlayerStateType type)
    {
        switch (type)
        {
            case PlayerStateType.jump:
                if (player.GroundCheck.IsGrounded) Spawn(jumpDust, Feet());
                else if (player.GroundCheck.IsTouchingWall) Spawn(wallSparks, WallPoint());
                Sfx.Play(SfxId.Jump, Feet());
                break;
            case PlayerStateType.land: Spawn(landDust, Feet()); Sfx.Play(SfxId.Land, Feet()); break;
            case PlayerStateType.dash: Spawn(dashBurst, Feet()); Sfx.Play(SfxId.Dash, Feet()); break;
            case PlayerStateType.slide: Spawn(slideDust, Feet()); Sfx.Play(SfxId.Slide, Feet()); break;
            case PlayerStateType.attack:
            case PlayerStateType.airAttack:
                PlaySpecialStart(); break;
        }
    }

    // Vào đòn đặc biệt (AttackState / AirAttackState đã gán data đè trong Enter; đòn nặng giữa AttackState gọi thẳng): vệt tốc độ + tiếng vút nặng
    public void PlaySpecialStart()
    {
        if (player.AnimationAttack == null) return;
        SpecialKind kind = player.AnimationAttack.CurrentSpecial(player.WeaponManager.CurrentType);
        if (kind == SpecialKind.None) return;
        Body(out Vector2 center, out _);
        if (kind == SpecialKind.DashAttack) ComboFx.SpeedLines(center, player.FacingDirection, false);
        else if (kind == SpecialKind.SlideAttack) ComboFx.SpeedLines(center, player.FacingDirection, true);
        else if (kind == SpecialKind.Heavy) ComboFx.ChargeBurst(center, player.FacingDirection);
        Sfx.Play(kind == SpecialKind.Dive ? SfxId.PunchSwing : SfxId.SpecialWhoosh, center);
    }

    /// <summary>Vệt đòn cận chiến lúc animation event ra đòn (step 0 = trên không).</summary>
    public void PlayAttack(WeaponType weapon, int step, int comboSteps)
    {
        HitFx prefab = null;
        if (weapon == WeaponType.Fighter) prefab = fistSwoosh;
        else if (weapon == WeaponType.Sword)
            prefab = step <= 0 ? swordAir
                : swordSlashes != null && swordSlashes.Length > 0 ? swordSlashes[Mathf.Min(step, swordSlashes.Length) - 1] : null;
        bool finisher = step > 0 && step >= comboSteps;
        float scale = finisher ? finisherScale : 1f;
        Body(out Vector2 center, out _);
        Vector2 at = center + new Vector2(attackOffset.x * player.FacingDirection, attackOffset.y);
        Spawn(prefab, at, scale);
        Sfx.Play(weapon == WeaponType.Sword ? SfxId.SwordSwing : step <= 0 ? SfxId.Kick : SfxId.PunchSwing, at);
        if (finisher) Sfx.Play(SfxId.SpecialWhoosh, at);
    }

    /// <summary>Mốc ra đòn của đòn đặc biệt / đòn cuối combo: vòng cung hất tung (cả khi trượt) + juice trên các mục tiêu trúng.</summary>
    public void PlaySpecial(SpecialKind kind, ICollection<IDamageable> hits)
    {
        if (kind == SpecialKind.None) return;
        Body(out Vector2 center, out _);
        if (kind == SpecialKind.Launcher) ComboFx.LaunchArc(center, player.FacingDirection);
        if (hits == null || hits.Count == 0) return;
        ComboFx.Impact(kind, hits, player.FacingDirection);
        if (kind != SpecialKind.Dive) Sfx.Play(SfxId.SlamImpact, center, 0.45f); // lớp trầm cho đòn nặng
    }

    /// <summary>Đập chạm đất: sóng chấn + tiếng nổ trầm (cả khi không trúng ai), loé các mục tiêu trúng.</summary>
    public void PlaySlamImpact(Vector2 feet, float radius, ICollection<IDamageable> hits)
    {
        ComboFx.Shockwave(feet, radius);
        Sfx.Play(SfxId.SlamImpact, feet);
        if (hits != null && hits.Count > 0) ComboFx.Impact(SpecialKind.Slam, hits, player.FacingDirection);
    }

    /// <summary>Vừa kéo đầy dây.</summary>
    public void PlayFullDraw(Vector2 hand)
    {
        Spawn(bowFullDraw, hand);
        Sfx.Play(SfxId.BowFull, hand);
    }

    /// <summary>Thả dây tại điểm xuất phát mũi tên.</summary>
    public void PlayBowRelease(Vector2 origin, bool full, Vector2 direction)
    {
        Spawn(bowRelease, origin, full ? bowFullReleaseScale : 1f);
        Sfx.Play(SfxId.BowRelease, origin);
        if (full) ComboFx.ChargedRelease(origin, direction);
    }

    private bool Repeat(float interval, HitFx prefab, Vector2 point)
    {
        repeatTimer -= Time.deltaTime;
        if (repeatTimer > 0f) return false;
        repeatTimer = interval;
        Spawn(prefab, point);
        return true;
    }

    private Vector2 Feet()
    {
        Body(out Vector2 c, out Vector2 e);
        return new Vector2(c.x, c.y - e.y);
    }

    private Vector2 WallPoint()
    {
        Body(out Vector2 c, out Vector2 e);
        return new Vector2(c.x + e.x * player.FacingDirection, c.y - e.y * 0.2f);
    }

    // Tâm + nửa kích thước thân theo hình collider (không dùng bounds: dash tắt collider => bounds rỗng)
    private void Body(out Vector2 center, out Vector2 extents)
    {
        CapsuleCollider2D col = player.Collider;
        Vector3 scale = transform.lossyScale;
        center = transform.TransformPoint(col.offset); // player lật bằng xoay 180° -> TransformPoint
        extents = new Vector2(col.size.x * Mathf.Abs(scale.x), col.size.y * Mathf.Abs(scale.y)) * 0.5f;
    }

    private void Spawn(HitFx prefab, Vector2 point, float scale = 1f)
    {
        if (prefab == null) return;
        var fx = ObjectPool.Spawn(prefab, point, Quaternion.identity);
        fx.Init(player.FacingDirection, scale);
    }
}
