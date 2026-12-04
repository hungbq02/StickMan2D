using UnityEngine;

// Đánh trên mặt đất. Mỗi bước đòn: quay theo hướng đang giữ, bước tới (AttackDataSO.lunge*, giữ hướng => xa hơn),
// tốc độ trong lúc đánh ≤ attackMoveSpeedRatio × moveSpeed rồi hãm dần (AttackMotion). Qua frame trúng: Jump / Dash / Slide ngắt được phần thu đòn,
// giữ hướng di chuyển thêm moveCancelDelay thì chạy luôn — độ trễ / cờ cho phép theo từng đòn (AttackDataSO, AttackCancel). Rời đòn chủ động / hết clip => giữ bước combo
// (bấm lại trong cửa sổ combo đánh tiếp bước sau; né bằng dash / slide => ân hạn comboResumeGrace); bị đánh / đổi vũ khí => Cancel, combo về 1.
// Giữ nút qua hết combo => đòn nặng kết chuỗi (MeleeAttackHandler, WeaponDataSO.heavyAttack).
// Cung: handler kéo dây / bắn (BowAttackHandler); đang kéo dây trên không mà chạm đất => vào đây giữ nguyên lực đã kéo.
// Vừa đi vừa ra đòn (mọi vũ khí): giữ D-pad trên đất => đi với tốc độ attackMoveSpeedRatio × moveSpeed (chung mọi vũ khí);
// cung: hướng mặt theo ngắm (WalkWhileBow); cận chiến: chân bước, tay + vũ khí theo frame combo (MeleeWalkRenderer), trừ đòn đặc biệt.
public class AttackState : State
{
    private const float MoveDeadZone = 0.01f;

    private IAttackHandler attackHandler;
    private AttackMotion motion;
    private int lastStepSerial;
    private bool released;
    private SpecialMove pendingSpecial;
    private float assistLungeSpeed; // > 0: bước lao đang nối dài bởi trợ lực => trần tốc độ nâng lên mức này
    private bool lowBody; // đòn trượt: giữ thân thấp (collider thu + LowProfile) suốt đòn

    public override PlayerStateType StateType => PlayerStateType.attack;

    public AttackState(PlayerStateMachine stateMachine, PlayerController player)
        : base(stateMachine, player)
    {
    }

    // Gọi ngay trước ChangeState(States.Attack): lần vào kế tiếp ra đòn đặc biệt (dash / slide attack, hất tung)
    // thay cho combo. Vũ khí không phải melee / không có đòn đó / đòn đang hồi chiêu => đánh thường.
    public void QueueSpecial(SpecialMove move)
    {
        PlayerSkill? skill = SkillOf(move);
        pendingSpecial = skill.HasValue && !player.SkillReady(skill.Value) ? null : move;
    }

    // Đòn đặc biệt -> kỹ năng hồi chiêu (so với các ô của vũ khí đang cầm)
    private PlayerSkill? SkillOf(SpecialMove move)
    {
        if (move == null) return null;
        WeaponDataSO weapon = player.WeaponAttackManager.GetWeaponData(player.WeaponManager.CurrentType);
        if (weapon == null) return null;
        if (move == weapon.dashAttack) return PlayerSkill.DashAttack;
        if (move == weapon.slideAttack) return PlayerSkill.SlideAttack;
        if (move == weapon.launcher) return PlayerSkill.Launcher;
        return null;
    }

    public override void Enter()
    {
        base.Enter();
        player.ResetWallJumpLock();
        released = false;
        motion.Stop();
        SpecialMove special = pendingSpecial;
        pendingSpecial = null;

        attackHandler = GetAttackHandler();
        if (attackHandler == null) return;
        lastStepSerial = attackHandler.StepSerial;
        if (attackHandler is BowAttackHandler bow && bow.IsDrawing)
        {
            bow.SetAirborne(false);
        }
        else if (special != null && special.IsSet && attackHandler is MeleeAttackHandler melee)
        {
            player.AnimationAttack.ActiveOverride = special.data;
            melee.AttackSpecial(special);
            PlayerSkill? skill = SkillOf(special);
            if (skill.HasValue) player.StartCooldown(skill.Value);
            if (skill == PlayerSkill.SlideAttack)
            {
                lowBody = true;
                player.ShrinkColliderHeight(player.stats.slideHeightMultiplier);
            }
        }
        else
        {
            attackHandler.Attack();
        }
        BeginStepIfNew();
    }

