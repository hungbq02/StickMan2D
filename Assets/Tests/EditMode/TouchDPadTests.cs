using NUnit.Framework;
using UnityEngine;

// Chia hướng D-pad cảm ứng (TouchDPad.Quantize): vùng chết ở tâm, ưu tiên ngang (nửa góc 55°)
public class TouchDPadTests
{
    private static Vector2 Q(float x, float y) => TouchDPad.Quantize(new Vector2(x, y), 30f, 55f);

    [Test] public void Center_DeadZone_IsZero() => Assert.AreEqual(Vector2.zero, Q(20f, 15f));
    [Test] public void Right() => Assert.AreEqual(Vector2.right, Q(100f, 0f));
    [Test] public void Left() => Assert.AreEqual(Vector2.left, Q(-100f, 10f));
    [Test] public void Up() => Assert.AreEqual(Vector2.up, Q(5f, 100f));
    [Test] public void Down() => Assert.AreEqual(Vector2.down, Q(-5f, -100f));
    // chéo 45° (và tới 55°) vẫn tính là ngang — ngón cái lệch lên khi chạy không thành leo thang
    [Test] public void Diagonal45_IsHorizontal() => Assert.AreEqual(Vector2.right, Q(100f, 100f));
    [Test] public void Angle50_IsHorizontal() => Assert.AreEqual(Vector2.left, Q(-100f, -119f));
    [Test] public void Angle60_IsVertical() => Assert.AreEqual(Vector2.up, Q(100f, 173f));
    [Test] public void OutputIsAlwaysUnitOrZero()
    {
        for (int a = 0; a < 360; a += 7)
        {
            Vector2 v = Q(Mathf.Cos(a * Mathf.Deg2Rad) * 120f, Mathf.Sin(a * Mathf.Deg2Rad) * 120f);
            Assert.IsTrue(v == Vector2.up || v == Vector2.down || v == Vector2.left || v == Vector2.right, $"góc {a}: {v}");
        }
    }
}
