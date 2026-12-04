using System;

// Nâng cấp mua bằng xu ở đền checkpoint (UP-01). Số cố định — thêm loại mới ở cuối (lưu theo tên SaveNumber).
public enum UpgradeType
{
    MaxHealth = 0,      // +20 máu tối đa / cấp
    PotionCapacity = 1, // +1 ô túi bình máu / cấp
    Damage = 2,         // +10% damage / cấp
    Cooldown = 3,       // -8% hồi chiêu kỹ năng / cấp
}

// Nơi lưu xu + cấp nâng cấp (bản thật: SaveGameUpgradeStore; test: bộ nhớ)
public interface IUpgradeStore
{
    int Coins { get; set; }
    int GetLevel(UpgradeType type);
    void SetLevel(UpgradeType type, int level);
}

public class MemoryUpgradeStore : IUpgradeStore
{
    private readonly int[] levels = new int[UpgradeTable.TypeCount];
    public int Coins { get; set; }
    public int GetLevel(UpgradeType type) => levels[(int)type];
    public void SetLevel(UpgradeType type, int level) => levels[(int)type] = level;
}

// Bảng nâng cấp: cấp tối đa, giá cấp kế (giá gốc × (cấp + 1)), hiệu ứng mỗi cấp.
public static class UpgradeTable
{
    public static readonly int TypeCount = Enum.GetValues(typeof(UpgradeType)).Length;

    public static int MaxLevel(UpgradeType t)
    {
        switch (t)
        {
            case UpgradeType.MaxHealth: return 5;
            case UpgradeType.PotionCapacity: return 2;
            case UpgradeType.Damage: return 5;
            case UpgradeType.Cooldown: return 3;
            default: return 0;
        }
    }

    public static int BaseCost(UpgradeType t)
    {
        switch (t)
        {
            case UpgradeType.MaxHealth: return 15;
            case UpgradeType.PotionCapacity: return 40;
            case UpgradeType.Damage: return 20;
            case UpgradeType.Cooldown: return 25;
            default: return 0;
        }
    }

    /// <summary>Giá lên cấp kế từ `level`; -1 = đã tối đa.</summary>
    public static int Cost(UpgradeType t, int level) => level >= MaxLevel(t) ? -1 : BaseCost(t) * (level + 1);

    public const int HealthPerLevel = 20;
    public const float DamagePerLevel = 0.1f;
    public const float CooldownPerLevel = 0.08f;
}

// Cấp nâng cấp của player + mua (trừ xu trong Wallet). Thuần C#, có EditMode test.
public class PlayerUpgrades
{
    private readonly IUpgradeStore store;
    public event Action Changed;

    public PlayerUpgrades(IUpgradeStore store) => this.store = store;

    public int Level(UpgradeType t) => Math.Max(0, Math.Min(UpgradeTable.MaxLevel(t), store.GetLevel(t)));
    public int NextCost(UpgradeType t) => UpgradeTable.Cost(t, Level(t));
    public bool IsMax(UpgradeType t) => Level(t) >= UpgradeTable.MaxLevel(t);

    public bool TryBuy(UpgradeType t, Wallet wallet)
    {
        int cost = NextCost(t);
        if (cost < 0 || wallet == null || !wallet.Spend(cost)) return false;
        store.SetLevel(t, Level(t) + 1);
        Changed?.Invoke();
        return true;
    }

    public int BonusMaxHealth => Level(UpgradeType.MaxHealth) * UpgradeTable.HealthPerLevel;
    public int BonusPotionSlots => Level(UpgradeType.PotionCapacity);
    public float DamageMultiplier => 1f + Level(UpgradeType.Damage) * UpgradeTable.DamagePerLevel;
    public float CooldownMultiplier => Math.Max(0.1f, 1f - Level(UpgradeType.Cooldown) * UpgradeTable.CooldownPerLevel);
}
