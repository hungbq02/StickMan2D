using System;

// Xu của player trong lượt chơi (thuần C#; chưa lưu — shop / save là việc sau).
public class Wallet
{
    public int Count { get; private set; }
    public event Action<int> Changed;

    public void Add(int amount)
    {
        if (amount <= 0) return;
        Count += amount;
        Changed?.Invoke(Count);
    }
}
