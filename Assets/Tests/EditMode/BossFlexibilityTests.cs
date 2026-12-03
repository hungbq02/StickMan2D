using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Độ linh hoạt của boss: chọn đòn theo tình huống, đòn nối, hệ số phase, khoảng nghỉ dao động,
// điểm dịch chuyển kẹp trong đấu trường, đếm đòn để phản.
public class BossFlexibilityTests
{
    private readonly List<Object> created = new List<Object>();

    [TearDown]
    public void TearDown()
    {
        foreach (var o in created)
            if (o != null) Object.DestroyImmediate(o);
        created.Clear();
    }

    private EnemyAttackSO Attack(float minRange = 0f, float maxRange = 3f, float weight = 1f, int minPhase = 0, int maxPhase = 99)
    {
        var a = ScriptableObject.CreateInstance<EnemyAttackSO>();
        a.minRange = minRange; a.maxRange = maxRange; a.weight = weight;
        a.minPhase = minPhase; a.maxPhase = maxPhase;
        created.Add(a);
        return a;
    }

    private static EnemyAttackContext Ctx(float dist = 1f, int phase = 0, float heightDiff = 0f, float sameLevel = 2f,
                                          bool airborne = false, bool behind = false, bool harassed = false)
    {
        var c = EnemyAttackContext.At(dist, phase);
        c.heightDiff = heightDiff; c.sameLevelHeight = sameLevel;
        c.airborne = airborne; c.behind = behind; c.harassed = harassed;
        return c;
    }

    // ---- chọn đòn theo tình huống ----

    [Test]
    public void NewFields_DefaultToOldBehaviour()
    {
        var a = Attack(weight: 2f);
        Assert.AreEqual(2f, EnemyAttackSelector.SituationalWeight(a, Ctx(airborne: true, behind: true, harassed: true, heightDiff: 3f)), 1e-5f);
        Assert.AreEqual(0f, a.heightReach);
        Assert.AreEqual(0f, a.followUpChance);
        Assert.AreEqual(0f, a.feintChance);
        Assert.AreEqual(TeleportMode.BehindTarget, a.teleportMode);
        var phase = new EnemyPhase();
        Assert.AreEqual(1f, phase.recoveryMultiplier);
        Assert.AreEqual(0f, phase.chainChanceBonus);
    }

    [Test]
    public void SituationalWeight_MultipliesOnlyActiveFlags()
    {
        var a = Attack(weight: 2f);
        a.airborneWeight = 3f; a.aboveWeight = 0.5f; a.behindWeight = 4f; a.harassedWeight = 10f;

        Assert.AreEqual(2f, EnemyAttackSelector.SituationalWeight(a, Ctx()), 1e-5f);
        Assert.AreEqual(6f, EnemyAttackSelector.SituationalWeight(a, Ctx(airborne: true)), 1e-5f);
        Assert.AreEqual(8f, EnemyAttackSelector.SituationalWeight(a, Ctx(behind: true)), 1e-5f);
        Assert.AreEqual(20f, EnemyAttackSelector.SituationalWeight(a, Ctx(harassed: true)), 1e-5f);
        // above chỉ khi cao hơn AboveHeight
        Assert.AreEqual(2f, EnemyAttackSelector.SituationalWeight(a, Ctx(heightDiff: EnemyAttackContext.AboveHeight * 0.5f)), 1e-5f);
        Assert.AreEqual(1f, EnemyAttackSelector.SituationalWeight(a, Ctx(heightDiff: EnemyAttackContext.AboveHeight + 0.5f)), 1e-5f);
        Assert.AreEqual(24f, EnemyAttackSelector.SituationalWeight(a, Ctx(airborne: true, behind: true, heightDiff: 0.2f)), 1e-5f);
    }

    [Test]
    public void Choose_SituationShiftsPick()
    {
        var swing = Attack(weight: 1f);
        var antiAir = Attack(weight: 1f);
        antiAir.airborneWeight = 9f; // trên không: 1 vs 9
        var list = new List<EnemyAttackSO> { swing, antiAir };

        Assert.AreSame(swing, EnemyAttackSelector.Choose(list, Ctx(), null, 0.45f));
        Assert.AreSame(antiAir, EnemyAttackSelector.Choose(list, Ctx(airborne: true), null, 0.15f));
        Assert.AreSame(swing, EnemyAttackSelector.Choose(list, Ctx(airborne: true), null, 0.05f));
    }

