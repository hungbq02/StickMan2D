// State cha cho các state đứng trên mặt đất (Idle, Run, Land).
// Gom các transition dùng chung để mọi state mặt đất xử lý giống nhau.
public abstract class GroundedState : State
{
    protected const float MoveDeadZone = 0.01f;

    protected GroundedState(PlayerStateMachine stateMachine, PlayerController player)
        : base(stateMachine, player)
    {
    }

    public override void Enter()
    {
        base.Enter();
        player.ResetWallJumpLock();
        player.ResetDash();
        player.RefreshCoyote();
    }

    public override void Update()
    {
        base.Update();
        TryGroundedTransitions();
    }

    // Thứ tự = độ ưu tiên (cao -> thấp)
    private void TryGroundedTransitions()
    {
        var input = player.InputHandler;
        var groundCheck = player.GroundCheck;

        //climb
        if (groundCheck.IsTouchingLadder
            && ClimbState.ClimbDirection(input.MoveInput, player.stats.climbInputThreshold) > 0)
        {
            ChangeState(States.Climb);
            return;
        }
        //slide (đang hồi chiêu => không dùng nút, bấm vẫn buffer tới khi hồi xong / hết buffer)
        if (input.SlidePressed && groundCheck.IsGrounded && player.SkillReady(PlayerSkill.Slide))
        {
            input.ConsumeSlide();
            ChangeState(States.Slide);
            return;
        }
        //dash
        if (input.DashPressed && groundCheck.IsGrounded && player.SkillReady(PlayerSkill.Dash))
        {
            input.ConsumeDash();
            ChangeState(States.Dash);
            return;
        }
        //attack
        if (input.AttackPressed || input.AttackHeld) // giữ nút = đánh liên tục (combo mới) / cung: kéo dây mũi kế
        {
            input.ConsumeAttack();
            // giữ lên + đánh = hất tung (thang đã được xét ở trên: đứng ở thang thì lên = leo); đang hồi chiêu => đánh thường
            if (input.MoveDirectionY > 0) EnterAttack(w => w.launcher);
            else ChangeState(States.Attack);
            return;
        }
        //xuống + nhảy trên bệ một chiều => rơi xuyên xuống
        if (input.JumpPressed && input.MoveDirectionY < 0 && groundCheck.TryDropThrough(player.Collider, player.stats.dropThroughTime))
        {
            input.ConsumeJump();
            ChangeState(States.Fall);
            return;
        }
        //jump
        if (input.JumpPressed && player.CanGroundJump)
        {
            input.ConsumeJump();
            ChangeState(States.Jump);
            return;
        }
        //fall (rời mép / mất mặt đất)
        if (!groundCheck.IsGrounded && player.Rigidbody.velocity.y < 0)
        {
            ChangeState(States.Fall);
        }
    }
}