    public override void Update()
    {
        base.Update();

        if (attackHandler == null)
        {
            ChangeToDefaultState();
            return;
        }

        attackHandler.Update();

        if (attackHandler.IsDone)
        {
            Leave(MoveHeld() && player.GroundCheck.IsGrounded ? States.Run : DefaultState());
            return;
        }

        BeginStepIfNew();
        TryCancel();
    }

    public override void Exit()
    {
        base.Exit();
        player.AnimationAttack.ActiveOverride = null;
        if (player.MeleeWalk != null) player.MeleeWalk.SetWalk(0);
        if (lowBody)
        {
            lowBody = false;
            player.ResetCollider();
        }
        // Bị ngắt giữa chừng (Hurt / Stun / đổi vũ khí / chết) => handler không kẹt ở trạng thái đang đánh, combo về 1
        if (released) attackHandler?.Release();
        else attackHandler?.Cancel();
    }

    public override void FixedUpdate()
    {
        base.FixedUpdate();
        int facing = player.FacingDirection;
        var stats = player.stats;
        if (attackHandler is BowAttackHandler bow && bow.CanWalk)
        {
            WalkWhileBow(bow, facing);
            return;
        }
        AttackDataSO data = attackHandler?.CurrentData;
        float cap = data != null && data.maxSpeed > 0f ? data.maxSpeed : stats.moveSpeed * stats.attackMoveSpeedRatio;
        if (motion.IsLunging && assistLungeSpeed > cap) cap = assistLungeSpeed;
        float vx = motion.Step(player.Rigidbody.velocity.x, facing, Time.fixedDeltaTime, stats.attackDeceleration, cap);
        // Giữ hướng di chuyển: đi đều theo hướng giữ thay vì hãm về 0 (bước lao đầu đòn vẫn giữ nếu cùng hướng)
        int moveDir = player.InputHandler.MoveDirectionX;
        bool walking = moveDir != 0 && player.GroundCheck.IsGrounded && !(attackHandler is MeleeAttackHandler m && m.IsSpecial)
                       && (player.MeleeWalk == null || player.MeleeWalk.FrameWalkable); // frame đá: chân là vũ khí, không bước
        if (walking && !(motion.IsLunging && moveDir == facing)) vx = moveDir * WalkSpeed();
        // Không lao / trượt / đi ra khỏi mép vực
        if (vx != 0f && !player.GroundCheck.HasGroundAhead(vx > 0f ? 1 : -1))
        {
            motion.Stop();
            vx = 0f;
        }
        player.SetVelocityX(vx);
        if (player.MeleeWalk != null) player.MeleeWalk.SetWalk(walking && vx != 0f ? moveDir * facing : 0);
    }

    // Tốc độ vừa đi vừa ra đòn — chung mọi vũ khí
    private float WalkSpeed() => player.stats.moveSpeed * player.stats.attackMoveSpeedRatio;

    // Cung: đang kéo dây / vừa bắn vẫn đi chậm theo D-pad. Hướng mặt do ngắm quyết định (rê ngón cái), nên có thể đi lùi.
    private void WalkWhileBow(BowAttackHandler bow, int facing)
    {
        int dir = player.InputHandler.MoveDirectionX;
        float vx = dir * WalkSpeed();
        if (vx != 0f && !player.GroundCheck.HasGroundAhead(dir)) vx = 0f; // không đi ra khỏi mép vực
        motion.Stop();
        player.SetVelocityX(vx);
        bow.SetWalk(vx == 0f ? 0 : dir * facing);
    }

