using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Cung chạy vật lý thật trên SampleScene (enemy tắt): chạm = mũi yếu cầu vồng, giữ đầy = mũi thẳng cắm tường,
// kéo dây trên không rơi chậm, chạm đất vẫn giữ lực. Input giả qua reflection như CombatFlowTests.
public class BowFlowTests
{
    private PlayerController player;
    private PlayerStateMachine machine;
    private PlayerInputHandler input;
    private static readonly BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        LogAssert.ignoreFailingMessages = true; // OnScreenControl "Invalid user" trong batchmode (xem LadderClimbTests)
        yield return SceneManager.LoadSceneAsync("SampleScene", LoadSceneMode.Single);
        yield return null;
        LogAssert.ignoreFailingMessages = false;
        foreach (var e in Object.FindObjectsOfType<EnemyController>()) e.gameObject.SetActive(false);
        player = Object.FindObjectOfType<PlayerController>();
        machine = player.GetComponent<PlayerStateMachine>();
        input = player.GetComponent<PlayerInputHandler>();
        player.WeaponManager.SetWeaponType(WeaponType.Bow);
        Vector2 open = new Vector2(4f, player.Rigidbody.position.y); // x=0 sát tường Map/Wall (1)
        player.Rigidbody.position = open; player.transform.position = open;
        yield return Hold(Vector2.zero, 0.6f);
    }

    [TearDown]
    public void TearDown()
    {
        if (input != null)
        {
            HoldAttack(false);
            AimDrag(null);
        }
    }

    private void Move(Vector2 v) => typeof(PlayerInputHandler).GetProperty("MoveInput").GetSetMethod(true).Invoke(input, new object[] { v });
    private void Press(string field) => typeof(PlayerInputHandler).GetField(field, Priv).SetValue(input, Time.time);
    private void HoldAttack(bool held) => typeof(PlayerInputHandler).GetField("forceAttackHeld", Priv).SetValue(input, held);
    private void AimDrag(Vector2? drag)
    {
        typeof(PlayerInputHandler).GetField("forceAimDragActive", Priv).SetValue(input, drag.HasValue);
        typeof(PlayerInputHandler).GetField("forcedAimDrag", Priv).SetValue(input, drag ?? Vector2.zero);
    }

    private IEnumerator Hold(Vector2 move, float seconds, System.Action perFrame = null)
    {
        for (float end = Time.time + seconds; Time.time < end;)
        {
            Move(move);
            yield return null;
            perFrame?.Invoke();
        }
    }

    private static Arrow[] Arrows() => Object.FindObjectsOfType<Arrow>().Where(a => a.isActiveAndEnabled).ToArray();

    [UnityTest]
    public IEnumerator Tap_FiresWeakArrowThatArcsDown()
    {
        Press("attackPressedTime"); // chạm rồi thả ngay
        yield return null;
        yield return null;
        Arrow[] arrows = Arrows();
        Assert.AreEqual(1, arrows.Length, "chạm nút phải bắn ngay 1 mũi");
        float y0 = arrows[0].transform.position.y;
        yield return Hold(Vector2.zero, 0.25f);
        Assert.Less(arrows[0].transform.position.y, y0 - 0.2f, "mũi bắn nhanh rơi theo cầu vồng");
    }

    [UnityTest]
    public IEnumerator HoldFullDraw_ThenRelease_FiresStraightArrow()
    {
        HoldAttack(true);
        yield return Hold(Vector2.zero, 0.75f);
        Assert.AreSame(player.States.Attack, machine.CurrentState);
        Assert.IsTrue(player.BowHandler.IsDrawing);
        Assert.AreEqual(1f, player.BowHandler.Charge, 1e-4f);
        Assert.AreEqual(0, Arrows().Length, "đang giữ dây chưa bắn");
        Assert.AreEqual(0f, player.Rigidbody.velocity.x, 0.05f, "kéo dây trên đất thì đứng yên");

        HoldAttack(false);
        yield return null;
        yield return null;
        Arrow[] arrows = Arrows();
        Assert.AreEqual(1, arrows.Length);
        float y0 = arrows[0].transform.position.y;
        float x0 = arrows[0].transform.position.x;
        yield return Hold(Vector2.zero, 0.15f);
        Assert.AreEqual(y0, arrows[0].transform.position.y, 0.01f, "mũi kéo đầy bay thẳng");
        Assert.Greater(arrows[0].transform.position.x, x0 + 2f, "bay nhanh về hướng mặt");
        yield return Hold(Vector2.zero, 0.4f);
        Assert.AreNotSame(player.States.Attack, machine.CurrentState, "bắn xong rời đòn");
    }

    [UnityTest]
    public IEnumerator FullArrow_SticksInWall_AsOneWayStep()
    {
        // Quay mặt về tường x=0 trong lúc kéo dây (trái = quay người), bắn đầy dây
        HoldAttack(true);
        yield return Hold(new Vector2(-1f, 0f), 0.75f);
        Assert.AreEqual(-1, player.FacingDirection, "trái lúc kéo dây phải quay người");
        Assert.AreSame(player.States.Attack, machine.CurrentState, "giữ dây thì không bị hướng di chuyển huỷ đòn");
        HoldAttack(false);
        yield return Hold(Vector2.zero, 0.5f);
        Arrow stuck = Arrows().FirstOrDefault(a => a.IsStuck);
        Assert.IsNotNull(stuck, "mũi kéo đầy phải cắm vào tường");
        Collider2D step = stuck.GetComponentsInChildren<Collider2D>().FirstOrDefault(c => c.enabled && c.gameObject.layer == 8);
        Assert.IsNotNull(step, "mũi cắm bật bậc đứng layer Ground");
        Assert.IsNotNull(step.GetComponent<PlatformEffector2D>());
    }

    [UnityTest]
    public IEnumerator AirDraw_SlowsFall_LandingKeepsCharge()
    {
        Press("jumpPressedTime");
        yield return Hold(Vector2.zero, 0.3f);
        Assert.IsFalse(player.GroundCheck.IsGrounded);
        Press("attackPressedTime");
        HoldAttack(true);
        yield return null;
        yield return null;
        Assert.AreSame(player.States.AirAttack, machine.CurrentState);
        float minVy = 0f;
        yield return Hold(Vector2.zero, 0.5f, () => minVy = Mathf.Min(minVy, player.Rigidbody.velocity.y));
        Assert.GreaterOrEqual(minVy, -player.WeaponAttackManager.GetWeaponData(WeaponType.Bow).bow.airHangFallSpeed - 0.3f, "kéo dây trên không rơi chậm");
        // hết thời gian rơi chậm => rơi xuống đất, vẫn giữ dây => AttackState kéo tiếp
        yield return Hold(Vector2.zero, 2f, () => { });
        Assert.IsTrue(player.GroundCheck.IsGrounded);
        Assert.AreSame(player.States.Attack, machine.CurrentState, "chạm đất lúc còn kéo dây vào AttackState");
        Assert.IsTrue(player.BowHandler.IsDrawing);
        Assert.AreEqual(1f, player.BowHandler.Charge, 1e-4f, "giữ nguyên lực đã kéo");
        HoldAttack(false);
        yield return null;
        yield return null;
        Assert.AreEqual(1, Arrows().Length);
    }

    [UnityTest]
    public IEnumerator DragOnAttackButton_AimsTheShot()
    {
        AimDrag(new Vector2(-120f, 120f)); // rê lên-trái 45° => quay mặt trái, bắn chéo lên
        HoldAttack(true);
        yield return Hold(Vector2.zero, 0.75f);
        Assert.AreEqual(-1, player.FacingDirection, "rê sang trái phải quay người");
        Assert.AreEqual(45f, player.BowHandler.AimAngle, 0.5f);
        yield return null; // LateUpdate của BowPoseRenderer đã chạy
        string shown = player.BowPose.GetComponent<SpriteRenderer>().sprite.name;
        Assert.AreEqual("bow_aim_g_135_d3", shown, "hình = tư thế 45°, kéo đầy (frame cuối)");
        HoldAttack(false);
        yield return null;
        yield return null;
        Arrow arrow = Arrows().Single();
        Vector2 p0 = arrow.transform.position;
        yield return Hold(Vector2.zero, 0.08f);
        Vector2 d = (Vector2)arrow.transform.position - p0;
        Assert.AreEqual(135f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, 3f, "mũi đầy dây bay đúng hướng rê (lên-trái)");
    }

    // Trên máy: nhấc ngón khỏi nút đánh => AimDragButton xoá Drag ngay (EventSystem), còn OnScreenButton xếp event nhả
    // vào hàng đợi => AttackHeld tắt muộn hơn (cùng frame hoặc frame sau). Mũi tên vẫn phải bay theo góc vừa rê.
    [UnityTest]
    public IEnumerator DragThenLiftFinger_SameFrame_KeepsTheAim() => DragThenLiftFinger(0);

    [UnityTest]
    public IEnumerator DragThenLiftFinger_DragClearedFrameBeforeRelease_KeepsTheAim() => DragThenLiftFinger(1);

    private IEnumerator DragThenLiftFinger(int framesBeforeRelease)
    {
        AimDrag(new Vector2(120f, 120f)); // rê lên-phải 45°
        HoldAttack(true);
        yield return Hold(Vector2.zero, 0.75f);
        Assert.AreEqual(1, player.FacingDirection);
        Assert.AreEqual(45f, player.BowHandler.AimAngle, 0.5f, "tiền đề: đang ngắm 45°");
        AimDrag(null); // nhấc ngón: hết rê
        for (int i = 0; i < framesBeforeRelease; i++) yield return null;
        HoldAttack(false);
        yield return null;
        yield return null;
        Arrow arrow = Arrows().Single();
        Vector2 p0 = arrow.transform.position;
        yield return Hold(Vector2.zero, 0.08f);
        Vector2 d = (Vector2)arrow.transform.position - p0;
        Assert.AreEqual(45f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, 3f, "nhấc ngón bắn đúng góc vừa rê, không về ngang");
    }

    [UnityTest]
    public IEnumerator ArrowStartsAtTheBowHandOfTheAimPose()
    {
        AimDrag(new Vector2(100f, 100f));
        HoldAttack(true);
        yield return Hold(Vector2.zero, 0.3f);
        Vector2 expected = player.AnimationAttack.ArrowOrigin(false, player.BowHandler.AimAngle);
        BowPoseSet.Stance stance = player.BowPose.Poses.ground;
        Assert.IsTrue(stance.IsValid, "BowPoseSet trên đất đủ frame");
        Vector2 shoulder = player.BowPose.transform.TransformPoint(stance.shoulder);
        Assert.AreEqual(stance.armLength + 0.1f, Vector2.Distance(shoulder, expected), 0.02f, "điểm xuất phát = vai + tay theo hướng ngắm");
        HoldAttack(false);
        yield return null;
        yield return null;
        Arrow arrow = Arrows().Single();
        Assert.Less(Vector2.Distance(expected, arrow.transform.position), 0.6f, "mũi tên ra ở tay cầm cung");
    }

    [UnityTest]
    public IEnumerator AimAssist_BendsTheShotTowardANearbyEnemy()
    {
        EnemyController enemy = Resources.FindObjectsOfTypeAll<EnemyController>().First(e => e.gameObject.scene.IsValid());
        enemy.gameObject.SetActive(true);
        enemy.enabled = false; // đứng yên làm bia
        var body = enemy.GetComponent<Rigidbody2D>();
        if (body != null) body.bodyType = RigidbodyType2D.Kinematic;
        // đặt sao cho tâm collider bia cao hơn điểm xuất phát mũi ngang ~4° (trong cone 6°, WP-07)
        Collider2D col = enemy.GetComponent<Collider2D>();
        Vector2 offset = (Vector2)col.bounds.center - (Vector2)enemy.transform.position;
        Vector2 want = player.AnimationAttack.ArrowOrigin(false, 0f) + new Vector2(6.5f, 0.45f);
        Vector2 spot = want - offset;
        if (body != null) body.position = spot;
        enemy.transform.position = spot;
        Physics2D.SyncTransforms();
        yield return null;

        HoldAttack(true); // không rê, không D-pad => ngắm ngang; bia lệch vài độ => nắn về bia
        yield return Hold(Vector2.zero, 0.75f);
        Assert.IsNotNull(player.BowHandler.AimTarget, "bia trong ±6° phải được khoá");
        Vector2 origin = player.AnimationAttack.ArrowOrigin(false, player.BowHandler.AimAngle);
        Vector2 to = (Vector2)player.BowHandler.AimTarget.bounds.center - origin;
        Assert.AreEqual(Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg, player.BowHandler.AimAngle, 1.5f, "đầy dây bay thẳng => góc = hướng tới bia");
        Assert.AreNotEqual(0f, player.BowHandler.AimAngle);
        HoldAttack(false);
        yield return null;
    }

    [UnityTest]
    public IEnumerator WalkWhileDrawing_MovesSlowly_WithWalkBodyAndBowOverlay()
    {
        float x0 = player.Rigidbody.position.x;
        HoldAttack(true);
        yield return Hold(new Vector2(1f, 0f), 0.6f);
        Assert.AreSame(player.States.Attack, machine.CurrentState, "đi lúc kéo dây không huỷ đòn");
        Assert.IsTrue(player.BowHandler.IsDrawing);
        float speed = player.Rigidbody.velocity.x;
        float expected = player.stats.moveSpeed * player.stats.attackMoveSpeedRatio;
        Assert.AreEqual(expected, speed, 0.05f, "đi chậm = moveSpeed × attackMoveSpeedRatio (chung mọi vũ khí)");
        Assert.Greater(player.Rigidbody.position.x, x0 + 0.5f);
        Assert.IsTrue(player.BowPose.IsWalking);
        yield return null;
        StringAssert.StartsWith("bow_walkbody_", player.BowPose.GetComponent<SpriteRenderer>().sprite.name, "thân = frame đi bộ không tay");
        var overlay = player.BowPose.GetComponentsInChildren<SpriteRenderer>().First(r => r.gameObject != player.BowPose.gameObject);
        Assert.IsTrue(overlay.enabled);
        StringAssert.StartsWith("bow_ovl_", overlay.sprite.name, "lớp tay + cung theo góc");
        Vector2 expectOrigin = player.AnimationAttack.ArrowOrigin(false, player.BowHandler.AimAngle);
        Assert.Less(Vector2.Distance(overlay.transform.position, expectOrigin), 0.8f, "lớp tay đặt ở vai, gần điểm xuất phát");
        HoldAttack(false);
        yield return null;
        yield return null;
        Assert.AreEqual(1, Arrows().Length, "đi vẫn bắn được");
    }

    [UnityTest]
    public IEnumerator DragAimBack_WhileWalkingForward_WalksBackwards()
    {
        AimDrag(new Vector2(-120f, 20f)); // ngắm sang trái
        HoldAttack(true);
        yield return Hold(new Vector2(1f, 0f), 0.5f); // đi sang phải
        Assert.AreEqual(-1, player.FacingDirection, "mặt theo hướng ngắm");
        Assert.Greater(player.Rigidbody.velocity.x, 0.5f, "vẫn đi sang phải (lùi)");
        Assert.IsTrue(player.BowPose.IsWalking);
        HoldAttack(false);
        yield return null;
    }

    [UnityTest]
    public IEnumerator HitWhileWalkingAndDrawing_ShowsOnlyOneBow()
    {
        HoldAttack(true);
        yield return Hold(new Vector2(1f, 0f), 0.4f);
        Assert.IsTrue(player.BowPose.IsWalking, "tiền đề: đang đi + kéo dây");
        var overlay = player.BowPose.GetComponentsInChildren<SpriteRenderer>(true).First(r => r.gameObject != player.BowPose.gameObject);
        var body = player.BowPose.GetComponent<SpriteRenderer>();

        var hit = new AttackData(5, 3f, 0f, 1f, 0f, 0f, AttackEffect.None, player.Rigidbody.position + Vector2.right);
        hit.sourceTeam = Team.Enemy;
        player.Damageable.TakeDamage(hit);
        string log = "";
        bool bad = false, desync = false;
        yield return Hold(new Vector2(1f, 0f), 0.6f, () =>
        {
            log += machine.CurrentState.GetType().Name + ":" + body.sprite.name + (body.enabled ? "" : "(ẩn)") + "/" + (overlay.enabled ? overlay.sprite.name : (overlay.sprite != null ? "(ẩn)" : "-")) + " ";
            // thứ mắt thấy (trạng thái sau LateUpdate frame trước): lớp cung chỉ hiện trên thân đi bộ không tay
            bad |= overlay.enabled && !body.sprite.name.StartsWith("bow_walkbody_");  // 2 cung
            desync |= overlay.sprite != null && overlay.enabled != body.enabled;      // nhấp nháy lệch => mất tay / cung
        });
        HoldAttack(false);
        Assert.IsFalse(bad, "lớp cung chỉ được bật khi đang đi + kéo dây: " + log);
        Assert.IsFalse(desync, "lớp cung phải nhấp nháy cùng thân: " + log);
    }
}
