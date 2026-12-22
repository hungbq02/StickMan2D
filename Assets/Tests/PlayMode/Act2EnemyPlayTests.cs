using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Quái Act II (EN-20 bay + lao bổ, EN-21 khiên hộ vệ, EN-22 độn thổ) — chạy trên bản sao MeleeEnemy của SampleScene
// với EnemyDataSO / EnemyAttackSO tạo lúc chạy (chưa cần art / prefab mới), đặt ở khoảng trống test (x 0–14) cạnh player.
public class Act2EnemyPlayTests
{
    private static readonly BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;
    private PlayerController player;
    private readonly List<Object> created = new List<Object>();
    private readonly List<GameObject> spawned = new List<GameObject>();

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
    public void TearDown()
    {
        // bản sao quái trước (còn tham chiếu data), rồi mới tới data
        foreach (var go in spawned)
            if (go != null) Object.DestroyImmediate(go);
        spawned.Clear();
        foreach (var o in created)
            if (o != null) Object.Destroy(o);
        created.Clear();
    }

    // ---- dựng dữ liệu ----

    private EnemyDataSO Data(params EnemyAttackSO[] attacks)
    {
        var d = ScriptableObject.CreateInstance<EnemyDataSO>();
        d.detectRange = 12f;
        d.loseRange = 15f;
        d.maxHeightDifference = 6f;
        d.attacks = new List<EnemyAttackSO>(attacks);
        created.Add(d);
        return d;
    }

    private EnemyDataSO Passive()
    {
        var d = Data();
        d.detectRange = 0f; // không thấy player => đi tuần tại chỗ
        return d;
    }

    private AttackDataSO Damage(int dmg, float knockback = 2f, float launchUp = 0f)
    {
        var a = ScriptableObject.CreateInstance<AttackDataSO>();
        a.damage = dmg;
        a.knockbackForce = knockback;
        a.criticalMultiplier = 1f;
        a.launchUp = launchUp;
        created.Add(a);
        return a;
    }

    private EnemyAttackSO Attack()
    {
        var a = ScriptableObject.CreateInstance<EnemyAttackSO>();
        a.telegraphPoseFrame = -1;
        a.minRange = 0f;
        a.maxRange = 99f;
        a.heightReach = 6f;
        created.Add(a);
        return a;
    }

    // Bản sao MeleeEnemy (chưa bật) gán data riêng, thêm component (trước Awake) rồi bật ở `offset` so với player
    private EnemyController Spawn(EnemyDataSO data, Vector2 offset, System.Action<GameObject> setup = null)
    {
        var proto = Object.FindObjectsOfType<EnemyController>(true).First(e => e.name.StartsWith("MeleeEnemy") && !e.name.Contains("Clone"));
        proto.gameObject.SetActive(false);
        Vector2 at = (Vector2)player.transform.position + offset;
        GameObject go = Object.Instantiate(proto.gameObject, at, Quaternion.identity);
        spawned.Add(go);
        var enemy = go.GetComponent<EnemyController>();
        typeof(EnemyController).GetField("data", Priv).SetValue(enemy, data);
        typeof(EnemyController).GetField("eliteChance", Priv).SetValue(enemy, 0f);
        typeof(EnemyController).GetField("forceElite", Priv).SetValue(enemy, false);
        setup?.Invoke(go);
        go.SetActive(true);
        return enemy;
    }

    private static AttackData Hit(int dmg, Vector2 from, Team team) =>
        new AttackData(dmg, 0f, 0f, 1f, 0f, 0f, AttackEffect.None, from) { sourceTeam = team };

    private static IEnumerator WaitUntil(System.Func<bool> condition, float timeout)
    {
        float end = Time.time + timeout;
        while (Time.time < end && !condition()) yield return null;
    }

    // ---- EN-20 bay ----

