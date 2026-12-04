using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Đỡ đòn (CB-20) + bộ đếm combo (CB-21) trên SampleScene thật.
public class ParryComboPlayTests
{
    private PlayerController player;
    private EnemyController enemy;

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
        yield return new WaitForSeconds(0.5f);
        foreach (var e in Object.FindObjectsOfType<EnemyController>(true))
            if (e.name.StartsWith("MeleeEnemy")) enemy = e;
        enemy.gameObject.SetActive(true);
        enemy.enabled = false; // đứng yên làm bia
        Vector2 pos = player.Rigidbody.position + new Vector2(1.2f * player.FacingDirection, 0.3f);
        enemy.GetComponent<Rigidbody2D>().position = pos;
        enemy.transform.position = pos;
    }

    [TearDown]
    public void TearDown() => Time.timeScale = 1f;

    private AttackData EnemyStrike(int dmg = 10)
    {
        var a = new AttackData(dmg, 1f, 0f, 1f, 0f, 0f, AttackEffect.None, enemy.transform.position)
            { sourceTeam = Team.Enemy, parryable = true, attacker = enemy };
        return a;
    }

    [UnityTest]
    public IEnumerator TimedTap_ParriesMeleeStrike_StunsEnemy()
    {
        Assert.IsNotNull(player.Parry, "PlayerController tự gắn PlayerParry");
        int hp = player.Health.Current;
        player.Parry.NotePress(Time.time);
        player.Damageable.TakeDamage(EnemyStrike());
        Assert.AreEqual(hp, player.Health.Current, "đỡ => không mất máu");
        Assert.AreEqual(1, player.Parry.ParryCount);
        Assert.IsTrue(enemy.GetComponent<StunEffect>().IsStunned, "quái bị choáng");
        yield return new WaitForSecondsRealtime(0.4f); // qua hit-stop + i-frame ngắn

        player.Damageable.TakeDamage(EnemyStrike()); // không chạm => trúng
        Assert.Less(player.Health.Current, hp);
    }

    [UnityTest]
    public IEnumerator NoParry_ForProjectiles_OrWithBow()
    {
        int hp = player.Health.Current;
        player.Parry.NotePress(Time.time);
        var shot = EnemyStrike();
        shot.parryable = false; // đạn / vùng nguy hiểm
        player.Damageable.TakeDamage(shot);
        Assert.Less(player.Health.Current, hp, "đạn không đỡ được");
        yield return new WaitForSeconds(player.stats.invincibilityDuration + 0.1f);

        hp = player.Health.Current;
        player.WeaponManager.SetWeaponType(WeaponType.Bow);
        player.Parry.NotePress(Time.time + 5f); // sau khoá
        player.Damageable.TakeDamage(EnemyStrike());
        Assert.Less(player.Health.Current, hp, "cầm cung không đỡ");
    }

    [UnityTest]
    public IEnumerator ComboHud_CountsHits_RewardsAtTen_BreaksWhenHurt()
    {
        var hud = Object.FindObjectOfType<ComboHUD>(true);
        Assert.IsNotNull(hud, "PlayerHUD dựng ComboHUD");
        enemy.Health.SetMaxHealth(10000);
        int coins = player.Coins.Count;
        for (int i = 0; i < 10; i++)
        {
            var hit = new AttackData(1, 0f, 0f, 1f, 0f, 0f, AttackEffect.None, player.transform.position) { sourceTeam = Team.Player };
            enemy.Damageable.TakeDamage(hit);
        }
        Assert.AreEqual(10, hud.Tracker.Count);
        Assert.AreEqual(coins + 1, player.Coins.Count, "mốc 10 => +1 xu");
        yield return null;
        player.Damageable.TakeDamage(new AttackData(5, 0f, 0f, 1f, 0f, 0f, AttackEffect.None, enemy.transform.position) { sourceTeam = Team.Enemy });
        Assert.AreEqual(0, hud.Tracker.Count, "player trúng đòn => đứt combo");
    }
}
