using NUnit.Framework;

// Hướng ngang từ joystick analog (PlayerInputHandler.ToDirection): so với hướng mặt / hướng tường phải dùng -1/0/1
public class InputDirectionTests
{
    [TestCase(1f, 1)]
    [TestCase(0.99f, 1)]    // joystick đẩy hết cỡ trên điện thoại — trước đây so == 1 thì sai
    [TestCase(0.6f, 1)]
    [TestCase(0.4f, 0)]     // dưới ngưỡng
    [TestCase(0f, 0)]
    [TestCase(-0.4f, 0)]
    [TestCase(-0.95f, -1)]
    [TestCase(-1f, -1)]
    public void ToDirection(float x, int expected)
    {
        Assert.AreEqual(expected, PlayerInputHandler.ToDirection(x, 0.5f));
    }
}
