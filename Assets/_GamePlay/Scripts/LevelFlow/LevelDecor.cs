using System.Collections.Generic;
using UnityEngine;

// Rải đồ trang trí nền (bia mộ, cột gãy, đá, bụi khô, cờ rách) lên nền đất của màn dựng từ json (thuần C#, có EditMode test).
// Tất định theo seed (cùng màn => cùng chỗ), cách nhau minGap..maxGap, tránh mép khối, chỗ đặt vật / quái, và đấu trường boss.
public static class LevelDecor
{
    public struct Spot
    {
        public float x, y;
        public int sprite;
        public bool flip;
    }

    public static List<Spot> Scatter(IEnumerable<TerrainPiece> floor, IReadOnlyList<float> avoidX, float arenaMin, float arenaMax,
                                     int spriteCount, int seed, float minGap = 4.5f, float maxGap = 8f,
                                     float edgeMargin = 0.8f, float avoidRadius = 1.2f)
    {
        var spots = new List<Spot>();
        if (spriteCount <= 0 || floor == null) return spots;
        var rng = new System.Random(seed);
        foreach (TerrainPiece t in floor)
        {
            if (t == null || (t.type != TerrainPiece.Ground && t.type != TerrainPiece.Block)) continue;
            for (float x = t.x0 + edgeMargin + (float)rng.NextDouble() * minGap; x <= t.x1 - edgeMargin;
                 x += minGap + (float)rng.NextDouble() * (maxGap - minGap))
            {
                if (arenaMax > arenaMin && x >= arenaMin - 1f && x <= arenaMax + 1f) continue;
                if (Near(x, avoidX, avoidRadius)) continue;
                spots.Add(new Spot { x = x, y = t.top, sprite = rng.Next(spriteCount), flip = rng.Next(2) == 1 });
            }
        }
        return spots;
    }

    private static bool Near(float x, IReadOnlyList<float> xs, float r)
    {
        if (xs == null) return false;
        for (int i = 0; i < xs.Count; i++)
            if (Mathf.Abs(xs[i] - x) < r) return true;
        return false;
    }
}