    [UnityTest]
    public IEnumerator GroundEnemy_KeepsGravity()
    {
        var enemy = Object.FindObjectsOfType<EnemyController>(true).First(e => e.name.StartsWith("MeleeEnemy"));
        float gravity = enemy.Rigidbody.gravityScale;
        Assert.IsFalse(enemy.IsFlying);
        enemy.gameObject.SetActive(true);
        yield return null;
        Assert.AreEqual(gravity, enemy.Rigidbody.gravityScale, 1e-5f, "quái đất giữ trọng lực của prefab");
        Assert.Greater(enemy.Rigidbody.gravityScale, 0f);
    }

    [UnityTest]
    public IEnumerator Flying_HoversAboveAndBesideTarget()
    {
        var data = Data();
        data.flying = true;
        var enemy = Spawn(data, new Vector2(6f, 1f));
        yield return null;
        Assert.AreEqual(0f, enemy.Rigidbody.gravityScale, "quái bay không trọng lực");
        yield return new WaitForSeconds(3f);
        Vector2 p = enemy.transform.position, t = player.transform.position;
        Assert.AreSame(enemy.Chase, enemy.CurrentState, "thấy player => đuổi");
        Assert.AreEqual(t.y + data.hoverHeight, p.y, 0.6f, "lơ lửng cao hơn mục tiêu hoverHeight (± nhấp nhô)");
        float dx = Mathf.Abs(p.x - t.x);
        Assert.GreaterOrEqual(dx, data.hoverMinDistance - 0.4f);
        Assert.LessOrEqual(dx, data.hoverMaxDistance + 0.4f);
    }

    [UnityTest]
    public IEnumerator Flying_DiveHitsPlayer_ThenRisesBack()
    {
        var dive = Attack();
        dive.telegraphTime = 0.3f;
        dive.movement = EnemyAttackMovement.Dive;
        dive.moveSpeed = 12f;
        dive.moveStart = 0f;
        dive.moveEnd = 0.6f;
        dive.activeDuration = 0.7f;
        dive.hitTimes = new float[0];
        dive.recoveryTime = 0.6f;
        dive.cooldown = 30f;
        dive.maxRange = 6f;
        dive.damage = Damage(10);
        var data = Data(dive);
        data.flying = true;
        // chỗ player đứng lúc load có khối tường treo ngay trên đầu (x -0.5..1.2, từ y 0.47) chặn đường lao (đúng luật:
        // lao bổ dừng khi chạm tường) => đưa player ra giữa khoảng trống test, chờ chạm đất rồi mới thả quái
        Vector2 open = new Vector2(7f, player.transform.position.y + 0.5f);
        player.Rigidbody.position = open; player.transform.position = open; player.Rigidbody.velocity = Vector2.zero;
        yield return new WaitForSeconds(0.8f);
        int hp = player.Health.Current;
        int hits = 0;
        player.Damageable.OnDamaged += (_, __) => hits++;
        var enemy = Spawn(data, new Vector2(3f, 2.5f));
        yield return WaitUntil(() => player.Health.Current < hp, 3f);
        Assert.Less(player.Health.Current, hp, "lao bổ chạm trúng player");
        yield return new WaitForSeconds(1.6f);
        Assert.AreEqual(1, hits, "trúng 1 lần / đòn");
        Assert.Greater(enemy.transform.position.y, player.transform.position.y + 1.2f, "hồi sức xong bay lên lại");
    }

    [UnityTest]
    public IEnumerator Flying_CorpseFalls()
    {
        var data = Data();
        data.flying = true;
        var enemy = Spawn(data, new Vector2(3f, 3f));
        yield return new WaitForSeconds(0.5f);
        float y0 = enemy.transform.position.y;
        enemy.Damageable.TakeDamage(Hit(9999, player.transform.position, Team.Player));
        Assert.AreSame(enemy.Dead, enemy.CurrentState);
        yield return new WaitForSeconds(0.6f);
        Assert.Less(enemy.transform.position.y, y0 - 1f, "chết trên không => xác rơi xuống");
    }

    // ---- EN-21 hộ vệ ----

    private EnemyAttackSO WardAttack()
    {
        var w = Attack();
        w.ward = true;
        return w;
    }

