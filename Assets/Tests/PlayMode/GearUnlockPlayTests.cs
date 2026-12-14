using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Kore.Utils.Core;

// EQ-05 / EQ-06: tab GEAR ở cửa hàng đền (màn hình trang bị) mua / mặc / cởi bộ, trang GEAR menu chính chỉ mặc / cởi; boss màn cuối chết lần đầu => trao Void (màn khác không).
// Kho bộ trong bộ nhớ (UpgradeStoreIsolation) — không đụng save thật.
public class GearUnlockPlayTests
{
    private PlayerController player;

    [SetUp]
    public void ResetStore()
    {
        GearInventory.Store = new MemoryGearStore();
        GearSelection.Set("");
        GearSelection.SetLevel(1);
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        GearSelection.Set("");
        // boss chết / đòn trúng bật hit-stop (timeScale thấp) — chờ hết để không lọt sang test sau
        float until = Time.realtimeSinceStartup + 1f;
        while (HitStop.IsActive && Time.realtimeSinceStartup < until) yield return null;
        Time.timeScale = 1f;
    }

    private void Teleport(Vector2 p)
    {
        player.Rigidbody.position = p; player.transform.position = p; player.Rigidbody.velocity = Vector2.zero;
    }

    [UnityTest]
    public IEnumerator Shop_GearTab_BuyIron_EquipsAndAddsHealth_ThenRemove()
    {
        LogAssert.ignoreFailingMessages = true;
        yield return SceneManager.LoadSceneAsync("SampleScene", LoadSceneMode.Single);
        yield return null;
        LogAssert.ignoreFailingMessages = false;
        foreach (var e in Object.FindObjectsOfType<EnemyController>()) e.gameObject.SetActive(false);
        player = Object.FindObjectOfType<PlayerController>();
        var shop = Object.FindObjectOfType<UpgradeShop>(true);
        var shrine = Object.FindObjectsOfType<CheckpointShrine>(true).First();

        Teleport((Vector2)shrine.transform.position + Vector2.up * 0.8f);
        yield return new WaitForSeconds(0.3f);
        Assert.IsTrue(shop.CanOpen);
        player.Coins.Add(40);
        int max0 = player.Health.Max;
        shop.Open();
        shop.ShowTab(true);
        Assert.IsTrue(shop.GearTabShown);

        Assert.IsFalse(shop.GearAction("ember"), "Ember còn khoá (chưa qua Level2)");
        Assert.IsFalse(shop.GearAction("void"), "Void không bán");
        Assert.AreEqual(40, player.Coins.Count);

        Assert.IsTrue(shop.GearAction("iron"));
        Assert.AreEqual(10, player.Coins.Count, "Iron 30 xu");
        Assert.IsTrue(GearInventory.Owns("iron"));
        Assert.AreEqual("iron", GearSelection.CurrentId, "mua xong tự mặc");
        Assert.AreEqual(max0 + 30, player.Health.Max, "chỉ số Iron áp ngay");

        Assert.IsTrue(shop.GearAction("iron"), "bấm lần nữa = cởi");
        Assert.AreEqual("", GearSelection.CurrentId);
        Assert.AreEqual(max0, player.Health.Max);
        Assert.AreEqual(10, player.Coins.Count, "cởi / mặc lại không tốn xu");
        Assert.IsTrue(shop.GearAction("iron"));
        Assert.AreEqual("iron", GearSelection.CurrentId);
        shop.Close();
    }

    private IEnumerator LoadLevel(string scene)
    {
        LogAssert.ignoreFailingMessages = true;
        LevelBootstrap.LoadScene(scene);
        yield return null;
        yield return null;
        LogAssert.ignoreFailingMessages = false;
        player = Object.FindObjectOfType<PlayerController>();
    }

    [UnityTest]
    public IEnumerator FinalBoss_Death_GrantsVoid_Once()
    {
        yield return LoadLevel("Level4");
        var builder = Object.FindObjectOfType<LevelBuilder>();
        Assert.AreEqual("void", builder.Layout.rewardGear);
        Health boss = builder.Encounter.Boss.GetComponent<Health>();
        Assert.IsFalse(GearInventory.Owns("void"));
        boss.TakeDamage(boss.Current);
        Assert.IsFalse(boss.IsAlive);
        Assert.IsTrue(GearInventory.Owns("void"), "hạ boss cuối => có Void ngay");
        Assert.AreEqual("", GearSelection.CurrentId, "không tự mặc");
        Assert.IsFalse(GearInventory.Grant("void"), "lần sau không trao lại");
        yield return null;
    }

    [UnityTest]
    public IEnumerator NonFinalBoss_DoesNotGrantVoid()
    {
        yield return LoadLevel("Level2");
        var builder = Object.FindObjectOfType<LevelBuilder>();
        Assert.AreEqual("", builder.Layout.rewardGear ?? "");
        Health boss = builder.Encounter.Boss.GetComponent<Health>();
        boss.TakeDamage(boss.Current);
        Assert.IsFalse(GearInventory.Owns("void"));
        yield return null;
    }

