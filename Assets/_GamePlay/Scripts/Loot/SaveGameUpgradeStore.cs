// Lưu xu (SaveGame ItemType.Coin) + cấp nâng cấp (SaveNumber.Upgrade*) qua ObscuredPrefs — giữ giữa các màn / lần chơi.
public class SaveGameUpgradeStore : IUpgradeStore
{
    public int Coins
    {
        get => SaveGame.GetNumOfItem(ItemType.Coin);
        set => SaveGame.SetNumOfItem(ItemType.Coin, value);
    }

    public int GetLevel(UpgradeType type) => SaveGame.GetNumber(Key(type), 0);
    public void SetLevel(UpgradeType type, int level) => SaveGame.SetNumber(Key(type), level);

    private static SaveNumber Key(UpgradeType type)
    {
        switch (type)
        {
            case UpgradeType.MaxHealth: return SaveNumber.UpgradeMaxHealth;
            case UpgradeType.PotionCapacity: return SaveNumber.UpgradePotionCapacity;
            case UpgradeType.Damage: return SaveNumber.UpgradeDamage;
            default: return SaveNumber.UpgradeCooldown;
        }
    }
}