    [Test]
    public void Choose_ZeroSituationalWeightExcludes()
    {
        var shockwave = Attack();
        shockwave.airborneWeight = 0f;
        var list = new List<EnemyAttackSO> { shockwave };
        Assert.IsNull(EnemyAttackSelector.Choose(list, Ctx(airborne: true), null, 0.5f));
        Assert.AreSame(shockwave, EnemyAttackSelector.Choose(list, Ctx(), null, 0.5f));
    }

    [Test]
    public void Choose_HeightFilter_OnlyHeightReachAttacksHitLedgeCamper()
    {
        var melee = Attack(maxRange: 14f);
        var meteor = Attack(maxRange: 14f);
        meteor.heightReach = 6f;
        var list = new List<EnemyAttackSO> { melee, meteor };

        // cùng tầm cao: cả 2
        Assert.AreSame(melee, EnemyAttackSelector.Choose(list, Ctx(heightDiff: 1f), null, 0f));
        // player đứng trên gờ cao 4u (> sameLevel 2): chỉ còn thiên thạch, kể cả khi lên kế hoạch
        Assert.AreSame(meteor, EnemyAttackSelector.Choose(list, Ctx(heightDiff: 4f), null, 0f));
        Assert.AreSame(meteor, EnemyAttackSelector.Choose(list, Ctx(dist: 20f, heightDiff: -4f), null, 0f, ignoreRange: true));
        // cao quá heightReach: không đòn nào
        Assert.IsNull(EnemyAttackSelector.Choose(list, Ctx(heightDiff: 7f), null, 0f));
        Assert.AreEqual(6f, EnemyAttackSelector.MaxHeightReach(list, 0), 1e-5f);
    }

    [Test]
    public void Choose_OldOverload_IgnoresHeight()
    {
        var melee = Attack();
        Assert.AreSame(melee, EnemyAttackSelector.Choose(new List<EnemyAttackSO> { melee }, 1f, 0, null, 0f));
        Assert.AreEqual(0f, EnemyAttackSelector.MaxHeightReach(new List<EnemyAttackSO> { melee }, 0));
        Assert.AreEqual(0f, EnemyAttackSelector.MaxHeightReach(null, 0));
    }

    // ---- đòn nối ----

    [Test]
    public void FollowUpChance_OnlyForChainingAttacks_AndClamped()
    {
        var plain = Attack();
        Assert.AreEqual(0f, EnemyAttackSelector.FollowUpChance(plain, 0.5f), "không khai báo nối: bonus phase không bật nối");

        var swing = Attack();
        swing.followUps = new[] { Attack() };
        Assert.AreEqual(0f, EnemyAttackSelector.FollowUpChance(swing, 0.5f), "followUpChance 0 = tắt");
        swing.followUpChance = 0.3f;
        Assert.AreEqual(0.3f, EnemyAttackSelector.FollowUpChance(swing, 0f), 1e-5f);
        Assert.AreEqual(0.55f, EnemyAttackSelector.FollowUpChance(swing, 0.25f), 1e-5f);
        Assert.AreEqual(1f, EnemyAttackSelector.FollowUpChance(swing, 0.9f), 1e-5f);

        swing.followUps = new EnemyAttackSO[0];
        Assert.AreEqual(0f, EnemyAttackSelector.FollowUpChance(swing, 0.25f));
    }

    [Test]
    public void ChooseFollowUp_RollRangeCooldownAndSituation()
    {
        var smash = Attack(maxRange: 2f);
        var charge = Attack(minRange: 3f, maxRange: 6f);
        var shock = Attack(maxRange: 3f);
        shock.behindWeight = 9f;
        var swing = Attack();
        swing.followUps = new[] { smash, charge, shock };

        Assert.IsNull(EnemyAttackSelector.ChooseFollowUp(swing, Ctx(), null, 0.3f, 0.3f, 0f), "gieo >= xác suất => không nối");
        Assert.AreSame(smash, EnemyAttackSelector.ChooseFollowUp(swing, Ctx(dist: 1f), null, 0.3f, 0.29f, 0f));
        Assert.AreSame(charge, EnemyAttackSelector.ChooseFollowUp(swing, Ctx(dist: 4f), null, 1f, 0f, 0f), "chỉ đòn trong tầm hiện tại");
        Assert.AreSame(shock, EnemyAttackSelector.ChooseFollowUp(swing, Ctx(dist: 1f), x => x != smash, 1f, 0f, 0f), "đòn còn cooldown bị bỏ");
        // player lách ra sau lưng: smash 1 vs shock 9
        Assert.AreSame(shock, EnemyAttackSelector.ChooseFollowUp(swing, Ctx(dist: 1f, behind: true), null, 1f, 0f, 0.2f));
        Assert.IsNull(EnemyAttackSelector.ChooseFollowUp(swing, Ctx(dist: 10f), null, 1f, 0f, 0f), "không ứng viên nào trong tầm");
        Assert.IsNull(EnemyAttackSelector.ChooseFollowUp(Attack(), Ctx(), null, 1f, 0f, 0f), "không có followUps");
    }

