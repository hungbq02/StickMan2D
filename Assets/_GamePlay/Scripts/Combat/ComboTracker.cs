// Đếm combo (CB-21, thuần C#): mỗi đòn trúng quái trong `window` giây kể từ đòn trước => +1; quá hạn hoặc player trúng đòn => về 0.
// Mỗi mốc `milestone` (10, 20, 30...) thưởng (count / milestone) xu.
public class ComboTracker
{
    public const int Milestone = 10;

    private float lastHit = float.NegativeInfinity;

    public float Window { get; }
    public int Count { get; private set; }
    public int Best { get; private set; }

    public ComboTracker(float window) => Window = window;

    public bool IsAlive(float now) => Count > 0 && now - lastHit <= Window;

    /// <summary>1 đòn trúng lúc `now`; trả về số xu thưởng (0 nếu chưa tới mốc).</summary>
    public int Register(float now)
    {
        if (!IsAlive(now)) Count = 0;
        Count++;
        lastHit = now;
        if (Count > Best) Best = Count;
        return Count % Milestone == 0 ? Count / Milestone : 0;
    }

    /// <summary>Hết hạn => về 0; true nếu vừa đứt.</summary>
    public bool Tick(float now)
    {
        if (Count == 0 || IsAlive(now)) return false;
        Count = 0;
        return true;
    }

    public void Break() => Count = 0;
}
