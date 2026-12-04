using NUnit.Framework;

// CB-19: combo linh hoạt — ân hạn nối combo sau né / đòn đặc biệt, đòn nặng khi giữ nút qua hết combo,
// cửa sổ chuỗi trên không sau hất tung (dùng 1 lần), tốc độ lướt trong chuỗi trên không.
public class ComboFlexTests
{
    [Test]
    public void NextComboStep_Graced_IgnoresWindow_ButNotEndOfCombo()
    {
        Assert.AreEqual(1, MeleeAttackHandler.NextComboStep(1, 1.2f, 0.4f, 3), "quá cửa sổ, không ân hạn => về 1");
        Assert.AreEqual(2, MeleeAttackHandler.NextComboStep(1, 1.2f, 0.4f, 3, graced: true), "né xong vẫn đánh tiếp bước 2");
        Assert.AreEqual(1, MeleeAttackHandler.NextComboStep(3, 0.1f, 0.4f, 3, graced: true), "hết combo => lại từ đầu");
        Assert.AreEqual(1, MeleeAttackHandler.NextComboStep(0, 0.1f, 0.4f, 3, graced: true), "chưa đánh");
    }

    [TestCase(3, true, 0.3f, true, false, true)]   // đòn cuối, giữ đủ, tới mốc nối => nặng
    [TestCase(3, true, 0.1f, true, false, false)]  // giữ chưa đủ, chưa hết clip => chờ
    [TestCase(3, true, 0.1f, false, true, true)]   // hết clip mà vẫn giữ => nặng
    [TestCase(3, false, 0.5f, true, true, false)]  // đã nhả nút trong đòn => không
    [TestCase(2, true, 0.5f, true, true, false)]   // chưa phải đòn cuối => combo thường
    public void WantsHeavy_OnlyOnLastStep_WhenHeldThrough(int step, bool held, float heldFor, bool chainReady, bool clipDone, bool expected)
    {
        Assert.AreEqual(expected, MeleeAttackHandler.WantsHeavy(step, 3, true, held, heldFor, 0.25f, chainReady, clipDone));
    }

    [Test]
    public void WantsHeavy_FalseWithoutHeavyData()
    {
        Assert.IsFalse(MeleeAttackHandler.WantsHeavy(3, 3, false, true, 1f, 0.25f, true, true));
        Assert.IsFalse(MeleeAttackHandler.WantsHeavy(0, 0, true, true, 1f, 0.25f, true, true), "đòn đặc biệt (maxStep 0)");
    }

    [Test]
    public void ComboWindow_OpensOnce_AndExpires()
    {
        var w = new ComboWindow();
        Assert.IsFalse(w.TryConsume(0f), "chưa mở");
        w.Open(10f, 1.5f);
        Assert.IsTrue(w.IsOpen(11.5f));
        Assert.IsFalse(w.IsOpen(11.6f), "hết hạn");
        Assert.IsTrue(w.TryConsume(11f));
        Assert.IsFalse(w.TryConsume(11.1f), "chỉ dùng 1 lần");
        w.Open(20f, 1f);
        w.Open(20.5f, 0.2f); // mở lại ngắn hơn không rút hạn cũ
        Assert.IsTrue(w.IsOpen(20.9f));
        w.Close();
        Assert.IsFalse(w.IsOpen(20.9f));
    }

    [Test]
    public void AirDrift_ClosesGap_Clamped()
    {
        Assert.AreEqual(0f, AirAttackState.AirDrift(0.4f, 0.6f, 3f), "đã sát => không lướt");
        Assert.AreEqual(1f, AirAttackState.AirDrift(0.8f, 0.6f, 3f), 1e-4f);
        Assert.AreEqual(3f, AirAttackState.AirDrift(5f, 0.6f, 3f), "trần");
    }
}
