using NUnit.Framework;
using UnityEngine;

// Quyết định bám / leo thang: nghiêng joystick đủ dọc, không vượt đỉnh thang
public class ClimbStateTests
{
    private const float Threshold = 0.5f;

    [TestCase(0f, 1f, 1)]        // lên thẳng
    [TestCase(0f, -1f, -1)]      // xuống thẳng
    [TestCase(0.3f, 0.6f, 1)]    // chéo nhưng dọc nhiều hơn
    [TestCase(-0.99f, 0.13f, 0)] // chạy ngang, joystick hơi lệch lên (log IN-01) => không bám
    [TestCase(0f, 0.4f, 0)]      // nghiêng dọc chưa đủ
    [TestCase(0.7f, 0.7f, 0)]    // chéo 45° => coi như ngang, không bám
    [TestCase(0f, 0f, 0)]
    public void ClimbDirection(float x, float y, int expected)
    {
        Assert.AreEqual(expected, ClimbState.ClimbDirection(new Vector2(x, y), Threshold));
    }

    private const float Dt = 0.02f;

    [Test]
    public void ClimbVelocity_BelowTop_MovesAtSpeed()
    {
        Assert.AreEqual(5f, ClimbState.ClimbVelocity(1f, 5f, 20f, 22.5f, Dt), 1e-5f);
        Assert.AreEqual(-2.5f, ClimbState.ClimbVelocity(-0.5f, 5f, 20f, 22.5f, Dt), 1e-5f);
    }

    [Test]
    public void ClimbVelocity_LastStep_LandsExactlyOnTop()
    {
        // còn 0.04u tới đỉnh, 5u/s × 0.02s = 0.1u => chỉ đi 0.04u
        Assert.AreEqual(0.04f / Dt, ClimbState.ClimbVelocity(1f, 5f, 22.46f, 22.5f, Dt), 1e-3f);
    }

    [Test]
    public void ClimbVelocity_AtOrAboveTop_StopsGoingUpButCanGoDown()
    {
        Assert.AreEqual(0f, ClimbState.ClimbVelocity(1f, 5f, 22.5f, 22.5f, Dt));
        Assert.AreEqual(0f, ClimbState.ClimbVelocity(1f, 5f, 23f, 22.5f, Dt));
        Assert.AreEqual(-5f, ClimbState.ClimbVelocity(-1f, 5f, 23f, 22.5f, Dt), 1e-5f);
    }
}
