using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

// EC-01: xu theo màn — hệ số xu tăng dần (LevelLayout.coinMultiplier), xu gộp vào ≤ 6 đồng.
// Mục tiêu: 1 lượt chơi 6 màn ≈ 1000 xu (đủ phần lớn nâng cấp đền + mua Iron / Ember + vài cấp bộ, 100n xu / cấp);
// Level1 vẫn ít xu (nhịp đầu game giữ như cũ).
public class CoinEconomyTests
{
    [Test]
    public void ScaleCoins_RoundsHalfUp_KeepsAtLeastOne()
    {
        Assert.AreEqual(0, LootTable.ScaleCoins(0, 3f));
        Assert.AreEqual(2, LootTable.ScaleCoins(1, 1.5f));
        Assert.AreEqual(3, LootTable.ScaleCoins(2, 1.5f));
        Assert.AreEqual(3, LootTable.ScaleCoins(3, 1f));
        Assert.AreEqual(24, LootTable.ScaleCoins(4, 6f));
        Assert.AreEqual(1, LootTable.ScaleCoins(1, 0.2f), "rơi xu thì ít nhất 1");
    }

    [Test]
    public void CoinSplit_SumsToTotal_AtMostSixPieces_EvenValues()
    {
        foreach (int total in new[] { 1, 2, 5, 6, 7, 13, 24, 84 })
        {
            int pieces = LootTable.CoinPieces(total);
            Assert.LessOrEqual(pieces, LootTable.MaxCoinPickups);
            int[] values = Enumerable.Range(0, pieces).Select(i => LootTable.CoinValue(total, pieces, i)).ToArray();
            Assert.AreEqual(total, values.Sum(), $"total {total}");
            Assert.LessOrEqual(values.Max() - values.Min(), 1);
            Assert.GreaterOrEqual(values.Min(), 1);
        }
    }

    [Test]
    public void LevelCoinMultiplier_DefaultsToOne()
    {
        Assert.AreEqual(1f, new LevelLayout().CoinMultiplier);
        Assert.AreEqual(2.5f, new LevelLayout { coinMultiplier = 2.5f }.CoinMultiplier);
    }

    private static float ExpectedCoins(EnemyDataSO data)
    {
        if (data == null || data.drops == null) return 0f;
        return data.drops.Where(d => d != null && d.kind == LootKind.Coin)
            .Sum(d => d.chance * (Mathf.Max(1, d.minCount) + Mathf.Max(d.minCount, d.maxCount)) * 0.5f);
    }

    // xu kỳ vọng 1 lượt màn: quái đặt sẵn + boss, nhân hệ số màn (bỏ tinh anh / làm tròn)
    private static float LevelCoins(string id)
    {
        LevelLayout layout = LevelLayout.Parse(Resources.Load<TextAsset>(LevelBootstrap.LevelResourceFolder + id).text);
        LevelRegistrySO registry = LevelRegistrySO.Load();
        float coins = 0f;
        foreach (var p in layout.placements)
        {
            var entry = registry.Find(p.key);
            var enemy = entry != null && entry.prefab != null ? entry.prefab.GetComponent<EnemyController>() : null;
            if (enemy != null) coins += ExpectedCoins(enemy.Data);
        }
        coins += ExpectedCoins(AssetDatabase.LoadAssetAtPath<EnemyDataSO>($"Assets/_GamePlay/Data/Enemy/{layout.boss}Data.asset"));
        return coins * layout.CoinMultiplier;
    }

    [Test]
    public void FullRun_FundsShrineUpgradesAndSetLevels_Level1StaysLean()
    {
        float[] perLevel = LevelProgress.Levels.Select(LevelCoins).ToArray();
        float run = perLevel.Sum();
        int shrine = System.Enum.GetValues(typeof(UpgradeType)).Cast<UpgradeType>()
            .Sum(t => Enumerable.Range(0, UpgradeTable.MaxLevel(t)).Sum(l => UpgradeTable.Cost(t, l)));
        int buySets = GearInventory.Offers.Where(o => o.price > 0).Sum(o => o.price);
        int oneSetToLv3 = GearInventory.CoinsPerLevel * (1 + 2);
        TestContext.WriteLine($"per level {string.Join(", ", perLevel.Select(c => c.ToString("0")))} | run {run:0} | shrine {shrine} sets {buySets}");
        Assert.LessOrEqual(perLevel[0], 60f, "Level1 không dư xu (nhịp đầu game)");
        for (int i = 1; i < perLevel.Length; i++)
            Assert.Greater(perLevel[i], perLevel[i - 1], $"{LevelProgress.Levels[i]} nhiều xu hơn màn trước");
        Assert.GreaterOrEqual(run, shrine + buySets + oneSetToLv3 - 300, "1 lượt ≈ đủ phần lớn nâng cấp đền + mua bộ + 1 bộ cấp 3");
        int allSetLevels = GearInventory.Offers.Length * GearInventory.CoinsPerLevel * (1 + 2 + 3 + 4);
        Assert.LessOrEqual(run, 0.6f * (shrine + buySets + allSetLevels), "không thừa xu tới mức nâng hết mọi thứ trong 1 lượt");
    }
}
