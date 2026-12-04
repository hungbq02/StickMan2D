using NUnit.Framework;
using UnityEngine;

// Luật huỷ đòn theo data (AttackCancel.Allows): chỉ sau mốc trúng, độ trễ + cờ cho phép theo từng đòn
public class AttackCancelTests
{
    private AttackDataSO data;

    [SetUp]
    public void SetUp() => data = ScriptableObject.CreateInstance<AttackDataSO>();

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(data);

    [Test]
    public void BeforeHitFrame_OnlyDashCancels()
    {
        // CB-18: lướt huỷ được cả lúc vung (trước mốc trúng) để né; còn lại chỉ sau mốc trúng
        foreach (CancelAction a in System.Enum.GetValues(typeof(CancelAction)))
            Assert.AreEqual(a == CancelAction.Dash, AttackCancel.Allows(data, a, -1f), a.ToString());
        data.cancelIntoDash = false;
        Assert.IsFalse(AttackCancel.Allows(data, CancelAction.Dash, -1f), "đòn tắt cờ dash");
    }

    [Test]
    public void Defaults_MatchPreviousFeel()
    {
        Assert.IsTrue(AttackCancel.Allows(data, CancelAction.Jump, 0f), "nhảy huỷ ngay tại mốc trúng");
        Assert.IsTrue(AttackCancel.Allows(data, CancelAction.Dash, 0f));
        Assert.IsFalse(AttackCancel.Allows(data, CancelAction.Move, 0.07f), "chạy chỉ huỷ sau 0.08s");
        Assert.IsTrue(AttackCancel.Allows(data, CancelAction.Move, 0.08f));
        Assert.AreEqual(0.06f, AttackCancel.ChainDelay(data), 1e-6f);
    }

    [Test]
    public void PerAttackDelaysAndFlags()
    {
        data.actionCancelDelay = 0.15f;
        data.cancelIntoSlide = false;
        Assert.IsFalse(AttackCancel.Allows(data, CancelAction.Jump, 0.1f));
        Assert.IsTrue(AttackCancel.Allows(data, CancelAction.Jump, 0.15f));
        Assert.IsFalse(AttackCancel.Allows(data, CancelAction.Slide, 1f), "đòn tắt cờ slide thì không bao giờ huỷ bằng slide");
    }

    [Test]
    public void NullData_UsesDefaults()
    {
        Assert.IsTrue(AttackCancel.Allows(null, CancelAction.Jump, 0f));
        Assert.IsFalse(AttackCancel.Allows(null, CancelAction.Move, 0.05f));
        Assert.AreEqual(AttackCancel.DefaultChainDelay, AttackCancel.ChainDelay(null));
    }
}
