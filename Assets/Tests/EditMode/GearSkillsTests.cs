using NUnit.Framework;

// EQ-08: kỹ năng bộ chỉ có hiệu lực ở cấp 5 của bộ đang mặc; thẻ trang bị hiện dòng kỹ năng.
public class GearSkillsTests
{
    private string savedGear;
    private int savedLevel;

    [SetUp]
    public void SetUp()
    {
        savedGear = GearSelection.CurrentId;
        savedLevel = GearSelection.Level;
    }

    [TearDown]
    public void TearDown()
    {
        GearSelection.Set(savedGear);
        GearSelection.SetLevel(savedLevel);
    }

    [Test]
    public void SkillOf_MapsEachSet()
    {
        Assert.AreEqual(GearSkill.IronWard, GearSkills.SkillOf("iron"));
        Assert.AreEqual(GearSkill.EmberSpread, GearSkills.SkillOf("ember"));
        Assert.AreEqual(GearSkill.VoidReap, GearSkills.SkillOf("void"));
        Assert.AreEqual(GearSkill.None, GearSkills.SkillOf(""));
        Assert.AreEqual(GearSkill.None, GearSkills.SkillOf("nope"));
    }

    [Test]
    public void Current_OnlyAtLevelFive()
    {
        GearSelection.Set("ember");
        GearSelection.SetLevel(4);
        Assert.AreEqual(GearSkill.None, GearSkills.Current);
        GearSelection.SetLevel(5);
        Assert.AreEqual(GearSkill.EmberSpread, GearSkills.Current);
        GearSelection.Set("");
        GearSelection.SetLevel(5);
        Assert.AreEqual(GearSkill.None, GearSkills.Current, "không đồ = không kỹ năng");
    }

    [Test]
    public void SkillText_GreyBelowFive_GoldAtFive()
    {
        StringAssert.Contains("LV5: IRON WARD", GearPanel.SkillText("iron", 4));
        StringAssert.Contains("SKILL: VOID REAP", GearPanel.SkillText("void", 5));
        Assert.AreEqual("", GearPanel.SkillText("", 5));
    }
}
