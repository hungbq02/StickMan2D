using UnityEngine;

// Leo thang. Vào: GroundedState (ấn lên) hoặc AirborneState (bám khi đang nhảy / rơi, ấn lên hoặc xuống).
// Joystick phải nghiêng dọc rõ (ClimbDirection) để chạy ngang qua thang không bị hút vào.
// Trong lúc leo: kéo người vào giữa thang, không leo quá đỉnh thang (dừng ở đỉnh, nhảy để ra),
// chạm đất mà không ấn lên => Idle; rời thang (bị đẩy ra) => Idle / Fall; nhảy => Jump.
public class ClimbState : State
{
    // Vừa rời thang bằng nhảy thì chưa bám lại ngay (đang giữ joystick lên sẽ hút ngược lại thang)
    public const float RegrabDelay = 0.25f;

    private float verticalInput;
    private float originalGravityScale;
    private Collider2D ladder;

    public float ReleaseTime { get; private set; } = float.NegativeInfinity;

    public override PlayerStateType StateType => PlayerStateType.climb;

    public ClimbState(PlayerStateMachine stateMachine, PlayerController player) : base(stateMachine, player)
    {
    }

    // 1 = lên, -1 = xuống, 0 = không tính là leo (nghiêng dọc chưa đủ hoặc ngang nhiều hơn dọc)
    public static int ClimbDirection(Vector2 move, float threshold)
    {
        float ay = Mathf.Abs(move.y);
        if (ay < threshold || ay <= Mathf.Abs(move.x)) return 0;
        return move.y > 0f ? 1 : -1;
    }

    // Vận tốc leo; đi lên thì bước cuối dừng đúng giới hạn (probeY không vượt limitY)
    public static float ClimbVelocity(float input, float speed, float probeY, float limitY, float deltaTime)
    {
        float vy = speed * input;
        if (vy > 0f)
            vy = Mathf.Min(vy, Mathf.Max(0f, (limitY - probeY) / deltaTime));
        return vy;
    }

    // Đỉnh leo được: đáy vòng kiểm thang dừng dưới đỉnh thang một chút => đứng ở đỉnh vẫn "chạm thang", không tuột ra rơi
    private const float TopMargin = 0.05f;

    // Bám được thang lúc đang trên không chưa (đang chạm thang, ấn dọc rõ, qua thời gian chờ sau khi nhảy ra)
    public bool CanGrabFromAir()
    {
        return player.GroundCheck.IsTouchingLadder
            && Time.time - ReleaseTime >= RegrabDelay
            && ClimbDirection(player.InputHandler.MoveInput, player.stats.climbInputThreshold) != 0;
    }

    public override void Enter()
    {
        base.Enter();
        player.ResetWallJumpLock();
        player.ResetDash(); // bám thang = có lại dash như chạm đất
        verticalInput = player.InputHandler.MoveInput.y;
        ladder = player.GroundCheck.CurrentLadder;

        player.Rigidbody.velocity = Vector2.zero;
        originalGravityScale = player.Rigidbody.gravityScale;
        player.Rigidbody.gravityScale = 0f;

        // Animation climb
        player.AnimationController.Play(StateType);
    }

    public override void FixedUpdate()
    {
        base.FixedUpdate();
        var groundCheck = player.GroundCheck;
        if (groundCheck.CurrentLadder != null) ladder = groundCheck.CurrentLadder;

        float vx = 0f;
        float vy = player.stats.climbSpeed * verticalInput;
        if (ladder != null)
        {
            vy = ClimbVelocity(verticalInput, player.stats.climbSpeed, ProbeY(), ladder.bounds.max.y - TopMargin, Time.fixedDeltaTime);
            // kéo vào giữa thang, không vượt quá (vận tốc đủ để tới nơi trong 1 bước thì dừng đúng tâm)
            float dx = ladder.bounds.center.x - player.Rigidbody.position.x;
            float snap = player.stats.ladderSnapSpeed;
            vx = Mathf.Clamp(dx / Time.fixedDeltaTime, -snap, snap);
        }
        player.Rigidbody.velocity = new Vector2(vx, vy);
    }

    public override void Update()
    {
        base.Update();
        var input = player.InputHandler;
        var groundCheck = player.GroundCheck;

        verticalInput = input.MoveInput.y;
        // animation đứng yên khi không leo / đã chạm đỉnh
        bool atTop = ladder != null && verticalInput > 0f && ProbeY() >= ladder.bounds.max.y - TopMargin - 0.01f;
        player.AnimationController.SetSpeedAnimation(atTop ? 0f : Mathf.Abs(verticalInput));

        //jump
        if (input.JumpPressed)
        {
            input.ConsumeJump();
            ChangeState(States.Jump);
            return;
        }
        // bị đẩy ra khỏi thang
        if (!groundCheck.IsTouchingLadder)
        {
            ChangeToDefaultState();
            return;
        }
        // xuống tới đất (hoặc đứng ở chân thang không ấn lên). Lúc mới bắt đầu leo chân còn chạm đất nhưng đang ấn lên => không thoát
        if (groundCheck.IsGrounded && verticalInput <= 0f)
        {
            ChangeState(States.Idle);
        }
    }

    // Đáy vòng kiểm thang theo Rigidbody (transform có Interpolate nên chậm 1 nhịp vật lý)
    private float ProbeY()
    {
        return player.Rigidbody.position.y + (player.GroundCheck.LadderProbeBottomY - player.transform.position.y);
    }

    public override void Exit()
    {
        base.Exit();
        player.AnimationController.SetSpeedAnimation(1f);
        player.Rigidbody.gravityScale = originalGravityScale;
        ReleaseTime = Time.time;
    }
}
