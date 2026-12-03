using System;
using System.Collections.Generic;

// Túi bình máu của player (thuần C#, có EditMode test): nhặt bình => cất vào túi (tối đa Capacity), bấm nút => uống 1 bình.
// Mỗi bình nhớ lượng hồi của chính nó (bình từ thùng / tinh anh có thể khác nhau); uống bình nhặt sau cùng trước.
// Uống có hồi ngắn (useCooldown) để bấm đúp không phí bình.
public class PotionPouch
{
    private readonly Func<int> capacity;
    private readonly Func<float> useCooldown;
    private readonly List<int> heals = new List<int>();
    private float lastUse = float.NegativeInfinity;

    /// <summary>Số bình đổi (nhặt / uống) — HUD nghe để cập nhật số.</summary>
    public event Action<int> Changed;

    public PotionPouch(Func<int> capacity, Func<float> useCooldown)
    {
        this.capacity = capacity;
        this.useCooldown = useCooldown;
    }

    public int Count => heals.Count;
    public int Capacity => Math.Max(0, capacity());
    public bool IsFull => heals.Count >= Capacity;

    /// <summary>Cất 1 bình; false nếu túi đầy hoặc lượng hồi ≤ 0.</summary>
    public bool TryAdd(int heal)
    {
        if (heal <= 0 || IsFull) return false;
        heals.Add(heal);
        Changed?.Invoke(heals.Count);
        return true;
    }

    public bool IsReady(float now) => now - lastUse >= useCooldown() - 1e-4f;

    public float RemainingCooldown(float now) => Math.Max(0f, useCooldown() - (now - lastUse));

    /// <summary>1 = vừa uống .. 0 = sẵn sàng.</summary>
    public float RemainingFraction(float now)
    {
        float cd = useCooldown();
        return cd > 0f ? Math.Min(1f, RemainingCooldown(now) / cd) : 0f;
    }

    /// <summary>Uống được: còn bình, hết hồi, còn sống và chưa đầy máu.</summary>
    public bool CanUse(int currentHp, int maxHp, float now) =>
        heals.Count > 0 && IsReady(now) && currentHp > 0 && currentHp < maxHp;

    /// <summary>Lấy 1 bình ra (lượng hồi), bắt đầu hồi. 0 = không uống được.</summary>
    public int Use(int currentHp, int maxHp, float now)
    {
        if (!CanUse(currentHp, maxHp, now)) return 0;
        int heal = heals[heals.Count - 1];
        heals.RemoveAt(heals.Count - 1);
        lastUse = now;
        Changed?.Invoke(heals.Count);
        return heal;
    }
}
