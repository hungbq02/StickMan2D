using NUnit.Framework;
using UnityEngine;

// EQ-04: số liệu bộ trang bị (GearStats) + toán GearBonus (cộng theo cấp, trần, làm tròn)
public class GearStatsTests
{
    private static GearStats Stats()
    {
        GearStats s = GearStats.Load();
        Assert.IsNotNull(s, "thiếu Resources/Gear/GearStats.asset");
        return s;
    }

    [Test]
    public void NoGear_IsNeutral()
    {
        GearBonus b = Stats().For(null, 1);
        Assert.AreEqual(0, b.MaxHealth);
        Assert.AreEqual(1f, b.DamageTakenMultiplier);
        Assert.AreEqual(1f, b.DamageMultiplier);
        Assert.AreEqual(0f, b.BurnChance);
        Assert.AreEqual(0f, b.CritChanceAdd);
        Assert.AreEqual(0f, b.Lifesteal);
        Assert.AreEqual(0.5f, b.CritChance(0.5f));
        Assert.AreEqual(2f, b.CritMultiplier(2f));
        Assert.AreEqual(Stats().For("", 3).MaxHealth, 0);
    }

    [Test]
    public void Iron_Level1_And_Level5()
    {
        GearBonus l1 = Stats().For("iron", 1), l5 = Stats().For("iron", 5);
        Assert.AreEqual(30, l1.MaxHealth);
        Assert.AreEqual(0.85f, l1.DamageTakenMultiplier, 1e-4f);
        Assert.AreEqual(70, l5.MaxHealth);
        Assert.AreEqual(0.73f, l5.DamageTakenMultiplier, 1e-4f);
        Assert.AreEqual(1f, l1.DamageMultiplier);
    }

    [Test]
    public void Ember_Level1_And_Level5()
    {
        GearBonus l1 = Stats().For("ember", 1), l5 = Stats().For("ember", 5);
        Assert.AreEqual(1.15f, l1.DamageMultiplier, 1e-4f);
        Assert.AreEqual(0.2f, l1.BurnChance, 1e-4f);
        Assert.AreEqual(3f, l1.BurnDuration, 1e-4f);
        Assert.AreEqual(1.31f, l5.DamageMultiplier, 1e-4f);
        Assert.AreEqual(0.4f, l5.BurnChance, 1e-4f);
    }

    [Test]
    public void Void_Crit_And_Lifesteal()
    {
        GearBonus l1 = Stats().For("void", 1), l5 = Stats().For("void", 5);
        Assert.AreEqual(0.6f, l1.CritChance(0.5f), 1e-4f);
        Assert.AreEqual(0.68f, l5.CritChance(0.5f), 1e-4f);
        Assert.AreEqual(0.85f, l1.CritChance(0.8f), 1e-4f, "trần 85%");
        Assert.AreEqual(0.05f, l1.Lifesteal, 1e-4f);
        Assert.AreEqual(0.09f, l5.Lifesteal, 1e-4f);
    }

    [Test]
    public void Void_PatchesZeroCritMultiplier()
    {
        GearBonus l1 = Stats().For("void", 1);
        Assert.AreEqual(1.7f, l1.CritMultiplier(0f), 1e-4f);
        Assert.AreEqual(2.2f, l1.CritMultiplier(2f), 1e-4f);
        Assert.AreEqual(2.6f, Stats().For("void", 5).CritMultiplier(2f), 1e-4f);
    }

    [Test]
    public void Caps_Apply()
    {
        var row = new GearStatRow { setId = "x", damageTaken = 0.9f, burnChance = 0.9f, critChance = 0.9f };
        GearBonus b = GearBonus.From(row, 1);
        Assert.AreEqual(0.6f, b.DamageTakenMultiplier, 1e-4f);
        Assert.AreEqual(0.4f, b.BurnChance, 1e-4f);
        Assert.AreEqual(0.85f, b.CritChance(0.5f), 1e-4f);
    }

    [Test]
    public void Level_IsClamped()
    {
        Assert.AreEqual(Stats().For("iron", 5).MaxHealth, Stats().For("iron", 9).MaxHealth);
        Assert.AreEqual(Stats().For("iron", 1).MaxHealth, Stats().For("iron", 0).MaxHealth);
    }

    [Test]
    public void ReduceIncoming_RoundsNormally()
    {
        GearBonus iron = Stats().For("iron", 1);
        Assert.AreEqual(3, iron.ReduceIncoming(4));
        Assert.AreEqual(5, iron.ReduceIncoming(6));
        Assert.AreEqual(1, iron.ReduceIncoming(1));
        Assert.AreEqual(0, iron.ReduceIncoming(0));
        Assert.AreEqual(17, iron.ReduceIncoming(20));
        Assert.AreEqual(20, GearBonus.None.ReduceIncoming(20));
    }

    private static AttackData Attack(float critChance, float critMult, AttackEffect effect = AttackEffect.None)
        => new AttackData(10, 0f, critChance, critMult, 0f, effect == AttackEffect.None ? 0f : 1f, effect, Vector2.zero);

    [Test]
    public void ApplyTo_NoGear_LeavesAttackUnchanged()
    {
        AttackData a = Attack(0.5f, 2f);
        bool crit = a.isCritical;
        GearCombat.ApplyTo(ref a, GearBonus.None);
        Assert.AreEqual(0.5f, a.criticalChance);
        Assert.AreEqual(2f, a.criticalMultiplier);
        Assert.AreEqual(crit, a.isCritical);
        Assert.AreEqual(AttackEffect.None, a.effectType);
    }

    [Test]
    public void ApplyTo_Void_RaisesCrit_AndPatchesZeroMultiplier()
    {
        AttackData a = Attack(0.5f, 2f);
        GearCombat.ApplyTo(ref a, Stats().For("void", 1));
        Assert.AreEqual(0.6f, a.criticalChance, 1e-4f);
        Assert.AreEqual(2.2f, a.criticalMultiplier, 1e-4f);

        AttackData air = Attack(0f, 0f); // như SwordAirAttackData
        GearCombat.ApplyTo(ref air, Stats().For("void", 1));
        air.isCritical = true;
        Assert.Greater(air.FinalDamage, 0, "crit của đòn hệ số 0 không còn gây 0 damage");
    }

    [Test]
    public void ApplyTo_Ember_BurnRate_AndKeepsExistingEffect()
    {
        Random.InitState(1234);
        GearBonus ember5 = Stats().For("ember", 5);
        int burns = 0;
        for (int i = 0; i < 1000; i++)
        {
            AttackData a = Attack(0f, 1f);
            GearCombat.ApplyTo(ref a, ember5);
            if (a.effectType == AttackEffect.Burn) { burns++; Assert.AreEqual(3f, a.effectDuration); }
        }
        Assert.That(burns, Is.InRange(340, 460), "tỉ lệ Burn 40% ở cấp 5");

        AttackData stun = Attack(0f, 1f, AttackEffect.Stun);
        for (int i = 0; i < 50; i++) GearCombat.ApplyTo(ref stun, ember5);
        Assert.AreEqual(AttackEffect.Stun, stun.effectType, "đòn đã có hiệu ứng giữ nguyên");
    }

    [Test]
    public void Describe_ShowsStats()
    {
        StringAssert.Contains("+30 HP", GearSelection.Describe("iron", 1));
        StringAssert.Contains("-15%", GearSelection.Describe("iron", 1));
        StringAssert.Contains("Lv5", GearSelection.Describe("void", 5));
        Assert.AreEqual("NONE", GearSelection.Describe("", 1));
    }
}
