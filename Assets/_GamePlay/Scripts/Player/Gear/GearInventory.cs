using UnityEngine;

// EQ-05: bộ đã sở hữu + bộ đang mặc. Iron bán ở đền (30 xu), Ember bán sau khi qua Level2 (80 xu),
// Void không bán — chỉ trao khi hạ boss màn cuối (LevelBuilder). Lưu qua IGearStore (test thay bằng bộ nhớ).
// GearSelection.Set = đổi bộ trong bộ nhớ (cheat / test, không ghi save); Equip = kiểm sở hữu + ghi save.
public interface IGearStore
{
    int Owned { get; set; }    // bitmask theo GearInventory.Offers
    int Equipped { get; set; } // 0 = không mặc, i + 1 = Offers[i]
    int Shards { get; set; }   // mảnh trang bị (EQ-07)
    int GetLevel(int index);   // cấp đã lưu của Offers[index] (0 / 1 = cấp 1)
    void SetLevel(int index, int level);
}

public class MemoryGearStore : IGearStore
{
    private readonly int[] levels = new int[8];
    public int Owned { get; set; }
    public int Equipped { get; set; }
    public int Shards { get; set; }
    public int GetLevel(int index) => levels[index];
    public void SetLevel(int index, int level) => levels[index] = level;
}

public class SaveGameGearStore : IGearStore
{
    public int Owned
    {
        get => SaveGame.GetNumber(SaveNumber.GearOwned, 0);
        set => SaveGame.SetNumber(SaveNumber.GearOwned, value);
    }

    public int Equipped
    {
        get => SaveGame.GetNumber(SaveNumber.GearEquipped, 0);
        set => SaveGame.SetNumber(SaveNumber.GearEquipped, value);
    }

    public int Shards
    {
        get => SaveGame.GetNumber(SaveNumber.GearShards, 0);
        set => SaveGame.SetNumber(SaveNumber.GearShards, value);
    }

    private static readonly SaveNumber[] LevelKeys = { SaveNumber.GearLevelIron, SaveNumber.GearLevelEmber, SaveNumber.GearLevelVoid };
    public int GetLevel(int index) => index >= 0 && index < LevelKeys.Length ? SaveGame.GetNumber(LevelKeys[index], 0) : 0;
    public void SetLevel(int index, int level) { if (index >= 0 && index < LevelKeys.Length) SaveGame.SetNumber(LevelKeys[index], level); }
}

public enum GearOfferState { Locked, ForSale, Owned }

public static class GearInventory
{
    public const string LegacyKey = "gear.set"; // PlayerPrefs của EQ-02..04
    public const int EmberUnlockLevel = 3;      // LevelProgress.Unlocked >= 3 = đã qua Level2

    public struct Offer
    {
        public string id;
        public int price; // -1 = không bán
    }

    // Thứ tự = bit trong Owned + số trong Equipped: chỉ thêm ở cuối
    public static readonly Offer[] Offers =
    {
        new Offer { id = "iron", price = 30 },
        new Offer { id = "ember", price = 80 },
        new Offer { id = "void", price = -1 },
    };

    public static IGearStore Store { get; set; } = new SaveGameGearStore();

    public static int IndexOf(string id)
    {
        for (int i = 0; i < Offers.Length; i++) if (Offers[i].id == id) return i;
        return -1;
    }

    public static int Price(string id) { int i = IndexOf(id); return i < 0 ? -1 : Offers[i].price; }

    public static bool Owns(string id)
    {
        int i = IndexOf(id);
        return i >= 0 && (Store.Owned & (1 << i)) != 0;
    }

    public static GearOfferState State(string id)
    {
        if (Owns(id)) return GearOfferState.Owned;
        return IsForSale(id) ? GearOfferState.ForSale : GearOfferState.Locked;
    }

    private static bool IsForSale(string id)
    {
        switch (id)
        {
            case "iron": return true;
            case "ember": return LevelProgress.Unlocked >= EmberUnlockLevel;
            default: return false;
        }
    }

    // Cách mở khoá cho dòng bị khoá (hiện ở cửa hàng)
    public static string UnlockHint(string id) => id == "ember" ? "CLEAR LV2" : id == "void" ? "FINAL BOSS" : "";

