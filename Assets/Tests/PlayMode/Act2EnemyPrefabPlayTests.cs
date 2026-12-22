using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// EN-20..22 bằng prefab thật (art + data + FX): mỗi quái ra đòn đặc trưng không lỗi cạnh player ở khoảng trống test của
// SampleScene (x 0–14), và Level5 / Level8 dựng đủ quái mới (hồn tro lơ lửng trên mặt đứng).
public class Act2EnemyPrefabPlayTests
{
    private PlayerController player;
    private readonly List<GameObject> spawned = new List<GameObject>();

    private IEnumerator LoadSample()
    {
        LogAssert.ignoreFailingMessages = true;
        yield return SceneManager.LoadSceneAsync("SampleScene", LoadSceneMode.Single);
        yield return null;
        LogAssert.ignoreFailingMessages = false;
        player = Object.FindObjectOfType<PlayerController>();
        foreach (var e in Object.FindObjectsOfType<EnemyController>()) e.gameObject.SetActive(false);
        // chỗ player đứng lúc load có khối tường treo trên đầu (Wall (1) x -0.5..1.2) => ra giữa khoảng trống, chờ chạm đất
        Vector2 open = new Vector2(7f, player.transform.position.y + 0.5f);
        player.Rigidbody.position = open;
        player.transform.position = open;
        player.Rigidbody.velocity = Vector2.zero;
        yield return new WaitForSeconds(0.8f);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var go in spawned)
            if (go != null) Object.Destroy(go);
        spawned.Clear();
    }

    private EnemyController Spawn(string key, Vector2 offset)
    {
        var entry = LevelRegistrySO.Load().Find(key);
        Assert.IsNotNull(entry?.prefab, key);
        var go = Object.Instantiate(entry.prefab, (Vector2)player.transform.position + offset, Quaternion.identity);
        spawned.Add(go);
        return go.GetComponent<EnemyController>();
    }

    private static EnemyAttackSO AttackWhere(EnemyController e, System.Func<EnemyAttackSO, bool> pick) => e.Data.attacks.First(pick);

    private static IEnumerator WaitUntil(System.Func<bool> condition, float timeout)
    {
        float end = Time.time + timeout;
        while (Time.time < end && !condition()) yield return null;
    }

    [UnityTest]
    public IEnumerator AshWraith_HoversThenDivesIntoPlayer()
    {
        yield return LoadSample();
        int hp = player.Health.Current;
        var wraith = Spawn("AshWraith", new Vector2(3.5f, 2.5f));
        yield return null;
        Assert.IsTrue(wraith.IsFlying);
        Assert.AreEqual(0f, wraith.Rigidbody.gravityScale);
        yield return WaitUntil(() => player.Health.Current < hp, 6f);
        Assert.Less(player.Health.Current, hp, "lao bổ trúng player");
        Assert.AreEqual(EnemyAttackMovement.Dive, wraith.Attack.Current.movement);
        yield return new WaitForSeconds(1.5f);
        Assert.IsTrue(wraith.Health.IsAlive);
        Assert.Greater(wraith.transform.position.y, player.transform.position.y - LevelLayout.PlayerPivotHeight + 0.8f, "bay lên lại, không nằm đất");
    }

    [UnityTest]
    public IEnumerator CinderAcolyte_WardsAlly_ThenCastsFlamePillar()
    {
        yield return LoadSample();
        player.Damageable.SetInvulnerable(60f);
        var acolyte = Spawn("CinderAcolyte", new Vector2(5.5f, 0.5f));
        var ally = Spawn("MagmaBurrower", new Vector2(3.5f, 0.5f));
        ally.Suspended = true; // đồng minh đứng yên (không độn thổ mất collider)
        yield return new WaitForSeconds(0.5f);

        acolyte.StartAttack(AttackWhere(acolyte, a => a.ward));
        yield return WaitUntil(() => WardShield.IsWarded(ally.Damageable), 2f);
        Assert.IsTrue(WardShield.IsWarded(ally.Damageable), "dựng khiên cho đồng minh");
        Assert.IsTrue(Object.FindObjectsOfType<AttachedFx>().Any(f => f.Target == ally.transform), "vòng khiên hiện quanh đồng minh");
        int allyHp = ally.Health.Current;
        ally.Damageable.TakeDamage(new AttackData(10, 0f, 0f, 1f, 0f, 0f, AttackEffect.None, player.transform.position) { sourceTeam = Team.Player });
        Assert.AreEqual(allyHp, ally.Health.Current, "khiên chặn damage");

        yield return WaitUntil(() => acolyte.CurrentState != acolyte.Attack, 2f);
        acolyte.StartAttack(AttackWhere(acolyte, a => a.hazard != null));
        bool hazard = false;
        for (float end = Time.time + 3f; Time.time < end && !hazard;)
        {
            yield return null;
            hazard = Object.FindObjectsOfType<GroundHazard>().Any(h => Mathf.Abs(h.transform.position.x - player.transform.position.x) < 1f);
        }
        Assert.IsTrue(hazard, "cột lửa dưới chân player");
        Assert.IsTrue(acolyte.Health.IsAlive);
    }

    [UnityTest]
    public IEnumerator MagmaBurrower_BurrowsUnderPlayer_AndBites()
    {
        yield return LoadSample();
        var worm = Spawn("MagmaBurrower", new Vector2(5.5f, 0.5f));
        worm.Suspended = true; // chỉ rơi xuống đất, chưa tự ra đòn
        yield return new WaitForSeconds(0.6f);
        int hp = player.Health.Current;
        worm.Suspended = false;
        worm.StartAttack(AttackWhere(worm, a => a.movement == EnemyAttackMovement.Burrow));
        yield return WaitUntil(() => worm.Hidden, 1.5f);
        Assert.IsTrue(worm.Hidden, "chui xuống đất");
        Assert.IsTrue(Object.FindObjectsOfType<AttachedFx>().Any(f => f.Target == worm.transform), "gò đất / vệt nứt theo quái");
        yield return WaitUntil(() => !worm.Hidden, 4f);
        Assert.IsFalse(worm.Hidden, "trồi lên");
        Assert.LessOrEqual(Mathf.Abs(worm.transform.position.x - player.transform.position.x), 1f, "trồi dưới chân player");
        yield return WaitUntil(() => player.Health.Current < hp, 1f);
        Assert.Less(player.Health.Current, hp, "trồi lên trúng player");

        yield return WaitUntil(() => worm.CurrentState != worm.Attack, 3f);
        worm.Suspended = true;
        yield return new WaitForSeconds(1.5f); // player rơi xuống + hết i-frame sau đòn trồi
        Vector2 side = (Vector2)player.transform.position + new Vector2(-1.4f, 0f);
        worm.Rigidbody.position = new Vector2(side.x, worm.Rigidbody.position.y);
        worm.transform.position = new Vector3(side.x, worm.transform.position.y, 0f);
        worm.Suspended = false;
        hp = player.Health.Current;
        worm.StartAttack(AttackWhere(worm, a => a.movement == EnemyAttackMovement.None));
        yield return WaitUntil(() => player.Health.Current < hp, 2f);
        Assert.Less(player.Health.Current, hp, "cắn trúng player");
    }

    private static IEnumerator LoadLevel(string scene)
    {
        LogAssert.ignoreFailingMessages = true;
        LevelBootstrap.LoadScene(scene);
        yield return null;
        yield return null;
        LogAssert.ignoreFailingMessages = false;
    }

    [UnityTest]
    public IEnumerator Level5And8_SpawnNewEnemies()
    {
        foreach (string scene in new[] { "Level5", "Level8" })
        {
            yield return LoadLevel(scene);
            var builder = Object.FindObjectOfType<LevelBuilder>();
            Assert.IsNotNull(builder, scene);
            var enemies = Object.FindObjectsOfType<EnemyController>();
            foreach (string key in new[] { "AshWraith", "CinderAcolyte", "MagmaBurrower" })
                Assert.IsTrue(enemies.Any(e => e.name.StartsWith(key)), $"{scene}: thiếu {key}");
            foreach (var w in enemies.Where(e => e.name.StartsWith("AshWraith")))
            {
                Assert.IsTrue(w.IsFlying);
                var p = builder.Layout.placements.First(pl => pl.key == "AshWraith" && Mathf.Abs(pl.x - w.HomeX) < 0.01f);
                Assert.Greater(w.HomeY, p.y + 1f, $"{scene}: hồn tro lơ lửng trên mặt tham chiếu");
            }
        }
    }
}
