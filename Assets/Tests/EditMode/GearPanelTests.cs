using NUnit.Framework;
using UnityEngine;

// EQ-06: màn hình trang bị — so chỉ số thẻ với bộ đang mặc (xanh = hơn, đỏ = mất), chân dung riêng mỗi bộ.
public class GearPanelTests
{
    private static GearBonus B(string id) => GearStats.Load().For(id, 1);
    private static string Green => ColorUtility.ToHtmlStringRGB(GearPanel.Better);
    private static string Red => ColorUtility.ToHtmlStringRGB(GearPanel.Worse);

    [Test]
    public void Iron_VsNothing_AllGreen()
    {
        string t = GearPanel.CompareText(B("iron"), GearBonus.None);
        StringAssert.Contains($"<color=#{Green}>+30 HP</color>", t);
        StringAssert.Contains($"<color=#{Green}>-15% TAKEN</color>", t);
        StringAssert.DoesNotContain(Red, t);
    }

    [Test]
    public void Ember_VsIron_GainsGreen_LossesRed()
    {
        string t = GearPanel.CompareText(B("ember"), B("iron"));
        StringAssert.Contains($"<color=#{Green}>+15% DMG</color>", t);
        StringAssert.Contains($"<color=#{Green}>+20% BURN</color>", t);
        StringAssert.Contains($"<color=#{Red}>-30 HP</color>", t, "bỏ Iron thì mất máu");
        StringAssert.Contains($"<color=#{Red}>+15% TAKEN</color>", t, "bỏ Iron thì nhận thêm damage");
    }

    [Test]
    public void SameSet_NoColors()
    {
        string t = GearPanel.CompareText(B("void"), B("void"));
        StringAssert.DoesNotContain("<color", t);
        StringAssert.Contains("+10% CRIT", t);
        StringAssert.Contains("+5% LIFESTEAL", t);
    }

    [Test]
    public void Nothing_VsNothing_Empty() => Assert.AreEqual("", GearPanel.CompareText(GearBonus.None, GearBonus.None));

    [Test]
    public void EverySet_HasPortrait()
    {
        foreach (var offer in GearInventory.Offers)
            Assert.IsNotNull(Resources.Load<Sprite>("Gear/Portraits/" + offer.id), $"thiếu chân dung {offer.id} (chạy Tools/ArtPipeline/gear_portraits.py)");
    }
}
