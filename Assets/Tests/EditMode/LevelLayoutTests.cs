using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

// Màn Level1 / Level2 (Resources/Levels/*.json + LevelRegistry.asset): đọc được, key prefab có thật,
// mọi placement đứng trên nền / trong biên, checkpoint trước boss, cổng có bia, hố nhảy qua được.
public class LevelLayoutTests
{
    private static readonly string[] LevelIds = { "Level1", "Level2" };

    private static LevelLayout Load(string id)
    {
        var json = Resources.Load<TextAsset>(LevelBootstrap.LevelResourceFolder + id);
        Assert.IsNotNull(json, $"thiếu Resources/Levels/{id}.json");
        var layout = LevelLayout.Parse(json.text);
        Assert.IsNotNull(layout, $"{id}.json không parse được");
        return layout;
    }

    [TestCaseSource(nameof(LevelIds))]
    public void Layout_Parses_WithTerrainAndPlacements(string id)
    {
        var layout = Load(id);
        Assert.AreEqual(id, layout.id);
        Assert.Greater(layout.terrain.Length, 3);
        Assert.Greater(layout.placements.Length, 10);
        Assert.Less(layout.minX, layout.maxX);
        Assert.IsFalse(string.IsNullOrEmpty(layout.nextScene), "thiếu nextScene");
    }

    [TestCaseSource(nameof(LevelIds))]
    public void Layout_PassesAllDesignRules(string id)
    {
        var registry = LevelRegistrySO.Load();
        Assert.IsNotNull(registry, "thiếu Resources/Levels/LevelRegistry.asset");
        var errors = Load(id).Validate(registry.Has);
        Assert.IsEmpty(errors, string.Join("\n", errors));
    }

    [Test]
    public void Registry_EveryKeyHasPrefab()
    {
        var registry = LevelRegistrySO.Load();
        Assert.IsNotNull(registry);
        foreach (var e in registry.prefabs)
            Assert.IsNotNull(e.prefab, $"key '{e.key}' chưa gán prefab");
        Assert.IsNotNull(registry.ground);
        Assert.IsNotNull(registry.solid);
        Assert.IsNotNull(registry.exitGate);
    }

    [TestCaseSource(nameof(LevelIds))]
    public void EveryPlacementKey_ResolvesToPrefab(string id)
    {
        var registry = LevelRegistrySO.Load();
        foreach (var p in Load(id).placements)
            Assert.IsTrue(registry.Has(p.key), $"{id}: key '{p.key}' không có prefab");
    }

    [TestCaseSource(nameof(LevelIds))]
    public void EveryPlacement_OnSolidGround_InsideBounds(string id)
    {
        var layout = Load(id);
        foreach (var p in layout.placements)
        {
            Assert.That(p.x, Is.InRange(layout.minX, layout.maxX), $"{p.key} x={p.x}");
            if (p.key == "CrumblePlatform") continue;
            Assert.IsNotNull(layout.SupportAt(p.x, p.y), $"{id}: {p.key} x={p.x} y={p.y} không có nền");
        }
    }

    [TestCaseSource(nameof(LevelIds))]
    public void Checkpoints_BeforeBossArena(string id)
    {
        var layout = Load(id);
        var shrines = layout.PlacementsOf("CheckpointShrine").Select(p => p.x).OrderBy(x => x).ToList();
        Assert.That(shrines.Count, Is.InRange(2, 3));
        Assert.IsTrue(shrines.All(x => x > layout.startX && x < layout.arenaMinX));
        Assert.LessOrEqual(layout.arenaMinX - shrines.Last(), 12f, "checkpoint cuối phải sát đấu trường");
    }

    [Test]
    public void Level1_EndsWithDemon_Level2_EndsWithUnmaker_AndLoops()
    {
        var l1 = Load("Level1");
        var l2 = Load("Level2");
        Assert.AreEqual("Demon", l1.boss);
        Assert.AreEqual("Unmaker", l2.boss);
        Assert.AreEqual("Level2", l1.nextScene);
        Assert.IsTrue(l2.finalLevel);
        Assert.AreEqual("Level1", l2.nextScene);
    }

    [Test]
    public void Level1_TeachesEveryNewElement()
    {
        var keys = new HashSet<string>(Load("Level1").placements.Select(p => p.key));
        foreach (string k in new[] { "Crate", "Pot", "SpikeTrap", "Pendulum", "Spider", "ExplosiveBarrel", "Shieldbearer", "Bomber", "Exploder", "CrumblePlatform" })
            Assert.IsTrue(keys.Contains(k), $"Level1 thiếu {k}");
    }

    [Test]
    public void Level2_HasGatePuzzlesAndVerticality()
    {
        var layout = Load("Level2");
        Assert.GreaterOrEqual(layout.PlacementsOf("Gate").Count(), 2);
        Assert.GreaterOrEqual(layout.PlacementsOf("BowTarget").Count(), 2);
        Assert.IsTrue(layout.terrain.Any(t => t.type == TerrainPiece.Ladder));
        Assert.IsTrue(layout.FloorPieces().Any(t => t.assist == "walljump"));
        Assert.Greater(layout.FloorPieces().Max(t => t.top) - LevelLayout.ArenaFloorY, 5f);
    }

    // Luật tự kiểm: layout lỗi phải bị Validate bắt
    [Test]
    public void Validate_CatchesWidePitAndFloatingPlacement()
    {
        var layout = Load("Level1");
        var floor = layout.FloorPieces();
        floor[1].x0 += 4f; // bậc -136..-128 thành -132..-128 => hố rộng 4 > MaxJumpGap
        layout.placements = layout.placements.Append(new Placement { key = "Pot", x = -100f, y = 5f }).ToArray();
        var errors = layout.Validate();
        Assert.IsTrue(errors.Any(e => e.Contains("không có nền")), string.Join("\n", errors));
        Assert.IsTrue(errors.Any(e => e.Contains("hố")), string.Join("\n", errors));
    }
}
