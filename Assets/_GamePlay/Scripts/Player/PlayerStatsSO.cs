using UnityEngine;

// Chỉ số di chuyển / combat của player (asset: Data/PlayerStats). PlayerController.stats trỏ vào đây.
[CreateAssetMenu(fileName = "PlayerStats", menuName = "Data/Player Stats")]
public class PlayerStatsSO : ScriptableObject
{
    [Header("Movement")]
    public float moveSpeed = 5f;
    public float jumpForce = 13f;
    [Tooltip("Thời gian (giây) sau khi rời mép vẫn được phép nhảy")]
    public float coyoteTime = 0.1f;
    [Tooltip("Tốc độ Kickdown (airAttack Fighter)")]
    public float diveSpeed = 25f;
    [Tooltip("Đá chéo: độ dốc xuống so với ngang (hướng = (mặt, -tỉ lệ này))")]
    public float diveDownRatio = 0.35f;
    [Tooltip("Đá chéo trúng => bật lên với vận tốc dọc này (pogo, nối đòn trên không)")]
    public float diveBounceVelocity = 10f;
    [Tooltip("Lao tối đa bao lâu (giây) rồi thả rơi thường — rơi xuống vực không lao mãi")]
    public float diveMaxDuration = 0.8f;
    [Tooltip("Đập (xuống + đánh trên không): tốc độ = diveSpeed × hệ số này")]
    public float slamSpeedMultiplier = 1.1f;
    [Tooltip("Đập chạm đất: bán kính sóng chấn quanh chân")]
    public float slamImpactRadius = 1.6f;
    [Tooltip("Rung màn hình khi đá chéo / đập chạm đất (CameraShake trauma)")]
    public float diveLandShake = 0.2f;
    public float slamLandShake = 0.45f;


    [Header("Wall Slide")]
    [Tooltip("Tốc độ trượt xuống khi nhân vật bám vào tường")]
    public float wallSlideSpeed = -1f;
    [Tooltip("Thời gian nhân vật bị khóa trong trạng thái nhảy tường trước khi chuyển sang trạng thái khác (giúp giữ quán tính nhảy).")]
    public float wallJumpDuration = 0.2f;
    [Tooltip("Lực nhảy theo phương ngang khi thực hiện nhảy khỏi tường.")]
    public float wallJumpForceX = 14f;
    [Tooltip("Lực nhảy theo phương thẳng đứng khi thực hiện nhảy khỏi tường.")]
    public float wallJumpForceY = 14f;

    [Header("Dash")]
    [Tooltip("Thời gian dash (giây)")]
    public float dashDuration = 0.15f;
    [Tooltip("Tốc độ dash")]
    public float dashSpeed = 20f;

    [Header("Slide")]
    [Tooltip("Thời gian trượt (giây)")]
    public float slideDuration = 0.2f;
    [Tooltip("Tốc độ trượt")]
    public float slideSpeed = 15f;
    [Tooltip("Tỉ lệ chiều cao collider khi trượt (0.5 = còn một nửa)")]
    public float slideHeightMultiplier = 0.5f;

    [Header("Climb")]
    [Tooltip("Tốc độ leo trèo")]
    public float climbSpeed = 5f;
    [Tooltip("Joystick phải nghiêng dọc quá mức này (và dọc nhiều hơn ngang) mới bám thang — tránh chạy ngang qua thang bị hút vào")]
    [Range(0.1f, 0.9f)] public float climbInputThreshold = 0.5f;
    [Tooltip("Tốc độ (unit/s) kéo người vào giữa thang khi đang leo")]
    public float ladderSnapSpeed = 8f;

    [Header("Combat")]
    [Tooltip("Thời gian cho phép bấm tiếp combo (fighter, sword)")]
    public float attackComboCooldown = 0.4f;
    [Tooltip("Xuống + nhảy trên bệ một chiều: bỏ va chạm với bệ ngần này giây để rơi xuyên")]
    public float dropThroughTime = 0.35f;
    [Tooltip("Rời combo bằng dash / slide, hoặc vừa xong đòn đặc biệt: bấm đánh trong ngần này giây vẫn nối tiếp bước combo")]
    public float comboResumeGrace = 0.8f;
    [Tooltip("Đòn cuối combo: giữ nút liên tục ít nhất ngần này giây (tính từ đầu đòn cuối) => ra đòn nặng (WeaponDataSO.heavyAttack)")]
    public float heavyHoldTime = 0.25f;
    [Tooltip("Hất tung trúng => mở cửa sổ combo trên không (giây): nhảy + đánh trong cửa sổ => chuỗi đánh trên không")]
    public float airComboWindow = 1.6f;
    [Tooltip("Số đòn tối đa của chuỗi đánh trên không")]
    public int airComboMaxSteps = 3;
    [Tooltip("Lúc đánh trên không trong chuỗi: vận tốc dọc giữ ở mức này (lơ lửng), ngang lướt tối đa airComboDrift về phía mục tiêu")]
    public float airComboHangVelocity = 0.3f;
    public float airComboDrift = 3f;
    [Tooltip("Tầm tìm mục tiêu bị hất để quay mặt / lướt tới trong chuỗi trên không (ngang, dọc)")]
    public float airComboAssistRange = 2.5f;
    public float airComboAssistMaxHeight = 2.5f;
    [Tooltip("Giữ hướng tiến khi ra đòn => quãng bước (AttackDataSO.lungeDistance) nhân hệ số này")]
    public float attackLungeHoldMultiplier = 1.25f;
    [Tooltip("Trần tốc độ ngang trong lúc đánh = tỉ lệ này × moveSpeed (đang chạy vào đòn => tụt ngay về trần). " +
             "Cũng là tốc độ vừa đi vừa ra đòn (giữ D-pad) — chung cho mọi vũ khí")]
    [Range(0f, 1f)] public float attackMoveSpeedRatio = 0.35f;
    [Tooltip("Gia tốc hãm ngang (unit/s²) sau khi hết bước tới")]
    public float attackDeceleration = 30f;
    [Tooltip("Trợ lực đòn cận chiến: tầm tìm enemy (unit, theo trục ngang) để tự quay mặt + lao tới. 0 = tắt")]
    public float attackAssistRange = 2.5f;
    [Tooltip("Chênh cao tối đa (unit, giữa tâm collider) để tính là mục tiêu")]
    public float attackAssistMaxHeight = 1.5f;
    [Tooltip("Lao tới tới khi còn cách mép mục tiêu khoảng này")]
    public float attackAssistStopDistance = 0.6f;
    [Tooltip("Nối dài bước lao tối đa thêm (unit)")]
    public float attackAssistMaxExtraLunge = 1.2f;
    [Tooltip("Tốc độ bước lao khi được trợ lực (unit/s)")]
    public float attackAssistLungeSpeed = 12f;

