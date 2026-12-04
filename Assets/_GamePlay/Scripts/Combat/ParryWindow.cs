// Cửa sổ đỡ đòn (CB-20, thuần C#): mỗi lần chạm nút đánh mở cửa sổ `window` giây; đòn tới trong cửa sổ => đỡ (dùng hết cửa sổ).
// Chạm hụt (cửa sổ hết mà không có đòn) => các lần chạm trong `lockout` giây sau đó không mở cửa sổ mới.
public class ParryWindow
{
    private float openedAt = float.NegativeInfinity;
    private bool consumed = true;

    public float Window { get; set; }
    public float Lockout { get; set; }

    public ParryWindow(float window, float lockout)
    {
        Window = window;
        Lockout = lockout;
    }

    public bool IsOpen(float now) => !consumed && now - openedAt <= Window;

    /// <summary>Ghi nhận 1 lần chạm; false = bị khoá (chạm hụt gần đây) hoặc cửa sổ đang mở.</summary>
    public bool Press(float now)
    {
        if (IsOpen(now)) return false;
        bool missedRecently = !consumed && now - openedAt < Window + Lockout;
        if (missedRecently) return false;
        openedAt = now;
        consumed = false;
        return true;
    }

    /// <summary>Đòn tới lúc `now`: đỡ được nếu cửa sổ còn mở (dùng hết cửa sổ, không tính hụt).</summary>
    public bool TryParry(float now)
    {
        if (!IsOpen(now)) return false;
        consumed = true;
        return true;
    }
}
