using NUnit.Framework;
using UnityEngine;

public class BowMathTests
{
    private static BowTuning T() => new BowTuning();

    [Test]
    public void Charge_RampsAndClamps()
    {
        Assert.AreEqual(0f, BowMath.Charge(0f, 0.5f), 1e-5f);
        Assert.AreEqual(0.5f, BowMath.Charge(0.25f, 0.5f), 1e-5f);
        Assert.AreEqual(1f, BowMath.Charge(2f, 0.5f), 1e-5f);
        Assert.AreEqual(1f, BowMath.Charge(0f, 0f), 1e-5f, "fullDrawTime 0 => luôn đầy");
    }

    [Test]
    public void Keys_UpAnywhere_DownOnlyInAir()
    {
        var t = T();
        Assert.AreEqual(t.keyAimAngle, BowMath.AngleFromKeys(1, false, t), 1e-4f);
        Assert.AreEqual(0f, BowMath.AngleFromKeys(-1, false, t), 1e-4f);
        Assert.AreEqual(-t.keyAimAngle, BowMath.AngleFromKeys(-1, true, t), 1e-4f);
        Assert.AreEqual(0f, BowMath.AngleFromKeys(0, true, t), 1e-4f);
    }

    [Test]
    public void Drag_BelowDeadZone_IsIgnored()
    {
        var t = T();
        Assert.IsFalse(BowMath.AngleFromDrag(new Vector2(t.dragDeadZone * 0.5f, 0f), false, t, 1, out _, out int facing));
        Assert.AreEqual(1, facing);
    }

    [Test]
    public void Drag_PointsTheShot_AndTurnsToTheDragSide()
    {
        var t = T();
        Assert.IsTrue(BowMath.AngleFromDrag(new Vector2(100f, 100f), false, t, 1, out float deg, out int facing));
        Assert.AreEqual(45f, deg, 1e-3f);
        Assert.AreEqual(1, facing);

        Assert.IsTrue(BowMath.AngleFromDrag(new Vector2(-100f, 50f), false, t, 1, out deg, out facing));
        Assert.AreEqual(-1, facing, "rê sang trái => quay mặt trái");
        Assert.AreEqual(Mathf.Atan2(50f, 100f) * Mathf.Rad2Deg, deg, 1e-3f);

        Assert.IsTrue(BowMath.AngleFromDrag(new Vector2(0f, 120f), false, t, -1, out deg, out facing));
        Assert.AreEqual(90f, deg, 1e-3f);
        Assert.AreEqual(-1, facing, "rê thẳng đứng giữ hướng mặt");
    }

    [Test]
    public void Drag_Down_ClampedOnGround_DeepInAir()
    {
        var t = T();
        BowMath.AngleFromDrag(new Vector2(10f, -200f), false, t, 1, out float ground, out _);
        BowMath.AngleFromDrag(new Vector2(10f, -200f), true, t, 1, out float air, out _);
        Assert.AreEqual(t.minGroundAngle, ground, 1e-4f);
        Assert.AreEqual(t.minAirAngle, air, 1e-4f);
    }

    [Test]
    public void Direction_FollowsFacingAndAngle()
    {
        Vector2 fwdLeft = BowMath.Direction(0f, -1);
        Assert.AreEqual(-1f, fwdLeft.x, 1e-5f);
        Assert.AreEqual(0f, fwdLeft.y, 1e-5f);
        Vector2 up = BowMath.Direction(45f, 1);
        Assert.AreEqual(45f, Mathf.Atan2(up.y, up.x) * Mathf.Rad2Deg, 1e-3f);
        Assert.AreEqual(1f, up.magnitude, 1e-5f);
        Vector2 down = BowMath.Direction(-60f, -1);
        Assert.Less(down.x, 0f);
        Assert.Less(down.y, 0f);
    }

    [Test]
    public void FullDraw_FlatFastPiercing_QuickShotArcs()
    {
        var t = T();
        Assert.AreEqual(0f, BowMath.Gravity(1f, t), "đầy dây bay thẳng");
        Assert.AreEqual(t.maxGravity, BowMath.Gravity(0f, t), 1e-5f);
        Assert.AreEqual(t.maxSpeed, BowMath.Speed(1f, t), 1e-5f);
        Assert.AreEqual(t.minSpeed, BowMath.Speed(0f, t), 1e-5f);
        Assert.AreEqual(t.fullPierce, BowMath.Pierce(1f, t));
        Assert.AreEqual(1, BowMath.Pierce(0.99f, t));
    }

    [Test]
    public void PointAt_IsParabola()
    {
        Vector2 p = BowMath.PointAt(Vector2.zero, new Vector2(10f, 0f), 20f, 0.5f);
        Assert.AreEqual(5f, p.x, 1e-4f);
        Assert.AreEqual(-2.5f, p.y, 1e-4f);
    }

    [TestCase(8f, 1f, 15f, 22f)]
    [TestCase(6f, -2f, 20f, 10f)]
    [TestCase(10f, 3f, 30f, 0f)]
    public void SolveAngle_TrajectoryPassesThroughTarget(float dx, float dy, float speed, float gravity)
    {
        Assert.IsTrue(BowMath.SolveAngle(dx, dy, speed, gravity, out float deg));
        Vector2 v = BowMath.Direction(deg, 1) * speed;
        float time = dx / v.x;
        Vector2 hit = BowMath.PointAt(Vector2.zero, v, gravity, time);
        Assert.AreEqual(dy, hit.y, 0.01f);
    }

    [Test]
    public void SolveAngle_OutOfReach_ReturnsFalse()
    {
        Assert.IsFalse(BowMath.SolveAngle(40f, 0f, 10f, 22f, out _), "tốc độ 10 với trọng lực 22 không tới 40u");
        Assert.IsFalse(BowMath.SolveAngle(-3f, 0f, 20f, 10f, out _), "mục tiêu phía sau");
    }

    [Test]
    public void PoseSet_PicksNearestAngle_AndStep()
    {
        var stance = new BowPoseSet.Stance { angles = new[] { -15f, 0f, 15f, 30f }, drawSteps = 2, releaseSteps = 1 };
        var tex = new Texture2D(2, 2);
        stance.draw = new Sprite[8];
        for (int i = 0; i < 8; i++) stance.draw[i] = Sprite.Create(tex, new Rect(0, 0, 2, 2), Vector2.zero);
        stance.release = new Sprite[4];
        for (int i = 0; i < 4; i++) stance.release[i] = Sprite.Create(tex, new Rect(0, 0, 2, 2), Vector2.zero);
        Assert.AreEqual(2, stance.NearestAngleIndex(20f));
        Assert.AreEqual(0, stance.NearestAngleIndex(-80f));
        Assert.AreSame(stance.draw[2 * 2 + 1], stance.Draw(20f, 1f), "góc 20 => bậc 15°, kéo đầy => frame cuối");
        Assert.AreSame(stance.draw[3 * 2 + 0], stance.Draw(40f, 0.2f));
        Object.DestroyImmediate(tex);
    }

    // Ngắm tự do hơn: trên đất chúc xuống tới -45 (trước -15), hỗ trợ ngắm hẹp lại 6°
    [Test]
    public void GroundAim_ReachesMinus45_AssistNarrow()
    {
        var t = new BowTuning();
        Assert.AreEqual(-40f, BowMath.ClampAngle(-40f, false, t), 1e-4f);
        Assert.AreEqual(-45f, BowMath.ClampAngle(-80f, false, t), 1e-4f);
        Assert.LessOrEqual(t.assistCone, 6f);
    }
}
