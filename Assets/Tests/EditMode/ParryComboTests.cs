using NUnit.Framework;

// Đỡ đòn (CB-20) + đếm combo (CB-21): logic thuần.
public class ParryComboTests
{
    [Test]
    public void Parry_InsideWindow_Succeeds_Once()
    {
        var w = new ParryWindow(0.2f, 0.45f);
        Assert.IsFalse(w.TryParry(0f), "chưa chạm");
        Assert.IsTrue(w.Press(1f));
        Assert.IsTrue(w.TryParry(1.15f));
        Assert.IsFalse(w.TryParry(1.16f), "1 lần chạm đỡ 1 đòn");
        Assert.IsTrue(w.Press(1.3f), "đỡ trúng không bị khoá");
    }

    [Test]
    public void Parry_TooEarly_Fails_AndMashingIsLockedOut()
    {
        var w = new ParryWindow(0.2f, 0.45f);
        w.Press(0f);
        Assert.IsFalse(w.TryParry(0.25f), "chạm quá sớm");
        Assert.IsFalse(w.Press(0.3f), "chạm hụt => khoá");
        Assert.IsFalse(w.TryParry(0.35f));
        Assert.IsFalse(w.Press(0.6f), "vẫn trong khoá (0.2 + 0.45)");
        Assert.IsTrue(w.Press(0.7f), "hết khoá");
        Assert.IsTrue(w.TryParry(0.8f));
    }

    [Test]
    public void Combo_CountsWithinWindow_ResetsAfter()
    {
        var c = new ComboTracker(2.5f);
        c.Register(0f);
        c.Register(2f);
        Assert.AreEqual(2, c.Count);
        Assert.IsFalse(c.Tick(4.4f));
        Assert.IsTrue(c.Tick(4.6f), "quá 2.5s => đứt");
        Assert.AreEqual(0, c.Count);
        c.Register(10f);
        Assert.AreEqual(1, c.Count);
        Assert.AreEqual(2, c.Best);
    }

    [Test]
    public void Combo_RewardsEveryTenHits_AndBreaks()
    {
        var c = new ComboTracker(2.5f);
        int coins = 0;
        for (int i = 0; i < 30; i++) coins += c.Register(i * 0.1f);
        Assert.AreEqual(1 + 2 + 3, coins);
        c.Break();
        Assert.AreEqual(0, c.Count);
        Assert.AreEqual(0, c.Register(5f));
        Assert.AreEqual(30, c.Best);
    }
}
