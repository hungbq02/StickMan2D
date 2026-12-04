using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Luồng combo của player chạy vật lý thật trên SampleScene (player đứng ở chỗ xuất phát, enemy tắt).
// Input giả: MoveInput (setter private), mốc bấm *PressedTime và forceAttackHeld (field private) qua reflection.
public class CombatFlowTests
{
    private PlayerController player;
    private PlayerStateMachine machine;
    private PlayerInputHandler input;
    private static readonly BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        // batchmode không có thiết bị input: OnScreenControl ném "Invalid user" lúc load (xem LadderClimbTests)
        LogAssert.ignoreFailingMessages = true;
        yield return SceneManager.LoadSceneAsync("SampleScene", LoadSceneMode.Single);
        yield return null;
        LogAssert.ignoreFailingMessages = false;
        foreach (var e in Object.FindObjectsOfType<EnemyController>()) e.gameObject.SetActive(false);
        player = Object.FindObjectOfType<PlayerController>();
        machine = player.GetComponent<PlayerStateMachine>();
        input = player.GetComponent<PlayerInputHandler>();
        player.WeaponManager.SetWeaponType(WeaponType.Fighter);
        // chỗ xuất phát x=0 sát tường Map/Wall (1) (layer Ground, từ y 0.47 lên) => dời ra khoảng trống x=4
        Vector2 open = new Vector2(4f, player.Rigidbody.position.y);
        player.Rigidbody.position = open; player.transform.position = open;
        yield return Hold(Vector2.zero, 0.6f); // rơi xuống đất
    }

    private void Move(Vector2 v) => typeof(PlayerInputHandler).GetProperty("MoveInput").GetSetMethod(true).Invoke(input, new object[] { v });
    private void Press(string field) => typeof(PlayerInputHandler).GetField(field, Priv).SetValue(input, Time.time);
    private void HoldAttack(bool held) => typeof(PlayerInputHandler).GetField("forceAttackHeld", Priv).SetValue(input, held);

    private IEnumerator Hold(Vector2 move, float seconds, System.Action perFrame = null)
    {
        for (float end = Time.time + seconds; Time.time < end;)
        {
            Move(move);
            yield return null;
            perFrame?.Invoke();
        }
    }

    [UnityTest]
    public IEnumerator HoldAttack_RunsFullCombo_ThenHeavy_ThenLoops()
    {
        Assert.IsTrue(player.GroundCheck.IsGrounded);
        var steps = new List<int>(); // -1 = đòn nặng
        HoldAttack(true);
        yield return Hold(Vector2.zero, 2.5f, () =>
        {
            int s = machine.CurrentState != player.States.Attack ? 0 : ((MeleeAttackHandler)player.MeleeHandler).IsSpecial ? -1 : player.MeleeHandler.CurrentStep;
            if (s != 0 && (steps.Count == 0 || steps[steps.Count - 1] != s)) steps.Add(s);
        });
        HoldAttack(false);
        string seq = string.Join(",", steps);
        StringAssert.StartsWith("1,2,3,-1", seq, "giữ nút phải ra đủ combo 1→2→3 rồi đòn nặng: " + seq);
        Assert.Contains(1, steps.GetRange(4, steps.Count - 4), "xong đòn nặng vẫn giữ thì đánh lại từ đòn 1: " + seq);
        yield return Hold(Vector2.zero, 0.8f);
        Assert.AreNotSame(player.States.Attack, machine.CurrentState, "thả nút thì dừng đánh");
    }

    [UnityTest]
    public IEnumerator AttackPressedDuringDash_IsStillBufferedWhenDashEnds()
    {
        Press("dashPressedTime");
        yield return null;
        yield return null;
        Assert.AreSame(player.States.Dash, machine.CurrentState);
        Press("attackPressedTime"); // bấm đánh ngay đầu dash (dash 0.15s, buffer đánh 0.18s)
        bool attacked = false;
        yield return Hold(Vector2.zero, 0.6f, () => attacked |= machine.CurrentState == player.States.Attack);
        Assert.IsTrue(attacked, "bấm đánh trong lúc dash phải ra đòn sau dash");
    }

    [UnityTest]
    public IEnumerator DashMidCombo_KeepsComboStep()
    {
        Press("attackPressedTime");
        yield return null;
        yield return null;
        float t0 = Time.time;
        while (player.MeleeHandler.TimeSinceHit < 0f && Time.time - t0 < 0.5f) yield return null;
        Assert.AreEqual(1, player.MeleeHandler.CurrentStep);
        Press("dashPressedTime");
        yield return Hold(Vector2.zero, 0.45f); // dash 0.15s + đứng chờ: quá cửa sổ combo thường (0.4s từ đầu đòn)
        Assert.AreNotSame(player.States.Attack, machine.CurrentState);
        Press("attackPressedTime");
        yield return null;
        yield return null;
        Assert.AreSame(player.States.Attack, machine.CurrentState);
        Assert.AreEqual(2, player.MeleeHandler.CurrentStep, "né giữa combo không mất bước");
    }

    [UnityTest]
    public IEnumerator AfterLaunch_AirAttack_IsAirCombo_UpToMaxSteps()
    {
        var weapon = player.WeaponAttackManager.GetWeaponData(WeaponType.Fighter);
        Vector2 start = player.Rigidbody.position + new Vector2(0f, 2.5f);
        player.Rigidbody.position = start; player.transform.position = start; player.Rigidbody.velocity = Vector2.zero;
        yield return Hold(Vector2.zero, 0.06f);
        Assert.IsFalse(player.GroundCheck.IsGrounded, "phải đang trên không");
        player.AirCombo.Open(Time.time, 2f); // như vừa hất tung trúng
        Press("attackPressedTime");
        HoldAttack(true);
        yield return null;
        yield return null;
        Assert.AreSame(player.States.AirAttack, machine.CurrentState);
        Assert.AreSame(weapon.airCombo.data, player.AnimationAttack.ActiveOverride, "chuỗi trên không dùng data riêng");
        int swings0 = player.AnimationAttack.SwingSerial;
        float y0 = player.Rigidbody.position.y;
        bool fell = false;
        int swingsAtFall = -1;
        float yAtFall = 0f;
        yield return Hold(Vector2.zero, 1.6f, () =>
        {
            if (fell || machine.CurrentState != player.States.Fall) return;
            fell = true;
            swingsAtFall = player.AnimationAttack.SwingSerial;
            yAtFall = player.Rigidbody.position.y;
        });
        HoldAttack(false);
        Assert.IsTrue(fell, "hết chuỗi thì rơi");
        Assert.AreEqual(player.stats.airComboMaxSteps, swingsAtFall - swings0, "giữ nút => đủ số đòn chuỗi");
        Assert.IsFalse(player.AirCombo.IsOpen(Time.time), "cửa sổ dùng 1 lần");
        Assert.Greater(yAtFall, y0 - 0.3f, "lơ lửng trong chuỗi, không rơi tự do");
    }

    [UnityTest]
    public IEnumerator JumpAfterHitFrame_CancelsRecovery()
    {
        Press("attackPressedTime");
        yield return null;
        yield return null;
        Assert.AreSame(player.States.Attack, machine.CurrentState);
        // chờ tới mốc trúng (event FighterAttack ở 0.05s của attack1) rồi bấm nhảy
        float t0 = Time.time;
        while (player.MeleeHandler.TimeSinceHit < 0f && Time.time - t0 < 0.5f) yield return null;
        Assert.GreaterOrEqual(player.MeleeHandler.TimeSinceHit, 0f, "phải tới mốc trúng");
        Press("jumpPressedTime");
        yield return null;
        yield return null;
        Assert.AreSame(player.States.Jump, machine.CurrentState, "nhảy huỷ phần thu đòn sau mốc trúng");
    }

    // Bật lại 1 enemy (đã tắt ở SetUp), tắt AI để đứng yên làm bia, đặt trước mặt player
    private Rigidbody2D PlaceDummy(float dx)
    {
        EnemyController enemy = null;
        foreach (var e in Object.FindObjectsOfType<EnemyController>(true))
            if (e.name.StartsWith("MeleeEnemy")) enemy = e;
        enemy.gameObject.SetActive(true);
        enemy.enabled = false;
        var rb = enemy.GetComponent<Rigidbody2D>();
        Vector2 pos = player.Rigidbody.position + new Vector2(dx, 0.3f);
        rb.position = pos;
        enemy.transform.position = pos;
        rb.velocity = Vector2.zero;
        return rb;
    }

    [UnityTest]
    public IEnumerator AttackDuringDash_IsDashAttack_WithOwnData()
    {
        var weapon = player.WeaponAttackManager.GetWeaponData(WeaponType.Fighter);
        float x0 = player.Rigidbody.position.x;
        Press("dashPressedTime");
        yield return null;
        yield return null;
        Assert.AreSame(player.States.Dash, machine.CurrentState);
        Press("attackPressedTime");
        yield return null;
        yield return null;
        Assert.AreSame(player.States.Attack, machine.CurrentState, "bấm đánh lúc dash => vào đòn ngay");
        Assert.AreSame(weapon.dashAttack.data, player.AnimationAttack.ActiveOverride, "đòn lướt dùng data riêng");
        Assert.AreEqual(weapon.dashAttack.clipStep, player.MeleeHandler.CurrentStep, "phát clip mượn");
        yield return Hold(Vector2.zero, 0.6f);
        Assert.IsNull(player.AnimationAttack.ActiveOverride, "rời đòn thì xoá data đè");
        Assert.Greater(player.Rigidbody.position.x - x0, 2f, "dash + đòn lướt phải đi xa");
    }

    [UnityTest]
    public IEnumerator UpAttack_LaunchesEnemy()
    {
        var dummy = PlaceDummy(0.9f);
        yield return Hold(Vector2.zero, 0.4f);
        float maxVy = 0f;
        Press("attackPressedTime");
        yield return Hold(Vector2.up, 0.5f, () => maxVy = Mathf.Max(maxVy, dummy.velocity.y));
        Assert.Greater(maxVy, 5f, "lên + đánh phải hất enemy lên");
    }

    [UnityTest]
    public IEnumerator DiveKick_HitsMidDive_ThenBounces()
    {
        // enemy đứng dưới đất phía trước-dưới; player nhảy lên cao rồi đá chéo trúng giữa quãng lao
        var dummy = PlaceDummy(2.6f);
        yield return Hold(Vector2.zero, 0.4f);
        Vector2 start = player.Rigidbody.position + new Vector2(0f, 1.6f);
        player.Rigidbody.position = start; player.transform.position = start; player.Rigidbody.velocity = Vector2.zero;
        yield return Hold(Vector2.zero, 0.06f); // chờ bước vật lý cập nhật IsGrounded
        Assert.IsFalse(player.GroundCheck.IsGrounded, "phải đang trên không");
        var dmg = dummy.GetComponent<Health>();
        int hp0 = dmg.Current;
        Press("attackPressedTime");
        bool bounced = false;
        yield return Hold(Vector2.zero, 0.6f, () => bounced |= machine.CurrentState == player.States.Fall && player.Rigidbody.velocity.y > 3f);
        Assert.Less(dmg.Current, hp0, "đá chéo phải trúng enemy (trước đây chỉ kiểm ở frame đầu)");
        Assert.IsTrue(bounced, "trúng thì bật lên");
    }

    [UnityTest]
    public IEnumerator DownAttackInAir_Slams_AndImpactHitsNearbyEnemy()
    {
        var dummy = PlaceDummy(1.0f);
        yield return Hold(Vector2.zero, 0.4f);
        Vector2 start = player.Rigidbody.position + new Vector2(0f, 3f);
        player.Rigidbody.position = start; player.transform.position = start; player.Rigidbody.velocity = Vector2.zero;
        yield return Hold(Vector2.zero, 0.06f); // chờ bước vật lý cập nhật IsGrounded
        Assert.IsFalse(player.GroundCheck.IsGrounded, "phải đang trên không");
        var hp = dummy.GetComponent<Health>();
        int hp0 = hp.Current;
        float maxVy = 0f;
        Move(Vector2.down);
        Press("attackPressedTime");
        yield return null;
        yield return null;
        Assert.AreSame(player.States.AirAttack, machine.CurrentState);
        Assert.AreSame(player.WeaponAttackManager.GetWeaponData(WeaponType.Fighter).slam.data, player.AnimationAttack.ActiveOverride, "xuống + đánh = đập");
        yield return Hold(Vector2.zero, 0.6f, () => maxVy = Mathf.Max(maxVy, dummy.velocity.y));
        Assert.IsTrue(player.GroundCheck.IsGrounded, "đập phải chạm đất");
        Assert.Less(hp.Current, hp0, "sóng chấn trúng enemy đứng cạnh");
        Assert.Greater(maxVy, 3f, "sóng chấn hất nhẹ");
    }

    // ---- vừa đi vừa đánh (cận chiến) ----
    private SpriteRenderer BodyRenderer => player.MeleeWalk.GetComponent<SpriteRenderer>();
    private SpriteRenderer OverlayRenderer => player.MeleeWalk.GetComponentsInChildren<SpriteRenderer>(true).First(r => r.gameObject != player.MeleeWalk.gameObject);

    [UnityTest]
    public IEnumerator FighterAttackWhileMoving_WalksAtSharedSpeed_WithArmsOverlay()
    {
        float x0 = player.Rigidbody.position.x;
        HoldAttack(true);
        bool walked = false; float speed = 0f; string seen = "";
        yield return Hold(new Vector2(1f, 0f), 0.35f, () =>
        {
            if (machine.CurrentState != player.States.Attack || !player.MeleeWalk.IsWalking) return;
            walked = true;
            speed = player.Rigidbody.velocity.x;
            seen = BodyRenderer.sprite.name + "/" + (OverlayRenderer.enabled ? OverlayRenderer.sprite.name : "-");
        });
        HoldAttack(false);
        Assert.IsTrue(walked, "đánh + giữ D-pad phải bước");
        Assert.AreEqual(player.stats.moveSpeed * player.stats.attackMoveSpeedRatio, speed, 0.05f, "tốc độ chung mọi vũ khí");
        Assert.Greater(player.Rigidbody.position.x, x0 + 0.3f);
        StringAssert.StartsWith("bow_walkbody_", seen.Split('/')[0], "thân = thân đi bộ không tay");
        StringAssert.StartsWith("melee_ovl_fighter_combo_", seen.Split('/')[1], "lớp tay theo frame combo đang phát");
    }

    [UnityTest]
    public IEnumerator KickFrames_DoNotWalk_ShowFullFrame()
    {
        HoldAttack(true);
        bool kickSeen = false, slid = false;
        yield return Hold(new Vector2(1f, 0f), 1.2f, () =>
        {
            string n = BodyRenderer.sprite.name;
            if (n == "fighter_combo_0069" || n == "fighter_combo_0070")
            {
                kickSeen = true;
                slid |= OverlayRenderer.enabled;
            }
        });
        HoldAttack(false);
        Assert.IsTrue(kickSeen, "combo giữ nút phải tới đòn đá");
        Assert.IsFalse(slid, "frame đá hiện nguyên frame, không có lớp tay chồng");
    }

    [UnityTest]
    public IEnumerator SwordHitWhileWalkingAttack_NoStaleOverlay()
    {
        player.WeaponManager.SetWeaponType(WeaponType.Sword);
        HoldAttack(true);
        yield return Hold(new Vector2(1f, 0f), 0.2f);
        var hit = new AttackData(5, 3f, 0f, 1f, 0f, 0f, AttackEffect.None, player.Rigidbody.position + Vector2.right);
        hit.sourceTeam = Team.Enemy;
        player.Damageable.TakeDamage(hit);
        bool bad = false, desync = false; string log = "";
        yield return Hold(new Vector2(1f, 0f), 0.8f, () =>
        {
            log += BodyRenderer.sprite.name + "/" + (OverlayRenderer.enabled ? OverlayRenderer.sprite.name : "-") + " ";
            bad |= OverlayRenderer.enabled && !BodyRenderer.sprite.name.StartsWith("bow_walkbody_");
            desync |= OverlayRenderer.sprite != null && OverlayRenderer.enabled != BodyRenderer.enabled;
        });
        HoldAttack(false);
        Assert.IsFalse(bad, "lớp tay + kiếm chỉ hiện trên thân đi bộ: " + log);
        Assert.IsFalse(desync, "nhấp nháy cùng thân: " + log);
    }
}
