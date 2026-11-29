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
        if (input != null) HoldAttack(false);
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
}
