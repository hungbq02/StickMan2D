#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// EN-14: boss Vua Tro (AshKing) chỉ có ở Level8 — dựng từ prefab "AshKingArena" của LevelRegistry (LevelBuilder.SpawnBossArenaIfMissing).
public class AshKingBossTests
{
    private const string DataPath = "Assets/_GamePlay/Data/Enemy/AshKingData.asset";
    private const string ControllerPath = "Assets/_GamePlay/Anim/Enemies/AshKing/AnimatorAshKing.controller";

    private static BossEncounter ArenaEncounter()
    {
        var entry = LevelRegistrySO.Load().Find("AshKing" + LevelBuilder.BossArenaSuffix);
        Assert.IsNotNull(entry, "LevelRegistry thiếu key AshKingArena");
        Assert.IsNotNull(entry.prefab, "AshKingArena chưa gán prefab");
        var encounter = entry.prefab.GetComponent<BossEncounter>();
        Assert.IsNotNull(encounter, "AshKingArena phải có BossEncounter");
        return encounter;
    }

    [Test]
    public void ArenaPrefab_HasEncounter_WithAshKingBoss()
    {
        var encounter = ArenaEncounter();
        Assert.IsTrue(encounter.GetComponent<Collider2D>().isTrigger);
        Assert.AreEqual("THE ASH KING", encounter.DisplayName);
        var boss = encounter.Boss;
        Assert.IsNotNull(boss, "BossEncounter chưa gán boss");
        StringAssert.Contains("AshKing", boss.name, "LevelBuilder tìm boss theo tên chứa layout.boss");
        Assert.IsTrue(boss.transform.IsChildOf(encounter.transform), "boss nằm trong prefab đấu trường");
        Assert.AreSame(AssetDatabase.LoadAssetAtPath<EnemyDataSO>(DataPath), boss.Data);
        Assert.AreEqual(LevelLayout.ArenaFloorY, boss.transform.position.y, 0.01f, "chân boss trên sàn đấu trường");
        Assert.AreEqual("AshKing", boss.GetComponentInChildren<EnemyAnimator>(true).AnimSet);
    }

    [Test]
    public void BossPrefab_HasHandlers_AndControllerBeforeStatusEffects()
    {
        var boss = ArenaEncounter().Boss;
        Assert.IsNotNull(boss.GetComponent<EnemyShooter>(), "EmberRain cần EnemyShooter");
        Assert.IsNotNull(boss.GetComponent<EnemySummoner>(), "Summon cần EnemySummoner");
        Assert.IsNotNull(boss.GetComponent<EnemyHazardCaster>(), "Slam cần EnemyHazardCaster");
        var components = boss.GetComponents<Component>().ToList();
        int controller = components.IndexOf(boss);
        foreach (var effect in boss.GetComponents<StatusEffect>())
            Assert.Less(controller, components.IndexOf(effect), $"EnemyController phải đứng trước {effect.GetType().Name}");
    }

    [Test]
    public void EveryAttack_HasItsAnimStates_AndHitbox()
    {
        var data = AssetDatabase.LoadAssetAtPath<EnemyDataSO>(DataPath);
        Assert.IsNotNull(data);
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        Assert.IsNotNull(controller, "thiếu AnimatorAshKing.controller");
        var states = new HashSet<string>(controller.layers[0].stateMachine.states.Select(s => s.state.name));
        void Check(string anim, string what)
        {
            if (string.IsNullOrEmpty(anim)) return;
            Assert.IsTrue(states.Contains($"{anim}_AshKing"), $"{what}: thiếu state {anim}_AshKing");
        }

        Check(data.animIdle, "idle"); Check(data.animWalk, "walk"); Check(data.animRun, "run");
        Check(data.animHit, "hit"); Check(data.animDeath, "death"); Check(data.animTaunt, "taunt");
        foreach (var phase in data.phases) Check(phase.transitionAnim, "phase");

        var boss = ArenaEncounter().Boss;
        Assert.AreEqual(5, data.attacks.Count);
        foreach (var attack in data.attacks)
        {
            Assert.IsNotNull(attack);
            Check(attack.telegraphAnim, attack.name);
            Assert.IsFalse(string.IsNullOrEmpty(attack.attackAnim), attack.name);
            Check(attack.attackAnim, attack.name);
            if (attack.damage != null && !string.IsNullOrEmpty(attack.hitbox))
                Assert.IsTrue(boss.GetComponentsInChildren<Hitbox>(true).Any(h => h.name == attack.hitbox), $"{attack.name}: thiếu hitbox {attack.hitbox}");
        }
        Assert.IsTrue(data.attacks.Any(a => a.summon != null && a.minPhase >= 1 && a.maxSummons == 2), "triệu hồi Imp từ phase 1, tối đa 2");
        Assert.IsTrue(data.attacks.Any(a => a.projectile != null && a.projectileOrigin == ProjectileOrigin.AboveTarget), "mưa lửa trên đầu mục tiêu");
        Assert.IsTrue(data.attacks.Any(a => a.hazard != null && a.damage != null), "đập đất: cận chiến + sóng tro");
        Assert.IsTrue(data.attacks.Any(a => a.movement == EnemyAttackMovement.Lunge), "lao tới");
    }
}
#endif
