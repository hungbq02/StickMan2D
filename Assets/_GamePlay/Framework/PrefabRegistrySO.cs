using UnityEngine;

// Prefab dùng chung cho runtime spawn (ObjectPool). Bootstrap đăng ký vào Service: Service.Get<PrefabRegistrySO>()
[CreateAssetMenu(fileName = "PrefabRegistry", menuName = "Data/Prefab Registry")]
public class PrefabRegistrySO : ScriptableObject
{
    public DamagePopup damagePopup;
    public GameObject ghostSprite;
    [Header("Màn chơi")]
    [Tooltip("Mảnh vỡ dùng chung (thùng, hũ, sàn sụp)")]
    public DebrisPiece debris;
    [Tooltip("Bình máu rơi từ thùng / enemy tinh anh")]
    public HealthPickup healthPickup;
    [Tooltip("Xu rơi từ enemy (EnemyDataSO.drops)")]
    public CoinPickup coinPickup;
    [Tooltip("Bùa sức mạnh rơi từ enemy (EnemyDataSO.drops)")]
    public PowerCharmPickup powerCharmPickup;
    [Tooltip("Mảnh trang bị rơi từ quái / boss (EQ-07, GearShards)")]
    public GearShardPickup gearShardPickup;
    [Tooltip("Thông số enemy tinh anh")]
    public EliteSettingsSO elite;
    [Header("Hiệu ứng trúng đòn (HitFeedback)")]
    public HitFx hitFx;
    public HitFx critFx;
    public HitFx blockFx;
    [Header("Hiệu ứng khác")]
    [Tooltip("Xác enemy tan thành khói (EnemyDeadState, lúc bắt đầu mờ)")]
    public HitFx enemyDeathFx;
    [Tooltip("Bùng lửa dưới chân quái lúc đổi phase (EnemyPhaseChangeState)")]
    public HitFx phaseBurstFx;
    [Tooltip("Khói đỏ lúc quái triệu hồi hiện ra (EnemySummoner)")]
    public HitFx spawnFx;
    [Tooltip("Loé sáng lúc đỡ đòn thành công (PlayerParry)")]
    public PopFx parryFx;
    [Header("Hình lặp bám theo (AttachedFx)")]
    public AttachedFx burnFx;
    public AttachedFx stunFx;
    public AttachedFx freezeFx;
    [Tooltip("Xoáy ở cổng ra khi mở (LevelExit)")]
    public AttachedFx portalFx;
    [Tooltip("Vòng khiên quanh quái được pháp sư hộ vệ che (EnemyWardCaster, EN-21)")]
    public AttachedFx wardFx;
    [Tooltip("Gò đất chạy theo quái độn thổ đang bò ngầm (EnemyBurrow, EN-22)")]
    public AttachedFx burrowMoundFx;
    [Tooltip("Vệt nứt báo hiệu chỗ quái độn thổ sắp trồi lên (EnemyBurrow, EN-22)")]
    public AttachedFx burrowWarnFx;
}
