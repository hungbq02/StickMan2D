using System;
using System.Collections.Generic;
using UnityEngine;

// Loại vật phẩm rơi. Số cố định (asset serialize theo số) — thêm loại mới ở cuối.
public enum LootKind
{
    Potion = 0,     // bình máu -> túi (HealthPickup)
    Coin = 1,       // xu -> PlayerController.Coins (chưa lưu)
    PowerCharm = 2, // bùa sức mạnh -> PlayerController.Power (×damage trong vài giây)
}

// 1 dòng trong bảng rơi của EnemyDataSO: tung xác suất `chance`, trúng thì rơi min..max cái.
[Serializable]
public class LootDrop
{
    public LootKind kind;
    [Range(0f, 1f)] public float chance = 0.5f;
    [Min(1)] public int minCount = 1;
    [Min(1)] public int maxCount = 1;
}

public struct LootRoll
{
    public LootKind kind;
    public int count;
}

// Tung bảng rơi (thuần C#, có EditMode test). rand01 = số ngẫu nhiên [0,1), randInclusive(min, max) = số nguyên min..max.
public static class LootTable
{
    public static void Roll(IReadOnlyList<LootDrop> drops, Func<float> rand01, Func<int, int, int> randInclusive, List<LootRoll> results)
    {
        results.Clear();
        if (drops == null) return;
        foreach (LootDrop d in drops)
        {
            if (d == null || d.chance <= 0f || rand01() >= d.chance) continue;
            int lo = Math.Max(1, d.minCount);
            int hi = Math.Max(lo, d.maxCount);
            int n = lo == hi ? lo : randInclusive(lo, hi);
            if (n > 0) results.Add(new LootRoll { kind = d.kind, count = n });
        }
    }

    // ---------- Kinh tế xu theo màn (EC-01) ----------
    /// <summary>Hệ số xu của màn đang chơi (LevelBootstrap đặt từ LevelLayout.coinMultiplier; scene không có json = 1).</summary>
    public static float CoinMultiplier { get; set; } = 1f;

    public const int MaxCoinPickups = 6; // xu rơi nhiều hơn => gộp giá trị, không tung quá 6 đồng

    /// <summary>Số xu sau hệ số màn (làm tròn, tối thiểu = số gốc nếu hệ số ≥ 1).</summary>
    public static int ScaleCoins(int count, float multiplier)
    {
        if (count <= 0) return 0;
        return Math.Max(1, (int)Math.Round(count * Math.Max(0f, multiplier), MidpointRounding.AwayFromZero));
    }

    /// <summary>Giá trị đồng thứ i khi chia `total` xu thành `pieces` đồng (chênh nhau tối đa 1, tổng đúng `total`).</summary>
    public static int CoinValue(int total, int pieces, int i)
    {
        if (pieces <= 0) return 0;
        return total / pieces + (i < total % pieces ? 1 : 0);
    }

    public static int CoinPieces(int total) => Math.Min(total, MaxCoinPickups);

    /// <summary>Vận tốc bật ra của món thứ i / n: toả quạt đều 2 bên, cao dần ở giữa.</summary>
    public static Vector2 PopVelocity(int i, int n, float spreadX, float upY)
    {
        float t = n <= 1 ? 0f : i / (float)(n - 1) * 2f - 1f; // -1..1
        return new Vector2(t * spreadX, upY * (1f - 0.25f * Mathf.Abs(t)));
    }
}
