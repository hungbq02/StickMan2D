using NUnit.Framework;
using UnityEngine;

// Hướng lao của đá chéo / đập (AirAttackState.DiveDirection)
public class DiveDirectionTests
{
    [Test]
    public void Dive_IsDiagonalForwardDown()
    {
        Vector2 d = AirAttackState.DiveDirection(1, false, 0.35f);
        Assert.AreEqual(1f, d.magnitude, 1e-5f);
        Assert.Greater(d.x, 0f);
        Assert.Less(d.y, 0f);
        Assert.AreEqual(-0.35f, d.y / d.x, 1e-4f);
        Assert.Less(AirAttackState.DiveDirection(-1, false, 0.35f).x, 0f, "mặt trái lao sang trái");
    }

    [Test]
    public void Slam_IsNearlyStraightDown()
    {
        Vector2 d = AirAttackState.DiveDirection(1, true, 0.35f);
        Assert.AreEqual(1f, d.magnitude, 1e-5f);
        Assert.Less(d.y, -0.95f);
        Assert.Greater(d.x, 0f);
    }
}
