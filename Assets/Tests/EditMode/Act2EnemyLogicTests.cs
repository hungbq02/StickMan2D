using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Quái Act II (EN-20..22): toán bay / lao bổ, bước bò ngầm của độn thổ, chọn đồng minh để che khiên.
public class Act2EnemyLogicTests
{
    // ---- EN-20 bay ----

    [Test]
    public void HoverPoint_AboveTarget_OnOwnSide_DistanceClamped()
    {
        Vector2 target = new Vector2(10f, 0f);
        Vector2 far = EnemyFlight.HoverPoint(new Vector2(20f, 5f), target, 2.5f, 2f, 4f);
        Assert.AreEqual(14f, far.x, 1e-4f, "xa quá => kẹp về hoverMaxDistance, giữ phía phải");
        Assert.AreEqual(2.5f, far.y, 1e-4f, "cao hơn mục tiêu hoverHeight");

        Vector2 near = EnemyFlight.HoverPoint(new Vector2(9.5f, 0f), target, 2.5f, 2f, 4f);
        Assert.AreEqual(8f, near.x, 1e-4f, "sát quá => lùi ra hoverMinDistance, giữ phía trái");

        Vector2 mid = EnemyFlight.HoverPoint(new Vector2(13f, 1f), target, 2.5f, 2f, 4f);
        Assert.AreEqual(13f, mid.x, 1e-4f, "trong khoảng => giữ nguyên x");
    }

    [Test]
    public void SteerVelocity_CapsSpeed_SlowsNearPoint()
    {
        Vector2 v = EnemyFlight.SteerVelocity(Vector2.zero, new Vector2(10f, 0f), 4f, 0.6f);
        Assert.AreEqual(4f, v.magnitude, 1e-4f);
        Assert.Greater(v.x, 0f);
        Vector2 close = EnemyFlight.SteerVelocity(Vector2.zero, new Vector2(0f, 0.3f), 4f, 0.6f);
        Assert.AreEqual(2f, close.magnitude, 1e-4f, "còn nửa arriveRadius => nửa tốc độ");
        Assert.AreEqual(Vector2.zero, EnemyFlight.SteerVelocity(Vector2.one, Vector2.one, 4f, 0.6f));
    }

    [Test]
    public void Bob_StaysWithinAmplitude()
    {
        for (float t = 0f; t < 3f; t += 0.07f)
            Assert.LessOrEqual(Mathf.Abs(EnemyFlight.Bob(t, 0.2f, 0.7f, 0.3f)), 0.2f + 1e-5f);
        Assert.AreEqual(0f, EnemyFlight.Bob(1f, 0f, 0.7f, 0.3f), 1e-6f);
    }

    [Test]
    public void DivePassed_OnlyAfterReachingGoal()
    {
        Vector2 start = new Vector2(0f, 3f), goal = new Vector2(3f, 0f);
        Assert.IsFalse(EnemyFlight.DivePassed(start, goal, start));
        Assert.IsFalse(EnemyFlight.DivePassed(start, goal, new Vector2(2.9f, 0.1f)));
        Assert.IsTrue(EnemyFlight.DivePassed(start, goal, goal));
        Assert.IsTrue(EnemyFlight.DivePassed(start, goal, new Vector2(3.5f, -0.5f)), "vượt qua => xong");
        Assert.IsTrue(EnemyFlight.DivePassed(goal, goal, goal), "đích trùng điểm đầu => không lao");
    }

    [Test]
    public void DiveSpeed_DoesNotOvershootInOneStep()
    {
        Assert.AreEqual(12f, EnemyFlight.DiveSpeed(new Vector2(10f, 0f), Vector2.zero, 12f, 0.02f), 1e-4f);
        Assert.AreEqual(5f, EnemyFlight.DiveSpeed(new Vector2(0.1f, 0f), Vector2.zero, 12f, 0.02f), 1e-4f, "còn 0.1u / 0.02s");
    }

    // ---- EN-22 độn thổ ----

    [Test]
    public void BurrowStep_MovesTowardTarget_StopsWithinArrive()
    {
        float x = EnemyBurrow.StepTowards(0f, 5f, 0.1f, 0.3f, out bool arrived);
        Assert.AreEqual(0.1f, x, 1e-5f);
        Assert.IsFalse(arrived);

        x = EnemyBurrow.StepTowards(4.6f, 5f, 0.5f, 0.3f, out arrived);
        Assert.AreEqual(5f, x, 1e-5f, "không vượt qua đích");
        Assert.IsTrue(arrived);

        x = EnemyBurrow.StepTowards(0f, -3f, 0.2f, 0.3f, out arrived);
        Assert.AreEqual(-0.2f, x, 1e-5f, "đi sang trái");

        x = EnemyBurrow.StepTowards(4.8f, 5f, 0.5f, 0.3f, out arrived);
        Assert.AreEqual(4.8f, x, 1e-5f, "đã trong arriveDistance => đứng yên");
        Assert.IsTrue(arrived);
    }

    // ---- EN-21 hộ vệ ----

    private class Ally
    {
        public Vector2 pos;
        public bool ok = true;
        public Ally(float x, float y, bool ok = true) { pos = new Vector2(x, y); this.ok = ok; }
    }

    [Test]
    public void WardPick_NearestValidInRange()
    {
        var a = new Ally(3f, 0f);
        var b = new Ally(1.5f, 0f, ok: false); // đã có khiên / là pháp sư khác
        var c = new Ally(-2f, 0.5f);
        var d = new Ally(7f, 0f);              // ngoài tầm
        var list = new List<Ally> { a, b, c, d };
        Assert.AreSame(c, EnemyWardCaster.PickTarget(Vector2.zero, list, x => x.pos, x => x.ok, 6f));

        c.ok = false;
        Assert.AreSame(a, EnemyWardCaster.PickTarget(Vector2.zero, list, x => x.pos, x => x.ok, 6f));

        a.ok = false;
        Assert.IsNull(EnemyWardCaster.PickTarget(Vector2.zero, list, x => x.pos, x => x.ok, 6f), "chỉ còn quái ngoài tầm");
        Assert.IsNull(EnemyWardCaster.PickTarget(Vector2.zero, new List<Ally>(), x => x.pos, x => x.ok, 6f));
    }
}