    [UnityTest]
    public IEnumerator MainMenu_GearPage_EquipsOwned_CannotBuy()
    {
        GearInventory.Grant("void");
        LogAssert.ignoreFailingMessages = true;
        yield return SceneManager.LoadSceneAsync(LevelProgress.MenuScene, LoadSceneMode.Single);
        yield return null;
        LogAssert.ignoreFailingMessages = false;
        var menu = Object.FindObjectOfType<MainMenuUI>();
        var panel = menu.GetComponentInChildren<GearPanel>(true);
        Assert.IsNotNull(panel, "menu chính có trang GEAR");
        Assert.IsFalse(panel.CanBuy, "menu chính không mua");
        foreach (var offer in GearInventory.Offers)
        {
            var card = panel.transform.Find("Card_" + offer.id);
            Assert.IsNotNull(card, offer.id);
            var portrait = card.Find("Portrait");
            Assert.IsNotNull(portrait, "chân dung " + offer.id);
            Assert.IsNotNull(portrait.GetComponent<UnityEngine.UI.Image>().sprite);
        }
        Assert.IsFalse(panel.Act("iron"), "Iron đang bán nhưng chỉ mua ở đền");
        Assert.IsFalse(GearInventory.Owns("iron"));
        Assert.IsTrue(panel.Act("void"));
        Assert.AreEqual("void", GearSelection.CurrentId);
        Assert.AreEqual(3, GearInventory.Store.Equipped, "lưu bộ đang mặc");
        Assert.IsTrue(panel.Act("void"), "bấm lại = cởi");
        Assert.AreEqual("", GearSelection.CurrentId);
    }

    [UnityTest]
    public IEnumerator PauseMenu_NoTestGearButton()
    {
        LogAssert.ignoreFailingMessages = true;
        yield return SceneManager.LoadSceneAsync("SampleScene", LoadSceneMode.Single);
        yield return null;
        LogAssert.ignoreFailingMessages = false;
        var pause = Object.FindObjectOfType<PauseMenu>(true);
        foreach (var b in pause.GetComponentsInChildren<UnityEngine.UI.Button>(true))
            Assert.IsFalse(b.name.StartsWith("BtnGear"), "nút GEAR bản test đã bỏ (EQ-06)");
    }

    [UnityTest]
    public IEnumerator Level3Boss_Tier2_MoreHealthAndDamage_KeptWhenEncounterStarts()
    {
        yield return LoadLevel("Level3");
        var builder = Object.FindObjectOfType<LevelBuilder>();
        var boss = builder.Encounter.Boss;
        int baseHp = boss.Data.maxHealth;
        Assert.AreEqual(Mathf.RoundToInt(baseHp * 1.5f), boss.Health.Max, "bậc 2 => máu ×1.5");
        Assert.AreEqual(1.25f, boss.TierDamage, 1e-4f);
        boss.enabled = false; boss.enabled = true; // bật lại lúc vào trận (OnEnable) vẫn giữ bậc
        Assert.AreEqual(Mathf.RoundToInt(baseHp * 1.5f), boss.Health.Max);
    }

    [UnityTest]
    public IEnumerator ShardPickup_Collected_AddsShard_ThenShopUpgradesIron()
    {
        LogAssert.ignoreFailingMessages = true;
        yield return SceneManager.LoadSceneAsync("SampleScene", LoadSceneMode.Single);
        yield return null;
        LogAssert.ignoreFailingMessages = false;
        foreach (var e in Object.FindObjectsOfType<EnemyController>()) e.gameObject.SetActive(false);
        player = Object.FindObjectOfType<PlayerController>();
        var registry = Service.Get<PrefabRegistrySO>();
        Assert.IsNotNull(registry.gearShardPickup, "PrefabRegistry có mảnh trang bị");
        for (int i = 0; i < 3; i++)
            ObjectPool.Spawn(registry.gearShardPickup, player.transform.position + Vector3.up * 0.5f, Quaternion.identity);
        float until = Time.time + 3f;
        while (GearInventory.Shards < 3 && Time.time < until) yield return null;
        Assert.AreEqual(3, GearInventory.Shards, "nhặt mảnh => +1 mỗi mảnh");

        var shop = Object.FindObjectOfType<UpgradeShop>(true);
        var shrine = Object.FindObjectsOfType<CheckpointShrine>(true).First();
        Teleport((Vector2)shrine.transform.position + Vector2.up * 0.8f);
        yield return new WaitForSeconds(0.3f);
        GearInventory.Grant("iron");
        GearInventory.Equip("iron");
        player.Coins.Add(100);
        int max1 = player.Health.Max;
        shop.Open();
        shop.ShowTab(true);
        var panel = shop.GetComponentInChildren<GearPanel>(true);
        Assert.IsTrue(panel.Upgrade("iron"));
        Assert.AreEqual(2, GearInventory.LevelOf("iron"));
        Assert.AreEqual(0, GearInventory.Shards);
        Assert.AreEqual(0, player.Coins.Count);
        Assert.AreEqual(max1 + 10, player.Health.Max, "Iron cấp 2: +10 máu");
        Assert.IsFalse(panel.Upgrade("iron"), "hết xu / mảnh");
        shop.Close();
    }
}