    // ---- phase + nhịp ----

    [Test]
    public void PhaseMultipliers()
    {
        var data = ScriptableObject.CreateInstance<EnemyDataSO>();
        created.Add(data);
        data.phases.Add(new EnemyPhase { healthFraction = 0.6f, tempoMultiplier = 0.85f, recoveryMultiplier = 0.85f, chainChanceBonus = 0.1f });
        data.phases.Add(new EnemyPhase { healthFraction = 0.3f, tempoMultiplier = 0.7f, recoveryMultiplier = 0.7f, chainChanceBonus = 0.25f });

        Assert.AreEqual(1f, data.TempoFor(0));
        Assert.AreEqual(1f, data.RecoveryFor(0));
        Assert.AreEqual(0f, data.ChainBonusFor(0));
        Assert.AreEqual(0.85f, data.RecoveryFor(1), 1e-5f);
        Assert.AreEqual(0.1f, data.ChainBonusFor(1), 1e-5f);
        Assert.AreEqual(0.7f, data.TempoFor(2), 1e-5f);
        Assert.AreEqual(0.7f, data.RecoveryFor(2), 1e-5f);
        Assert.AreEqual(0.25f, data.ChainBonusFor(2), 1e-5f);
        Assert.AreEqual(1f, data.RecoveryFor(5), "phase không khai báo => 1");
    }

    [Test]
    public void JitteredInterval_SpreadsAroundBase()
    {
        Assert.AreEqual(0.6f, EnemyAttackSelector.JitteredInterval(0.6f, 0f, 0.9f), 1e-5f, "jitter 0 = đều đặn");
        Assert.AreEqual(0.3f, EnemyAttackSelector.JitteredInterval(0.6f, 0.5f, 0f), 1e-5f);
        Assert.AreEqual(0.6f, EnemyAttackSelector.JitteredInterval(0.6f, 0.5f, 0.5f), 1e-5f);
        Assert.AreEqual(0.9f, EnemyAttackSelector.JitteredInterval(0.6f, 0.5f, 1f), 1e-5f);
        Assert.GreaterOrEqual(EnemyAttackSelector.JitteredInterval(0.6f, 1f, 0f), 0f);
    }

    // ---- điểm dịch chuyển ----

    private const float Inf = float.PositiveInfinity;

    [Test]
    public void Blink_Behind_GoesToOtherSideOfTarget()
    {
        // boss ở trái player (x 40 vs 45) => hiện ra bên phải player
        Assert.AreEqual(47.2f, EnemyBlink.ResolveX(TeleportMode.BehindTarget, 40f, 45f, 2.2f, -Inf, Inf, 1.2f, 0f), 1e-4f);
        Assert.AreEqual(42.8f, EnemyBlink.ResolveX(TeleportMode.BehindTarget, 50f, 45f, 2.2f, -Inf, Inf, 1.2f, 0f), 1e-4f);
    }

    [Test]
    public void Blink_Behind_ClampedByArena_FlipsToFrontWhenNoRoom()
    {
        // player sát tường phải (mép 51.5): sau lưng chỉ còn 0.5u < minGap => hiện ra phía trước
        float x = EnemyBlink.ResolveX(TeleportMode.BehindTarget, 45f, 51f, 2.2f, 43f, 51.5f, 1.2f, 0f);
        Assert.AreEqual(48.8f, x, 1e-4f);
        // còn đủ chỗ (>= minGap) thì vẫn sau lưng, kẹp trong mép
        x = EnemyBlink.ResolveX(TeleportMode.BehindTarget, 45f, 50f, 2.2f, 43f, 51.5f, 1.2f, 0f);
        Assert.AreEqual(51.5f, x, 1e-4f);
    }

