using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// Bộ hình UI AS-11 (AS-12): asset Resources/UI/UiSkin đủ sprite, khung 9-slice có viền.
public class UiSkinTests
{
    [Test]
    public void UiSkin_Loads_WithEverySpriteAssigned()
    {
        var skin = Resources.Load<UiSkinSO>(UiKit.SkinResourcePath);
        Assert.IsNotNull(skin, "Resources/" + UiKit.SkinResourcePath);
        foreach (var f in typeof(UiSkinSO).GetFields(BindingFlags.Public | BindingFlags.Instance))
            if (f.FieldType == typeof(Sprite))
                Assert.IsNotNull(f.GetValue(skin), "UiSkin." + f.Name);
        Assert.GreaterOrEqual(skin.levelCards.Length, LevelProgress.Levels.Length, "mỗi màn 1 ảnh thẻ");
        foreach (var card in skin.levelCards) Assert.IsNotNull(card);
        Assert.AreEqual("menu_bg", skin.menuBackground.name);
    }

    [Test]
    public void StretchedFrames_Have9SliceBorders()
    {
        var skin = Resources.Load<UiSkinSO>(UiKit.SkinResourcePath);
        foreach (var s in new[] { skin.button, skin.buttonPressed, skin.panel, skin.tooltip })
        {
            Vector4 b = s.border;
            Assert.IsTrue(b.x > 0f && b.y > 0f && b.z > 0f && b.w > 0f, s.name + " cần viền 9-slice");
            Assert.Less(b.x + b.z, s.rect.width, s.name);
            Assert.Less(b.y + b.w, s.rect.height, s.name);
        }
    }
}
