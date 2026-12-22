using System.Collections;
using System.Linq;
using Kore.Utils.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// PL-01: FX có art nhưng chưa gắn (cháy / choáng / băng, bùng phase, cổng ra, loé đỡ đòn) + xác bỏ màu phase.
public class PolishFxPlayTests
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

    [TearDown]
    public void TearDown() => Time.timeScale = 1f;

    // quái tắt AI ở khoảng trống test (x 0–14): bẫy LevelContent không trúng
    private EnemyController PlaceEnemy(string prefix)
    {
        var enemy = Object.FindObjectsOfType<EnemyController>(true).First(e => e.name.StartsWith(prefix));
        Vector2 open = (Vector2)player.transform.position + new Vector2(3f, 0.5f);
        enemy.transform.position = open;
        enemy.gameObject.SetActive(true);
        enemy.enabled = false;
        enemy.Rigidbody.position = open;
        return enemy;
    }

    private static AttachedFx[] FxOn(Transform t) =>
        Object.FindObjectsOfType<AttachedFx>().Where(f => f.Target == t).ToArray();

    [Test]
    public void Registry_HasAllPolishFx()
    {
        var reg = Service.Get<PrefabRegistrySO>();
        Assert.IsNotNull(reg.phaseBurstFx);
        Assert.IsNotNull(reg.spawnFx);
        Assert.IsNotNull(reg.parryFx);
        Assert.IsNotNull(reg.burnFx);
        Assert.IsNotNull(reg.stunFx);
        Assert.IsNotNull(reg.freezeFx);
        Assert.IsNotNull(reg.portalFx);
    }

    [UnityTest]
    public IEnumerator StatusEffects_ShowLoopFx_WhileActive_ThenRelease()
    {
        var enemy = PlaceEnemy("MeleeEnemy");
        yield return null;
        var reg = Service.Get<PrefabRegistrySO>();
        var effects = new StatusEffect[] { enemy.GetComponent<BurnEffect>(), enemy.GetComponent<StunEffect>(), enemy.GetComponent<FreezeEffect>() };
        foreach (var effect in effects)
        {
            if (effect == null) continue;
            effect.Apply(0.4f);
            yield return null;
            var fx = FxOn(enemy.transform);
            Assert.AreEqual(1, fx.Length, effect.GetType().Name + ": 1 hình lặp bám theo quái");
            Assert.IsTrue(fx[0].GetComponent<SpriteRenderer>().enabled);
            Bounds body = enemy.BodyBounds;
            Assert.LessOrEqual(Mathf.Abs(fx[0].transform.position.x - body.center.x), 0.05f, "đặt giữa thân");
            effect.Apply(0.4f); // trúng lại => không sinh thêm hình
            yield return null;
            Assert.AreEqual(1, FxOn(enemy.transform).Length, effect.GetType().Name + ": làm mới không nhân đôi hình");
            // cháy chạy theo nhịp tick (1s) => chờ tới khi hiệu ứng thật sự tắt
            float until = Time.time + 3f;
            while (effect.IsActive && Time.time < until) yield return null;
            yield return null;
            Assert.IsFalse(effect.IsActive);
            Assert.AreEqual(0, FxOn(enemy.transform).Length, effect.GetType().Name + ": hết hiệu ứng => thu hình");
        }
        Assert.IsNotNull(effects[0], "MeleeEnemy có BurnEffect");
        Assert.IsNotNull(reg.burnFx);
    }

    [UnityTest]
    public IEnumerator StatusFx_ReleasedWhenOwnerDisabled()
    {
        var enemy = PlaceEnemy("MeleeEnemy");
        yield return null;
        enemy.GetComponent<StunEffect>().Apply(5f);
        yield return null;
        var fx = FxOn(enemy.transform).Single();
        enemy.gameObject.SetActive(false);
        yield return null;
        Assert.IsFalse(fx.gameObject.activeSelf, "quái về pool => hình lặp cũng thu");
    }

    [UnityTest]
    public IEnumerator Corpse_DropsPhaseTint()
    {
        var demon = PlaceEnemy("Demon");
        yield return null;
        var sr = demon.GetComponentInChildren<SpriteRenderer>();
        Color normal = sr.color;
        demon.EnterPhase(2); // phase 2 (enrage, máu < 30%) tô đỏ
        Assert.Greater(Mathf.Abs(sr.color.g - normal.g), 0.1f, "enrage của Demon đổi màu");
        demon.Damageable.TakeDamage(new AttackData(99999, 0f, 0f, 1f, 0f, 0f, AttackEffect.None, player.transform.position) { sourceTeam = Team.Player });
        Assert.IsFalse(demon.Health.IsAlive);
        yield return new WaitForSeconds(0.2f); // hết nháy trúng đòn
        // AI tắt trong test: gọi 1 nhịp Update như frame thường (Update trả màu sau nháy)
        typeof(EnemyController).GetMethod("Update", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(demon, null);
        Assert.AreEqual(normal.g, sr.color.g, 0.05f, "xác về màu gốc (bỏ màu enrage)");
        Assert.AreEqual(normal.b, sr.color.b, 0.05f);
    }

    [UnityTest]
    public IEnumerator PhaseChange_SpawnsBurst()
    {
        var demon = PlaceEnemy("Demon");
        demon.enabled = true;
        yield return null;
        int before = Object.FindObjectsOfType<HitFx>().Count(f => f.name.StartsWith("Fx_phase_burst"));
        demon.EnterPhase(0);
        var state = new EnemyPhaseChangeState(demon);
        state.Enter();
        int after = Object.FindObjectsOfType<HitFx>().Count(f => f.name.StartsWith("Fx_phase_burst"));
        Assert.AreEqual(before + 1, after, "đổi phase => bùng lửa dưới chân");
    }

    [UnityTest]
    public IEnumerator LevelExit_Unlocked_ShowsPortal_LockedHidesIt()
    {
        var go = new GameObject("TestExit", typeof(BoxCollider2D), typeof(SpriteRenderer));
        go.transform.position = player.transform.position + Vector3.right * 6f;
        var sr = go.GetComponent<SpriteRenderer>();
        sr.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0f), 2f); // 2u x 2u
        var exit = go.AddComponent<LevelExit>();
        exit.Init(null, null, sr, null); // không boss => mở luôn
        yield return null;
        Assert.IsTrue(exit.Unlocked);
        var portal = FxOn(go.transform);
        Assert.AreEqual(1, portal.Length, "cổng mở => xoáy");
        Assert.Greater(portal[0].GetComponent<SpriteRenderer>().sortingOrder, sr.sortingOrder, "xoáy vẽ đè lên cổng");
        exit.SetUnlocked(false);
        yield return null;
        Assert.AreEqual(0, FxOn(go.transform).Length, "khoá lại => thu xoáy");
        Object.Destroy(go);
    }

    [UnityTest]
    public IEnumerator Parry_SpawnsFlash_AndStunStars()
    {
        var enemy = PlaceEnemy("MeleeEnemy");
        Vector2 pos = player.Rigidbody.position + new Vector2(1.2f * player.FacingDirection, 0.3f);
        enemy.Rigidbody.position = pos; enemy.transform.position = pos;
        yield return null;
        player.Parry.NotePress(Time.time);
        int hp = player.Health.Current;
        player.Damageable.TakeDamage(new AttackData(10, 1f, 0f, 1f, 0f, 0f, AttackEffect.None, enemy.transform.position)
            { sourceTeam = Team.Enemy, parryable = true, attacker = enemy });
        Assert.AreEqual(hp, player.Health.Current, "đỡ được");
        Assert.AreEqual(1, Object.FindObjectsOfType<PopFx>().Length, "loé sáng đỡ đòn");
        Assert.AreEqual(1, FxOn(enemy.transform).Length, "quái choáng => vòng sao");
        yield return new WaitForSecondsRealtime(0.5f);
        Assert.AreEqual(0, Object.FindObjectsOfType<PopFx>().Length, "loé tự thu");
    }
}
