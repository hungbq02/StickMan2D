using NUnit.Framework;

public class SkillCooldownsTests
{
    private static SkillCooldowns Make(float dash = 0.6f, float slam = 5f)
    {
        return new SkillCooldowns(s => s == PlayerSkill.Dash ? dash : s == PlayerSkill.Slam ? slam : 0f);
    }

    [Test]
    public void AllReady_BeforeAnyUse()
    {
        var cd = Make();
        for (int i = 0; i < SkillCooldowns.Count; i++)
        {
            var s = (PlayerSkill)i;
            Assert.IsTrue(cd.IsReady(s, 0f), s.ToString());
            Assert.AreEqual(0f, cd.Remaining(s, 0f));
            Assert.AreEqual(0f, cd.RemainingFraction(s, 0f));
        }
    }

    [Test]
    public void Start_BlocksUntilDurationPasses()
    {
        var cd = Make(dash: 0.6f);
        cd.Start(PlayerSkill.Dash, 10f);
        Assert.IsFalse(cd.IsReady(PlayerSkill.Dash, 10f));
        Assert.IsFalse(cd.IsReady(PlayerSkill.Dash, 10.59f));
        Assert.IsTrue(cd.IsReady(PlayerSkill.Dash, 10.6f));
        Assert.IsTrue(cd.IsReady(PlayerSkill.Slide, 10f), "kỹ năng khác không bị ảnh hưởng");
    }

    [Test]
    public void Remaining_AndFraction_CountDown()
    {
        var cd = Make(slam: 5f);
        cd.Start(PlayerSkill.Slam, 2f);
        Assert.AreEqual(5f, cd.Remaining(PlayerSkill.Slam, 2f), 1e-4f);
        Assert.AreEqual(1f, cd.RemainingFraction(PlayerSkill.Slam, 2f), 1e-4f);
        Assert.AreEqual(2.5f, cd.Remaining(PlayerSkill.Slam, 4.5f), 1e-4f);
        Assert.AreEqual(0.5f, cd.RemainingFraction(PlayerSkill.Slam, 4.5f), 1e-4f);
        Assert.AreEqual(0f, cd.Remaining(PlayerSkill.Slam, 8f));
        Assert.AreEqual(0f, cd.RemainingFraction(PlayerSkill.Slam, 8f));
    }

    [Test]
    public void ZeroDuration_MeansNoCooldown()
    {
        var cd = Make(dash: 0f);
        cd.Start(PlayerSkill.Dash, 1f);
        Assert.IsTrue(cd.IsReady(PlayerSkill.Dash, 1f));
        Assert.AreEqual(0f, cd.RemainingFraction(PlayerSkill.Dash, 1f));
    }

    [Test]
    public void ResetAll_MakesEverythingReady()
    {
        var cd = Make();
        cd.Start(PlayerSkill.Dash, 0f);
        cd.Start(PlayerSkill.Slam, 0f);
        cd.ResetAll();
        Assert.IsTrue(cd.IsReady(PlayerSkill.Dash, 0f));
        Assert.IsTrue(cd.IsReady(PlayerSkill.Slam, 0f));
        Assert.AreEqual(0f, cd.RemainingFraction(PlayerSkill.Slam, 0f));
    }

    [Test]
    public void Restart_UsesLatestDuration()
    {
        float d = 1f;
        var cd = new SkillCooldowns(_ => d);
        cd.Start(PlayerSkill.Launcher, 0f);
        d = 4f; // chỉnh stats lúc chạy => lần dùng sau theo số mới
        cd.Start(PlayerSkill.Launcher, 2f);
        Assert.AreEqual(4f, cd.Remaining(PlayerSkill.Launcher, 2f), 1e-4f);
        Assert.AreEqual(0.5f, cd.RemainingFraction(PlayerSkill.Launcher, 4f), 1e-4f);
    }

    [Test]
    public void StatsAsset_MapsEverySkill()
    {
        var stats = UnityEngine.ScriptableObject.CreateInstance<PlayerStatsSO>();
        try
        {
            for (int i = 0; i < SkillCooldowns.Count; i++)
                Assert.Greater(stats.CooldownOf((PlayerSkill)i), 0f, ((PlayerSkill)i).ToString());
            Assert.Greater(stats.dashCooldown, stats.dashDuration, "hồi dash phải dài hơn chính cú dash");
            Assert.Greater(stats.slideCooldown, stats.slideDuration);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(stats);
        }
    }
}
