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
}
