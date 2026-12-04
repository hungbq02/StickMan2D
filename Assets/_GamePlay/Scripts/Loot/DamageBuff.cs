using System;

// Bùa sức mạnh (thuần C#, có EditMode test): nhân damage player trong `duration` giây. Nhặt thêm khi đang có => làm mới thời gian,
// giữ hệ số lớn hơn (không cộng dồn hệ số).
public class DamageBuff
{
    private float until = float.NegativeInfinity;
    private float multiplier = 1f;
    public float Duration { get; private set; }

    public event Action Activated;

    public void Activate(float now, float duration, float mult)
    {
        if (duration <= 0f || mult <= 0f) return;
        multiplier = IsActive(now) ? Math.Max(multiplier, mult) : mult;
        until = Math.Max(until, now + duration);
        Duration = duration;
        Activated?.Invoke();
    }

    public bool IsActive(float now) => now < until;
    public float Multiplier(float now) => IsActive(now) ? multiplier : 1f;
    public float Remaining(float now) => Math.Max(0f, until - now);
    public float RemainingFraction(float now) => Duration > 0f ? Math.Min(1f, Remaining(now) / Duration) : 0f;

    /// <summary>Damage sau bùa (làm tròn, tối thiểu = damage gốc nếu > 0).</summary>
    public int Apply(int damage, float now)
    {
        if (damage <= 0) return damage;
        return Math.Max(damage, (int)Math.Round(damage * Multiplier(now), MidpointRounding.AwayFromZero));
    }

    public void Clear() => until = float.NegativeInfinity;
}
