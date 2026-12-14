using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// EQ-03: chọn bộ => thân hiện frame skin của frame Animator đang phát, bỏ chọn => về frame gốc; bộ bậc cao bật FX riêng.
// EQ-02 (dự phòng cho frame không có skin): mũ / giáp / áo choàng hiện đúng chỗ đầu của frame đang hiện; bỏ chọn / nhấp nháy => ẩn.
public class GearPlayTests
{
    private PlayerController player;
    private CharacterSpriteLayers layers;
    private string savedGear;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        savedGear = GearSelection.CurrentId;
        GearSelection.Set("");
        LogAssert.ignoreFailingMessages = true;
        yield return SceneManager.LoadSceneAsync("SampleScene", LoadSceneMode.Single);
        yield return null;
        LogAssert.ignoreFailingMessages = false;
        foreach (var e in Object.FindObjectsOfType<EnemyController>()) e.gameObject.SetActive(false);
        player = Object.FindObjectOfType<PlayerController>();
        layers = player.GetComponentInChildren<CharacterSpriteLayers>();
        yield return new WaitForSeconds(0.3f);
    }

    [TearDown]
    public void TearDown() => GearSelection.Set(savedGear);

    private SpriteRenderer Gear(string name)
    {
        Transform t = layers.transform.Find(name);
        return t != null ? t.GetComponent<SpriteRenderer>() : null;
    }

    [UnityTest]
    public IEnumerator Equip_ShowsSkinFrame_AndUnequipRestoresOriginal()
    {
        GearSelection.Set("iron");
        yield return null; yield return null;
        GearSet iron = GearLibrary.Load().Find("iron");
        Sprite[] ironSkins = iron.Skin.to;
        Sprite source = layers.SourceSprite;
        Assert.IsNotNull(iron.SkinOf(source), "frame đang phát có skin: " + source.name);
        Assert.AreEqual(iron.SkinOf(source), layers.Body.sprite, "thân hiện frame skin");
        SpriteRenderer helm = Gear("GearHelm");
        Assert.IsTrue(helm == null || !helm.enabled, "có skin => không vẽ trang bị bằng code");

        layers.Visible = false; // nhấp nháy bất tử
        yield return null;
        Assert.IsFalse(layers.Body.enabled, "ẩn theo nhân vật");
        layers.Visible = true;

        GearSelection.Set("");
        yield return null;
        Assert.AreEqual(layers.SourceSprite, layers.Body.sprite, "bỏ chọn => frame gốc");
        CollectionAssert.DoesNotContain(ironSkins, layers.Body.sprite, "không còn sót frame skin");
    }

    [UnityTest]
    public IEnumerator Skin_FollowsAnimationWhileRunning()
    {
        GearSelection.Set("ember");
        GearSet ember = GearLibrary.Load().Find("ember");
        var sources = new System.Collections.Generic.HashSet<Sprite>();
        for (int i = 0; i < 40; i++)
        {
            player.Rigidbody.velocity = new Vector2(4f, player.Rigidbody.velocity.y);
            yield return null;
            Sprite src = layers.SourceSprite;
            Assert.AreEqual(ember.SkinOf(src), layers.Body.sprite, "frame " + src.name);
            sources.Add(src);
        }
        Assert.GreaterOrEqual(sources.Count, 3, "animation vẫn chạy qua nhiều frame");
    }

    [UnityTest]
    public IEnumerator HigherTierSkins_HaveTheirOwnFx()
    {
        GearSelection.Set("iron");
        yield return null;
        SkinFx fx = player.GetComponent<SkinFx>();
        Assert.IsTrue(fx == null || fx.Kind == SkinFxKind.None, "bộ thường không có FX");

        GearSelection.Set("ember");
        yield return new WaitForSeconds(0.6f);
        fx = player.GetComponent<SkinFx>();
        Assert.IsNotNull(fx);
        Assert.AreEqual(SkinFxKind.Ember, fx.Kind);
        Assert.Greater(fx.Trail.particleCount, 0, "tàn lửa bay quanh người");
        Assert.IsFalse(fx.Aura.enabled, "ember không có hào quang");
        Assert.AreNotEqual(Color.white, player.GhostSpawner.Tint, "bóng mờ tô màu");

        GearSelection.Set("void");
        yield return new WaitForSeconds(0.3f);
        Assert.AreEqual(SkinFxKind.Void, fx.Kind);
        Assert.IsTrue(fx.Aura.enabled, "hào quang tím");

        GearSelection.Set("");
        yield return null;
        Assert.AreEqual(SkinFxKind.None, fx.Kind);
        Assert.AreEqual(0, fx.Trail.particleCount, "tắt FX => dọn hạt");
        Assert.IsFalse(fx.Aura.enabled);
        Assert.AreEqual(Color.white, player.GhostSpawner.Tint);
    }

    // Hiệu năng: chỉ skin của bộ đang mặc nằm trong RAM — đổi bộ => asset skin (và atlas) bộ cũ được giải phóng
    [UnityTest]
    public IEnumerator SwitchingSet_UnloadsThePreviousSetSkin()
    {
        GearSelection.Set("iron");
        yield return null; yield return null;
        Assert.IsTrue(LoadedSkinNames().Contains("iron"), "mặc iron => nạp skin iron");
        GearSelection.Set("void");
        yield return null; yield return null;
        yield return Resources.UnloadUnusedAssets();
        var loaded = LoadedSkinNames();
        Assert.IsFalse(loaded.Contains("iron"), "skin iron còn trong RAM sau khi đổi bộ: " + string.Join(",", loaded));
        Assert.IsTrue(loaded.Contains("void"), "skin void đang mặc phải nạp");
        Assert.IsFalse(loaded.Contains("ember"), "bộ chưa mặc không nạp");

        // RAM texture sau skin bộ đang mặc (atlas khi đã đóng gói, texture rời khi chưa)
        GearSkin skin = GearLibrary.Load().Find("void").Skin;
        var textures = new System.Collections.Generic.HashSet<Texture2D>();
        foreach (Sprite k in skin.to) if (k != null) textures.Add(k.texture);
        long bytes = 0;
        foreach (Texture2D t in textures) bytes += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(t);
        Debug.Log($"[GearSkinMemory] void: {skin.to.Length} sprite, {textures.Count} texture, {bytes / (1024f * 1024f):F1} MB");
    }

    private static System.Collections.Generic.List<string> LoadedSkinNames()
    {
        var names = new System.Collections.Generic.List<string>();
        foreach (GearSkin g in Resources.FindObjectsOfTypeAll<GearSkin>()) names.Add(g.name);
        return names;
    }

    // Mũi tên bắn ra mang skin của bộ đang mặc (sprite + màu vệt bay), bỏ mặc => mũi tên gốc
    [UnityTest]
    public IEnumerator Arrow_UsesSkinOfCurrentSet()
    {
        WeaponDataSO bow = player.WeaponAttackManager.GetWeaponData(WeaponType.Bow);
        Assert.IsNotNull(bow);
        Arrow arrow = Object.Instantiate(bow.projectile);
        SpriteRenderer sr = arrow.GetComponentInChildren<SpriteRenderer>();
        Sprite original = sr.sprite;
        GearSet voidSet = GearLibrary.Load().Find("void");
        arrow.ApplySkin(voidSet);
        yield return null;
        Assert.IsNotNull(voidSet.SkinOf(original), "bộ void có skin mũi tên");
        Assert.AreEqual(voidSet.SkinOf(original), sr.sprite);
        arrow.ApplySkin(null);
        Assert.AreEqual(original, sr.sprite, "bỏ mặc => mũi tên gốc");
        Object.Destroy(arrow.gameObject);
    }

    // Dự phòng EQ-02: bộ không có skin => trang bị vẽ bằng code đặt theo neo đầu
    [UnityTest]
    public IEnumerator SetWithoutSkin_FallsBackToCodeDrawnGear()
    {
        GearSet iron = GearLibrary.Load().Find("iron");
        layers.Gear = new GearSet { id = "test", helm = iron.helm, helmBack = iron.helmBack, vest = iron.vest, cape = iron.cape };
        yield return null; yield return null;
        SpriteRenderer helm = Gear("GearHelm"), vest = Gear("GearVest"), cape = Gear("GearCape");
        Assert.IsNotNull(helm);
        Assert.IsTrue(helm.enabled, "mũ hiện");
        Assert.Less(cape.sortingOrder, layers.Body.sortingOrder, "áo choàng sau thân");
        Assert.Greater(helm.sortingOrder, vest.sortingOrder, "mũ trên giáp");
        Assert.Greater(layers.Overlay(0).sortingOrder, helm.sortingOrder, "vũ khí vẫn đè lên trên");
        Assert.IsTrue(GearLibrary.Load().TryGetAnchor(layers.Body.sprite, out GearAnchor a));
        Assert.Less(Vector2.Distance(helm.transform.localPosition, a.head), 0.001f, "mũ đặt tại tâm đầu frame đang hiện");
        layers.Gear = null;
        yield return null;
        Assert.IsFalse(helm.enabled || vest.enabled || cape.enabled, "bỏ => ẩn");
    }
}
