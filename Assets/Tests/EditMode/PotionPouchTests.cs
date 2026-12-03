using NUnit.Framework;

// Túi bình máu: nhặt cất vào túi tới sức chứa, uống lấy bình nhặt sau cùng, hồi giữa 2 lần uống, không uống khi đầy máu / đã chết.
public class PotionPouchTests
{
    private static PotionPouch Make(int capacity = 3, float cooldown = 1f) => new PotionPouch(() => capacity, () => cooldown);

    [Test]
    public void TryAdd_StoresUntilFull()
    {
        var p = Make(capacity: 2);
        Assert.IsTrue(p.TryAdd(25));
        Assert.IsTrue(p.TryAdd(25));
        Assert.IsTrue(p.IsFull);
        Assert.IsFalse(p.TryAdd(25), "túi đầy => không cất");
        Assert.AreEqual(2, p.Count);
    }

    [Test]
    public void TryAdd_RejectsNonPositiveHeal_AndZeroCapacity()
    {
        Assert.IsFalse(Make().TryAdd(0));
        Assert.IsFalse(Make(capacity: 0).TryAdd(25));
    }

    [Test]
    public void Use_ReturnsLastPickedHeal_AndCountsDown()
    {
        var p = Make();
        p.TryAdd(25);
        p.TryAdd(40);
        Assert.AreEqual(40, p.Use(50, 100, 0f));
        Assert.AreEqual(1, p.Count);
        Assert.AreEqual(25, p.Use(50, 100, 5f));
        Assert.AreEqual(0, p.Count);
        Assert.AreEqual(0, p.Use(50, 100, 10f), "hết bình");
    }

    [Test]
    public void Use_BlockedByCooldown()
    {
        var p = Make(cooldown: 1f);
        p.TryAdd(25);
        p.TryAdd(25);
        Assert.AreEqual(25, p.Use(10, 100, 3f));
        Assert.AreEqual(0, p.Use(10, 100, 3.5f), "đang hồi");
        Assert.AreEqual(0.5f, p.RemainingFraction(3.5f), 1e-4f);
        Assert.AreEqual(25, p.Use(10, 100, 4f), "hết hồi đúng mốc");
        Assert.AreEqual(0, p.Count);
    }

    [Test]
    public void Use_NotAtFullHealth_OrDead_KeepsPotion()
    {
        var p = Make();
        p.TryAdd(25);
        Assert.AreEqual(0, p.Use(100, 100, 0f), "đầy máu");
        Assert.AreEqual(0, p.Use(0, 100, 0f), "đã chết");
        Assert.AreEqual(1, p.Count);
        Assert.IsTrue(p.IsReady(0f), "không uống được thì không tính hồi");
    }

    [Test]
    public void Changed_FiresOnAddAndUse()
    {
        var p = Make();
        int last = -1, calls = 0;
        p.Changed += c => { last = c; calls++; };
        p.TryAdd(25);
        Assert.AreEqual(1, last);
        p.TryAdd(0); // bị từ chối => không báo
        p.Use(10, 100, 0f);
        Assert.AreEqual(0, last);
        Assert.AreEqual(2, calls);
    }
}
