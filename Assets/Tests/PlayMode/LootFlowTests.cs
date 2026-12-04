using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Kore.Utils.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Rơi đồ trên SampleScene (vật lý thật): enemy chết rơi đồ theo bảng, đồ rơi xuống đất rồi hút về player.
public class LootFlowTests
{
    private PlayerController player;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        LogAssert.ignoreFailingMessages = true;
        yield return SceneManager.LoadSceneAsync("SampleScene", LoadSceneMode.Single);
        yield return null;
        LogAssert.ignoreFailingMessages = false;
        foreach (var e in Object.FindObjectsOfType<EnemyController>()) e.gameObject.SetActive(false);
        player = Object.FindObjectOfType<PlayerController>();
        Vector2 open = new Vector2(4f, player.Rigidbody.position.y);
        player.Rigidbody.position = open; player.transform.position = open;
        yield return new WaitForSeconds(0.6f);
    }

    private static IEnumerator Wait(float seconds, System.Func<bool> until = null)
    {
        for (float end = Time.time + seconds; Time.time < end;)
        {
            if (until != null && until()) yield break;
            yield return null;
        }
    }

    [UnityTest]
    public IEnumerator EnemyDeath_DropsTable_CoinsFlyToPlayer()
    {
        EnemyController enemy = null;
        foreach (var e in Object.FindObjectsOfType<EnemyController>(true))
            if (e.name.StartsWith("MeleeEnemy")) enemy = e;
        // bảng rơi chắc chắn: 3 xu (data clone, không sửa asset)
        var data = Object.Instantiate(enemy.Data);
        data.drops = new List<LootDrop> { new LootDrop { kind = LootKind.Coin, chance = 1f, minCount = 3, maxCount = 3 } };
        typeof(EnemyController).GetField("data", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(enemy, data);
        Vector2 pos = player.Rigidbody.position + new Vector2(2f, 0.3f);
        enemy.transform.position = pos;
        enemy.gameObject.SetActive(true);
        enemy.GetComponent<Rigidbody2D>().position = pos;
        yield return null;
        int coins0 = player.Coins.Count;
        var dmg = enemy.GetComponent<Damageable>();
        var hit = new AttackData(9999, 0f, 0f, 1f, 0f, 0f, AttackEffect.None, player.transform.position) { sourceTeam = Team.Player };
        dmg.TakeDamage(hit);
        yield return null;
        Assert.AreEqual(3, Object.FindObjectsOfType<CoinPickup>().Length, "chết phải rơi đủ 3 xu");
        yield return Wait(2.5f, () => player.Coins.Count >= coins0 + 3);
        Assert.AreEqual(coins0 + 3, player.Coins.Count, "xu hút về player và được nhặt");
        Assert.AreEqual(0, Object.FindObjectsOfType<CoinPickup>().Length, "nhặt xong về pool");
    }

    [UnityTest]
    public IEnumerator FullPouch_FullHealth_PotionStaysOnGround()
    {
        var registry = Service.Get<PrefabRegistrySO>();
        while (!player.Potions.IsFull) player.Potions.TryAdd(25);
        Assert.AreEqual(player.Health.Max, player.Health.Current);
        HealthPickup potion = ObjectPool.Spawn(registry.healthPickup, player.transform.position + new Vector3(1.5f, 1f), Quaternion.identity);
        potion.Pop(new Vector2(0f, 2f));
        yield return Wait(1.5f);
        Assert.IsTrue(potion.gameObject.activeSelf, "không nhận được thì không hút / không nhặt");
        Assert.IsFalse(potion.IsMagnetized);
        Assert.Less(Mathf.Abs(potion.transform.position.y - player.GroundCheck.FeetPosition.y), 0.6f, "rơi xuống nằm trên đất");
    }

    [UnityTest]
    public IEnumerator PowerCharm_BoostsDamage()
    {
        var registry = Service.Get<PrefabRegistrySO>();
        PowerCharmPickup charm = ObjectPool.Spawn(registry.powerCharmPickup, player.transform.position + new Vector3(1f, 0.5f), Quaternion.identity);
        yield return Wait(2f, () => player.Power.IsActive(Time.time));
        Assert.IsTrue(player.Power.IsActive(Time.time), "nhặt bùa => bật buff");
        Assert.AreEqual(15, player.Power.Apply(10, Time.time));
        Assert.IsFalse(charm.gameObject.activeSelf);
    }
}
