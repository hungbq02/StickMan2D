using UnityEngine;
using UnityEngine.InputSystem;

// Các nút bấm được giữ (buffer) một khoảng cho tới khi bị Consume, để state kế tiếp vẫn nhận được lệnh bấm hơi sớm
// (vd: bấm nhảy ngay trước khi chạm đất, bấm đánh lúc đang dash). Màn cảm ứng trễ hơn bàn phím => đánh / nhảy giữ lâu hơn.
public class PlayerInputHandler : MonoBehaviour
{
    [Tooltip("Thời gian (giây) giữ lại 1 lần bấm Dash / Slide cho tới khi được dùng")]
    [SerializeField] private float inputBufferTime = 0.1f;
    [Tooltip("Buffer riêng cho nút đánh — đủ dài để bấm trong lúc dash (0.15s) / slide (0.2s) vẫn ra đòn khi kết thúc")]
    [SerializeField] private float attackBufferTime = 0.18f;
    [Tooltip("Buffer riêng cho nút nhảy")]
    [SerializeField] private float jumpBufferTime = 0.15f;

    [Tooltip("Joystick ngang phải nghiêng quá mức này mới tính là đang ấn trái / phải (MoveDirectionX)")]
    [SerializeField, Range(0.05f, 0.95f)] private float directionDeadZone = 0.5f;

    public Vector2 MoveInput { get; private set; }

    // Hướng ngang đang ấn: -1 / 0 / 1. Dùng khi cần so với hướng (bám tường...) — joystick analog không bao giờ đúng ±1
    public int MoveDirectionX => ToDirection(MoveInput.x, directionDeadZone);
    // Hướng dọc đang ấn: -1 / 0 / 1 (đòn theo hướng: lên = hất tung, xuống trên không = đập)
    public int MoveDirectionY => ToDirection(MoveInput.y, directionDeadZone);

    public static int ToDirection(float x, float deadZone)
    {
        if (Mathf.Abs(x) < deadZone) return 0;
        return x > 0f ? 1 : -1;
    }

    public bool JumpPressed => IsBuffered(jumpPressedTime, jumpBufferTime);       //Key "Space"
    public bool AttackPressed => IsBuffered(attackPressedTime, attackBufferTime); //Key "Enter"
    public bool DashPressed => IsBuffered(dashPressedTime, inputBufferTime);      //Key "Shift"
    public bool SlidePressed => IsBuffered(slidePressedTime, inputBufferTime);    //Key "Ctrl"

    // Nút đánh đang được giữ (giữ = tự ra combo / bắn liên tục). Đọc thẳng action thay vì message để không kẹt "đang giữ"
    public bool AttackHeld => forceAttackHeld || (attackAction != null && attackAction.IsPressed());
    private InputAction attackAction;
    private bool forceAttackHeld; // test (PlayMode) gán qua reflection — không có thiết bị input thật

    // Rê ngón cái trên nút đánh (AimDragButton, đơn vị canvas, y lên) — cung dùng làm hướng ngắm. zero = không rê
    public Vector2 AimDrag => forceAimDragActive ? forcedAimDrag : (AimDragButton.Active ? AimDragButton.Drag : Vector2.zero);
    // Ngón cái còn đặt trên nút đánh (kể cả chưa rê quá vùng chết). Nhấc ngón thì tắt NGAY, sớm hơn AttackHeld
    // (OnScreenButton xếp event nhả vào hàng đợi Input System) — cung dựa vào đây để giữ góc vừa rê cho phát bắn
    public bool AimDragHeld => forceAimDragActive || AimDragButton.Active;
    private bool forceAimDragActive; // test (PlayMode) gán qua reflection
    private Vector2 forcedAimDrag;

    private float jumpPressedTime = float.NegativeInfinity;
    private float attackPressedTime = float.NegativeInfinity;
    private float dashPressedTime = float.NegativeInfinity;
    private float slidePressedTime = float.NegativeInfinity;

    private WeaponManager weaponManager;
    private Health health;

    private void Awake()
    {
        weaponManager = GetComponent<WeaponManager>();
        health = GetComponent<Health>();
        var playerInput = GetComponent<PlayerInput>();
        if (playerInput != null && playerInput.actions != null)
        {
            attackAction = playerInput.actions.FindAction("Attack");
            jumpAction = playerInput.actions.FindAction("Jump");
        }
    }

    public void OnMove(InputValue value)
    {
        MoveInput = value.Get<Vector2>();
    }

    public void OnJump(InputValue value)
    {
        if (value.isPressed)
            jumpPressedTime = LastJumpPressTime = Time.time;
    }

    public void OnAttack(InputValue value)
    {
        if (value.isPressed)
            attackPressedTime = LastAttackPressTime = Time.time;
    }

    /// <summary>Lần bấm / nhả nút nhảy gần nhất (không bị Consume xoá) — JumpState cắt nhảy khi nhả sớm (FL-01).
    /// Nhả đọc từ action (thiết bị thật); test không nhả => nhảy luôn cao tối đa như cũ.</summary>
    public float LastJumpPressTime { get; private set; } = float.NegativeInfinity;
    public float LastJumpReleaseTime { get; private set; } = float.NegativeInfinity;
    private InputAction jumpAction;

    private void Update()
    {
        if (jumpAction != null && jumpAction.WasReleasedThisFrame()) LastJumpReleaseTime = Time.time;
    }

    /// <summary>Lần chạm nút đánh gần nhất (không bị Consume xoá) — PlayerParry đọc.</summary>
    public float LastAttackPressTime { get; private set; } = float.NegativeInfinity;

    public void OnDash(InputValue value)
    {
        if (value.isPressed)
            dashPressedTime = Time.time;
    }

    public void OnSlide(InputValue value)
    {
        if (value.isPressed)
            slidePressedTime = Time.time;
    }

    // Đổi vũ khí ngay (không buffer); bỏ qua khi đã chết
    public void OnSwapWeapon(InputValue value)
    {
        if (!value.isPressed || weaponManager == null) return;
        if (health != null && !health.IsAlive) return;
        weaponManager.CycleWeapon();
    }

    public void ConsumeJump() => jumpPressedTime = float.NegativeInfinity;
    public void ConsumeAttack() => attackPressedTime = float.NegativeInfinity;
    public void ConsumeDash() => dashPressedTime = float.NegativeInfinity;
    public void ConsumeSlide() => slidePressedTime = float.NegativeInfinity;

    // Bỏ mọi nút đang buffer (vd: bấm trong lúc chết không được dùng ngay khi hồi sinh)
    public void ClearBuffer()
    {
        ConsumeJump();
        ConsumeAttack();
        ConsumeDash();
        ConsumeSlide();
    }

    private static bool IsBuffered(float pressedTime, float window) => Time.time - pressedTime <= window;
}
