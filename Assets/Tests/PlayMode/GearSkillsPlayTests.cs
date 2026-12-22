using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// EQ-08: kỹ năng bộ cấp 5 trên player thật (SampleScene).
public class GearSkillsPlayTests
{
    private PlayerController player;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        GearSelection.Set("");
        GearSelection.SetLevel(1);
        LogAssert.ignoreFailingMessages = true;
        yield return SceneManager.LoadSceneAsync("SampleScene", LoadSceneMode.Single);
        yield return null;
        LogAssert.ignoreFailingMessages = false;
        player = Object.FindObjectOfType<PlayerController>();
        yield return new WaitForSeconds(0.2f);
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        GearSelection.Set("");
        GearSelection.SetLevel(1);
        float until = Time.realtimeSinceStartup + 1f;
        while (HitStop.IsActive && Time.realtimeSinceStartup < until) yield return null;
        Time.timeScale = 1f;
    }

    private static AttackData Hit(int damage, Team from, AttackEffect effect = AttackEffect.None, float effectDuration = 0f)
    {
        var a = new AttackData(damage, 0f, 0f, 1f, 0f, effectDuration, effect, Vector2.zero);
        a.sourceTeam = from;
        return a;
    }

    // Quái thường đặt ở các x cho trước trong khoảng trống test, khoá đứng yên. Luôn là bản sao mới của prefab MeleeEnemy
    // (không tinh anh, không phase, đầy máu): quái có sẵn trong SampleScene khác nhau mỗi lần (thứ tự FindObjectsOfType,
    // tinh anh tung ngẫu nhiên => thân to hơn, Lính tự nổ nổ khi chết, đã bị bẫy LevelContent chạy theo Time.time đánh trước)
    // => test bị lắc theo độ dài suite. Quái của scene tắt hết để không lọt vào vùng lan lửa.
    private EnemyController[] Enemies(params float[] xs)
    {
        foreach (var e in Object.FindObjectsOfType<EnemyController>()) e.gameObject.SetActive(false);
        var prefab = LevelRegistrySO.Load().Find("MeleeEnemy").prefab;
        var list = new EnemyController[xs.Length];
        for (int i = 0; i < xs.Length; i++)
        {
            list[i] = Object.Instantiate(prefab).GetComponent<EnemyController>();
            Assert.IsFalse(list[i].IsElite, "bản sao prefab không tinh anh");
            Assert.IsNotNull(list[i].GetComponent<BurnEffect>());
            Place(list[i], xs[i]);
        }
        return list;
    }

    private static void Place(EnemyController e, float x)
    {
        var rb = e.GetComponent<Rigidbody2D>();
        Vector2 at = new Vector2(x, 0f);
        if (rb != null) { rb.position = at; rb.velocity = Vector2.zero; rb.constraints = RigidbodyConstraints2D.FreezeAll; }
        e.transform.position = at;
    }

    private EnemyController[] TwoEnemies() => Enemies(7f, 8.2f);

    [UnityTest]
    public IEnumerator IronWard_BlocksOneHit_Every12s_ResetsOnRespawn()
    {
        GearSelection.Set("iron");
        GearSelection.SetLevel(4);
        int hp = player.Health.Current;
        player.Damageable.TakeDamage(Hit(20, Team.Enemy));
        Assert.Less(player.Health.Current, hp, "cấp 4: chưa có khiên");
        yield return new WaitForSeconds(player.stats.invincibilityDuration + 0.1f);

        GearSelection.SetLevel(5);
        player.Skills.ResetWard();
        Assert.IsTrue(player.Skills.WardReady);
        yield return null;
        var ring = player.GetComponentsInChildren<SpriteRenderer>(true).FirstOrDefault(r => r.name == "IronWardRing");
        Assert.IsNotNull(ring);
        Assert.IsTrue(ring.enabled, "vòng sáng khi sẵn sàng");

        hp = player.Health.Current;
        player.Damageable.TakeDamage(Hit(20, Team.Enemy));
        Assert.AreEqual(hp, player.Health.Current, "khiên chặn hết đòn");
        Assert.IsFalse(player.Skills.WardReady, "hồi 12s");
        yield return null;
        Assert.IsFalse(ring.enabled);
        player.Damageable.TakeDamage(Hit(20, Team.Enemy));
        Assert.Less(player.Health.Current, hp, "đang hồi: đòn tiếp trúng");

        player.Respawn();
        Assert.IsTrue(player.Skills.WardReady, "hồi sinh => sẵn sàng");
    }

    [UnityTest]
    public IEnumerator EmberSpread_KillingBurnHit_SpreadsBurnToNeighbour_NoChain()
    {
        GearSelection.Set("ember");
        GearSelection.SetLevel(5);
        EnemyController[] pair = Enemies(7f, 8.2f, 10f, -30f); // C cách A 3u (ngoài 2u), cách B 1.8u; D để xa
        yield return new WaitForFixedUpdate();
        Health a = pair[0].GetComponent<Health>();
        BurnEffect bBurn = pair[1].GetComponent<BurnEffect>();
        BurnEffect cBurn = pair[2].GetComponent<BurnEffect>();
        Assert.IsFalse(bBurn.IsActive);
        a.TakeDamage(a.Current - 1);
        pair[0].GetComponent<Damageable>().TakeDamage(Hit(10, Team.Player, AttackEffect.Burn, 2f));
        Assert.IsFalse(a.IsAlive);
        Assert.IsTrue(bBurn.IsActive, "đòn kết liễu mang Burn => lan sang quái cạnh");
        Assert.IsFalse(cBurn.IsActive, "ngoài 2u: không lan");

        // lửa lan không lan tiếp: B chết vì tick của lửa lan => C (cạnh B) không bị cháy
        Health b = pair[1].GetComponent<Health>();
        b.TakeDamage(b.Current - 1);
        float until = Time.time + 2.5f;
        while (b.IsAlive && Time.time < until) yield return null;
        Assert.IsFalse(b.IsAlive, "tick cháy hạ B");
        Assert.IsFalse(cBurn.IsActive, "không lan dây chuyền");

        // quái đang cháy THẬT chết vì tick => lan
        Health c = pair[2].GetComponent<Health>();
        EnemyController d = pair[3];
        Place(d, 11.2f);
        yield return new WaitForFixedUpdate();
        cBurn.Apply(3f);
        c.TakeDamage(c.Current - 1);
        until = Time.time + 2.5f;
        while (c.IsAlive && Time.time < until) yield return null;
        Assert.IsFalse(c.IsAlive);
        Assert.IsTrue(d.GetComponent<BurnEffect>().IsActive, "chết vì tick cháy thật => lan");
    }

    [UnityTest]
    public IEnumerator EmberSpread_NeedsLevelFive()
    {
        GearSelection.Set("ember");
        GearSelection.SetLevel(4);
        EnemyController[] pair = TwoEnemies();
        yield return new WaitForFixedUpdate();
        Health a = pair[0].GetComponent<Health>();
        a.TakeDamage(a.Current - 1);
        pair[0].GetComponent<Damageable>().TakeDamage(Hit(10, Team.Player, AttackEffect.Burn, 2f));
        Assert.IsFalse(pair[1].GetComponent<BurnEffect>().IsActive);
    }

    [UnityTest]
    public IEnumerator VoidReap_CritKill_Heals5_NonCritDoesNot()
    {
        GearSelection.Set("void");
        GearSelection.SetLevel(5);
        EnemyController[] pair = TwoEnemies();
        yield return new WaitForFixedUpdate();
        player.Health.TakeDamage(player.Health.Max / 2);
        float lifesteal = GearSelection.Bonus.Lifesteal;

        Health a = pair[0].GetComponent<Health>();
        a.TakeDamage(a.Current - 1);
        int hp = player.Health.Current;
        pair[0].GetComponent<Damageable>().TakeDamage(Hit(10, Team.Player)); // không chí mạng
        int afterNormal = player.Health.Current;
        Assert.AreEqual(hp + (int)(1 * lifesteal), afterNormal, "không chí mạng: chỉ hút máu");

        Health b = pair[1].GetComponent<Health>();
        b.TakeDamage(b.Current - 1);
        AttackData crit = Hit(10, Team.Player);
        crit.isCritical = true;
        pair[1].GetComponent<Damageable>().TakeDamage(crit);
        Assert.AreEqual(afterNormal + GearSkills.ReapHeal, player.Health.Current, "chí mạng hạ gục => +5 (hút máu 1 máu thật < 1)");
    }
}
