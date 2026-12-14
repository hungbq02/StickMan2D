using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

// EN-14: Level8 dựng đấu trường boss Vua Tro từ prefab LevelRegistry "AshKingArena" (scene không có sẵn boss này),
// boss bậc 4 ra đủ 5 đòn không lỗi, hạ boss => cổng ra mở.
public class AshKingBossPlayTests
{
    private PlayerController player;
    private LevelBuilder builder;

    private IEnumerator Load(string scene)
    {
        LogAssert.ignoreFailingMessages = true;
        LevelBootstrap.LoadScene(scene);
        yield return null;
        yield return null;
        LogAssert.ignoreFailingMessages = false;
        player = Object.FindObjectOfType<PlayerController>();
        builder = Object.FindObjectOfType<LevelBuilder>();
        Assert.IsNotNull(builder, $"{scene}: LevelBootstrap phải dựng LevelBuilder");
    }

    private void Teleport(Vector2 p)
    {
        player.Rigidbody.position = p;
        player.transform.position = p;
        player.Rigidbody.velocity = Vector2.zero;
    }

    private EnemyController StartEncounter()
    {
        var layout = builder.Layout;
        var encounter = builder.Encounter;
        Assert.IsNotNull(encounter, "Level8 phải có BossEncounter (dựng từ AshKingArena)");
        var boss = encounter.Boss;
        StringAssert.Contains("AshKing", boss.name);
        Assert.AreEqual("AshKingData", boss.Data.name);
        Assert.AreEqual(Mathf.RoundToInt(600 * layout.BossHealthMultiplier), boss.Health.Max, "bậc 4: máu ×2.5");
        Assert.AreEqual(1500, boss.Health.Max);
        Assert.IsFalse(boss.enabled, "boss ngủ tới khi player vào trigger");
        player.Damageable.SetInvulnerable(60f);
        Teleport(new Vector2(layout.ArenaTriggerX, LevelLayout.ArenaFloorY + LevelLayout.PlayerPivotHeight));
        return boss;
    }

    [UnityTest]
    public IEnumerator Level8_AshKing_Tier4_PerformsEveryAttack()
    {
        yield return Load("Level8");
        var boss = StartEncounter();
        for (float end = Time.time + 2f; Time.time < end && !builder.Encounter.InProgress;) yield return null;
        Assert.IsTrue(builder.Encounter.InProgress, "bước vào trigger phải bắt đầu trận");
        Assert.IsTrue(boss.enabled);
        Assert.IsTrue(boss.HasTarget);

        foreach (var attack in boss.Data.attacks)
        {
            player.Damageable.SetInvulnerable(60f);
            boss.StartAttack(attack);
            Assert.AreSame(boss.Attack, boss.CurrentState, attack.name);
            bool spawnedProjectile = false, spawnedHazard = false;
            for (float end = Time.time + 6f; Time.time < end; )
            {
                yield return null;
                spawnedProjectile |= Object.FindObjectsOfType<EnemyProjectile>().Length > 0;
                spawnedHazard |= Object.FindObjectsOfType<GroundHazard>().Length > 0;
                if (boss.CurrentState != boss.Attack || boss.Attack.Current != attack) break;
            }
            Assert.IsTrue(boss.CurrentState != boss.Attack || boss.Attack.Current != attack, $"{attack.name} phải kết thúc");
            Assert.IsTrue(boss.Health.IsAlive);
            if (attack.projectile != null) Assert.IsTrue(spawnedProjectile, $"{attack.name}: phải rơi đạn lửa");
            if (attack.hazard != null) Assert.IsTrue(spawnedHazard, $"{attack.name}: phải sinh sóng tro");
            if (attack.summon != null)
            {
                int alive = boss.GetComponent<EnemySummoner>().AliveCount;
                Assert.Greater(alive, 0, $"{attack.name}: phải triệu hồi");
                Assert.LessOrEqual(alive, attack.maxSummons);
            }
        }
    }

    [UnityTest]
    public IEnumerator Level8_KillingAshKing_OpensExit()
    {
        yield return Load("Level8");
        var boss = StartEncounter();
        for (float end = Time.time + 2f; Time.time < end && !builder.Encounter.InProgress;) yield return null;
        Assert.IsTrue(builder.Encounter.InProgress);
        Assert.IsFalse(builder.Exit.Unlocked, "cổng khoá khi boss còn sống");

        boss.Health.TakeDamage(boss.Health.Current);
        for (float end = Time.realtimeSinceStartup + 15f; Time.realtimeSinceStartup < end && !builder.Exit.Unlocked;) yield return null;
        Assert.IsTrue(builder.Exit.Unlocked, "hạ boss => cổng ra mở");
        Assert.IsFalse(builder.Encounter.InProgress);
    }
}
