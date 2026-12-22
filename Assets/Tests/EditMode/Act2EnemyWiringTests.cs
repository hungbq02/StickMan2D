#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// EN-20..22: 3 quái Act II (Hồn tro bay, Pháp sư hộ vệ, Sâu độn thổ) — prefab / data / animator / FX / registry nối đúng,
// rải vào Level5..8, quái bay được đặt trên vực (miễn luật nền / mép rơi).
public class Act2EnemyWiringTests
{
    private static readonly string[] Names = { "AshWraith", "CinderAcolyte", "MagmaBurrower" };
    private static readonly string[] ActTwo = { "Level5", "Level6", "Level7", "Level8" };

    private static EnemyController Prefab(string name)
    {
        var entry = LevelRegistrySO.Load().Find(name);
        Assert.IsNotNull(entry, $"LevelRegistry thiếu key {name}");
        Assert.IsNotNull(entry.prefab, $"{name} chưa gán prefab");
        var enemy = entry.prefab.GetComponent<EnemyController>();
        Assert.IsNotNull(enemy, $"{name}: thiếu EnemyController");
        return enemy;
    }

    private static LevelLayout Load(string id) =>
        LevelLayout.Parse(Resources.Load<TextAsset>(LevelBootstrap.LevelResourceFolder + id).text);

    [TestCaseSource(nameof(Names))]
    public void Prefab_WiredToData_Animator_Layer(string name)
    {
        var enemy = Prefab(name);
        Assert.AreSame(AssetDatabase.LoadAssetAtPath<EnemyDataSO>($"Assets/_GamePlay/Data/Enemy/{name}Data.asset"), enemy.Data);
        Assert.AreEqual(7, enemy.gameObject.layer, "layer Enemy");
        Assert.AreEqual(name, enemy.GetComponentInChildren<EnemyAnimator>(true).AnimSet);
        var animator = enemy.GetComponentInChildren<Animator>(true);
        Assert.AreSame(AssetDatabase.LoadAssetAtPath<AnimatorController>($"Assets/_GamePlay/Anim/Enemies/{name}/Animator{name}.controller"),
                       animator.runtimeAnimatorController);
        Assert.AreEqual(Team.Enemy, enemy.GetComponent<Damageable>().Team);
        var components = enemy.GetComponents<Component>().ToList();
        foreach (var effect in enemy.GetComponents<StatusEffect>())
            Assert.Less(components.IndexOf(enemy), components.IndexOf(effect), $"EnemyController phải đứng trước {effect.GetType().Name}");
        Assert.Greater(enemy.Data.drops.Count(d => d.kind == LootKind.Coin), 0, "quái thường rơi xu");
    }

    [TestCaseSource(nameof(Names))]
    public void EveryAnim_HasState_AndAttackHitboxes(string name)
    {
        var enemy = Prefab(name);
        var data = enemy.Data;
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>($"Assets/_GamePlay/Anim/Enemies/{name}/Animator{name}.controller");
        Assert.IsNotNull(controller);
        var states = new HashSet<string>(controller.layers[0].stateMachine.states.Select(s => s.state.name));
        void Check(string anim, string what)
        {
            if (string.IsNullOrEmpty(anim)) return;
            Assert.IsTrue(states.Contains($"{anim}_{name}"), $"{what}: thiếu state {anim}_{name}");
        }
        Check(data.animIdle, "idle"); Check(data.animWalk, "walk"); Check(data.animRun, "run");
        Check(data.animHit, "hit"); Check(data.animDeath, "death"); Check(data.animTaunt, "taunt");
        Assert.Greater(data.attacks.Count, 0);
        foreach (var attack in data.attacks)
        {
            Assert.IsNotNull(attack);
            Check(attack.telegraphAnim, attack.name);
            Assert.IsFalse(string.IsNullOrEmpty(attack.attackAnim), attack.name);
            Check(attack.attackAnim, attack.name);
            if (attack.movement == EnemyAttackMovement.Burrow) Check(attack.emergeAnim, attack.name);
            if (attack.damage != null && !string.IsNullOrEmpty(attack.hitbox))
                Assert.IsTrue(enemy.GetComponentsInChildren<Hitbox>(true).Any(h => h.name == attack.hitbox), $"{attack.name}: thiếu hitbox {attack.hitbox}");
        }
    }