    /// <summary>Mua bộ đang bán, đủ xu => trừ xu, sở hữu, tự mặc. Đã có / khoá / thiếu xu => false, không trừ.</summary>
    public static bool TryBuy(string id, Wallet wallet)
    {
        if (wallet == null || State(id) != GearOfferState.ForSale) return false;
        if (!wallet.Spend(Price(id))) return false;
        Grant(id);
        Equip(id);
        return true;
    }

    /// <summary>Thêm bộ vào kho; true = vừa có lần đầu.</summary>
    public static bool Grant(string id)
    {
        int i = IndexOf(id);
        if (i < 0 || Owns(id)) return false;
        Store.Owned |= 1 << i;
        return true;
    }

    /// <summary>Mặc bộ đã có ("" = cởi) và lưu. Chưa có => false.</summary>
    public static bool Equip(string id)
    {
        id ??= "";
        if (id.Length > 0 && !Owns(id)) return false;
        Store.Equipped = id.Length == 0 ? 0 : IndexOf(id) + 1;
        GearSelection.Set(id);
        return true;
    }

    // ---------- EQ-07: mảnh + nâng cấp bộ ----------
    public const int CoinsPerLevel = 100;  // giá cấp n -> n + 1: 100 × n xu
    public const int ShardsPerLevel = 3;   //                    3 × n mảnh

    public static int Shards => Store.Shards;

    public static void AddShards(int count)
    {
        if (count > 0) Store.Shards += count;
    }

    /// <summary>Cấp của bộ (1..MaxLevel); bộ lạ / không đồ = 1.</summary>
    public static int LevelOf(string id)
    {
        int i = IndexOf(id);
        return i < 0 ? 1 : UnityEngine.Mathf.Clamp(Store.GetLevel(i), 1, GearBonus.MaxLevel);
    }

    /// <summary>Giá nâng bộ lên cấp kế: (xu, mảnh); đã tối đa => (-1, -1).</summary>
    public static (int coins, int shards) UpgradeCost(string id)
    {
        int n = LevelOf(id);
        return n >= GearBonus.MaxLevel ? (-1, -1) : (CoinsPerLevel * n, ShardsPerLevel * n);
    }

    /// <summary>Nâng bộ đã có: đủ xu + mảnh => trừ cả hai, +1 cấp (bộ đang mặc đổi chỉ số ngay). Thiếu / chưa có / tối đa => false.</summary>
    public static bool TryUpgrade(string id, Wallet wallet)
    {
        if (wallet == null || !Owns(id)) return false;
        var (coins, shards) = UpgradeCost(id);
        if (coins < 0 || Store.Shards < shards || wallet.Count < coins) return false;
        if (!wallet.Spend(coins)) return false;
        Store.Shards -= shards;
        int level = LevelOf(id) + 1;
        Store.SetLevel(IndexOf(id), level);
        if (GearSelection.CurrentId == id) GearSelection.SetLevel(level);
        return true;
    }

    // Số mảnh rơi khi quái chết: boss 5..8, tinh anh 50% 1 mảnh, quái thường 8% 1 mảnh
    public const float NormalShardChance = 0.08f;
    public const float EliteShardChance = 0.5f;
    public const int BossShardMin = 5, BossShardMax = 8;

    public static int ShardDrop(bool elite, bool boss, System.Func<float> rand01, System.Func<int, int, int> randInclusive)
    {
        if (boss) return randInclusive(BossShardMin, BossShardMax);
        return rand01() < (elite ? EliteShardChance : NormalShardChance) ? 1 : 0;
    }

    /// <summary>Bộ đang mặc trong save (không sở hữu / số lạ => ""). Save cũ (PlayerPrefs) chuyển sang, rồi xoá key cũ.</summary>
    public static string LoadEquippedId()
    {
        if (PlayerPrefs.HasKey(LegacyKey))
        {
            string legacy = PlayerPrefs.GetString(LegacyKey, "");
            PlayerPrefs.DeleteKey(LegacyKey);
            if (Owns(legacy)) Store.Equipped = IndexOf(legacy) + 1;
        }
        int e = Store.Equipped - 1;
        if (e < 0 || e >= Offers.Length) return "";
        string id = Offers[e].id;
        return Owns(id) ? id : "";
    }
}
