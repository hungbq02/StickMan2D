using UnityEngine;

public enum EnemyAttackMovement
{
    None,
    Lunge,     // lao tới theo hướng mặt (charge)
    Retreat,   // lùi ra xa mục tiêu (dash lùi của cung thủ)
    Teleport,  // biến mất rồi hiện ra phía sau mục tiêu
    Dive,      // quái bay: lao thẳng tới vị trí mục tiêu chốt lúc hết báo hiệu, dừng khi tới / va đất, tường (EN-20)
    Burrow,    // độn thổ: chui xuống (attackAnim), bò ngầm tới dưới chân mục tiêu, báo hiệu rồi trồi lên (emergeAnim) (EN-22)
}

// Đòn Teleport: hiện ra ở đâu (luôn kẹp trong đấu trường / trước tường, xem EnemyBlink)
public enum TeleportMode
{
    BehindTarget,   // phía bên kia mục tiêu (mặc định, như cũ)
    AwayFromTarget, // ra xa mục tiêu về phía còn nhiều chỗ (thoát khi bị dồn)
    RandomInArena,  // điểm ngẫu nhiên trong đấu trường, không sát mục tiêu
}

public enum HazardPlacement
{
    AtTarget,   // dưới chân mục tiêu
    InFront,    // hàng nối tiếp phía trước mặt
    AroundSelf, // 2 bên thân, lan ra
}

public enum ProjectileOrigin
{
    Muzzle,      // từ điểm ra đạn, bay theo hướng mặt
    AboveTarget, // rơi thẳng xuống quanh mục tiêu (mưa tên / thiên thạch)
}

// 1 đòn / hành động của enemy: Telegraph (báo hiệu) -> Active (các mốc trúng) -> Recovery.
// EnemyController chọn ngẫu nhiên theo weight trong các đòn hợp lệ (tầm, phase, cooldown).
[CreateAssetMenu(fileName = "NewEnemyAttack", menuName = "Data/Enemy Attack")]
public class EnemyAttackSO : ScriptableObject
{
    [Header("Animation (tên ngắn: 'smash' => state smash_{animSet})")]
    [Tooltip("Tư thế báo hiệu (để trống = giữ tư thế lấy đà của chính clip đòn, xem telegraphPoseFrame)")]
    public string telegraphAnim;
    public string attackAnim;
    [Tooltip("Không có telegraphAnim: lúc báo hiệu đứng ở frame này của clip đòn (frame 0 thường giống idle, frame 1 là lấy đà); " +
             "ra đòn thì clip chạy tiếp từ frame đó (mốc trúng vẫn tính từ đầu clip). -1 = đứng idle (mặc định, enemy thường)")]
    public int telegraphPoseFrame = -1;
    [Tooltip("Rung ngang hình lúc báo hiệu, tăng dần tới biên độ này (unit) — đòn đang dồn lực. 0 = không rung")]
    public float telegraphShake = 0.05f;

    [Header("Timing (giây)")]
    [Tooltip("Thời gian báo hiệu trước khi ra đòn — player dựa vào đây để né")]
    public float telegraphTime = 0.4f;
    [Tooltip("Tô màu sprite trong lúc báo hiệu (windupTint của EnemyController)")]
    public bool tintTelegraph = true;
    [Tooltip("Các mốc gây damage / bắn / sinh vùng nguy hiểm, tính từ lúc bắt đầu animation đòn")]
    public float[] hitTimes = { 0.2f };
    [Tooltip("Độ dài pha ra đòn; 0 = theo độ dài clip attackAnim (không có clip => mốc trúng cuối)")]
    public float activeDuration;
    [Tooltip("Đứng yên sau đòn (player phản công)")]
    public float recoveryTime = 0.35f;
    [Tooltip("Chờ tối thiểu trước khi dùng lại đúng đòn này (tính từ mốc trúng đầu tiên)")]
    public float cooldown = 1.2f;

    [Header("Chọn đòn")]
    [Tooltip("Khoảng cách X tới mục tiêu để dùng được đòn")]
    public float minRange;
    public float maxRange = 1.2f;
    [Min(0f)] public float weight = 1f;
    [Tooltip("Chỉ dùng từ phase này (0 = phase đầu; enrage / boss phase 2 = 1...)")]
    public int minPhase;
    public int maxPhase = 99;

    [Header("Ứng biến theo tình huống (nhân weight; 1 = không đổi)")]
    [Tooltip("Mục tiêu đang ở trên không (nhảy / rơi)")]
    [Min(0f)] public float airborneWeight = 1f;
    [Tooltip("Mục tiêu cao hơn enemy > EnemyAttackContext.AboveHeight")]
    [Min(0f)] public float aboveWeight = 1f;
    [Tooltip("Mục tiêu ở sau lưng lúc chọn đòn (thường gặp ở đòn nối: player lách qua người trong lúc boss vung)")]
    [Min(0f)] public float behindWeight = 1f;
    [Tooltip("Vừa bị bắn tỉa (trúng đạn / mũi tên trong vài giây gần đây)")]
    [Min(0f)] public float harassedWeight = 1f;
    [Tooltip("> 0: vẫn dùng được khi mục tiêu lệch độ cao tới chừng này (vượt maxHeightDifference) — chống đứng trên gờ né boss")]
    [Min(0f)] public float heightReach;

    [Header("Đòn nối (combo): hết pha ra đòn thì có thể ra ngay đòn khác thay vì hồi sức")]
    [Tooltip("Ứng viên đòn nối (lọc tầm / phase / cooldown riêng, chọn theo weight × tình huống)")]
    public EnemyAttackSO[] followUps;
    [Tooltip("Xác suất nối (cộng EnemyPhase.chainChanceBonus). 0 = không nối")]
    [Range(0f, 1f)] public float followUpChance;
    [Tooltip("Nghỉ giữa đòn này và đòn nối (thay recoveryTime); đòn nối vẫn có báo hiệu riêng")]
    public float followUpDelay = 0.15f;

