using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Rơi đồ: tung bảng rơi, quạt bật ra, bùa sức mạnh, ví xu.
public class LootTests
{
    private static List<LootDrop> Table() => new List<LootDrop>
    {
        new LootDrop { kind = LootKind.Coin, chance = 0.8f, minCount = 2, maxCount = 4 },
        new LootDrop { kind = LootKind.Potion, chance = 0.1f },
        new LootDrop { kind = LootKind.PowerCharm, chance = 0f },
    };

    [Test]
    public void Roll_UsesChancePerRow_AndCountRange()
    {
        var results = new List<LootRoll>();
        float[] rolls = { 0.5f, 0.05f, 0f };
        int r = 0;
        LootTable.Roll(Table(), () => rolls[r++], (lo, hi) => hi, results);
        Assert.AreEqual(2, results.Count, "chance 0 không bao giờ rơi (không tốn lượt tung)");
        Assert.AreEqual(LootKind.Coin, results[0].kind);
        Assert.AreEqual(4, results[0].count);
        Assert.AreEqual(LootKind.Potion, results[1].kind);
        Assert.AreEqual(1, results[1].count);

        LootTable.Roll(Table(), () => 0.95f, (lo, hi) => lo, results);
        Assert.AreEqual(0, results.Count, "trượt hết");
        LootTable.Roll(null, () => 0f, (lo, hi) => lo, results);
        Assert.AreEqual(0, results.Count);
    }

    [Test]
    public void Roll_BadCountRange_ClampsToAtLeastOne()
    {
        var results = new List<LootRoll>();
        var drops = new List<LootDrop> { new LootDrop { kind = LootKind.Coin, chance = 1f, minCount = 0, maxCount = 0 } };
        LootTable.Roll(drops, () => 0f, (lo, hi) => { Assert.Fail("min == max thì không cần random"); return 0; }, results);
        Assert.AreEqual(1, results[0].count);
    }

    [Test]
    public void PopVelocity_FansOutSymmetric()
    {
        Assert.AreEqual(0f, LootTable.PopVelocity(0, 1, 2f, 6f).x, "1 món bật thẳng lên");
        Vector2 a = LootTable.PopVelocity(0, 3, 2f, 6f), c = LootTable.PopVelocity(2, 3, 2f, 6f);
        Assert.AreEqual(-a.x, c.x, 1e-4f);
        Assert.Greater(LootTable.PopVelocity(1, 3, 2f, 6f).y, a.y, "giữa cao nhất");
    }

    [Test]
    public void DamageBuff_MultipliesWhileActive_RefreshKeepsHigher()
    {
        var b = new DamageBuff();
        Assert.AreEqual(10, b.Apply(10, 0f));
        b.Activate(0f, 10f, 1.5f);
        Assert.AreEqual(15, b.Apply(10, 5f));
        Assert.AreEqual(2, b.Apply(1, 5f), "làm tròn lên từ 1.5");
        Assert.AreEqual(0.5f, b.RemainingFraction(5f), 1e-4f);
        b.Activate(5f, 10f, 1.2f);
        Assert.AreEqual(15, b.Apply(10, 14f), "nhặt lại: giữ hệ số lớn hơn, làm mới thời gian");
        Assert.AreEqual(10, b.Apply(10, 15.01f), "hết hạn");
        Assert.AreEqual(0, b.Apply(0, 5f));
    }

    [Test]
    public void Wallet_AddsPositiveOnly_AndNotifies()
    {
        var w = new Wallet();
        int last = -1;
        w.Changed += c => last = c;
        w.Add(3);
        w.Add(0);
        w.Add(-2);
        Assert.AreEqual(3, w.Count);
        Assert.AreEqual(3, last);
    }
}
