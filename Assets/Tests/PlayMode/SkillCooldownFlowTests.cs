using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Hồi chiêu kỹ năng chạy vật lý thật trên SampleScene (cùng cách giả input với CombatFlowTests: field *PressedTime qua reflection).
public class SkillCooldownFlowTests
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
        Vector2 open = new Vector2(4f, player.Rigidbody.position.y); // khoảng trống cho test (x 0–14)
        player.Rigidbody.position = open; player.transform.position = open;
        yield return Hold(Vector2.zero, 0.6f); // rơi xuống đất
    }

    private void Move(Vector2 v) => typeof(PlayerInputHandler).GetProperty("MoveInput").GetSetMethod(true).Invoke(input, new object[] { v });
    private void Press(string field) => typeof(PlayerInputHandler).GetField(field, Priv).SetValue(input, Time.time);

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
    public IEnumerator DashTwiceQuickly_SecondIgnored_ThenWorksAfterCooldown()
    {
        Assert.IsTrue(player.GroundCheck.IsGrounded);
        Assert.Greater(player.stats.dashCooldown, player.stats.dashDuration + 0.2f, "test cần hồi dash dài hơn cú dash");

        Press("dashPressedTime");
        yield return null;
        yield return null;
        Assert.AreSame(player.States.Dash, machine.CurrentState, "dash đầu chạy");
        float firstDash = Time.time;

        // hết cú dash (0.15s) nhưng còn hồi chiêu
        yield return Hold(Vector2.zero, player.stats.dashDuration + 0.05f);
        Assert.AreNotSame(player.States.Dash, machine.CurrentState);
        Assert.IsFalse(player.SkillReady(PlayerSkill.Dash), "vẫn đang hồi");

        bool dashed = false;
        Press("dashPressedTime");
        yield return Hold(Vector2.zero, 0.15f, () => dashed |= machine.CurrentState == player.States.Dash);
        Assert.IsFalse(dashed, "dash lần 2 trong lúc hồi chiêu bị bỏ qua");
        Assert.Less(Time.time - firstDash, player.stats.dashCooldown, "kiểm trong lúc còn hồi");

        // chờ hồi xong
        float t0 = Time.time;
        while (!player.SkillReady(PlayerSkill.Dash) && Time.time - t0 < player.stats.dashCooldown + 0.5f) yield return null;
        Assert.IsTrue(player.SkillReady(PlayerSkill.Dash));
        yield return null;

        Press("dashPressedTime");
        yield return null;
        yield return null;
        Assert.AreSame(player.States.Dash, machine.CurrentState, "hồi xong thì dash lại được");
    }

    [UnityTest]
    public IEnumerator Respawn_ResetsCooldowns()
    {
        Press("dashPressedTime");
        yield return null;
        yield return null;
        Assert.AreSame(player.States.Dash, machine.CurrentState);
        Assert.IsFalse(player.SkillReady(PlayerSkill.Dash));
        player.Respawn();
        Assert.IsTrue(player.SkillReady(PlayerSkill.Dash), "hồi sinh => sẵn sàng hết");
    }

    [UnityTest]
    public IEnumerator Launcher_OnCooldown_FallsBackToNormalAttack()
    {
        var weapon = player.WeaponAttackManager.GetWeaponData(WeaponType.Fighter);
        if (weapon == null || !weapon.launcher.IsSet) Assert.Ignore("Fighter không có đòn hất tung");

        Press("attackPressedTime");
        yield return Hold(Vector2.up, 0.05f);
        Assert.AreSame(player.States.Attack, machine.CurrentState);
        Assert.AreSame(weapon.launcher.data, player.AnimationAttack.ActiveOverride, "lần đầu = hất tung");
        Assert.IsFalse(player.SkillReady(PlayerSkill.Launcher));

        yield return Hold(Vector2.zero, 1.0f); // hết đòn
        Assert.AreNotSame(player.States.Attack, machine.CurrentState);
        Assert.IsFalse(player.SkillReady(PlayerSkill.Launcher), "vẫn đang hồi (4s)");

        Press("attackPressedTime");
        yield return Hold(Vector2.up, 0.05f);
        Assert.AreSame(player.States.Attack, machine.CurrentState, "đang hồi vẫn đánh được");
        Assert.IsNull(player.AnimationAttack.ActiveOverride, "đang hồi => đánh thường, không phải hất tung");
        Assert.AreEqual(1, player.MeleeHandler.CurrentStep, "đòn combo 1");
    }
}
