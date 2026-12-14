using NUnit.Framework;

// EQ-07: mảnh trang bị + nâng bộ cấp 1 -> 5 (giá 100 × n xu + 3 × n mảnh), cấp lưu riêng từng bộ, rơi mảnh theo loại quái.
public class GearUpgradeTests
{
    private IGearStore savedStore;
    private string savedGear;
    private MemoryGearStore store;

    [SetUp]
    public void SetUp()
    {
        savedGear = GearSelection.CurrentId;
        savedStore = GearInventory.Store;
        store = new MemoryGearStore();
        GearInventory.Store = store;
        GearSelection.Set("");
    }

    [TearDown]
    public void TearDown()
    {
        GearInventory.Store = savedStore;
        GearSelection.Set(savedGear);
    }

    [Test]
    public void Level_DefaultsToOne_CostScalesWithLevel()
    {
        Assert.AreEqual(1, GearInventory.LevelOf("iron"));
        Assert.AreEqual((100, 3), GearInventory.UpgradeCost("iron"));
        store.SetLevel(0, 4);
        Assert.AreEqual((400, 12), GearInventory.UpgradeCost("iron"));
        store.SetLevel(0, 5);
        Assert.AreEqual((-1, -1), GearInventory.UpgradeCost("iron"), "cấp 5 = tối đa");
        Assert.AreEqual(1, GearInventory.LevelOf(""), "không đồ = cấp 1");
    }

    [Test]
    public void Upgrade_NeedsOwnership_CoinsAndShards_SpendsBoth()
    {
        var wallet = new Wallet(1000);
        GearInventory.AddShards(10);
        Assert.IsFalse(GearInventory.TryUpgrade("iron", wallet), "chưa có bộ");
        GearInventory.Grant("iron");

        var poor = new Wallet(99);
        Assert.IsFalse(GearInventory.TryUpgrade("iron", poor));
        Assert.AreEqual(99, poor.Count);
        store.Shards = 2;
        Assert.IsFalse(GearInventory.TryUpgrade("iron", wallet), "thiếu mảnh");
        Assert.AreEqual(1000, wallet.Count, "thiếu mảnh => không trừ xu");

        store.Shards = 10;
        Assert.IsTrue(GearInventory.TryUpgrade("iron", wallet));
        Assert.AreEqual(900, wallet.Count);
        Assert.AreEqual(7, GearInventory.Shards);
        Assert.AreEqual(2, GearInventory.LevelOf("iron"));
        Assert.AreEqual(1, GearInventory.LevelOf("ember"), "cấp riêng từng bộ");
    }

    [Test]
    public void Upgrade_WornSet_RaisesCurrentLevel_SwitchingRestoresEachSetsLevel()
    {
        GearInventory.Grant("iron");
        GearInventory.Grant("void");
        GearInventory.Equip("iron");
        GearInventory.AddShards(3);
        Assert.IsTrue(GearInventory.TryUpgrade("iron", new Wallet(100)));
        Assert.AreEqual(2, GearSelection.Level, "bộ đang mặc lên cấp ngay");
        GearInventory.Equip("void");
        Assert.AreEqual(1, GearSelection.Level);
        GearInventory.Equip("iron");
        Assert.AreEqual(2, GearSelection.Level);
    }

    [Test]
    public void Upgrade_StopsAtMax()
    {
        GearInventory.Grant("ember");
        store.SetLevel(1, 5);
        GearInventory.AddShards(100);
        var wallet = new Wallet(10000);
        Assert.IsFalse(GearInventory.TryUpgrade("ember", wallet));
        Assert.AreEqual(10000, wallet.Count);
        Assert.AreEqual(5, GearInventory.LevelOf("ember"));
    }

    [Test]
    public void ShardDrop_BossFiveToEight_EliteHalf_NormalRare()
    {
        var rng = new System.Random(42);
        float R() => (float)rng.NextDouble();
        int Ri(int lo, int hi) => rng.Next(lo, hi + 1);
        for (int i = 0; i < 50; i++)
            Assert.That(GearInventory.ShardDrop(false, true, R, Ri), Is.InRange(5, 8));
        int elite = 0, normal = 0;
        for (int i = 0; i < 1000; i++)
        {
            elite += GearInventory.ShardDrop(true, false, R, Ri);
            normal += GearInventory.ShardDrop(false, false, R, Ri);
        }
        Assert.That(elite, Is.InRange(440, 560), "tinh anh ~50%");
        Assert.That(normal, Is.InRange(50, 110), "quái thường ~8%");
    }
}
