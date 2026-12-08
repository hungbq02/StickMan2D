public abstract class State : IState
{
    protected readonly PlayerStateMachine stateMachine;
    protected readonly PlayerController player;

    // Dùng làm key animation "{StateType}_{WeaponType}"
    public abstract PlayerStateType StateType { get; }

    protected PlayerStates States => player.States;
    protected bool IsActive => stateMachine.CurrentState == this;

    protected State(PlayerStateMachine stateMachine, PlayerController player)
    {
        this.stateMachine = stateMachine;
        this.player = player;
    }

    public virtual void Enter() { }
    public virtual void Update() { }
    public virtual void FixedUpdate() { }
    public virtual void Exit() { }

    public virtual void OnWeaponChanged(AnimationController animationController)
    {
        animationController.Play(StateType);
    }

    // State đã bị thay giữa chừng (vd: đòn chí mạng tới trong lúc Update / animation event => DeadState) thì code còn lại
    // của state cũ không được đổi state nữa — trước đây ghi đè DeadState => máu 0 mà không bao giờ hồi sinh (FIX-16).
    protected void ChangeState(State newState)
    {
        if (stateMachine.CurrentState != this) return;
        stateMachine.ChangeState(newState);
    }

    // Vào AttackState, ra đòn đặc biệt của vũ khí hiện tại nếu có (melee + data được gán), không thì đánh thường
    protected void EnterAttack(System.Func<WeaponDataSO, SpecialMove> pick)
    {
        WeaponDataSO weapon = player.WeaponAttackManager.GetWeaponData(player.WeaponManager.CurrentType);
        if (weapon != null && weapon.attackStyle == AttackStyle.Melee)
        {
            SpecialMove move = pick(weapon);
            if (move != null && move.IsSet) States.Attack.QueueSpecial(move);
        }
        ChangeState(States.Attack);
    }

    // Hết dash / slide: lệnh bấm trong lúc lướt (còn trong buffer) được dùng ngay, không đi vòng qua Fall / Land
    // làm hết buffer. Đứng trên đất: đánh > nhảy > Idle; trên không: Fall.
    protected State NextAfterMove()
    {
        var input = player.InputHandler;
        if (!player.GroundCheck.IsGrounded) return States.Fall;
        if (input.AttackPressed)
        {
            input.ConsumeAttack();
            return States.Attack;
        }
        if (input.JumpPressed && player.CanGroundJump)
        {
            input.ConsumeJump();
            return States.Jump;
        }
        return States.Idle;
    }

    // Về state di chuyển mặc định theo việc đang đứng trên đất hay không
    protected void ChangeToDefaultState()
    {
        ChangeState(player.GroundCheck.IsGrounded ? States.Idle : (State)States.Fall);
    }
}
