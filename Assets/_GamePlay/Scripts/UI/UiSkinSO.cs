using UnityEngine;

// Bộ hình UI (AS-11) cho UI dựng bằng code (UiKit, menu chính, tạm dừng, cửa hàng, HUD). Asset ở Resources/UI/UiSkin
// (chỉ tham chiếu sprite trong Art/UI, không copy). Thiếu asset / field => UI dùng màu trơn như cũ.
[CreateAssetMenu(fileName = "UiSkin", menuName = "Data/UI Skin")]
public class UiSkinSO : ScriptableObject
{
    [Header("Menu chính")]
    public Sprite menuBackground;
    public Sprite logo;
    [Tooltip("Ảnh thẻ màn theo thứ tự LevelProgress.Levels (thiếu => dùng ảnh cuối)")]
    public Sprite[] levelCards;

    [Header("Khung (9-slice)")]
    public Sprite button;
    public Sprite buttonPressed;
    public Sprite buttonLocked;
    public Sprite buttonRound;
    public Sprite panel;
    public Sprite tooltip;
    public Sprite comboBadge;

    [Header("Icon")]
    public Sprite coin;
    public Sprite pause;
    public Sprite play;
    public Sprite restart;
    public Sprite home;
    public Sprite musicOn;
    public Sprite musicOff;
    public Sprite soundOn;
    public Sprite soundOff;
    public Sprite vibration;

    [Header("Icon nâng cấp (UpgradeShop)")]
    public Sprite upgradeMaxHealth;
    public Sprite upgradePotionCapacity;
    public Sprite upgradeDamage;
    public Sprite upgradeCooldown;

    public Sprite LevelCard(int index)
    {
        if (levelCards == null || levelCards.Length == 0) return null;
        return levelCards[Mathf.Clamp(index, 0, levelCards.Length - 1)];
    }

    public Sprite UpgradeIcon(UpgradeType type)
    {
        switch (type)
        {
            case UpgradeType.MaxHealth: return upgradeMaxHealth;
            case UpgradeType.PotionCapacity: return upgradePotionCapacity;
            case UpgradeType.Damage: return upgradeDamage;
            default: return upgradeCooldown;
        }
    }
}