    [Header("Cooldown (giây, tính từ lúc dùng; 0 = không hồi chiêu)")]
    [Tooltip("Dash (dài dashDuration 0.15s) => còn ~0.45s chờ: né 1 đòn / nối 1 chuỗi combo, không lướt liên tục xuyên quái. " +
             "Dash trên không vẫn chỉ 1 lần / lần rời đất (CanDash), cộng thêm hồi chiêu này")]
    public float dashCooldown = 0.6f;
    [Tooltip("Slide (dài slideDuration 0.2s, thu collider chui dưới đòn) => hơi lâu hơn dash")]
    public float slideCooldown = 0.8f;
    [Tooltip("Đòn lướt (đánh lúc dash). Đang hồi => đánh thường")]
    public float dashAttackCooldown = 2.5f;
    [Tooltip("Đòn trượt (đánh lúc slide). Đang hồi => đánh thường")]
    public float slideAttackCooldown = 3f;
    [Tooltip("Hất tung (lên + đánh): mở chuỗi đánh trên không ~2-3s => hồi 4s, mỗi lượt combo 1 lần. Đang hồi => đánh thường")]
    public float launcherCooldown = 4f;
    [Tooltip("Đập (xuống + đánh trên không): sóng chấn diện rộng, mạnh nhất => hồi 5s. Đang hồi => đòn trên không thường")]
    public float slamCooldown = 5f;

    [Header("Bình máu (túi + nút dùng)")]
    [Tooltip("Số bình mang tối đa. Túi đầy mà nhặt thêm => uống ngay (đầy máu thì để lại trên đất)")]
    public int potionCapacity = 3;
    [Tooltip("Hồi giữa 2 lần uống (giây) — bấm đúp không phí bình")]
    public float potionUseCooldown = 1f;

    [Header("Hurt")]
    [Tooltip("Thời gian mất điều khiển sau khi trúng đòn (giây)")]
    public float hurtDuration = 0.3f;
    [Tooltip("Thời gian bất tử (i-frame) sau khi trúng đòn (giây)")]
    public float invincibilityDuration = 0.8f;
    [Tooltip("Gia tốc hãm ngang (unit/s²) khi đứng trên đất mà không chạy (Idle, Land, Hurt, Stun) — triệt tiêu knockback. " +
             "Collider dùng NoFriction nên không hãm thì bị đẩy là trượt mãi")]
    public float groundDeceleration = 40f;

    [Header("Cảm giác nhảy (FL-01)")]
    [Tooltip("Nhả nút nhảy khi còn đang lên => vận tốc lên × hệ số này (nhảy thấp). 1 = tắt")]
    [Range(0.1f, 1f)] public float jumpCutMultiplier = 0.5f;
    [Tooltip("Tốc độ rơi tối đa (unit/s) ở FallState")]
    public float maxFallSpeed = 20f;

    [Header("Parry (CB-20): chạm nút đánh ngay trước khi đòn cận chiến của quái trúng")]
    [Tooltip("Chạm sớm tối đa bao lâu trước mốc trúng vẫn đỡ được (giây)")]
    public float parryWindow = 0.2f;
    [Tooltip("Chạm hụt (không có đòn tới trong cửa sổ) => khoá thêm bấy lâu mới mở cửa sổ mới — bấm loạn không đỡ được mọi đòn")]
    public float parryLockout = 0.45f;
    [Tooltip("Quái bị đỡ choáng bao lâu (giây)")]
    public float parryStunDuration = 1.2f;
    [Tooltip("Hit-stop khi đỡ (giây thật)")]
    public float parryHitStop = 0.12f;

    [Header("Death")]
    [Tooltip("Thời gian (giây) từ lúc hết máu tới lúc hồi sinh tại điểm xuất phát")]
    public float respawnDelay = 2f;

    // Thời lượng hồi chiêu của kỹ năng (SkillCooldowns đọc mỗi lần dùng)
    public float CooldownOf(PlayerSkill skill)
    {
        switch (skill)
        {
            case PlayerSkill.Dash: return dashCooldown;
            case PlayerSkill.Slide: return slideCooldown;
            case PlayerSkill.DashAttack: return dashAttackCooldown;
            case PlayerSkill.SlideAttack: return slideAttackCooldown;
            case PlayerSkill.Launcher: return launcherCooldown;
            case PlayerSkill.Slam: return slamCooldown;
            default: return 0f;
        }
    }
}
