using System.Collections.Generic;
using UnityEngine;

// Đòn trên không. Kiểu theo vũ khí + hướng giữ:
// - Cung: kéo dây trên không (rơi chậm airHangTime), thả = bắn, giữ tư thế bắn hết clip rồi Fall;
//   chạm đất lúc còn kéo dây => AttackState kéo tiếp (giữ lực), chạm đất sau khi bắn => Land.
// - Kiếm (thường): chém 1 lần theo animation event, giữ tư thế tới khi chạm đất.
// - Fighter (thường) = ĐÁ CHÉO: lao chéo xuống vận tốc đều, hitbox chân kiểm liên tục (mỗi mục tiêu 1 lần);
//   trúng => bật lên (pogo, hồi dash) để nối đòn trên không; đụng tường / quá diveMaxDuration => Fall.
// - Giữ xuống + đánh (melee có WeaponDataSO.slam) = ĐẬP: lao thẳng xuống xuyên qua mục tiêu trên đường,
//   chạm đất => sóng chấn quanh chân (slamImpactRadius) + rung.
// - Hất tung vừa trúng (PlayerController.AirCombo còn mở, lấy 1 lần) = CHUỖI TRÊN KHÔNG: tối đa airComboMaxSteps đòn,
//   phát lại clip attack1..N trên đất với data WeaponDataSO.airCombo (hất nhẹ giữ mục tiêu lơ lửng), lơ lửng + lướt về mục tiêu,
//   bấm / giữ đánh => nối đòn kế sau mốc ra đòn; hết chuỗi => Fall.
// Lúc lao, animation event trên không bị chặn (DiveActive) để không trúng 2 lần.
public class AirAttackState : State
{
    private enum Mode { Bow, SwordAir, Dive, Slam, AirCombo }

    private Mode mode;
    private Vector2 diveVelocity;
    private float diveTime;
    private WeaponType weapon;
    private readonly HashSet<IDamageable> diveHits = new HashSet<IDamageable>();
    private bool handOffDraw; // chạm đất lúc đang kéo dây: AttackState nhận tiếp, không huỷ dây
    // chuỗi trên không
    private int airStep, airMaxSteps, swingSerial;
    private float swingAt, airDriftX;
    private bool airQueued;
    private AttackDataSO airData;

    public override PlayerStateType StateType => PlayerStateType.airAttack;

    public AirAttackState(PlayerStateMachine stateMachine, PlayerController player)
        : base(stateMachine, player)
    {
    }

    // Hướng lao (đã chuẩn hoá): đá chéo = (mặt, -downRatio); đập = gần thẳng đứng, lệch nhẹ theo hướng mặt
    public static Vector2 DiveDirection(int facing, bool slam, float downRatio)
    {
        return slam ? new Vector2(facing * 0.25f, -1f).normalized : new Vector2(facing, -downRatio).normalized;
    }

    public override void Enter()
    {
        base.Enter();
        weapon = player.WeaponManager.CurrentType;
        WeaponDataSO weaponData = player.WeaponAttackManager.GetWeaponData(weapon);
        bool ranged = weaponData != null && weaponData.attackStyle == AttackStyle.Ranged;
        // đập đang hồi chiêu => đòn trên không thường (đá chéo / chém)
        bool wantSlam = !ranged && player.InputHandler.MoveDirectionY < 0 && weaponData != null && weaponData.slam.IsSet
                        && player.SkillReady(PlayerSkill.Slam);

        diveHits.Clear();
        diveTime = 0f;
        handOffDraw = false;
        var stats = player.stats;
        if (ranged) mode = Mode.Bow;
        else if (wantSlam) mode = Mode.Slam;
        else if (weaponData != null && weaponData.airCombo.IsSet && player.AirCombo.TryConsume(Time.time)) mode = Mode.AirCombo;
        else if (weapon == WeaponType.Fighter) mode = Mode.Dive;
        else mode = Mode.SwordAir;

        if (mode == Mode.Dive || mode == Mode.Slam)
        {
            player.AnimationAttack.DiveActive = true;
            if (mode == Mode.Slam)
            {
                player.AnimationAttack.ActiveOverride = weaponData.slam.data;
                player.StartCooldown(PlayerSkill.Slam);
            }
            float speed = stats.diveSpeed * (mode == Mode.Slam ? stats.slamSpeedMultiplier : 1f);
            diveVelocity = DiveDirection(player.FacingDirection, mode == Mode.Slam, stats.diveDownRatio) * speed;
            player.Rigidbody.velocity = diveVelocity;
            if (player.GhostSpawner != null) player.GhostSpawner.SpawnFor(stats.diveMaxDuration, 0.18f);
        }

        if (mode == Mode.AirCombo)
        {
            airData = weaponData.airCombo.data;
            player.AnimationAttack.ActiveOverride = airData;
            airMaxSteps = Mathf.Max(1, Mathf.Min(stats.airComboMaxSteps, player.WeaponAttackManager.GetComboStepCount(weapon)));
            airStep = 0;
            StartAirStep();
            return;
        }
        if (mode == Mode.Bow) player.BowHandler.BeginDraw(true);
        else player.AnimationController.PlayAirAttack(weapon);
    }

