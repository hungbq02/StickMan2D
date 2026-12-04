using System;

// Xu của player (thuần C#). PlayerController nạp số đã lưu và ghi lại mỗi lần đổi (SaveGameUpgradeStore).
public class Wallet
{
    public int Count { get; private set; }
    public event Action<int> Changed;

    public Wallet(int initial = 0) => Count = Math.Max(0, initial);

    /// <summary>Trừ xu nếu đủ; false = không đủ (không trừ).</summary>
    public bool Spend(int amount)
    {
        if (amount < 0 || amount > Count) return false;
        if (amount == 0) return true;
        Count -= amount;
        Changed?.Invoke(Count);
        return true;
    }

    public void Add(int amount)
    {
        if (amount <= 0) return;
        Count += amount;
        Changed?.Invoke(Count);
    }
}