    [Test]
    public void Blink_Away_PicksSideWithMoreRoom()
    {
        // không đấu trường: giữ phía đang đứng
        Assert.AreEqual(40f, EnemyBlink.ResolveX(TeleportMode.AwayFromTarget, 44f, 45f, 5f, -Inf, Inf, 1.2f, 0f), 1e-4f);
        // đấu trường 43..52, player 45, boss bên trái: trái chỉ còn 2u, phải 5u => sang phải
        Assert.AreEqual(50f, EnemyBlink.ResolveX(TeleportMode.AwayFromTarget, 44f, 45f, 5f, 43f, 52f, 1.2f, 0f), 1e-4f);
    }

    [Test]
    public void Blink_Random_StaysInArenaAndAwayFromTarget()
    {
        for (float r = 0f; r < 1f; r += 0.05f)
        {
            float x = EnemyBlink.ResolveX(TeleportMode.RandomInArena, 44f, 47f, 4f, 43f, 52f, 1.2f, r);
            Assert.That(x, Is.InRange(43f, 52f), "r=" + r);
            Assert.GreaterOrEqual(Mathf.Abs(x - 47f), 1.2f - 1e-4f, "r=" + r);
        }
        Assert.AreEqual(43f, EnemyBlink.ResolveX(TeleportMode.RandomInArena, 44f, 47f, 4f, 43f, 52f, 1.2f, 0f), 1e-4f);
        Assert.AreEqual(52f, EnemyBlink.ResolveX(TeleportMode.RandomInArena, 44f, 47f, 4f, 43f, 52f, 1.2f, 1f), 1e-3f);
    }

    [Test]
    public void Blink_NarrowArena_Centers()
    {
        Assert.AreEqual(45f, EnemyBlink.ResolveX(TeleportMode.BehindTarget, 44f, 45f, 2f, 46f, 44f, 1.2f, 0f), 1e-4f);
    }

    // ---- đếm đòn để phản ----

    [Test]
    public void HitCounter_TriggersOnThresholdWithinWindow()
    {
        var c = new EnemyHitCounter();
        Assert.IsFalse(c.Register(0f, 3, 1.5f, 6f));
        Assert.IsFalse(c.Register(0.5f, 3, 1.5f, 6f));
        Assert.IsTrue(c.Register(1f, 3, 1.5f, 6f));
        Assert.AreEqual(0, c.Count, "phản xong xoá đếm");
    }

    [Test]
    public void HitCounter_OldHitsExpire_AndCooldownBlocks()
    {
        var c = new EnemyHitCounter();
        c.Register(0f, 3, 1.5f, 6f);
        c.Register(0.2f, 3, 1.5f, 6f);
        Assert.IsFalse(c.Register(2f, 3, 1.5f, 6f), "2 đòn đầu đã quá window");
        Assert.IsFalse(c.Register(2.5f, 3, 1.5f, 6f));
        Assert.IsTrue(c.Register(3f, 3, 1.5f, 6f));
        // trong cooldown 6s: đủ đòn cũng không phản
        c.Register(4f, 3, 1.5f, 6f);
        c.Register(4.2f, 3, 1.5f, 6f);
        Assert.IsFalse(c.Register(4.4f, 3, 1.5f, 6f));
        Assert.IsTrue(c.Register(9.1f, 3, 1.5f, 6f) || c.Register(9.2f, 3, 1.5f, 6f) || c.Register(9.3f, 3, 1.5f, 6f));
    }

    [Test]
    public void HitCounter_CannotTrigger_KeepsCount_ThresholdZeroDisabled()
    {
        var c = new EnemyHitCounter();
        c.Register(0f, 2, 2f, 0f, canTrigger: false);
        Assert.IsFalse(c.Register(0.3f, 2, 2f, 0f, canTrigger: false));
        Assert.IsTrue(c.Register(0.6f, 2, 2f, 0f, canTrigger: true), "đếm giữ nguyên lúc chưa phản được");

        var off = new EnemyHitCounter();
        for (int i = 0; i < 10; i++) Assert.IsFalse(off.Register(i * 0.1f, 0, 2f, 0f));
    }
}
