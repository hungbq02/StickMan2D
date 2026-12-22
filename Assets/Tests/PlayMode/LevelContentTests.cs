using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Nội dung màn (LV): bẫy, vật phá được, đền checkpoint, bia + cổng, enemy đặc biệt / tinh anh — trên SampleScene thật.
public class LevelContentTests
{
    private PlayerController player;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        LogAssert.ignoreFailingMessages = true;
        yield return SceneManager.LoadSceneAsync("SampleScene", LoadSceneMode.Single);
        yield return null;
        LogAssert.ignoreFailingMessages = false;
        player = Object.FindObjectOfType<PlayerController>();
        foreach (var e in Object.FindObjectsOfType<EnemyController>()) e.gameObject.SetActive(false);
    }

    private static T Find<T>() where T : Component => Object.FindObjectsOfType<T>(true).First();

    private void Teleport(Vector2 p)
    {
        player.Rigidbody.position = p; player.transform.position = p; player.Rigidbody.velocity = Vector2.zero;
    }

    private static AttackData Hit(int dmg, Vector2 from, Team team, bool projectile = false)
    {
        var a = new AttackData(dmg, 1f, 0f, 1f, 0f, 0f, AttackEffect.None, from) { sourceTeam = team, projectile = projectile };
        return a;
    }

    // FIX-16 (bot chơi thử): chết giữa lúc state khác đang chạy => state cũ đổi sang Fall đè DeadState, không bao giờ hồi sinh
    [UnityTest]
    public IEnumerator Death_DuringStaleStateUpdate_StillRespawns()
    {
        var machine = player.GetComponent<PlayerStateMachine>();
        Teleport(player.Rigidbody.position + Vector2.up * 3f); // đang trên không
        yield return null;
        player.Damageable.TakeDamage(Hit(9999, (Vector2)player.transform.position + Vector2.right, Team.Neutral));
        Assert.AreSame(player.States.Dead, machine.CurrentState);
        player.States.Idle.Update(); // phần còn lại của state cũ chạy sau khi đã chết
        Assert.AreSame(player.States.Dead, machine.CurrentState, "state cũ không được ghi đè DeadState");
        yield return new WaitForSeconds(player.stats.respawnDelay + 0.5f);
        Assert.IsFalse(player.IsDead, "hồi sinh sau respawnDelay");
    }

    [UnityTest]
    public IEnumerator SpikeTrap_HurtsPlayerWhenUp()
    {
        var spike = Find<SpikeTrap>();
        int hp = player.Health.Current;
        Teleport((Vector2)spike.transform.position + Vector2.up * 0.6f);
        float end = Time.time + 3.5f;
        while (Time.time < end && player.Health.Current == hp) yield return null;
        Assert.Less(player.Health.Current, hp, "gai trồi phải gây damage");
    }

    [UnityTest]
    public IEnumerator Crate_BreaksAndDisappears()
    {
        var crate = Object.FindObjectsOfType<Breakable>().First(b => b.name.StartsWith("Crate"));
        crate.GetComponent<Damageable>().TakeDamage(Hit(50, (Vector2)crate.transform.position + Vector2.left, Team.Player));
        yield return null;
        Assert.IsFalse(crate.gameObject.activeSelf, "thùng hết máu phải vỡ");
    }

    [UnityTest]
    public IEnumerator Shrine_SetsSpawnPointAndHeals()
    {
        var shrine = Find<CheckpointShrine>();
        player.Damageable.TakeDamage(Hit(40, (Vector2)player.transform.position + Vector2.right, Team.Enemy));
        yield return new WaitForSeconds(1f);
        int hp = player.Health.Current;
        Teleport((Vector2)shrine.transform.position + Vector2.up * 0.8f);
        yield return new WaitForSeconds(0.3f);
        Assert.IsTrue(shrine.IsActive);
        Assert.Greater(player.Health.Current, hp, "đền hồi máu");
        var spawn = (Vector2)typeof(PlayerController).GetField("spawnPoint", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(player);
        // không gán respawnPoint => trên chân đền 1.35 (pivot player), không kẹt trong đất
        Assert.Less(Vector2.Distance(spawn, (Vector2)shrine.transform.position + Vector2.up * 1.35f), 0.1f, "điểm hồi sinh = chân đền + pivot player");
    }

    [UnityTest]
    public IEnumerator BowTarget_OnlyArrowsOpenTheGate()
    {
        var target = Find<BowTarget>();
        var gate = Find<Gate>();
        target.TakeDamage(Hit(10, target.transform.position, Team.Player));
        yield return new WaitForSeconds(0.2f);
        Assert.IsFalse(target.Triggered, "đòn cận chiến không kích hoạt bia");
        target.TakeDamage(Hit(10, target.transform.position, Team.Player, projectile: true));
        yield return new WaitForSeconds(1.2f);
        Assert.IsTrue(gate.IsOpen, "mũi tên trúng bia => cổng mở");
    }

    [UnityTest]
    public IEnumerator Shieldbearer_BlocksFront_ChargedArrowPierces()
    {
        var shield = Object.FindObjectsOfType<EnemyController>(true).First(e => e.name.StartsWith("Shieldbearer"));
        shield.gameObject.SetActive(true);
        yield return null;
        shield.Suspended = true;
        var dmg = shield.GetComponent<Damageable>();
        int hp = shield.Health.Current;
        Vector2 front = (Vector2)shield.transform.position + Vector2.right * shield.FacingDirection;
        dmg.TakeDamage(Hit(10, front, Team.Player));
        Assert.AreEqual(hp, shield.Health.Current, "khiên chặn đòn phía trước");
        dmg.TakeDamage(Hit(24, front, Team.Player, projectile: true));
        Assert.Less(shield.Health.Current, hp, "mũi tên kéo đầy xuyên khiên");
    }

    [UnityTest]
    public IEnumerator EliteEnemy_HasMoreHealth()
    {
        var grunt = Object.FindObjectsOfType<EnemyController>(true).First(e => e.name.StartsWith("MeleeEnemy"));
        typeof(EnemyController).GetField("forceElite", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(grunt, true);
        grunt.gameObject.SetActive(true);
        yield return null;
        Assert.IsTrue(grunt.IsElite);
        Assert.AreEqual(Mathf.RoundToInt(50 * 2.5f), grunt.Health.Max, "máu tinh anh = 2.5 lần");
    }

    [UnityTest]
    public IEnumerator Exploder_DeathBlastHurtsNearbyEnemy()
    {
        var all = Object.FindObjectsOfType<EnemyController>(true);
        var boom = all.First(e => e.name.StartsWith("Exploder"));
        var victim = all.First(e => e.name.StartsWith("MeleeEnemy"));
        boom.gameObject.SetActive(true); victim.gameObject.SetActive(true);
        yield return null;
        boom.Suspended = true; victim.Suspended = true;
        victim.transform.position = boom.transform.position + Vector3.right * 1f;
        victim.Rigidbody.position = victim.transform.position;
        Physics2D.SyncTransforms();
        int hp = victim.Health.Current;
        boom.Health.TakeDamage(boom.Health.Current); // chết => nổ
        yield return null;
        Assert.Less(victim.Health.Current, hp, "nổ trúng cả enemy cạnh bên");
    }

    [UnityTest]
    public IEnumerator Spider_HangsThenDropsWhenHit()
    {
        var spider = Object.FindObjectsOfType<EnemyController>(true).First(e => e.name.StartsWith("Spider"));
        // treo ở khoảng trống test (x 0–14), ngoài tầm thả của player: trong LevelContent rìu / gai / tháp tên
        // (chạy theo Time.time) có thể trúng nhện ngay frame bật => rơi sớm, test chập chờn theo độ dài cả bộ test
        spider.transform.position = player.transform.position + new Vector3(4f, 3f, 0f);
        spider.gameObject.SetActive(true);
        yield return null;
        yield return null;
        Assert.IsTrue(spider.Suspended, "nhện treo: AI tạm dừng");
        Assert.AreEqual(RigidbodyType2D.Kinematic, spider.Rigidbody.bodyType);
        var sr = spider.GetComponent<SpriteRenderer>();
        var col = spider.GetComponent<Collider2D>();
        Assert.IsTrue(sr.flipY, "treo lộn ngược");
        Assert.Less(Mathf.Abs(sr.bounds.center.y - col.bounds.center.y), 0.3f, "collider khớp hình lật");
        float visualY = sr.bounds.center.y;
        spider.GetComponent<Damageable>().TakeDamage(Hit(1, (Vector2)spider.transform.position + Vector2.left, Team.Player));
        yield return null;
        Assert.IsFalse(spider.Suspended, "bị đánh lúc treo => rơi xuống, AI chạy lại");
        Assert.AreEqual(RigidbodyType2D.Dynamic, spider.Rigidbody.bodyType);
        Assert.IsFalse(sr.flipY, "rơi thì đứng thẳng lại");
        Assert.Less(Mathf.Abs(sr.bounds.center.y - visualY), 0.35f, "bỏ lật không làm hình nhảy chỗ");
    }

    [UnityTest]
    public IEnumerator HealthPickup_GoesToPouch_ThenPotionButtonHeals()
    {
        var registry = Kore.Utils.Core.Service.Get<PrefabRegistrySO>();
        Assert.IsNotNull(registry.healthPickup);
        Assert.IsNotNull(Object.FindObjectOfType<PotionButton>(), "HUD dựng nút bình máu");
        player.Damageable.TakeDamage(Hit(40, (Vector2)player.transform.position + Vector2.right, Team.Enemy));
        yield return new WaitForSeconds(1f);
        int hp = player.Health.Current;
        Assert.Less(hp, player.Health.Max);

        var pickup = ObjectPool.Spawn(registry.healthPickup, player.transform.position, Quaternion.identity);
        yield return new WaitForSeconds(0.5f);
        Assert.IsFalse(pickup.gameObject.activeSelf, "chạm bình => nhặt");
        Assert.AreEqual(1, player.Potions.Count, "bình vào túi");
        Assert.AreEqual(hp, player.Health.Current, "nhặt không hồi máu ngay");

        Assert.IsTrue(player.TryUsePotion());
        Assert.Greater(player.Health.Current, hp, "uống bình hồi máu");
        Assert.AreEqual(0, player.Potions.Count);
        Assert.IsFalse(player.TryUsePotion(), "hết bình");
    }
}
