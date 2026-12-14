using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

// EQ-02: thư viện trang bị sinh bởi Tools/ArtPipeline/gear.py phải phủ MỌI sprite thân player dùng
// (Animator + bộ hình cung / đi bộ) — thiếu neo thì trang bị biến mất ở frame đó; EQ-03: thiếu skin thì frame đó lộ thân trần.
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

    private static HashSet<Sprite> BodySprites(bool withWeaponLayers = false)
    {
        var bodies = new HashSet<Sprite>();
        IEnumerable<string> sources = withWeaponLayers ? BodySources.Append("Assets/_GamePlay/Prefabs/Arrow.prefab") : BodySources;
        foreach (string src in sources)
            foreach (string dep in AssetDatabase.GetDependencies(src, true))
            {
                if (!dep.EndsWith(".png")) continue;
                if (!withWeaponLayers && (dep.Contains("_ovl_") || dep.EndsWith("arrow.png"))) continue; // lớp phủ / mũi tên không phải thân
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(dep);
                if (sprite != null) bodies.Add(sprite);
            }
        Assert.Greater(bodies.Count, 200, "quét được quá ít sprite thân — đường dẫn nguồn sai?");
        return bodies;
    }

    [Test]
    public void EveryPlayerBodySprite_HasAnAnchor()
    {
        GearLibrary lib = GearLibrary.Load();
        HashSet<Sprite> bodies = BodySprites();
        var missing = bodies.Where(s => !lib.TryGetAnchor(s, out _)).Select(s => s.name).ToList();
        Assert.IsEmpty(missing, "sprite thân chưa có neo (chạy lại Tools/ArtPipeline/gear.py): " + string.Join(", ", missing));
    }

    // EQ-03: mỗi bộ có skin cho MỌI sprite thân + lớp phủ tay / vũ khí + mũi tên, cùng cỡ / pivot / PPU với sprite gốc
    // (đổi sprite không xê dịch nhân vật / vũ khí)
    private const string SkinArt = "Assets/_GamePlay/Art/Equipment/Skins/";

    // asset skin của bộ (Resources/Gear/Skins/<id>, gear.py sinh) — đọc qua AssetDatabase, không nạp vào GearSet
    private static GearSkin SkinAsset(string id) =>
        AssetDatabase.LoadAssetAtPath<GearSkin>("Assets/Resources/" + GearSkin.ResourceFolder + id + ".asset");

    [Test]
    public void EverySet_HasASkinForEveryBodyAndWeaponSprite_WithSameGeometry()
    {
        GearLibrary lib = GearLibrary.Load();
        Assert.AreEqual(SkinFxKind.None, lib.Find("iron").fx);
        Assert.AreEqual(SkinFxKind.Ember, lib.Find("ember").fx);
        Assert.AreEqual(SkinFxKind.Void, lib.Find("void").fx);
        Assert.Less(lib.Find("iron").tier, lib.Find("ember").tier);
        Assert.Less(lib.Find("ember").tier, lib.Find("void").tier);
        HashSet<Sprite> bodies = BodySprites(true);
        Assert.IsTrue(bodies.Any(b => b.name.Contains("_ovl_")), "phải quét cả lớp phủ");
        Assert.IsTrue(bodies.Any(b => b.name == "arrow"), "phải quét cả mũi tên");
        foreach (GearSet s in lib.sets)
        {
            GearSkin skin = SkinAsset(s.id);
            Assert.IsNotNull(skin, s.id + ": thiếu Resources/" + GearSkin.ResourceFolder + s.id + " (chạy lại skin_install.py + gear.py)");
            Assert.AreEqual(skin.from.Length, skin.to.Length, s.id);
            var missing = bodies.Where(b => skin.Of(b) == null).Select(b => b.name).ToList();
            Assert.IsEmpty(missing, s.id + ": thiếu skin " + missing.Count + " (chạy lại skin_install.py + gear.py): " + string.Join(", ", missing.Take(20)));
            foreach (Sprite b in bodies)
            {
                Sprite k = skin.Of(b);
                Assert.AreEqual(b.rect.size, k.rect.size, s.id + "/" + b.name + ": cỡ");
                Assert.AreEqual(b.pivot, k.pivot, s.id + "/" + b.name + ": pivot");
                Assert.AreEqual(b.pixelsPerUnit, k.pixelsPerUnit, s.id + "/" + b.name + ": PPU");
            }
        }
    }

    // Hiệu năng: GearLibrary (Resources, luôn nạp) không được tham chiếu sprite skin — nếu không mọi bộ cùng nằm trong RAM.
    // Skin mỗi bộ đóng gói trong atlas riêng của bộ (Skins/<id>/<id>.spriteatlas), atlas bộ khác không chứa nó.
    [Test]
    public void SkinSprites_LiveOnlyInTheirSetAsset_AndArePackedInTheSetAtlas()
    {
        string[] libDeps = AssetDatabase.GetDependencies("Assets/Resources/" + GearLibrary.ResourcePath + ".asset", true);
        CollectionAssert.IsEmpty(libDeps.Where(d => d.StartsWith(SkinArt)).ToList(), "GearLibrary tham chiếu thẳng sprite skin");
        Assert.IsFalse(typeof(GearSet).GetFields().Any(f => typeof(Object).IsAssignableFrom(f.FieldType.IsArray ? f.FieldType.GetElementType() : f.FieldType)
                                                          && f.FieldType != typeof(Sprite)),
                       "GearSet chỉ giữ sprite trang bị vẽ bằng code, không giữ asset skin");

        GearLibrary lib = GearLibrary.Load();
        var atlases = new Dictionary<string, SpriteAtlas>();
        foreach (GearSet s in lib.sets)
        {
            if (SkinAsset(s.id) == null) continue;
            var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(SkinArt + s.id + "/" + s.id + ".spriteatlas");
            Assert.IsNotNull(atlas, s.id + ": thiếu atlas (chạy lại gear.py)");
            Assert.IsTrue(atlas.IsIncludeInBuild(), s.id + ": atlas phải vào build");
            Assert.AreEqual(4, atlas.GetPackingSettings().padding, s.id);
            Assert.IsFalse(atlas.GetPackingSettings().enableRotation, s.id);
            Assert.IsFalse(atlas.GetTextureSettings().generateMipMaps, s.id);
            TextureImporterPlatformSettings android = atlas.GetPlatformSettings("Android");
            Assert.IsTrue(android.overridden, s.id + ": override Android");
            Assert.AreEqual(TextureImporterFormat.ASTC_4x4, android.format, s.id);
            atlases[s.id] = atlas;
        }
        if (atlases.Count == 0) Assert.Ignore("chưa cài skin nào (Art/Equipment/Skins trống)");
        SpriteAtlasUtility.PackAtlases(atlases.Values.ToArray(), EditorUserBuildSettings.activeBuildTarget);
        foreach (var kv in atlases)
        {
            GearSkin skin = SkinAsset(kv.Key);
            Assert.Greater(skin.to.Length, 0, kv.Key);
            foreach (Sprite k in skin.to)
            {
                Assert.IsNotNull(k, kv.Key + ": skin null");
                Assert.IsTrue(kv.Value.CanBindTo(k), kv.Key + ": atlas không chứa " + k.name);
                foreach (var other in atlases)
                    if (other.Key != kv.Key) Assert.IsFalse(other.Value.CanBindTo(k), other.Key + " chứa skin của " + kv.Key + ": " + k.name);
            }
        }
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
