using UnityEngine;

[CreateAssetMenu(fileName = "NewAttackData", menuName = "Attack Data", order = 0)]
public class AttackDataSO : ScriptableObject
{
    public int damage; // Sát thương
    public float knockbackForce; // Lực đẩy của đòn tấn công
    public float criticalChance; // Xác suất chí mạng
    public float criticalMultiplier; // Hệ số chí mạng
    public float range; // Khoảng cách tấn công
    public float effectDuration; // Thời gian hiệu ứng (nếu có)
    public AttackEffect attackEffect; // Loại hiệu ứng

    [Tooltip("Hiệu ứng trúng đòn riêng của đòn này (trống = PrefabRegistrySO.hitFx)")]
    public HitFx hitFx;
    [Tooltip("Cỡ hiệu ứng trúng đòn (đòn kết combo to hơn)")]
    public float hitFxScale = 1f;
    [Tooltip("Rung màn hình khi trúng (trauma 0..1, CameraShake) — 0 = dùng mức tối thiểu của bên bị đánh")]
    [Range(0f, 1f)] public float shake;
    [Tooltip("Hit-stop khi trúng (giây thật). 0 = mặc định của bên bị đánh (HitFeedback). Đòn cuối combo / đòn mạnh khựng lâu hơn")]
    public float hitStop;

    [Header("Player: lao tới khi ra đòn (enemy bỏ qua)")]
    [Tooltip("Quãng lao tới theo hướng mặt khi bắt đầu đòn (unit). 0 = không lao")]
    public float lungeDistance;
    [Tooltip("Thời gian lao (giây)")]
    public float lungeDuration = 0.08f;
    [Tooltip("Trần tốc độ ngang khi ra đòn này (unit/s). 0 = theo PlayerStats.attackMoveSpeedRatio. Đòn lướt (dash attack) cần cao để giữ đà")]
    public float maxSpeed;

    [Tooltip("Hất tung: vận tốc dọc (unit/s) gán cho mục tiêu khi trúng (0 = không). Nhân KnockbackEffect.launchMultiplier của mục tiêu")]
    public float launchUp;

    [Header("Player: huỷ đòn — tính từ mốc trúng (melee: animation event, cung: lúc bắt đầu kéo dây / lúc thả)")]
    [Tooltip("Đã bấm đòn kế: ra đòn kế sau mốc trúng bao lâu (giây) — đủ thấy tư thế trúng")]
    public float comboChainDelay = 0.06f;
    [Tooltip("Sau mốc trúng bao lâu được huỷ bằng Jump / Dash / Slide")]
    public float actionCancelDelay = 0f;
    [Tooltip("Sau mốc trúng bao lâu giữ hướng di chuyển thì huỷ phần thu đòn để chạy")]
    public float moveCancelDelay = 0.08f;
    public bool cancelIntoJump = true;
    public bool cancelIntoDash = true;
    public bool cancelIntoSlide = true;
}
