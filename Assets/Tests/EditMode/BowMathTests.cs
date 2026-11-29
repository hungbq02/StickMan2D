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
    public void Aim_DownOnlyInAir()
    {
        Assert.AreEqual(BowAim.Up, BowMath.AimFromInput(1, false));
        Assert.AreEqual(BowAim.Forward, BowMath.AimFromInput(-1, false));
        Assert.AreEqual(BowAim.Down, BowMath.AimFromInput(-1, true));
        Assert.AreEqual(BowAim.Forward, BowMath.AimFromInput(0, true));
    }

    [Test]
    public void Direction_FollowsFacingAndAngle()
    {
        var t = T();
        Vector2 fwdLeft = BowMath.Direction(BowAim.Forward, -1, t);
        Assert.AreEqual(-1f, fwdLeft.x, 1e-5f);
        Assert.AreEqual(0f, fwdLeft.y, 1e-5f);

        Vector2 up = BowMath.Direction(BowAim.Up, 1, t);
        Assert.Greater(up.x, 0f);
        Assert.Greater(up.y, 0f);
        Assert.AreEqual(t.aimUpAngle, Mathf.Atan2(up.y, up.x) * Mathf.Rad2Deg, 1e-3f);
        Assert.AreEqual(1f, up.magnitude, 1e-5f);

        Vector2 down = BowMath.Direction(BowAim.Down, -1, t);
        Assert.Less(down.x, 0f);
        Assert.Less(down.y, 0f);
    }

    [Test]
    public void FullDraw_FlatFastPiercing_QuickShotArcs()
    {
        var t = T();
        Assert.AreEqual(0f, BowMath.Gravity(1f, t), "đầy dây bay thẳng");
        Assert.AreEqual(t.maxGravity, BowMath.Gravity(0f, t), 1e-5f);
        Assert.Greater(BowMath.Gravity(0.5f, t), 0f);
        Assert.Less(BowMath.Gravity(0.5f, t), t.maxGravity);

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
}