    // Bước kế của chuỗi trên không: quay mặt + lướt về mục tiêu gần nhất (đang bị hất), phát clip combo trên đất
    private void StartAirStep()
    {
        airStep++;
        airQueued = false;
        swingSerial = player.AnimationAttack.SwingSerial;
        swingAt = -1f;
        var stats = player.stats;
        int held = player.InputHandler.MoveDirectionX;
        Vector2 self = player.Collider.bounds.center;
        airDriftX = 0f;
        if (AttackAssist.TryFind(self, stats.airComboAssistRange, stats.airComboAssistMaxHeight, held, out float targetX, out float gap))
        {
            if ((targetX >= self.x ? 1 : -1) != player.FacingDirection) player.Flip();
            airDriftX = player.FacingDirection * AirDrift(gap, stats.attackAssistStopDistance, stats.airComboDrift);
        }
        player.AnimationController.PlayAttack(weapon, airStep);
    }

    // Tốc độ lướt ngang trong 1 bước chuỗi trên không: khép khoảng cách (trừ khoảng dừng) trong ~0.2s, tối đa maxDrift
    public static float AirDrift(float gap, float stopDistance, float maxDrift)
    {
        return Mathf.Clamp((gap - stopDistance) / 0.2f, 0f, Mathf.Max(0f, maxDrift));
    }

    public override void FixedUpdate()
    {
        base.FixedUpdate();
        if (mode == Mode.Bow) player.BowHandler.ApplyAirHang(player.Rigidbody);
        if (mode == Mode.AirCombo)
        {
            // lơ lửng cùng mục tiêu bị hất; bù trọng lực của bước vật lý sắp chạy (không thì vẫn tụt ~0.7 unit/s)
            Rigidbody2D rb = player.Rigidbody;
            float gravityStep = -Physics2D.gravity.y * rb.gravityScale * Time.fixedDeltaTime;
            rb.velocity = new Vector2(airDriftX, player.stats.airComboHangVelocity + gravityStep);
            return;
        }
        if (mode != Mode.Dive && mode != Mode.Slam) return;
        player.Rigidbody.velocity = diveVelocity; // vận tốc đều, không bị trọng lực kéo lệch hướng
    }

    public override void Update()
    {
        base.Update();
        var groundCheck = player.GroundCheck;

        if (mode == Mode.Bow)
        {
            UpdateBow(groundCheck);
            return;
        }

        if (mode == Mode.Dive || mode == Mode.Slam)
        {
            diveTime += Time.deltaTime;
            int hits = player.AnimationAttack.CheckDiveHit(weapon, diveHits);
            if (hits > 0 && mode == Mode.Dive)
            {
                // trúng => bật lên, có lại dash, nối được đòn trên không kế tiếp
                player.ResetDash();
                player.Rigidbody.velocity = new Vector2(player.FacingDirection * player.stats.moveSpeed * 0.4f, player.stats.diveBounceVelocity);
                ChangeState(States.Fall);
                return;
            }
        }

        if (groundCheck.IsGrounded)
        {
            if (mode == Mode.Slam)
            {
                player.AnimationAttack.SlamImpact(weapon, player.stats.slamImpactRadius, diveHits);
                CameraShake.Add(player.stats.slamLandShake);
            }
            else if (mode == Mode.Dive)
            {
                CameraShake.Add(player.stats.diveLandShake);
            }
            player.SetVelocityX(0f);
            ChangeState(States.Land);
            return;
        }

        if (mode == Mode.AirCombo)
        {
            UpdateAirCombo();
            return;
        }

        if (mode == Mode.Dive || mode == Mode.Slam)
        {
            // đụng tường (vận tốc đè vào tường sẽ kẹt) hoặc lao quá lâu (rơi xuống vực) => thả rơi bình thường
            if (diveTime >= player.stats.diveMaxDuration || (mode == Mode.Dive && groundCheck.IsTouchingWall))
                ChangeState(States.Fall);
            return;
        }

        // Kiếm (thường) giữ đòn tới khi chạm đất
    }

    private void UpdateAirCombo()
    {
        var input = player.InputHandler;
        if (swingAt < 0f && player.AnimationAttack.SwingSerial != swingSerial) swingAt = Time.time;
        if ((input.AttackPressed || input.AttackHeld) && airStep < airMaxSteps)
        {
            input.ConsumeAttack();
            airQueued = true;
        }
        bool clipDone = player.AnimationController.IsDone();
        bool chainReady = swingAt >= 0f && Time.time - swingAt >= AttackCancel.ChainDelay(airData);
        if (airQueued && (chainReady || clipDone))
        {
            StartAirStep();
            return;
        }
        if (clipDone) ChangeState(States.Fall);
    }

    private void UpdateBow(GroundCheck groundCheck)
    {
        BowAttackHandler bow = player.BowHandler;
        bow.Update();
        if (groundCheck.IsGrounded)
        {
            if (bow.IsDrawing)
            {
                handOffDraw = true;
                ChangeState(States.Attack);
                return;
            }
            player.SetVelocityX(0f);
            ChangeState(States.Land);
            return;
        }
        // Bắn xong: giữ tư thế bắn hết clip rồi mới rơi
        if (bow.IsDone) ChangeState(States.Fall);
    }

    public override void Exit()
    {
        base.Exit();
        if ((mode == Mode.Dive || mode == Mode.Slam) && player.GhostSpawner != null) player.GhostSpawner.StopSpawn();
        player.AnimationAttack.DiveActive = false;
        player.AnimationAttack.ActiveOverride = null;
        // Rời state lúc đang kéo dây (bị đánh, chết...) => bỏ dây; chạm đất thì AttackState kéo tiếp
        if (mode == Mode.Bow && !handOffDraw) player.BowHandler.Release();
    }
}
