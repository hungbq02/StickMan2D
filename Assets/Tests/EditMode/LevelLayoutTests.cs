using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

// Màn Level1..Level8 (Resources/Levels/*.json + LevelRegistry.asset): đọc được, key prefab có thật,
// mọi placement đứng trên nền / trong biên, checkpoint trước boss, cổng có bia, hố nhảy qua được,
// bệ / đồ đều nhảy tới được, quái đứng chỗ trống, bia bắn được, đấu trường boss dựng bằng code ~20u.
public class LevelLayoutTests
{
    private static readonly string[] LevelIds = { "Level1", "Level2", "Level3", "Level4", "Level5", "Level6", "Level7", "Level8" };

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
            if (p.key == "CrumblePlatform" || LevelLayout.IsFlyingKey(p.key)) continue; // quái bay đặt được trên vực
            Assert.IsNotNull(layout.SupportAt(p.x, p.y), $"{id}: {p.key} x={p.x} y={p.y} không có nền");
        }
    }

    [TestCaseSource(nameof(LevelIds))]
    public void Checkpoints_BeforeBossArena(string id)
    {
        var layout = Load(id);
        var shrines = layout.PlacementsOf("CheckpointShrine").Select(p => p.x).OrderBy(x => x).ToList();
        Assert.That(shrines.Count, Is.InRange(2, layout.MaxCheckpoints));
        float previous = layout.startX;
        foreach (float x in shrines)
        {
            Assert.LessOrEqual(x - previous, LevelLayout.CheckpointSpacing, $"đền x={x} xa điểm hồi sinh trước");
            previous = x;
        }
        Assert.IsTrue(shrines.All(x => x > layout.startX && x < layout.arenaMinX));
        Assert.LessOrEqual(layout.arenaMinX - shrines.Last(), 12f, "checkpoint cuối phải sát đấu trường");
    }

    [Test]
    public void Levels_ChainInOrder_LastIsFinal_AndLoops()
    {
        string[] bosses = { "Demon", "Unmaker", "Demon", "Unmaker", "Demon", "Unmaker", "Unmaker", "AshKing" };
        var levels = LevelProgress.Levels;
        Assert.AreEqual(8, levels.Length);
        for (int i = 0; i < levels.Length; i++)
        {
            var layout = Load(levels[i]);
            bool last = i == levels.Length - 1;
            Assert.AreEqual(bosses[i], layout.boss, levels[i]);
            Assert.AreEqual(last, layout.finalLevel, $"{levels[i]}: chỉ màn cuối là finalLevel");
            Assert.AreEqual(last ? levels[0] : levels[i + 1], layout.nextScene, levels[i]);
        }
    }

    // LV-05: màn 3 / 4 dài hơn và phức tạp hơn màn 2, độ khó tăng dần 3 -> 4
    [TestCase("Level3", 1.4f, 1.6f, 4)]
    [TestCase("Level4", 1.75f, 2.0f, 5)]
    public void LaterLevels_LongerAndMoreComplex_ThanLevel2(string id, float minRatio, float maxRatio, int checkpoints)
    {
        var l2 = Load("Level2");
        var layout = Load(id);
        float len2 = l2.maxX - l2.minX, len = layout.maxX - layout.minX;
        Assert.That(len / len2, Is.InRange(minRatio, maxRatio), $"{id} dài {len} so với Level2 {len2}");
        Assert.GreaterOrEqual(layout.PlacementsOf("Gate").Count(), 2, "2 câu đố bia / cổng");
        Assert.AreEqual(checkpoints, layout.PlacementsOf("CheckpointShrine").Count());
        foreach (string k in new[] { "Shieldbearer", "Bomber", "Spider", "Exploder", "SpikeTrap", "Pendulum", "CrumblePlatform",
                                     "ArrowTurret", "ExplosiveBarrel", "HealthPickup", "Pot", "Crate" })
            Assert.IsTrue(layout.PlacementsOf(k).Any(), $"{id} thiếu {k}");
        Assert.IsTrue(layout.placements.Any(p => p.forceElite), "1 quái ép tinh anh (mini-boss)");
        Assert.IsTrue(layout.terrain.Any(t => t.type == TerrainPiece.Ladder));
        Assert.IsTrue(layout.FloorPieces().Any(t => t.assist == "walljump"));
        Assert.GreaterOrEqual(layout.terrain.Count(t => t.type == TerrainPiece.Platform), 4, "nhiều bệ một chiều");
        int enemies = layout.placements.Count(p => LevelLayout.IsEnemyKey(p.key));
        int enemies2 = l2.placements.Count(p => LevelLayout.IsEnemyKey(p.key));
        Assert.Greater(enemies, enemies2, $"{id} nhiều quái hơn Level2");
        Assert.IsFalse(string.IsNullOrEmpty(layout.theme), "màn 3 / 4 có theme riêng");
        Assert.IsNotNull(LevelRegistrySO.Load().FindTheme(layout.theme), $"thiếu theme {layout.theme} trong LevelRegistry");
    }

    [Test]
    public void Level4_HarderThanLevel3()
    {
        var l3 = Load("Level3");
        var l4 = Load("Level4");
        Assert.Greater(l4.maxX - l4.minX, l3.maxX - l3.minX);
        Assert.Greater(l4.placements.Count(p => LevelLayout.IsEnemyKey(p.key)), l3.placements.Count(p => LevelLayout.IsEnemyKey(p.key)));
        Assert.Greater(l4.placements.Where(p => LevelLayout.IsEnemyKey(p.key)).Average(p => p.eliteChance),
                       l3.placements.Where(p => LevelLayout.IsEnemyKey(p.key)).Average(p => p.eliteChance), "tỉ lệ tinh anh cao hơn");
    }

    [Test]
    public void Validate_CatchesCheckpointsTooFarApart()
    {
        var layout = Load("Level3");
        var shrine = layout.PlacementsOf("CheckpointShrine").OrderBy(p => p.x).First();
        shrine.x = layout.startX + LevelLayout.CheckpointSpacing + 5f; // đền 1 xa start quá 55
        Assert.IsTrue(layout.Validate().Any(e => e.Contains("cách điểm hồi sinh trước")));
        Assert.AreEqual(3, Load("Level2").MaxCheckpoints, "màn ngắn vẫn tối đa 3 đền");
    }

    [Test]
    public void Level1_TeachesEveryNewElement()
    {
        var keys = new HashSet<string>(Load("Level1").placements.Select(p => p.key));
        foreach (string k in new[] { "Crate", "Pot", "SpikeTrap", "Pendulum", "Spider", "ExplosiveBarrel", "Shieldbearer", "Bomber", "Exploder",
                                     "CrumblePlatform", "ArrowTurret", "BowTarget", "Gate", "CheckpointShrine", "MeleeEnemy" })
            Assert.IsTrue(keys.Contains(k), $"Level1 thiếu {k}");
    }

    [Test]
    public void Level1_IsCompact_WithOneWayPlatforms()
    {
        var layout = Load("Level1");
        Assert.LessOrEqual(layout.maxX - layout.minX, 130f, "màn 1 rút gọn ~125u");
        Assert.GreaterOrEqual(layout.terrain.Count(t => t.type == TerrainPiece.Platform), 2, "cần bệ một chiều");
    }

    [TestCaseSource(nameof(LevelIds))]
    public void Arena_WideEnough_TriggerAndBossInside_ExitPastPillar(string id)
    {
        var layout = Load(id);
        Assert.GreaterOrEqual(layout.ArenaWidth, LevelLayout.ArenaMinWidth);
        Assert.That(layout.ArenaTriggerX, Is.InRange(layout.arenaMinX + 1.5f, layout.arenaMaxX), "trigger phải cách cột trái");
        Assert.That(layout.ArenaBossX, Is.InRange(layout.ArenaTriggerX + 5f, layout.arenaMaxX - 1f), "boss ngủ trong đấu trường, xa trigger");
        Assert.Greater(layout.exitX, layout.arenaMaxX + LevelLayout.ArenaPillarWidth, "cổng ra sau cột phải");
    }

    // Hằng số tầm nhảy phải khớp chỉ số thật của player
    [Test]
    public void JumpConstants_MatchPlayerStats()
    {
        var stats = AssetDatabase.LoadAssetAtPath<PlayerStatsSO>("Assets/_GamePlay/Data/PlayerStats.asset");
        Assert.IsNotNull(stats);
        Assert.AreEqual(stats.jumpForce, LevelLayout.JumpSpeed, 1e-4f);
        Assert.AreEqual(stats.moveSpeed, LevelLayout.RunSpeed, 1e-4f);
        Assert.AreEqual(2.153f, LevelLayout.JumpApex, 0.01f);
        Assert.Greater(LevelLayout.JumpApex, LevelLayout.MaxStep);
        Assert.AreEqual(3.31f, LevelLayout.JumpReach(0f), 0.01f);
        Assert.Greater(LevelLayout.JumpReach(0f), LevelLayout.MaxJumpGap);
        Assert.AreEqual(2.10f, LevelLayout.JumpReach(LevelLayout.MaxStep), 0.01f);
        Assert.Greater(LevelLayout.JumpReach(-2f), LevelLayout.JumpReach(0f), "nhảy xuống thấp hơn bay xa hơn");
        Assert.Less(LevelLayout.JumpReach(LevelLayout.JumpApex + 0.1f), 0f, "cao hơn đỉnh nhảy = không tới");
    }

    private static TerrainPiece Piece(string type, float x0, float x1, float top, float thick = 0.25f) =>
        new TerrainPiece { type = type, x0 = x0, x1 = x1, top = top, bottom = top - thick };

    [Test]
    public void CanMove_OneWayFromBelow_SolidFromSide_TooHighOrFarFails()
    {
        var ground = Piece(TerrainPiece.Ground, 0f, 20f, 0f, 30f);
        Assert.IsTrue(LevelLayout.CanMove(ground, Piece(TerrainPiece.Platform, 5f, 8f, 1.8f)), "bệ một chiều ngay trên đầu: nhảy xuyên lên");
        Assert.IsFalse(LevelLayout.CanMove(ground, Piece(TerrainPiece.Platform, 5f, 8f, 2.6f)), "cao hơn MaxStep");
        Assert.IsTrue(LevelLayout.CanMove(ground, Piece(TerrainPiece.Block, 5f, 8f, 1.8f)), "khối đặc: nhảy lên từ cạnh bên");
        Assert.IsFalse(LevelLayout.CanMove(Piece(TerrainPiece.Ground, 5f, 8f, 0f, 30f), Piece(TerrainPiece.Block, 4f, 9f, 1.8f)),
            "khối đặc phủ kín đầu: không lên được");
        Assert.IsTrue(LevelLayout.CanMove(ground, Piece(TerrainPiece.Ground, 22.9f, 30f, 0f, 30f)), "hố 2.9");
        Assert.IsFalse(LevelLayout.CanMove(ground, Piece(TerrainPiece.Ground, 23.5f, 30f, 0f, 30f)), "hố 3.5 quá xa");
        Assert.IsFalse(LevelLayout.CanMove(ground, Piece(TerrainPiece.Platform, 22f, 25f, 2f)), "cách 2 mà cao 2: quá xa (tin 1.89)");
        Assert.IsTrue(LevelLayout.CanMove(Piece(TerrainPiece.Platform, 5f, 8f, 1.8f), ground), "bước khỏi bệ rơi xuống nền");
    }

    [Test]
    public void SegmentHitsBox_ClearAndBlocked()
    {
        var box = Rect.MinMaxRect(2f, 0f, 3f, 2f);
        Assert.IsTrue(LevelLayout.SegmentHitsBox(new Vector2(0f, 1f), new Vector2(5f, 1f), box));
        Assert.IsFalse(LevelLayout.SegmentHitsBox(new Vector2(0f, 3f), new Vector2(5f, 3f), box));
        Assert.IsFalse(LevelLayout.SegmentHitsBox(new Vector2(0f, 1f), new Vector2(1.9f, 1f), box), "dừng trước hộp");
        Assert.IsFalse(LevelLayout.SegmentHitsBox(new Vector2(0f, 2f), new Vector2(5f, 2f), box), "lướt mép trên không tính");
        Assert.IsTrue(LevelLayout.SegmentHitsBox(new Vector2(2.5f, -1f), new Vector2(2.5f, 5f), box), "bắn thẳng lên");
    }

    [Test]
    public void Validate_CatchesUnreachablePlatform()
    {
        var layout = Load("Level1");
        var platform = layout.terrain.First(t => t.type == TerrainPiece.Platform);
        float lift = LevelLayout.MaxStep + 0.6f - (platform.top - LevelLayout.ArenaFloorY);
        platform.top += lift;
        platform.bottom += lift;
        var errors = layout.Validate();
        Assert.IsTrue(errors.Any(e => e.Contains("không nhảy tới")), string.Join("\n", errors));
    }

    [Test]
    public void Validate_CatchesEnemyBesideSpikeOrPitEdge()
    {
        var layout = Load("Level1");
        var spike = layout.PlacementsOf("SpikeTrap").OrderBy(p => p.x).First();
        var enemy = layout.placements.First(p => p.key == "MeleeEnemy");
        enemy.x = spike.x + 1.5f;
        enemy.y = spike.y;
        var pit = layout.Pits().First(p => p.x > layout.minX + 1f);
        var shield = layout.placements.First(p => p.key == "Shieldbearer");
        shield.x = pit.y + 1f;
        shield.y = layout.SupportAt(pit.y + 0.5f, LevelLayout.ArenaFloorY, 3f)?.top ?? shield.y;
        var errors = layout.Validate();
        Assert.IsTrue(errors.Any(e => e.Contains("sát SpikeTrap")), string.Join("\n", errors));
        Assert.IsTrue(errors.Any(e => e.Contains("mép rơi")), string.Join("\n", errors));
    }

    [Test]
    public void Validate_CatchesBowTargetBehindCover()
    {
        var layout = Load("Level1");
        var target = layout.PlacementsOf("BowTarget").First();
        var gate = layout.FindById(target.links[0]);
        // khối đặc phủ hết đường tới từ trước bia tới sát cổng: đáy thấp hơn bia, đỉnh quá cao để đứng lên
        var cover = new TerrainPiece { type = TerrainPiece.Block, x0 = target.x - 15f, x1 = gate.x - 0.5f, top = target.y + target.h + 4f, bottom = target.y + 2f };
        layout.terrain = layout.terrain.Append(cover).ToArray();
        var errors = layout.Validate();
        Assert.IsTrue(errors.Any(e => e.Contains("không bắn được")), string.Join("\n", errors));
    }

    [Test]
    public void StandsOnOneWay_OnlyWhenAboveTopAndNotRising()
    {
        Assert.IsTrue(GroundCheck.StandsOnOneWay(1.08f, 1f, 0f), "đứng trên bệ");
        Assert.IsTrue(GroundCheck.StandsOnOneWay(1.08f, 1f, -5f), "rơi xuống bệ");
        Assert.IsFalse(GroundCheck.StandsOnOneWay(1.08f, 1f, 6f), "đang bay lên xuyên bệ");
        Assert.IsFalse(GroundCheck.StandsOnOneWay(0.8f, 1f, -2f), "chân còn dưới mặt bệ");
    }

    [Test]
    public void ArenaPillars_SunkOffset_EasesFromHiddenToRaised()
    {
        Assert.AreEqual(10f, ArenaPillars.SunkOffset(0f, 10f), 1e-4f);
        Assert.AreEqual(0f, ArenaPillars.SunkOffset(1f, 10f), 1e-4f);
        float prev = 10f;
        for (float t = 0.1f; t <= 1.001f; t += 0.1f)
        {
            float v = ArenaPillars.SunkOffset(t, 10f);
            Assert.Less(v, prev, "trồi lên đơn điệu");
            prev = v;
        }
        Assert.Less(ArenaPillars.SunkOffset(0.5f, 10f), 2f, "ease-out: nửa thời gian đã lên > 80%");
    }

    [Test]
    public void Level2_HasGatePuzzlesAndVerticality()
    {
        var layout = Load("Level2");
        Assert.That(layout.maxX - layout.minX, Is.InRange(150f, 175f), "màn 2 rút gọn ~165u");
        Assert.GreaterOrEqual(layout.PlacementsOf("Gate").Count(), 1);
        Assert.GreaterOrEqual(layout.PlacementsOf("BowTarget").Count(), 1);
        foreach (string k in new[] { "Axeman", "Knight", "Stalker" })
            Assert.IsTrue(layout.PlacementsOf(k).Any(), $"Level2 thiếu quái nặng {k}");
        Assert.GreaterOrEqual(layout.terrain.Count(t => t.type == TerrainPiece.Platform), 2, "cần bệ một chiều");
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
        floor[1].x0 += 4f; // bậc thứ 2 lùi 4 => hố rộng 4 > MaxJumpGap
        layout.placements = layout.placements.Append(new Placement { key = "Pot", x = floor[0].x0 + 3f, y = 5f }).ToArray();
        var errors = layout.Validate();
        Assert.IsTrue(errors.Any(e => e.Contains("không có nền")), string.Join("\n", errors));
        Assert.IsTrue(errors.Any(e => e.Contains("hố")), string.Join("\n", errors));
    }

    // LV-07: bậc boss nhân máu / damage; Level3 = Demon bậc 2 (không lùi so với Unmaker L2); phần thưởng Void theo rewardGear, không theo finalLevel
    [Test]
    public void BossTier_Multipliers()
    {
        var l = new LevelLayout { bossTier = 0 };
        Assert.AreEqual(1f, l.BossHealthMultiplier, 1e-4f);
        l.bossTier = 1;
        Assert.AreEqual(1f, l.BossDamageMultiplier, 1e-4f);
        l.bossTier = 2;
        Assert.AreEqual(1.5f, l.BossHealthMultiplier, 1e-4f);
        Assert.AreEqual(1.25f, l.BossDamageMultiplier, 1e-4f);
        l.bossTier = 3;
        Assert.AreEqual(2f, l.BossHealthMultiplier, 1e-4f);
    }

    [Test]
    public void Level3_BossTier2_OnlyLevel4_RewardsVoid()
    {
        Assert.AreEqual(2, Load("Level3").bossTier, "Demon L3 mạnh hơn Demon L1");
        Assert.LessOrEqual(Load("Level1").bossTier, 1);
        foreach (var id in LevelIds)
            Assert.AreEqual(id == "Level4" ? "void" : "", Load(id).rewardGear ?? "", id);
    }

    // LV-08: Act II (Level5 / Level6) sau màn Void: dài hơn, nhiều quái + tinh anh hơn Level4, boss bậc cao hơn
    [Test]
    public void ActTwo_HarderThanLevel4()
    {
        var l4 = Load("Level4"); var l5 = Load("Level5"); var l6 = Load("Level6");
        float Len(LevelLayout l) => l.maxX - l.minX;
        int Enemies(LevelLayout l) => l.placements.Count(p => EnemyKeysForTest.Contains(p.key));
        Assert.Greater(Len(l5), Len(l4));
        Assert.Greater(Len(l6), Len(l5));
        Assert.Greater(Enemies(l5), Enemies(l4));
        Assert.GreaterOrEqual(Enemies(l6), Enemies(l5));
        Assert.AreEqual(3, l5.bossTier);
        Assert.AreEqual(2, l6.bossTier);
        Assert.AreEqual("Level5", l4.nextScene, "Void ở Level4 rồi sang Act II");
        Assert.IsFalse(l4.finalLevel);
    }

    // LV-09: Level7 / Level8 nối tiếp Act II — nhiều quái + tinh anh hơn, boss bậc cao nhất ở màn cuối
    [Test]
    public void ActTwo_Level7And8_ClimbFurther()
    {
        var l6 = Load("Level6"); var l7 = Load("Level7"); var l8 = Load("Level8");
        int Enemies(LevelLayout l) => l.placements.Count(p => EnemyKeysForTest.Contains(p.key));
        float Elite(LevelLayout l) => (float)l.placements.Where(p => EnemyKeysForTest.Contains(p.key))
            .Average(p => p.forceElite ? 1f : Mathf.Max(0f, p.eliteChance));
        Assert.Greater(Enemies(l7), Enemies(l6));
        Assert.Greater(Enemies(l8), Enemies(l7));
        Assert.Greater(Elite(l7), Elite(l6) - 0.02f);
        Assert.Greater(Elite(l8), Elite(l7) - 0.02f);
        Assert.AreEqual(3, l7.bossTier);
        Assert.AreEqual(4, l8.bossTier);
        Assert.AreEqual("Level7", l6.nextScene);
        Assert.IsFalse(l6.finalLevel);
        Assert.AreEqual("Level8", l7.nextScene);
        Assert.IsTrue(l8.finalLevel, "Level8 = màn cuối");
        Assert.Greater(l8.maxX - l8.minX, l7.maxX - l7.minX - 40f);
    }

    private static readonly string[] EnemyKeysForTest =
        { "MeleeEnemy", "Axeman", "Knight", "Stalker", "Imp", "Spider", "Shieldbearer", "Bomber", "Exploder",
          "AshWraith", "CinderAcolyte", "MagmaBurrower" };
}
