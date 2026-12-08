public class JumpState : AirborneState
{
    public override PlayerStateType StateType => PlayerStateType.jump;

    public JumpState(PlayerStateMachine stateMachine, PlayerController player) : base(stateMachine, player)
    {
    }

    private float pressTime;
    private bool cut;

    public override void Enter()
    {
        base.Enter();
        pressTime = player.InputHandler.LastJumpPressTime;
        cut = false;
        player.ConsumeCoyote();
        player.SetVelocityY(player.stats.jumpForce);
        player.AnimationController.Play(StateType);
    }

    public override void Update()
    {
        base.Update();

        if (TryAirborneTransitions()) return;

        // Nhả nút sớm => cắt đà lên (nhảy thấp, FL-01). Chỉ khi đã bấm thật (pressTime) và nhả sau lần bấm đó.
        var input = player.InputHandler;
        float vy = player.Rigidbody.velocity.y;
        if (!cut && vy > 0f && input.LastJumpReleaseTime >= pressTime && pressTime > float.NegativeInfinity)
        {
            cut = true;
            player.SetVelocityY(vy * player.stats.jumpCutMultiplier);
        }

        //Fall
        if (player.Rigidbody.velocity.y < 0)
        {
            ChangeState(States.Fall);
        }
    }
}