    // Bước đòn mới bắt đầu (đòn đầu hoặc combo kế): quay theo hướng giữ rồi lao tới
    private void BeginStepIfNew()
    {
        if (attackHandler.StepSerial == lastStepSerial) return;
        lastStepSerial = attackHandler.StepSerial;

        float moveX = player.InputHandler.MoveInput.x;
        bool held = Mathf.Abs(moveX) > MoveDeadZone;
        bool special = attackHandler is MeleeAttackHandler m && m.IsSpecial;
        // trợ lực (CB-18): enemy gần nhất trong tầm, phía đang giữ (không giữ = cả 2 phía) => quay mặt + lao tới sát nó
        var stats = player.stats;
        Vector2 self = player.Collider.bounds.center;
        float targetX = 0f, gap = 0f;
        bool assisted = !special && attackHandler is MeleeAttackHandler && stats.attackAssistRange > 0f
                        && AttackAssist.TryFind(self, stats.attackAssistRange, stats.attackAssistMaxHeight,
                            held ? (moveX > 0f ? 1 : -1) : 0, out targetX, out gap);
        if (assisted)
        {
            if ((targetX >= self.x ? 1 : -1) != player.FacingDirection) player.Flip();
        }
        else if (held && !special) player.CheckIfShouldFlip(moveX); // đòn đặc biệt giữ hướng lướt

        AttackDataSO data = attackHandler.CurrentData;
        // nối đòn nhanh / đòn đặc biệt: bóng mờ che độ giật của animation vẽ từng frame
        if ((special || attackHandler.CurrentStep >= 2) && attackHandler is MeleeAttackHandler && player.GhostSpawner != null)
            player.GhostSpawner.SpawnFor(0.15f, 0.2f);
        if (data == null)
        {
            motion.Stop();
            return;
        }
        float distance = data.lungeDistance * (held ? stats.attackLungeHoldMultiplier : 1f);
        float duration = data.lungeDuration;
        assistLungeSpeed = 0f;
        if (assisted)
        {
            distance = AttackAssist.Lunge(gap, distance, stats.attackAssistStopDistance, stats.attackAssistMaxExtraLunge);
            assistLungeSpeed = stats.attackAssistLungeSpeed;
            duration = Mathf.Max(duration, distance / Mathf.Max(0.01f, assistLungeSpeed));
        }
        motion.Begin(distance, duration);
    }

    // Thứ tự = độ ưu tiên
    private void TryCancel()
    {
        var input = player.InputHandler;
        var groundCheck = player.GroundCheck;
        AttackDataSO data = attackHandler.CurrentData;
        float sinceHit = attackHandler.TimeSinceHit;

        if (input.JumpPressed && player.CanGroundJump && AttackCancel.Allows(data, CancelAction.Jump, sinceHit))
        {
            input.ConsumeJump();
            Leave(States.Jump);
            return;
        }
        if (input.DashPressed && groundCheck.IsGrounded && player.SkillReady(PlayerSkill.Dash) && AttackCancel.Allows(data, CancelAction.Dash, sinceHit))
        {
            input.ConsumeDash();
            KeepComboThroughDodge();
            Leave(States.Dash);
            return;
        }
        if (input.SlidePressed && groundCheck.IsGrounded && player.SkillReady(PlayerSkill.Slide) && AttackCancel.Allows(data, CancelAction.Slide, sinceHit))
        {
            input.ConsumeSlide();
            KeepComboThroughDodge();
            Leave(States.Slide);
            return;
        }

        // Còn nút đánh đang chờ / đang giữ / đã xếp hàng đòn kế => ưu tiên đánh tiếp, không chạy
        if (!attackHandler.NextStepQueued && !input.AttackPressed && !input.AttackHeld && MoveHeld() && groundCheck.IsGrounded
            && AttackCancel.Allows(data, CancelAction.Move, sinceHit))
            Leave(States.Run);
    }

    // Né giữa combo (dash / slide) không mất bước: bấm đánh trong comboResumeGrace sau đó => đánh tiếp bước sau
    private void KeepComboThroughDodge()
    {
        if (attackHandler is MeleeAttackHandler melee) melee.HoldCombo(player.stats.comboResumeGrace);
    }

    private bool MoveHeld() => Mathf.Abs(player.InputHandler.MoveInput.x) > MoveDeadZone;

    private State DefaultState() => player.GroundCheck.IsGrounded ? States.Idle : (State)States.Fall;

    // Rời đòn chủ động: giữ bước combo
    private void Leave(State next)
    {
        released = true;
        ChangeState(next);
    }

    // Chọn handler theo kiểu đánh khai báo trong WeaponDataSO (không hardcode theo WeaponType)
    private IAttackHandler GetAttackHandler()
    {
        WeaponType weaponType = player.WeaponManager.CurrentType;
        WeaponDataSO weapon = player.WeaponAttackManager.GetWeaponData(weaponType);
        if (weapon == null)
        {
            Debug.LogWarning($"[AttackState] Không có WeaponDataSO cho {weaponType}");
            return null;
        }
        return weapon.attackStyle == AttackStyle.Ranged ? player.BowHandler : player.MeleeHandler;
    }

    public void CancelAttack()
    {
        attackHandler?.Cancel();
        ChangeState(States.Idle);
    }
}