    [Header("Đòn nhử: báo hiệu dở chừng rồi đổi sang đòn khác (đòn đó báo hiệu lại đủ)")]
    [Range(0f, 1f)] public float feintChance;
    public EnemyAttackSO feintInto;
    [Tooltip("Đổi đòn khi báo hiệu đi được tỉ lệ này")]
    [Range(0.1f, 0.9f)] public float feintAt = 0.5f;

    [Header("Damage cận chiến (để trống = đòn không chém)")]
    public AttackDataSO damage;
    [Tooltip("Tên child Hitbox của enemy; trống = attackHitbox mặc định")]
    public string hitbox;
    [Tooltip("Đòn quét thấp (đập đất, chém quét, sóng chấn...): trúng cả người đang trượt. Tắt = đòn ngang thân, trượt chui qua được")]
    public bool lowAttack;

    [Header("Di chuyển trong pha ra đòn")]
    public EnemyAttackMovement movement;
    [Tooltip("Lunge / Retreat: tốc độ (u/s). Teleport: khoảng cách hiện ra so với mục tiêu")]
    public float moveSpeed = 8f;
    [Tooltip("Teleport: hiện ra ở đâu")]
    public TeleportMode teleportMode;
    [Tooltip("Khoảng thời gian di chuyển, tính từ lúc bắt đầu animation đòn (Teleport dùng moveStart)")]
    public float moveStart;
    public float moveEnd = 0.3f;
    [Tooltip("Lunge: dừng lao khi mục tiêu ở ngay phía trước trong khoảng này (không xuyên qua người)")]
    public float lungeStopDistance = 0.8f;

    [Header("Độn thổ (movement = Burrow): attackAnim = chui xuống; mốc trúng / activeDuration tính từ lúc trồi lên")]
    [Tooltip("Animation trồi lên (đòn trúng); hitTimes tính từ đầu clip này")]
    public string emergeAnim = "emerge";
    [Tooltip("Thời gian chui xuống trước khi ẩn; 0 = theo độ dài clip attackAnim")]
    public float burrowSinkTime;
    [Tooltip("Bò ngầm tối đa chừng này giây (tốc độ = moveSpeed) rồi báo hiệu tại chỗ")]
    public float burrowMaxTime = 2.5f;
    [Tooltip("Báo hiệu (vệt nứt) tại chỗ trước khi trồi lên")]
    public float burrowWarnTime = 0.6f;
    [Tooltip("Tới dưới chân mục tiêu (lệch ngang <= khoảng này) thì thôi bò")]
    public float burrowArriveDistance = 0.3f;

    [Header("Đạn (EnemyShooter) — bắn ở mỗi mốc trúng")]
    public EnemyProjectile projectile;
    public AttackDataSO projectileDamage;
    [Min(1)] public int projectileCount = 1;
    [Tooltip("Muzzle: góc tỏa (độ) giữa viên đầu và viên cuối")]
    public float spreadAngle;
    public ProjectileOrigin projectileOrigin;
    [Tooltip("Tên child điểm ra đạn; trống = muzzle mặc định của EnemyShooter")]
    public string muzzle;
    [Tooltip("AboveTarget: rơi từ độ cao này trên đầu mục tiêu, rải đều trên bề rộng rainWidth")]
    public float rainHeight = 6f;
    public float rainWidth = 3f;

    [Header("Vùng nguy hiểm trên đất (EnemyHazardCaster) — sinh ở mỗi mốc trúng")]
    public GroundHazard hazard;
    public AttackDataSO hazardDamage;
    [Min(1)] public int hazardCount = 1;
    public HazardPlacement hazardPlacement;
    [Tooltip("InFront / AroundSelf: khoảng cách vùng đầu tiên; AtTarget (không có mục tiêu): đặt trước mặt")]
    public float hazardStartDistance = 1.5f;
    public float hazardSpacing = 1.5f;
    [Tooltip("Trễ giữa 2 vùng liên tiếp (lan dần ra)")]
    public float hazardStagger = 0.12f;
    [Tooltip("AtTarget: lệch ngẫu nhiên ± theo trục X")]
    public float hazardScatter;

    [Header("Triệu hồi (EnemySummoner) — ở mỗi mốc trúng")]
    public EnemyController summon;
    [Min(1)] public int summonCount = 1;
    public float summonDistance = 2f;
    [Tooltip("Tối đa minion còn sống cùng lúc")]
    public int maxSummons = 4;

    [Header("Phòng thủ")]
    [Tooltip("Pha ra đòn chặn mọi đòn đến từ phía trước (cần EnemyGuard trên enemy)")]
    public bool guardFront;

    [Header("Hộ vệ (EnemyWardCaster) — ở mốc trúng dựng khiên cho 1 quái đồng minh gần nhất")]
    [Tooltip("Không có đồng minh hợp lệ thì đòn không được chọn (IEnemyAttackGate)")]
    public bool ward;

    // Hết pha ra đòn: activeDuration > 0 thì theo nó, không thì theo clip; luôn >= mốc trúng cuối
    public float ResolveActiveDuration(float clipLength)
    {
        float lastHit = hitTimes != null && hitTimes.Length > 0 ? hitTimes[hitTimes.Length - 1] : 0f;
        float d = activeDuration > 0f ? activeDuration : clipLength;
        return Mathf.Max(d, lastHit);
    }

    public bool IsUsableAt(float distanceX, int phase)
    {
        return phase >= minPhase && phase <= maxPhase && distanceX >= minRange && distanceX <= maxRange;
    }
}
