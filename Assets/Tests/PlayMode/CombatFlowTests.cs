using System.Collections;
using System.Collections.Generic;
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
    public IEnumerator HoldAttack_RunsFullCombo_ThenLoops()
    {
        Assert.IsTrue(player.GroundCheck.IsGrounded);
        var steps = new List<int>();
        HoldAttack(true);
        yield return Hold(Vector2.zero, 1.5f, () =>
        {
            int s = machine.CurrentState == player.States.Attack ? player.MeleeHandler.CurrentStep : 0;
            if (s != 0 && (steps.Count == 0 || steps[steps.Count - 1] != s)) steps.Add(s);
        });
        HoldAttack(false);
        string seq = string.Join(",", steps);
        StringAssert.StartsWith("1,2,3", seq, "giữ nút phải ra đủ combo 1→2→3: " + seq);
        Assert.Contains(1, steps.GetRange(3, steps.Count - 3), "hết combo vẫn giữ thì đánh lại từ đòn 1: " + seq);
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
}
