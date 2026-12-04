using NUnit.Framework;

// Nâng cấp ở đền (UP-01): giá tăng theo cấp, tối đa, mua trừ xu, hệ số máu / damage / hồi chiêu; Wallet.Spend.
public class PlayerUpgradesTests
{
    private static PlayerUpgrades Make(out MemoryUpgradeStore store)
    {
        store = new MemoryUpgradeStore();
        return new PlayerUpgrades(store);
    }

    [Test]
    public void Cost_GrowsPerLevel_AndIsMinusOneAtMax()
    {
        Assert.AreEqual(15, UpgradeTable.Cost(UpgradeType.MaxHealth, 0));
        Assert.AreEqual(30, UpgradeTable.Cost(UpgradeType.MaxHealth, 1));
        Assert.AreEqual(80, UpgradeTable.Cost(UpgradeType.PotionCapacity, 1));
        Assert.AreEqual(-1, UpgradeTable.Cost(UpgradeType.PotionCapacity, 2));
    }

    [Test]
    public void TryBuy_SpendsCoins_RaisesLevel_FiresChanged()
    {
        var up = Make(out var store);
        var wallet = new Wallet(50);
        int changed = 0;
        up.Changed += () => changed++;
        Assert.IsTrue(up.TryBuy(UpgradeType.Damage, wallet));
        Assert.AreEqual(30, wallet.Count);
        Assert.AreEqual(1, up.Level(UpgradeType.Damage));
        Assert.AreEqual(1, store.GetLevel(UpgradeType.Damage), "ghi vào store");
        Assert.AreEqual(40, up.NextCost(UpgradeType.Damage));
        Assert.AreEqual(1, changed);
    }

    [Test]
    public void TryBuy_FailsWithoutEnoughCoins_OrAtMax()
    {
        var up = Make(out var store);
        var wallet = new Wallet(10);
        Assert.IsFalse(up.TryBuy(UpgradeType.MaxHealth, wallet), "thiếu xu");
        Assert.AreEqual(10, wallet.Count);
        store.SetLevel(UpgradeType.PotionCapacity, 2);
        wallet = new Wallet(1000);
        Assert.IsTrue(up.IsMax(UpgradeType.PotionCapacity));
        Assert.IsFalse(up.TryBuy(UpgradeType.PotionCapacity, wallet), "đã tối đa");
        Assert.AreEqual(1000, wallet.Count);
        Assert.IsFalse(up.TryBuy(UpgradeType.Damage, null));
    }

    [Test]
    public void Bonuses_FollowLevels_AndClampCorruptSave()
    {
        var up = Make(out var store);
        Assert.AreEqual(0, up.BonusMaxHealth);
        Assert.AreEqual(1f, up.DamageMultiplier, 1e-5f);
        Assert.AreEqual(1f, up.CooldownMultiplier, 1e-5f);
        store.SetLevel(UpgradeType.MaxHealth, 3);
        store.SetLevel(UpgradeType.Damage, 2);
        store.SetLevel(UpgradeType.Cooldown, 99); // save hỏng => kẹp về tối đa
        store.SetLevel(UpgradeType.PotionCapacity, -4);
        Assert.AreEqual(60, up.BonusMaxHealth);
        Assert.AreEqual(1.2f, up.DamageMultiplier, 1e-5f);
        Assert.AreEqual(1f - 3 * 0.08f, up.CooldownMultiplier, 1e-5f);
        Assert.AreEqual(0, up.BonusPotionSlots);
    }

    [Test]
    public void Wallet_Spend_RejectsNegativeAndOverdraft()
    {
        var w = new Wallet(5);
        int events = 0;
        w.Changed += _ => events++;
        Assert.IsFalse(w.Spend(6));
        Assert.IsFalse(w.Spend(-1));
        Assert.IsTrue(w.Spend(0));
        Assert.AreEqual(0, events, "không đổi => không báo");
        Assert.IsTrue(w.Spend(5));
        Assert.AreEqual(0, w.Count);
        Assert.AreEqual(1, events);
    }
}
