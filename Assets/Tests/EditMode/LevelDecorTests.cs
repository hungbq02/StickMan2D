using System.Collections.Generic;
using NUnit.Framework;

// VP-01: rải đồ trang trí nền tất định, tránh đấu trường / chỗ đặt vật / mép khối, không đặt lên bệ / tường.
public class LevelDecorTests
{
    private static List<TerrainPiece> Floor() => new List<TerrainPiece>
    {
        new TerrainPiece { type = TerrainPiece.Ground, x0 = 0f, x1 = 60f, top = 0f, bottom = -3f },
        new TerrainPiece { type = TerrainPiece.Platform, x0 = 10f, x1 = 14f, top = 2f, bottom = 1.8f },
        new TerrainPiece { type = TerrainPiece.Wall, x0 = 60f, x1 = 61f, top = 10f, bottom = -3f },
    };

    [Test]
    public void Scatter_IsDeterministic_AndRespectsRules()
    {
        var avoid = new List<float> { 20f };
        var a = LevelDecor.Scatter(Floor(), avoid, 40f, 55f, 5, 123);
        var b = LevelDecor.Scatter(Floor(), avoid, 40f, 55f, 5, 123);
        Assert.Greater(a.Count, 2);
        Assert.AreEqual(a.Count, b.Count);
        for (int i = 0; i < a.Count; i++)
        {
            Assert.AreEqual(a[i].x, b[i].x, "cùng seed => cùng chỗ");
            Assert.AreEqual(0f, a[i].y, "chỉ trên mặt đất (không lên bệ / tường)");
            Assert.That(a[i].x, Is.InRange(0.8f, 59.2f), "tránh mép");
            Assert.IsFalse(a[i].x >= 39f && a[i].x <= 56f, "không trong đấu trường");
            Assert.GreaterOrEqual(System.Math.Abs(a[i].x - 20f), 1.2f, "tránh chỗ đặt vật");
            Assert.That(a[i].sprite, Is.InRange(0, 4));
            if (i > 0) Assert.GreaterOrEqual(a[i].x - a[i - 1].x, 4.5f - 1e-4f, "không dày đặc");
        }
    }

    [Test]
    public void Scatter_NoSprites_Empty()
    {
        Assert.AreEqual(0, LevelDecor.Scatter(Floor(), null, 0f, 0f, 0, 1).Count);
    }
}
