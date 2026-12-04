// Cửa sổ thời gian dùng 1 lần (thuần C#, có EditMode test): mở trong `duration` giây, TryConsume lấy 1 lần rồi đóng.
// Dùng cho: hất tung trúng => mở cửa sổ combo trên không (vào AirAttackState lúc còn mở => chuỗi đánh trên không).
public class ComboWindow
{
    private float until = float.NegativeInfinity;

    public void Open(float now, float duration)
    {
        if (duration > 0f && now + duration > until) until = now + duration;
    }

    public bool IsOpen(float now) => now <= until;

    public bool TryConsume(float now)
    {
        if (!IsOpen(now)) return false;
        until = float.NegativeInfinity;
        return true;
    }

    public void Close() => until = float.NegativeInfinity;
}
