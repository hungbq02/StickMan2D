using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Cửa hàng nâng cấp ở đền (UP-01) trên SampleScene: đứng ở đền đã thắp => mở được, mở thì dừng game,
// mua máu tối đa nâng trần + hồi phần thêm, rời đền => tự đóng và chạy lại.
public class UpgradeShopPlayTests
{
    private PlayerController player;
    private UpgradeShop shop;
    private CheckpointShrine shrine;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        LogAssert.ignoreFailingMessages = true;
        yield return SceneManager.LoadSceneAsync("SampleScene", LoadSceneMode.Single);
        yield return null;
        LogAssert.ignoreFailingMessages = false;
        foreach (var e in Object.FindObjectsOfType<EnemyController>()) e.gameObject.SetActive(false);
        player = Object.FindObjectOfType<PlayerController>();
        shop = Object.FindObjectOfType<UpgradeShop>(true);
        shrine = Object.FindObjectsOfType<CheckpointShrine>(true).First();
    }

    [TearDown]
    public void TearDown() => Time.timeScale = 1f;

    private void Teleport(Vector2 p)
    {
        player.Rigidbody.position = p; player.transform.position = p; player.Rigidbody.velocity = Vector2.zero;
    }

    [UnityTest]
    public IEnumerator Shop_OpensAtLitShrine_BuysMaxHealth_ClosesWhenLeaving()
    {
        Assert.IsNotNull(shop, "PlayerHUD dựng UpgradeShop");
        Assert.IsFalse(shop.CanOpen, "chưa ở đền");
        Teleport((Vector2)shrine.transform.position + Vector2.up * 0.8f);
        yield return new WaitForSeconds(0.3f);
        Assert.IsTrue(shrine.IsActive);
        Assert.IsTrue(shop.CanOpen, "đứng ở đền đã thắp");

        player.Coins.Add(100);
        int max0 = player.Health.Max, hp0 = player.Health.Current;
        shop.Open();
        Assert.IsTrue(shop.IsOpen);
        Assert.AreEqual(0f, Time.timeScale, "mở cửa hàng dừng game");

        Assert.IsTrue(shop.Buy(UpgradeType.MaxHealth));
        Assert.AreEqual(max0 + UpgradeTable.HealthPerLevel, player.Health.Max);
        Assert.AreEqual(hp0 + UpgradeTable.HealthPerLevel, player.Health.Current, "hồi đúng phần máu vừa thêm");
        Assert.AreEqual(100 - 15, player.Coins.Count);

        Assert.IsTrue(shop.Buy(UpgradeType.Damage));
        Assert.AreEqual(Mathf.RoundToInt(20 * 1.1f), player.ModifyDamage(20), "damage +10%");
        Assert.AreEqual(1, player.ModifyDamage(1), "đòn nhỏ không bị làm tròn xuống");

        // rời đền ra khoảng trống test (x 0–14): đền đầu tiên ở x 29.6, "lùi 6u" rơi vào tầm rìu con lắc x 21.3 / thùng nổ của
        // LevelContent (chạy theo Time.time) => trúng đòn => HitStop giữ timeScale 0.05 lúc kiểm (lắc theo độ dài suite)
        Teleport(new Vector2(7f, shrine.transform.position.y + 0.8f));
        Physics2D.SyncTransforms();
        Time.timeScale = 1f; // vật lý cần chạy để trigger rời đền
        for (int i = 0; i < 10 && shop.IsOpen; i++) yield return new WaitForFixedUpdate();
        yield return null;
        Assert.IsFalse(shop.IsOpen, "rời đền => đóng");
        Assert.AreEqual(1f, Time.timeScale);
    }
}
