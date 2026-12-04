using NUnit.Framework;
using UnityEngine;

// CB-18: trợ lực ra đòn cận chiến — chọn mục tiêu gần nhất trong tầm (ưu tiên hướng đang giữ), nối dài bước lao tới sát mục tiêu.
public class AttackAssistTests
{
    [Test]
    public void Pick_NearestInRange_IgnoresTooHighOrFar()
    {
        var targets = new[] { new Vector2(2f, 0f), new Vector2(-1.5f, 0.2f), new Vector2(0.5f, 3f), new Vector2(5f, 0f) };
        Assert.AreEqual(1, AttackAssist.Pick(Vector2.zero, targets, 2.5f, 1.5f, 0));
        Assert.AreEqual(-1, AttackAssist.Pick(Vector2.zero, new[] { new Vector2(0.5f, 3f) }, 2.5f, 1.5f, 0), "cao quá => bỏ");
    }

    [Test]
    public void Pick_PrefersHeldDirection()
    {
        var targets = new[] { new Vector2(2f, 0f), new Vector2(-1.5f, 0f) };
        Assert.AreEqual(0, AttackAssist.Pick(Vector2.zero, targets, 2.5f, 1.5f, 1), "giữ phải => chỉ xét bên phải");
        Assert.AreEqual(-1, AttackAssist.Pick(Vector2.zero, new[] { new Vector2(-1.5f, 0f) }, 2.5f, 1.5f, 1));
    }

    [Test]
    public void Lunge_ExtendsToStopDistance_Capped()
    {
        Assert.AreEqual(1.1f, AttackAssist.Lunge(2f, 0.3f, 0.9f, 1.2f), 1e-4f, "lao tới cách mép mục tiêu 0.9");
        Assert.AreEqual(0.3f, AttackAssist.Lunge(0.8f, 0.3f, 0.9f, 1.2f), 1e-4f, "đã sát => giữ bước gốc");
        Assert.AreEqual(1.5f, AttackAssist.Lunge(5f, 0.3f, 0.9f, 1.2f), 1e-4f, "nối dài tối đa +1.2");
    }
}
