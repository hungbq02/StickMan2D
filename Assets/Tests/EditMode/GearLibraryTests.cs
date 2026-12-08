using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

// EQ-02: thư viện trang bị sinh bởi Tools/ArtPipeline/gear.py phải phủ MỌI sprite thân player dùng
// (Animator + bộ hình cung / đi bộ) — thiếu neo thì trang bị biến mất ở frame đó.
public class GearLibraryTests
{
    private static readonly string[] BodySources =
    {
        "Assets/_GamePlay/Anim/AnimatorPlayer.controller",
        "Assets/_GamePlay/Data/BowPoseSet.asset",
        "Assets/_GamePlay/Data/WalkBodySet.asset",
        "Assets/_GamePlay/Data/MeleeWalkSet.asset",
    };

    [Test]
    public void Library_HasThreeCompleteSets()
    {
        GearLibrary lib = GearLibrary.Load();
        Assert.IsNotNull(lib, "thiếu Resources/" + GearLibrary.ResourcePath);
        CollectionAssert.AreEquivalent(new[] { "iron", "ember", "void" }, lib.sets.Select(s => s.id).ToArray());
        foreach (GearSet s in lib.sets)
        {
            Assert.IsNotNull(s.helm, s.id + ".helm"); Assert.IsNotNull(s.helmBack, s.id + ".helmBack");
            Assert.IsNotNull(s.vest, s.id + ".vest"); Assert.IsNotNull(s.cape, s.id + ".cape");
            Assert.AreEqual(100f, s.helm.pixelsPerUnit, s.id + ": PPU phải bằng sprite thân");
        }
    }

    [Test]
    public void EveryPlayerBodySprite_HasAnAnchor()
    {
        GearLibrary lib = GearLibrary.Load();
        var bodies = new HashSet<Sprite>();
        foreach (string src in BodySources)
            foreach (string dep in AssetDatabase.GetDependencies(src, true))
            {
                if (!dep.EndsWith(".png") || dep.Contains("_ovl_") || dep.EndsWith("arrow.png")) continue; // lớp phủ / mũi tên không phải thân
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(dep);
                if (sprite != null) bodies.Add(sprite);
            }
        Assert.Greater(bodies.Count, 200, "quét được quá ít sprite thân — đường dẫn nguồn sai?");
        var missing = bodies.Where(s => !lib.TryGetAnchor(s, out _)).Select(s => s.name).ToList();
        Assert.IsEmpty(missing, "sprite thân chưa có neo (chạy lại Tools/ArtPipeline/gear.py): " + string.Join(", ", missing));
    }

    [Test]
    public void Anchors_AreNearTheHeadOfAStandingFrame()
    {
        GearLibrary lib = GearLibrary.Load();
        var idle = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_GamePlay/Art/Stick Figure Character Sprites 2D/Sword sprites/sword_Idle_0001.png");
        Assert.IsTrue(lib.TryGetAnchor(idle, out GearAnchor a));
        Assert.Greater(a.head.y, a.neck.y, "đầu trên cổ");
        Assert.Greater(a.neck.y, a.torso.y, "cổ trên trọng tâm thân");
        Assert.AreEqual(1f, a.headScale.x, 0.05f);
        Assert.Less(Mathf.Abs(a.tilt), 20f, "đứng thẳng");
        Assert.IsFalse(a.back);
    }
}
