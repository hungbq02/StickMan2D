using UnityEngine;
using UnityEngine.InputSystem;

// Các nút bấm được giữ (buffer) trong inputBufferTime giây cho tới khi bị Consume,
// để state kế tiếp vẫn nhận được lệnh bấm hơi sớm (vd: bấm nhảy ngay trước khi chạm đất).
public class PlayerInputHandler : MonoBehaviour
{
    [Tooltip("Thời gian (giây) giữ lại 1 lần bấm nút cho tới khi được dùng")]
    [SerializeField] private float inputBufferTime = 0.1f;

    [Tooltip("Joystick ngang phải nghiêng quá mức này mới tính là đang ấn trái / phải (MoveDirectionX)")]
    [SerializeField, Range(0.05f, 0.95f)] private float directionDeadZone = 0.5f;

    public Vector2 MoveInput { get; private set; }

    // Hướng ngang đang ấn: -1 / 0 / 1. Dùng khi cần so với hướng (bám tường...) — joystick analog không bao giờ đúng ±1
    public int MoveDirectionX => ToDirection(MoveInput.x, directionDeadZone);

    public static int ToDirection(float x, float deadZone)
    {
        if (Mathf.Abs(x) < deadZone) return 0;
        return x > 0f ? 1 : -1;
    }

    public bool JumpPressed => IsBuffered(jumpPressedTime);     //Key "Space"
    public bool AttackPressed => IsBuffered(attackPressedTime); //Key "Enter"
    public bool DashPressed => IsBuffered(dashPressedTime);     //Key "Shift"
    public bool SlidePressed => IsBuffered(slidePressedTime);   //Key "Ctrl"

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
    }

    public void OnMove(InputValue value)
    {
        MoveInput = value.Get<Vector2>();
    }

    public void OnJump(InputValue value)
    {
        if (value.isPressed)
            jumpPressedTime = Time.time;
    }

    public void OnAttack(InputValue value)
    {
        if (value.isPressed)
            attackPressedTime = Time.time;
    }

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

    private bool IsBuffered(float pressedTime) => Time.time - pressedTime <= inputBufferTime;
}
