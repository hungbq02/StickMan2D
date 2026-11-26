using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Bám tường bằng joystick analog (không bao giờ đúng ±1) trên SampleScene: tường Map/Wall (1) x −0.53..1.19, y 0.47..25
public class WallSlideTests
{
    private PlayerController player;
    private PlayerStateMachine machine;
    private PlayerInputHandler input;
    private MethodInfo setMove;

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
        setMove = typeof(PlayerInputHandler).GetProperty("MoveInput").GetSetMethod(true);
    }

    private IEnumerator Hold(Vector2 move, float seconds, System.Func<bool> until = null)
    {
        for (float end = Time.time + seconds; Time.time < end;)
        {
            setMove.Invoke(input, new object[] { move });
            yield return null;
            if (until != null && until()) yield break;
        }
    }

    [UnityTest]
    public IEnumerator AnalogJoystickTowardWall_InAir_WallSlides_ThenReleaseFalls()
    {
        var wall = GameObject.Find("Map/Wall (1)").GetComponent<Collider2D>();
        Vector2 start = new Vector2(wall.bounds.max.x + 1.2f, 8f);
        player.Rigidbody.velocity = Vector2.zero;
        player.Rigidbody.position = start;
        player.transform.position = start;

        yield return Hold(new Vector2(-0.95f, 0.2f), 1.5f, () => machine.CurrentState == player.States.WallSlide);
        Assert.AreSame(player.States.WallSlide, machine.CurrentState, "joystick analog nghiêng về tường phải bám tường");

        yield return Hold(new Vector2(-0.95f, 0.2f), 0.4f);
        Assert.AreSame(player.States.WallSlide, machine.CurrentState, "giữ joystick về tường phải tiếp tục bám");
        // WallSlideState kẹp vy = wallSlideSpeed rồi vật lý cộng trọng lực của bước đó => thực tế ~ -1.78 u/s (có sẵn, chưa đổi)
        Assert.Greater(player.Rigidbody.velocity.y, -2.5f, "phải trượt chậm, không rơi tự do");

        yield return Hold(Vector2.zero, 0.1f);
        Assert.AreSame(player.States.Fall, machine.CurrentState, "thả joystick phải rời tường");
    }
}
