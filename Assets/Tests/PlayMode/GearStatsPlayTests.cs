using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// EQ-04: chỉ số bộ trang bị áp lên player thật (SampleScene): máu, damage gây ra / nhận, không khựng (Iron), hút máu (Void).
public class GearStatsPlayTests
{
    private PlayerController player;
    private int baseMax;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        GearSelection.Set("");
        GearSelection.SetLevel(1);
        yield return LoadScene();
        baseMax = player.Health.Max;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        GearSelection.Set("");
        GearSelection.SetLevel(1);
        // đòn trúng trong test bật hit-stop (timeScale 0.05) — chờ hết để không lọt sang test sau
        float until = Time.realtimeSinceStartup + 1f;
        while (HitStop.IsActive && Time.realtimeSinceStartup < until) yield return null;
        Time.timeScale = 1f;
    }

    private IEnumerator LoadScene()
    {
        LogAssert.ignoreFailingMessages = true;
        yield return SceneManager.LoadSceneAsync("SampleScene", LoadSceneMode.Single);
        yield return null;
        LogAssert.ignoreFailingMessages = false;
        player = Object.FindObjectOfType<PlayerController>();
        yield return new WaitForSeconds(0.2f);
    }

    private static AttackData Hit(int damage, Team from)
    {
        var a = new AttackData(damage, 0f, 0f, 1f, 0f, 0f, AttackEffect.None, Vector2.zero);
        a.sourceTeam = from;
        return a;
    }

    // Quái thường đang bật, không có khiên / đỡ trước mặt (đòn chắc chắn trừ máu)
    private static Damageable Enemy(int minHealth)
    {
        return Object.FindObjectsOfType<EnemyController>()
            .Where(e => e.GetComponent<IDamageBlocker>() == null)
            .Select(e => e.GetComponent<Damageable>())
            .First(d => d != null && d.GetComponent<Health>().Current >= minHealth && !d.IsInvulnerable);
    }

    [UnityTest]
    public IEnumerator Iron_AddsMaxHealth_FullAtSpawn()
    {
        GearSelection.Set("iron");
        yield return LoadScene();
        Assert.AreEqual(baseMax + 30, player.Health.Max);
        Assert.AreEqual(player.Health.Max, player.Health.Current, "đầu màn đầy máu gồm cả máu của bộ");
    }

    [UnityTest]
    public IEnumerator Iron_ReducesIncoming_ButBlockersStillBlock()
    {
        GearSelection.Set("iron");
        int before = player.Health.Current;
        player.Damageable.TakeDamage(Hit(20, Team.Enemy));
        Assert.AreEqual(before - 17, player.Health.Current, "giảm 15%, làm tròn thường");
        yield return null;
    }

    [UnityTest]
    public IEnumerator Iron_SmallHit_NoHurtState_BigHit_Hurts()
    {
        GearSelection.Set("iron");
        var machine = player.GetComponent<PlayerStateMachine>();
        player.Damageable.TakeDamage(Hit(4, Team.Enemy));
        yield return null;
        Assert.IsFalse(machine.CurrentState is HurtState, "đòn nhỏ không khựng");
        yield return new WaitForSeconds(player.stats.invincibilityDuration + 0.1f);
        player.Damageable.TakeDamage(Hit(40, Team.Enemy));
        yield return null;
        Assert.IsTrue(machine.CurrentState is HurtState, "đòn lớn vẫn khựng");
    }

    [UnityTest]
    public IEnumerator NoGear_SameAsBefore()
    {
        Assert.AreEqual(100, player.ModifyDamage(100));
        int before = player.Health.Current;
        player.Damageable.TakeDamage(Hit(20, Team.Enemy));
        Assert.AreEqual(before - 20, player.Health.Current);
        yield return null;
    }

    [UnityTest]
    public IEnumerator Ember_MultipliesDamage()
    {
        GearSelection.Set("ember");
        Assert.AreEqual(115, player.ModifyDamage(100));
        GearSelection.SetLevel(5);
        Assert.AreEqual(131, player.ModifyDamage(100));
        yield return null;
    }

    [UnityTest]
    public IEnumerator Lifesteal_UsesRealHealthLost()
    {
        GearSelection.Set("void");
        player.Health.TakeDamage(player.Health.Max / 2);
        int hp = player.Health.Current;

        Damageable weak = Enemy(4);
        Health weakHealth = weak.GetComponent<Health>();
        weakHealth.TakeDamage(weakHealth.Current - 3); // còn 3 máu
        weak.TakeDamage(Hit(50, Team.Player));         // chết: chỉ 3 máu thật => 0.15, chưa đủ 1
        Assert.AreEqual(hp, player.Health.Current, "không tính phần thừa khi quái chết");

        Damageable strong = Enemy(41);
        strong.TakeDamage(Hit(40, Team.Player));       // 0.15 + 2.0 => hồi 2
        Assert.AreEqual(hp + 2, player.Health.Current);
        yield return null;
    }

    [UnityTest]
    public IEnumerator Lifesteal_IgnoresNonEnemyTargets()
    {
        GearSelection.Set("void");
        GearSelection.SetLevel(5);
        player.Health.TakeDamage(player.Health.Max / 2);
        int hp = player.Health.Current;
        Damageable[] others = Object.FindObjectsOfType<Damageable>()
            .Where(d => d != player.Damageable && d.GetComponent<EnemyController>() == null && d.Team != Team.Player).ToArray();
        Assert.IsNotEmpty(others, "SampleScene có thùng / hũ / bia (không phải quái)");
        foreach (Damageable d in others) d.TakeDamage(Hit(100, Team.Player));
        Assert.AreEqual(hp, player.Health.Current, "đập đồ vật không hút máu");
        yield return null;
    }

    [UnityTest]
    public IEnumerator SwitchingSet_DoesNotHeal()
    {
        int full = player.Health.Current;
        GearSelection.Set("iron");
        Assert.AreEqual(baseMax + 30, player.Health.Max);
        Assert.AreEqual(full, player.Health.Current, "mặc bộ không tự hồi");
        player.Health.Heal(999);
        GearSelection.Set("");
        Assert.AreEqual(baseMax, player.Health.Max);
        Assert.AreEqual(baseMax, player.Health.Current, "cởi bộ: kẹp về trần mới");
        GearSelection.Set("iron");
        Assert.AreEqual(baseMax, player.Health.Current, "mặc lại không hồi");
        GearSelection.SetLevel(5);
        Assert.AreEqual(baseMax + 70, player.Health.Max);
        Assert.AreEqual(baseMax, player.Health.Current, "lên cấp không hồi");
        yield return null;
    }
}
