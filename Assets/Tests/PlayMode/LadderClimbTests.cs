using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Leo thang chạy vật lý thật trên SampleScene (thang Map/Ladder x≈12.4, y −2.25..22.49, đỉnh không có sàn).
// Input giả bằng cách gán PlayerInputHandler.MoveInput (setter private) mỗi frame; enemy bị tắt để không đánh player.
public class LadderClimbTests
{
    private PlayerController player;
    private PlayerStateMachine machine;
    private PlayerInputHandler input;
    private Collider2D ladder;
    private MethodInfo setMove;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        // batchmode không có thiết bị input: OnScreenControl (nút cảm ứng) đổi control scheme của PlayerInput lúc
        // OnEnable => Input System ném "Invalid user". Chỉ bỏ qua log lỗi trong lúc load scene, sau đó kiểm lại bình thường.
        LogAssert.ignoreFailingMessages = true;
        yield return SceneManager.LoadSceneAsync("SampleScene", LoadSceneMode.Single);
        yield return null;
        LogAssert.ignoreFailingMessages = false;
        foreach (var e in Object.FindObjectsOfType<EnemyController>()) e.gameObject.SetActive(false);
        player = Object.FindObjectOfType<PlayerController>();
        machine = player.GetComponent<PlayerStateMachine>();
        input = player.GetComponent<PlayerInputHandler>();
        ladder = GameObject.Find("Map/Ladder").GetComponent<Collider2D>();
        setMove = typeof(PlayerInputHandler).GetProperty("MoveInput").GetSetMethod(true);
    }

    private void Move(Vector2 v) => setMove.Invoke(input, new object[] { v });

    private void Place(float x, float y)
    {
        player.Rigidbody.velocity = Vector2.zero;
        player.Rigidbody.position = new Vector2(x, y);
        player.transform.position = new Vector3(x, y, 0f);
    }

    // Giữ input trong `seconds` giây (thời gian game), ghi lại state mỗi frame
    private IEnumerator Hold(Vector2 move, float seconds, List<State> log)
    {
        float end = Time.time + seconds;
        while (Time.time < end)
        {
            Move(move);
            yield return null;
            log?.Add(machine.CurrentState);
        }
    }

    private IEnumerator StandAtLadderFoot()
    {
        Place(ladder.bounds.center.x - 0.3f, -0.9f);
        yield return Hold(Vector2.zero, 0.6f, null);
        Assert.IsTrue(player.GroundCheck.IsGrounded, "player phải đứng trên đất ở chân thang");
        Assert.IsTrue(player.GroundCheck.IsTouchingLadder, "player phải chạm thang");
    }

    private static int Entries(List<State> log, State s)
    {
        int n = 0;
        for (int i = 0; i < log.Count; i++)
            if (log[i] == s && (i == 0 || log[i - 1] != s)) n++;
        return n;
    }

    [UnityTest]
    public IEnumerator StartClimbing_FromGround_EntersOnce_AndRises()
    {
        yield return StandAtLadderFoot();
        float y0 = player.transform.position.y;
        var log = new List<State>();
        yield return Hold(Vector2.up, 1f, log);
        Assert.AreEqual(1, Entries(log, player.States.Climb), "Climb phải vào đúng 1 lần (không giật Climb↔Idle)");
        Assert.AreSame(player.States.Climb, machine.CurrentState);
        Assert.Greater(player.transform.position.y - y0, 3f, "1s leo ở 5u/s phải lên > 3u");
        Assert.AreEqual(ladder.bounds.center.x, player.Rigidbody.position.x, 0.05f, "phải được kéo vào giữa thang");
    }

    [UnityTest]
    public IEnumerator ReachTop_StaysOnLadder_DoesNotFall()
    {
        Place(ladder.bounds.center.x, ladder.bounds.max.y - 3f);
        var log = new List<State>();
        yield return Hold(Vector2.up, 0.3f, log); // đang rơi, ấn lên => bám
        Assert.AreSame(player.States.Climb, machine.CurrentState, "phải bám thang giữa không trung");
        yield return Hold(Vector2.up, 2f, log);
        float yTop = player.Rigidbody.position.y;
        Assert.AreSame(player.States.Climb, machine.CurrentState, "tới đỉnh vẫn phải ở trên thang");
        Assert.LessOrEqual(player.GroundCheck.FeetPosition.y, ladder.bounds.max.y + 0.15f, "không leo quá đỉnh thang");
        yield return Hold(Vector2.up, 1f, log);
        Assert.AreEqual(yTop, player.Rigidbody.position.y, 0.01f, "giữ ấn lên ở đỉnh: đứng yên, không rơi");
        int firstClimb = log.IndexOf(player.States.Climb);
        Assert.Less(log.LastIndexOf(player.States.Fall), firstClimb, "không được rơi sau khi đã bám thang");
    }

    [UnityTest]
    public IEnumerator AtTop_JumpLeft_LandsOnPlatform()
    {
        // đỉnh thang không có sàn: lối ra là nhảy sang bậc Map/Ladder/Ground (1) bên trái
        var platform = GameObject.Find("Map/Ladder/Ground (1)").GetComponent<Collider2D>();
        Place(ladder.bounds.center.x, ladder.bounds.max.y - 3f);
        yield return Hold(Vector2.up, 1.5f, null);
        Assert.AreSame(player.States.Climb, machine.CurrentState, "phải đang ở đỉnh thang");
        typeof(PlayerInputHandler).GetField("jumpPressedTime", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(input, Time.time);
        yield return Hold(Vector2.left, 0.6f, null); // đủ bay qua khe 0.7u, thả trước khi chạy quá mép trái của bậc
        yield return Hold(Vector2.zero, 0.6f, null);
        Assert.IsTrue(player.GroundCheck.IsGrounded,
            $"phải đáp xuống sàn — pos={player.Rigidbody.position} feet={player.GroundCheck.FeetPosition.y:F2} state={machine.CurrentState?.GetType().Name} platform x {platform.bounds.min.x:F2}..{platform.bounds.max.x:F2} top {platform.bounds.max.y:F2}");
        Assert.Greater(player.GroundCheck.FeetPosition.y, platform.bounds.max.y - 0.2f, "phải đứng trên bậc sàn, không rơi xuống đáy");
    }

    [UnityTest]
    public IEnumerator RunPast_WithSlightUpwardJoystick_DoesNotGrab()
    {
        Place(ladder.bounds.min.x - 2.5f, -0.9f);
        yield return Hold(Vector2.zero, 0.5f, null);
        var log = new List<State>();
        yield return Hold(new Vector2(0.99f, 0.13f), 1.2f, log); // chạy phải qua thang
        Assert.AreEqual(0, Entries(log, player.States.Climb), "chạy ngang qua thang không được bám");
        Assert.Greater(player.transform.position.x, ladder.bounds.max.x, "phải chạy qua hẳn thang");
    }

    [UnityTest]
    public IEnumerator ClimbDown_ToGround_ReturnsToIdle()
    {
        Place(ladder.bounds.center.x, 2f);
        yield return Hold(Vector2.up, 0.3f, null);
        Assert.AreSame(player.States.Climb, machine.CurrentState);
        yield return Hold(Vector2.down, 1.5f, null);
        yield return Hold(Vector2.zero, 0.2f, null);
        Assert.IsTrue(player.GroundCheck.IsGrounded);
        Assert.AreSame(player.States.Idle, machine.CurrentState, "xuống tới đất phải về Idle");
    }
}