    [UnityTest]
    public IEnumerator Ward_ShieldsNearestAlly_UntilCasterIsHit()
    {
        var ward = WardAttack();
        var caster = Spawn(Passive(), new Vector2(4f, 0.5f), go => go.AddComponent<EnemyWardCaster>());
        var ally = Spawn(Passive(), new Vector2(6f, 0.5f));
        yield return null;
        caster.Suspended = ally.Suspended = true;
        var wc = caster.GetComponent<EnemyWardCaster>();

        Assert.IsTrue(caster.IsOffCooldown(ward), "có đồng minh => dùng được đòn ward");
        caster.ExecuteHit(ward, 0);
        Assert.AreSame(ally, wc.Warded);
        Assert.IsTrue(WardShield.IsWarded(ally.Damageable));
        Assert.IsFalse(caster.IsOffCooldown(ward), "đang giữ khiên => không dựng thêm");

        bool blocked = false;
        ally.Damageable.OnBlocked += _ => blocked = true;
        int hp = ally.Health.Current;
        ally.Damageable.TakeDamage(Hit(10, (Vector2)ally.transform.position + Vector2.left, Team.Player));
        Assert.AreEqual(hp, ally.Health.Current, "khiên chặn mọi damage");
        Assert.IsTrue(blocked, "đòn bị chặn => OnBlocked");

        caster.Damageable.TakeDamage(Hit(1, (Vector2)caster.transform.position + Vector2.left, Team.Player));
        Assert.IsNull(wc.Warded, "pháp sư trúng đòn => khiên tan");
        Assert.IsFalse(WardShield.IsWarded(ally.Damageable));
        ally.Damageable.TakeDamage(Hit(10, (Vector2)ally.transform.position + Vector2.left, Team.Player));
        Assert.Less(ally.Health.Current, hp, "hết khiên => trúng đòn");
    }

    [UnityTest]
    public IEnumerator Ward_NotUsable_WithoutValidAlly()
    {
        var ward = WardAttack();
        var caster = Spawn(Passive(), new Vector2(4f, 0.5f), go => go.AddComponent<EnemyWardCaster>());
        var otherCaster = Spawn(Passive(), new Vector2(6f, 0.5f), go => go.AddComponent<EnemyWardCaster>());
        yield return null;
        caster.Suspended = otherCaster.Suspended = true;
        Assert.IsFalse(caster.IsOffCooldown(ward), "pháp sư khác không được che");
        Assert.IsNull(caster.GetComponent<EnemyWardCaster>().FindTarget());

        var far = Spawn(Passive(), new Vector2(4f + 9f, 0.5f)); // ngoài tầm 6u
        yield return null;
        far.Suspended = true;
        Assert.IsFalse(caster.IsOffCooldown(ward), "đồng minh ngoài tầm");
        var plain = Attack();
        Assert.IsTrue(caster.IsOffCooldown(plain), "đòn không phải ward không bị chặn");
    }

    [UnityTest]
    public IEnumerator Ward_ExpiresAfterDuration()
    {
        var ward = WardAttack();
        var caster = Spawn(Passive(), new Vector2(4f, 0.5f), go =>
        {
            var wc = go.AddComponent<EnemyWardCaster>();
            typeof(EnemyWardCaster).GetField("duration", Priv).SetValue(wc, 0.3f);
        });
        var ally = Spawn(Passive(), new Vector2(6f, 0.5f));
        yield return null;
        caster.Suspended = ally.Suspended = true;
        caster.ExecuteHit(ward, 0);
        Assert.IsTrue(WardShield.IsWarded(ally.Damageable));
        yield return new WaitForSeconds(0.5f);
        Assert.IsFalse(WardShield.IsWarded(ally.Damageable), "hết duration => khiên tan");
    }

    // ---- EN-22 độn thổ ----

    private EnemyAttackSO BurrowAttack()
    {
        var b = Attack();
        b.telegraphTime = 0.1f;
        b.movement = EnemyAttackMovement.Burrow;
        b.attackAnim = "burrow";
        b.burrowSinkTime = 0.3f;
        b.moveSpeed = 5f;
        b.burrowMaxTime = 2.5f;
        b.burrowWarnTime = 0.4f;
        b.burrowArriveDistance = 0.3f;
        b.emergeAnim = "emerge";
        b.hitTimes = new[] { 0.05f };
        b.activeDuration = 0.3f;
        b.recoveryTime = 0.5f;
        b.cooldown = 30f;
        b.lowAttack = true;
        b.damage = Damage(14, 2f, 8f);
        return b;
    }