    [Test]
    public void AshWraith_Flies_AndDives()
    {
        var wraith = Prefab("AshWraith");
        Assert.IsTrue(wraith.Data.flying);
        Assert.AreEqual(30, wraith.Data.maxHealth);
        Assert.GreaterOrEqual(wraith.Data.maxHeightDifference, 4f);
        var dive = wraith.Data.attacks.Single(a => a.movement == EnemyAttackMovement.Dive);
        Assert.AreEqual(10, dive.damage.damage);
        Assert.GreaterOrEqual(dive.activeDuration, dive.moveEnd);
        Assert.GreaterOrEqual(dive.heightReach, 4f);
        Assert.Greater(LevelRegistrySO.Load().Find("AshWraith").yOffset, 1f, "sinh ra lơ lửng trên mặt đứng");
    }

    [Test]
    public void CinderAcolyte_WardsAndCastsFlame()
    {
        var acolyte = Prefab("CinderAcolyte");
        Assert.IsNotNull(acolyte.GetComponent<EnemyWardCaster>());
        Assert.IsNotNull(acolyte.GetComponent<EnemyHazardCaster>());
        Assert.AreEqual(35, acolyte.Data.maxHealth);
        Assert.Greater(acolyte.Data.keepAwayDistance, 0f);
        var attacks = acolyte.Data.attacks;
        Assert.IsTrue(attacks.Any(a => a.ward && a.damage == null), "đòn dựng khiên");
        var flame = attacks.Single(a => a.hazard != null);
        Assert.AreEqual(HazardPlacement.AtTarget, flame.hazardPlacement);
        Assert.AreEqual(10, flame.hazardDamage.damage);
        Assert.IsTrue(attacks.Any(a => a.movement == EnemyAttackMovement.Retreat), "lùi khi bị áp sát");
    }

    [Test]
    public void MagmaBurrower_BitesAndBurrows()
    {
        var worm = Prefab("MagmaBurrower");
        Assert.AreEqual(45, worm.Data.maxHealth);
        var attacks = worm.Data.attacks;
        Assert.IsTrue(attacks.Any(a => a.movement == EnemyAttackMovement.None && a.damage != null && a.damage.damage == 8), "cắn 8");
        var burrow = attacks.Single(a => a.movement == EnemyAttackMovement.Burrow);
        Assert.AreEqual(14, burrow.damage.damage);
        Assert.Greater(burrow.damage.launchUp, 0f, "trồi lên hất tung");
        Assert.IsTrue(burrow.lowAttack);
        Assert.AreEqual(3f, burrow.minRange);
        Assert.AreEqual(10f, burrow.maxRange);
        Assert.Greater(burrow.hitTimes.Length, 0);
    }

    [Test]
    public void Registry_HasAct2Fx()
    {
        var reg = AssetDatabase.LoadAssetAtPath<PrefabRegistrySO>("Assets/_GamePlay/Data/PrefabRegistry.asset");
        foreach (var fx in new[] { reg.wardFx, reg.burrowMoundFx, reg.burrowWarnFx })
        {
            Assert.IsNotNull(fx);
            var seq = fx.GetComponent<SpriteSequence>();
            Assert.IsNotNull(seq);
            Assert.Greater(seq.Duration, 0f, $"{fx.name}: chưa có frame");
        }
    }

    [TestCaseSource(nameof(ActTwo))]
    public void ActTwoLevel_Has2To4NewEnemies(string id)
    {
        var layout = Load(id);
        int added = layout.placements.Count(p => Names.Contains(p.key));
        Assert.That(added, Is.InRange(2, 4), id);
        Assert.GreaterOrEqual(layout.placements.Select(p => p.key).Where(Names.Contains).Distinct().Count(), 3, $"{id}: đủ 3 loại mới");
    }

    [Test]
    public void FlyingEnemy_MayHoverOverPit_GroundEnemyMayNot()
    {
        var layout = Load("Level5");
        var wraith = layout.placements.First(p => p.key == "AshWraith");
        Assert.IsNull(layout.SupportAt(wraith.x, wraith.y), "hồn tro đặt trên vực (không có nền)");
        Assert.IsTrue(LevelLayout.IsFlyingKey("AshWraith"));
        Assert.IsFalse(LevelLayout.IsFlyingKey("MagmaBurrower"));
        Assert.IsEmpty(layout.Validate(LevelRegistrySO.Load().Has));

        wraith.key = "MagmaBurrower"; // cùng chỗ nhưng quái đất => vi phạm luật nền
        Assert.IsTrue(layout.Validate(LevelRegistrySO.Load().Has).Any(e => e.Contains("MagmaBurrower")));
    }
}
#endif
