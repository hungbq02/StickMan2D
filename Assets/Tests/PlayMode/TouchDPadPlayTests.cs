using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// D-pad cảm ứng end-to-end: sự kiện chạm => OnScreenControl (<Gamepad>/leftStick) => action Move => PlayerInputHandler.MoveInput
public class TouchDPadPlayTests
{
    private PlayerInputHandler input;
    private GameObject dpad;
    private RectTransform visual;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        // batchmode không có thiết bị input: OnScreenControl ném "Invalid user" lúc load (xem LadderClimbTests)
        LogAssert.ignoreFailingMessages = true;
        yield return SceneManager.LoadSceneAsync("SampleScene", LoadSceneMode.Single);
        yield return null;
        foreach (var e in Object.FindObjectsOfType<EnemyController>()) e.gameObject.SetActive(false);
        input = Object.FindObjectOfType<PlayerInputHandler>();
        // TouchControls tự ẩn trên PC => bật lại để thử
        var hud = Object.FindObjectOfType<SafeAreaPanel>(true);
        foreach (var t in hud.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "TouchControls") t.gameObject.SetActive(true);
            if (t.name == "DPad") dpad = t.gameObject;
        }
        visual = (RectTransform)dpad.transform.Find("Visual");
        yield return null;
        LogAssert.ignoreFailingMessages = false;
    }

    private PointerEventData At(int pointerId, Vector2 localOffset)
    {
        Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, visual.TransformPoint(localOffset));
        return new PointerEventData(EventSystem.current) { pointerId = pointerId, position = screen, pressPosition = screen };
    }

    private IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

    [UnityTest]
    public IEnumerator Press_Slide_SecondFinger_Release()
    {
        ExecuteEvents.Execute(dpad, At(1, new Vector2(120f, 0f)), ExecuteEvents.pointerDownHandler);
        yield return Frames(2);
        Assert.AreEqual(Vector2.right, input.MoveInput, "chạm nhánh phải");

        // trượt ngón sang nhánh trên, không nhấc tay
        ExecuteEvents.Execute(dpad, At(1, new Vector2(10f, 120f)), ExecuteEvents.dragHandler);
        yield return Frames(2);
        Assert.AreEqual(Vector2.up, input.MoveInput, "trượt lên");

        // ngón thứ 2 chạm vào D-pad bị bỏ qua
        ExecuteEvents.Execute(dpad, At(2, new Vector2(-120f, 0f)), ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(dpad, At(2, new Vector2(-120f, 0f)), ExecuteEvents.pointerUpHandler);
        yield return Frames(2);
        Assert.AreEqual(Vector2.up, input.MoveInput, "ngón thứ 2 không đổi hướng / không nhả ngón đầu");

        // trượt ra ngoài hình (vẫn bám) sang trái
        ExecuteEvents.Execute(dpad, At(1, new Vector2(-400f, 30f)), ExecuteEvents.dragHandler);
        yield return Frames(2);
        Assert.AreEqual(Vector2.left, input.MoveInput, "kéo ra ngoài hình vẫn nhận hướng");

        ExecuteEvents.Execute(dpad, At(1, new Vector2(-400f, 30f)), ExecuteEvents.pointerUpHandler);
        yield return Frames(2);
        Assert.AreEqual(Vector2.zero, input.MoveInput, "thả tay về 0");
    }
}