    private static bool[] RendererStates(EnemyController e) =>
        e.GetComponentsInChildren<SpriteRenderer>(true).Select(r => r.enabled).ToArray();

    [UnityTest]
    public IEnumerator Burrow_HidesTravelsUnderTarget_EmergesAndHits()
    {
        var burrow = BurrowAttack();
        var enemy = Spawn(Passive(), new Vector2(5f, 0.5f));
        yield return new WaitForSeconds(0.6f); // rơi xuống đất (bò ngầm cần đất dưới chân)
        bool[] shown = RendererStates(enemy);
        var body = enemy.GetComponent<Collider2D>();
        int hp = player.Health.Current;
        enemy.StartAttack(burrow);

        yield return WaitUntil(() => enemy.Hidden, 1.5f);
        Assert.IsTrue(enemy.Hidden, "chui xuống đất");
        Assert.IsFalse(body.enabled, "không va chạm thân (hitbox / mũi tên không thấy)");
        Assert.IsTrue(RendererStates(enemy).All(on => !on), "ẩn hình");
        Assert.AreEqual(RigidbodyType2D.Kinematic, enemy.Rigidbody.bodyType, "không rơi khi tắt collider");
        Assert.IsFalse(Physics2D.OverlapCircleAll(enemy.transform.position + Vector3.up * 0.9f, 0.6f).Contains(body));

        yield return WaitUntil(() => !enemy.Hidden, 4f);
        Assert.IsFalse(enemy.Hidden, "trồi lên");
        Assert.LessOrEqual(Mathf.Abs(enemy.transform.position.x - player.transform.position.x), 1f, "trồi lên dưới chân mục tiêu");
        Assert.IsTrue(body.enabled);
        CollectionAssert.AreEqual(shown, RendererStates(enemy), "hiện lại đúng như cũ");
        Assert.AreEqual(RigidbodyType2D.Dynamic, enemy.Rigidbody.bodyType);

        yield return WaitUntil(() => player.Health.Current < hp, 1f);
        Assert.Less(player.Health.Current, hp, "trồi lên trúng player");
    }

    [UnityTest]
    public IEnumerator Burrow_Interrupted_RestoresBody()
    {
        var burrow = BurrowAttack();
        var enemy = Spawn(Passive(), new Vector2(5f, 0.5f));
        yield return new WaitForSeconds(0.6f);
        bool[] shown = RendererStates(enemy);
        var body = enemy.GetComponent<Collider2D>();

        // choáng giữa lúc dưới đất => Hurt, hiện lại
        enemy.StartAttack(burrow);
        yield return WaitUntil(() => enemy.Hidden, 1.5f);
        Assert.IsTrue(enemy.Hidden);
        enemy.GetComponent<StunEffect>().Apply(0.3f);
        yield return null;
        yield return null;
        Assert.IsFalse(enemy.Hidden, "choáng => huỷ độn thổ");
        Assert.IsTrue(body.enabled);
        CollectionAssert.AreEqual(shown, RendererStates(enemy));
        Assert.AreEqual(RigidbodyType2D.Dynamic, enemy.Rigidbody.bodyType);

        // tắt / về pool giữa lúc dưới đất
        yield return new WaitForSeconds(0.5f);
        enemy.StartAttack(burrow);
        yield return WaitUntil(() => enemy.Hidden, 1.5f);
        Assert.IsTrue(enemy.Hidden);
        enemy.gameObject.SetActive(false);
        Assert.IsFalse(enemy.Hidden, "tắt => huỷ độn thổ");
        Assert.IsTrue(body.enabled);
        CollectionAssert.AreEqual(shown, RendererStates(enemy));
        Assert.AreEqual(RigidbodyType2D.Dynamic, enemy.Rigidbody.bodyType);
    }
}
