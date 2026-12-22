using System;
using System.Collections.Generic;
using UnityEngine;

// Dữ liệu một màn đọc từ Resources/Levels/<tên scene>.json (JsonUtility).
// File json sinh bởi Docs/levels/build_levels.py — sửa màn ở đó rồi chạy lại, không sửa tay json.
// Toạ độ = toạ độ world. Đấu trường boss arenaMinX..arenaMaxX (sàn phẳng ở ArenaFloorY) do LevelBuilder dựng bằng code:
// dời boss + trigger BossEncounter của scene vào đó, 2 cột đá (ArenaPillars) ở hai đầu trồi lên khi vào trận.
[Serializable]
public class LevelLayout
{
    public const float ArenaFloorY = -2.27f;  // mặt sàn đấu trường boss trong SampleScene (bản sao Level1/Level2)
    public const float MaxStep = 2.0f;        // bậc cao nhất leo bằng nhảy thường (nhảy tối đa ≈ 2.15)
    public const float MaxJumpGap = 3.0f;     // hố rộng nhất nhảy qua khi chạy (≈ 3.3 không dash)
    public const float PlayerPivotHeight = 1.35f; // pivot player cao hơn chân (collider 1.75, offset -0.44)

    // Tầm nhảy (khớp build_levels.py): Data/PlayerStats jumpForce 13, moveSpeed 5; trọng lực 9.81 × gravityScale 4 của Player.
    // => đỉnh nhảy 2.153 (MaxStep 2.0), xa cùng độ cao 3.31 (MaxJumpGap 3.0). Không tính dash (dư an toàn).
    public const float JumpSpeed = 13f;
    public const float RunSpeed = 5f;
    public const float PlayerGravity = 9.81f * 4f;
    public const float ReachMargin = 0.9f;       // chỉ tin 90% tầm xa lý thuyết

    // Đấu trường boss dựng bằng code
    public const float ArenaMinWidth = 18f;
    public const float ArenaPillarWidth = 1f;    // cột đá ở [min-1, min] và [max, max+1]
    public const float ArenaTriggerInset = 2.5f; // trigger vào trận cách cột trái (player đã qua hẳn chỗ cột trồi)

    // Quái đứng chỗ trống / bia bắn được
    public const float EnemyEdgeClearance = 2f;
    public const float EnemyHazardClearance = 2f;
    public const float BowShotRange = 10f;
    public const float BowShoulderHeight = 1.2f;
    public const float BowTargetRadius = 0.3f;
    // Checkpoint: điểm hồi sinh liền nhau (start, các đền) cách ≤ CheckpointSpacing; số đền tối đa = max(3, dài màn / CheckpointPerUnits)
    public const float CheckpointSpacing = 55f;
    public const float CheckpointPerUnits = 50f;
    public const float StepEpsilon = 1e-3f; // sai số float khi so bậc đúng bằng MaxStep
    // Bậc boss: mỗi bậc trên 1 => máu +50%, damage +25%
    public const float BossHealthPerTier = 0.5f;
    public const float BossDamagePerTier = 0.25f;
    public float BossHealthMultiplier => 1f + BossHealthPerTier * Mathf.Max(0, bossTier - 1);
    public float BossDamageMultiplier => 1f + BossDamagePerTier * Mathf.Max(0, bossTier - 1);
    private static readonly string[] EnemyKeys = { "MeleeEnemy", "Axeman", "Knight", "Stalker", "Imp", "Spider", "Shieldbearer", "Bomber", "Exploder",
                                                   "AshWraith", "CinderAcolyte", "MagmaBurrower" };
    // quái bay (EN-20): đặt được trên vực / không cần mặt đứng (y = độ cao gốc tham chiếu), không xét mép rơi / bẫy / tầm với
    private static readonly string[] FlyingEnemyKeys = { "AshWraith" };
    // đồ không cần player đứng tới (mặt đỡ chúng không phải kiểm tầm với)
    private static readonly string[] NoReachKeys = { "BowTarget", "Gate", "Pendulum", "ArrowTurret", "SpikeTrap", "CrumblePlatform" };

    public string id;
    public string title;          // dòng lớn lúc vào màn ("LEVEL 1")
    public string subtitle;       // tên màn
    public string nextScene;      // scene nạp sau khi qua màn
    public bool finalLevel;       // qua màn này = thắng game (hiện thông báo rồi nạp nextScene)
    public string boss;           // tên boss giữ lại (khớp tên GameObject boss trong scene: Demon / Unmaker)
    public int bossTier;          // bậc boss (≤ 1 = gốc): máu × BossHealthMultiplier, damage × BossDamageMultiplier (LV-07)
    public string rewardGear;     // bộ trang bị trao khi hạ boss màn này lần đầu ("" = không; EQ-05 Void ở Level4)
    public float coinMultiplier;  // xu quái rơi × hệ số này (EC-01; ≤ 0 = 1) — màn sau nhiều xu hơn cho nâng cấp bộ
    public float CoinMultiplier => coinMultiplier > 0f ? coinMultiplier : 1f;
    public float arenaMinX, arenaMaxX;
    public float startX, startY;  // y = mặt đứng chỗ xuất phát
    public float exitX, exitY;
    public float deathY;          // rơi thấp hơn => chết (hố)
    public float minX, maxX, minY, maxY; // biên level = biên camera
    public string theme;          // "" = bộ hình gốc, "L2" / "L3" / "L4" = theme trong LevelRegistrySO.themes
    public TerrainPiece[] terrain = new TerrainPiece[0];
    public Placement[] placements = new Placement[0];

    public static LevelLayout Parse(string json)
    {
        if (string.IsNullOrEmpty(json)) return null;
        var layout = JsonUtility.FromJson<LevelLayout>(json);
        if (layout == null) return null;
        layout.terrain ??= new TerrainPiece[0];
        layout.placements ??= new Placement[0];
        foreach (var p in layout.placements) p.links ??= new string[0];
        return layout;
    }

    // Mặt đứng (ground / block / platform) có đỉnh = y tại x
    public TerrainPiece SupportAt(float x, float y, float tolerance = 0.05f)
    {
        foreach (var t in terrain)
            if (t.IsSupport && x >= t.x0 - 0.01f && x <= t.x1 + 0.01f && Mathf.Abs(t.top - y) <= tolerance)
                return t;
        return null;
    }

    // Các mảnh "ground" (nền chính) theo thứ tự x
    public List<TerrainPiece> FloorPieces()
    {
        var list = new List<TerrainPiece>();
        foreach (var t in terrain) if (t.type == TerrainPiece.Ground) list.Add(t);
        list.Sort((a, b) => a.x0.CompareTo(b.x0));
        return list;
    }

    // Hố = khoảng trống giữa các mảnh nền chính trong [minX, maxX]
    public List<Vector2> Pits()
    {
        var pits = new List<Vector2>();
        float cursor = minX;
        foreach (var g in FloorPieces())
        {
            if (g.x0 > cursor + 0.01f) pits.Add(new Vector2(cursor, g.x0));
            cursor = Mathf.Max(cursor, g.x1);
        }
        if (maxX > cursor + 0.01f) pits.Add(new Vector2(cursor, maxX));
        return pits;
    }

    public float ArenaWidth => arenaMaxX - arenaMinX;
    // Màn dài được thêm đền (màn ≤ 199u: tối đa 3 như Level1/2)
    public int MaxCheckpoints => Mathf.Max(3, Mathf.FloorToInt((maxX - minX) / CheckpointPerUnits));
    public float ArenaTriggerX => arenaMinX + ArenaTriggerInset;
    // Chỗ boss ngủ: lệch về phía cổng ra (Demon cũ đứng cách tường phải 4 trong đấu trường 11)
    public float ArenaBossX => arenaMaxX - Mathf.Min(6f, ArenaWidth * 0.3f);

    public static bool IsEnemyKey(string key) => Array.IndexOf(EnemyKeys, key) >= 0;
    public static bool IsFlyingKey(string key) => Array.IndexOf(FlyingEnemyKeys, key) >= 0;

    public IEnumerable<Placement> PlacementsOf(string key)
    {
        foreach (var p in placements) if (p.key == key) yield return p;
    }

    public Placement FindById(string placementId)
    {
        if (string.IsNullOrEmpty(placementId)) return null;
        foreach (var p in placements) if (p.id == placementId) return p;
        return null;
    }

    // Kiểm tra luật thiết kế; trả danh sách lỗi (rỗng = hợp lệ). keyExists == null => bỏ qua kiểm key prefab.
    public List<string> Validate(Func<string, bool> keyExists = null)
    {
        var errors = new List<string>();
        void Err(string msg) => errors.Add($"[{id}] {msg}");

        if (string.IsNullOrEmpty(id)) Err("thiếu id");
        if (minX >= maxX || minY >= maxY) Err("biên level sai");
        if (deathY > ArenaFloorY - 2f) Err($"deathY {deathY} quá cao (phải thấp hơn nền ít nhất 2)");
        if (terrain.Length == 0) Err("không có terrain");

        foreach (var t in terrain)
        {
            if (!TerrainPiece.IsKnownType(t.type)) Err($"loại terrain lạ '{t.type}'");
            if (t.x1 <= t.x0 || t.top <= t.bottom) Err($"terrain {t.type} {t.x0}..{t.x1} kích thước sai");
        }

        // nền chính không chồng nhau
        var floor = FloorPieces();
        for (int i = 1; i < floor.Count; i++)
            if (floor[i].x0 < floor[i - 1].x1 - 0.01f) Err($"ground chồng nhau tại x={floor[i].x0}");

        if (SupportAt(startX, startY) == null) Err($"điểm xuất phát ({startX}, {startY}) không đứng trên nền");
        if (SupportAt(exitX, exitY) == null) Err($"cổng ra ({exitX}, {exitY}) không đứng trên nền");
        if (startX < minX || startX > maxX || exitX < minX || exitX > maxX) Err("start / exit ngoài biên");

        // đấu trường: sàn phẳng liền ở ArenaFloorY, cổng ra sau đấu trường
        for (float x = arenaMinX; x <= arenaMaxX; x += 0.5f)
            if (SupportAt(x, ArenaFloorY) == null) { Err($"sàn đấu trường hở tại x={x}"); break; }
        if (exitX <= arenaMaxX + ArenaPillarWidth + 0.5f) Err("cổng ra phải nằm sau đấu trường (sau cột phải)");
        if (ArenaWidth < ArenaMinWidth) Err($"đấu trường rộng {ArenaWidth:0.#} < {ArenaMinWidth}");
        if (string.IsNullOrEmpty(boss)) Err("thiếu boss");

        foreach (var p in placements)
        {
            if (string.IsNullOrEmpty(p.key)) { Err("placement thiếu key"); continue; }
            if (keyExists != null && !keyExists(p.key)) Err($"key prefab không có trong registry: {p.key}");
            if (p.x < minX || p.x > maxX || p.y + p.h < minY || p.y + p.h > maxY) Err($"{p.key} x={p.x} ngoài biên");
            // CrumblePlatform tự là nền (y = đỉnh của nó); còn lại phải có mặt đứng ở y
            if (p.key != "CrumblePlatform" && !IsFlyingKey(p.key) && SupportAt(p.x, p.y) == null) Err($"{p.key} x={p.x} y={p.y} không có nền bên dưới");
            if (p.x > arenaMinX - ArenaPillarWidth - 0.5f && p.x < arenaMaxX + ArenaPillarWidth + 0.5f)
                Err($"{p.key} x={p.x} nằm trong đấu trường boss / chỗ cột đá");
        }

        // checkpoint: 2..MaxCheckpoints đền, đều trước đấu trường, cách nhau ≤ CheckpointSpacing, đền cuối gần cửa đấu trường
        var shrines = new List<float>();
        foreach (var p in PlacementsOf("CheckpointShrine")) shrines.Add(p.x);
        shrines.Sort();
        if (shrines.Count < 2 || shrines.Count > MaxCheckpoints) Err($"cần 2–{MaxCheckpoints} checkpoint, có {shrines.Count}");
        float previousSpawn = startX;
        foreach (float x in shrines)
        {
            if (x - previousSpawn > CheckpointSpacing + 0.001f) Err($"checkpoint x={x} cách điểm hồi sinh trước {x - previousSpawn:0.#} > {CheckpointSpacing}");
            previousSpawn = x;
        }
        foreach (float x in shrines)
            if (x >= arenaMinX || x <= startX) Err($"checkpoint x={x} phải nằm giữa start và đấu trường");
        if (shrines.Count > 0 && arenaMinX - shrines[shrines.Count - 1] > 12f) Err("checkpoint cuối cách đấu trường > 12");

        // bia cung -> cổng: link tồn tại, là Gate, bia ở phía người chơi đi tới (trái cổng); cổng có tường chắn phía trên
        foreach (var target in PlacementsOf("BowTarget"))
        {
            if (target.links.Length == 0) Err($"BowTarget x={target.x} không nối cổng nào");
            foreach (string link in target.links)
            {
                var gate = FindById(link);
                if (gate == null || gate.key != "Gate") { Err($"BowTarget x={target.x} nối tới '{link}' không phải Gate"); continue; }
                if (target.x >= gate.x) Err($"BowTarget x={target.x} phải ở phía trước cổng x={gate.x}");
            }
        }
        foreach (var gate in PlacementsOf("Gate"))
        {
            bool linked = false;
            foreach (var target in PlacementsOf("BowTarget"))
                if (Array.IndexOf(target.links, gate.id) >= 0) linked = true;
            if (!linked) Err($"Gate {gate.id} không có bia nào mở");
            if (!HasWallAbove(gate.x, gate.y + Gate3)) Err($"Gate {gate.id} không có tường chắn phía trên (nhảy qua được)");
        }

        // hố: phần không có chỗ đặt chân (crumble / block / platform) không rộng quá MaxJumpGap
        foreach (var pit in Pits())
        {
            if (pit.x <= minX + 0.01f || pit.y >= maxX - 0.01f) { Err($"hố chạm mép level {pit.x}..{pit.y}"); continue; }
            float hole = LargestHole(pit.x, pit.y);
            if (hole > MaxJumpGap + 0.01f) Err($"hố {pit.x}..{pit.y}: khoảng trống {hole:0.0} > {MaxJumpGap}");
        }

        // bậc lên: cao hơn MaxStep phải có trợ giúp (thang / bật tường / bậc trung gian)
        for (int i = 1; i < floor.Count; i++)
        {
            var lo = floor[i - 1];
            var hi = floor[i];
            if (Mathf.Abs(hi.x0 - lo.x1) > 0.01f) continue; // cách nhau bởi hố => luật hố
            float rise = hi.top - lo.top;
            if (rise <= MaxStep) continue;
            if (!HasAssist(lo, hi)) Err($"bậc x={hi.x0} cao {rise:0.0} không có thang / tường bật / bậc trung gian (assist='{hi.assist}')");
        }

        // tầm với: mọi bệ một chiều + mặt đỡ đồ / quái phải tới được từ điểm xuất phát
        var reach = ReachableSupports();
        foreach (var t in terrain)
            if (t.type == TerrainPiece.Platform && !reach.Contains(t))
                Err($"bệ {t.x0}..{t.x1} cao {t.top - ArenaFloorY:0.0} không nhảy tới được");
        foreach (var p in placements)
        {
            if (string.IsNullOrEmpty(p.key) || Array.IndexOf(NoReachKeys, p.key) >= 0 || IsFlyingKey(p.key)) continue;
            var s = SupportAt(p.x, p.y);
            if (s != null && !reach.Contains(s)) Err($"{p.key} x={p.x} đứng trên mặt không tới được");
        }

        // quái đứng chỗ trống: cách mép rơi + vùng nguy hiểm của bẫy
        foreach (var p in placements)
        {
            if (!IsEnemyKey(p.key) || IsFlyingKey(p.key)) continue;
            var s = SupportAt(p.x, p.y);
            if (s == null) continue;
            if ((p.x - s.x0 < EnemyEdgeClearance - 0.001f && IsDropEdge(s, s.x0, -1))
                || (s.x1 - p.x < EnemyEdgeClearance - 0.001f && IsDropEdge(s, s.x1, 1)))
                Err($"{p.key} x={p.x} đứng sát mép rơi");
            foreach (var hz in placements)
            {
                float radius = HazardRadius(hz);
                if (radius < 0f || Mathf.Abs(hz.y - p.y) > 1.5f) continue;
                if (Mathf.Abs(p.x - hz.x) - radius < EnemyHazardClearance - 0.001f) Err($"{p.key} x={p.x} đứng sát {hz.key} x={hz.x}");
            }
        }

        // bia mở cổng: gần cổng, bắn được (đường thẳng không vướng địa hình) từ chỗ đứng tới được phía trước cổng
        foreach (var target in PlacementsOf("BowTarget"))
            foreach (string link in target.links)
            {
                var gate = FindById(link);
                if (gate == null || gate.key != "Gate") continue;
                if (gate.x - target.x > BowShotRange) Err($"BowTarget x={target.x} cách cổng {link} > {BowShotRange}");
                if (!TargetHittable(target, gate.x, reach)) Err($"BowTarget x={target.x} không bắn được từ phía trước cổng {link}");
            }
        return errors;
    }

    // ---------- tầm nhảy / tầm với ----------

    // Quãng ngang tối đa khi chạy nhảy tới mặt cao hơn `rise` (âm = thấp hơn); -1 nếu không với tới
    public static float JumpReach(float rise)
    {
        float disc = JumpSpeed * JumpSpeed - 2f * PlayerGravity * rise;
        if (disc < 0f) return -1f;
        return RunSpeed * (JumpSpeed + Mathf.Sqrt(disc)) / PlayerGravity;
    }

    public static float JumpApex => JumpSpeed * JumpSpeed / (2f * PlayerGravity);

    // Từ mặt a tới được mặt b bằng đi / nhảy thường (không dash, không thang)
    public static bool CanMove(TerrainPiece a, TerrainPiece b)
    {
        float rise = b.top - a.top;
        if (rise > MaxStep + 0.001f) return false;
        float gap = Mathf.Max(b.x0 - a.x1, a.x0 - b.x1);
        if (gap > 0.001f) return gap <= JumpReach(rise) * ReachMargin;
        if (rise > 0.001f)
        {
            if (b.type == TerrainPiece.Platform) // bệ một chiều: nhảy thẳng xuyên lên từ ngay bên dưới
                return Mathf.Min(a.x1, b.x1) - Mathf.Max(a.x0, b.x0) >= 0.3f;
            return a.x0 < b.x0 - 0.3f || a.x1 > b.x1 + 0.3f; // khối đặc: lên từ cạnh bên
        }
        return b.x0 < a.x0 - 0.3f || b.x1 > a.x1 + 0.3f;   // bước khỏi mép a rơi xuống b
    }

    // Mặt đứng: ground / block / platform + bục sụp (mảnh tạm type "crumble")
    public List<TerrainPiece> Supports()
    {
        var list = new List<TerrainPiece>();
        foreach (var t in terrain) if (t.IsSupport) list.Add(t);
        foreach (var p in PlacementsOf("CrumblePlatform"))
            list.Add(new TerrainPiece { type = TerrainPiece.Crumble, x0 = p.x - TerrainPiece.CrumbleHalfWidth, x1 = p.x + TerrainPiece.CrumbleHalfWidth, top = p.y, bottom = p.y - 0.34f });
        return list;
    }

    // Các mặt đứng tới được từ điểm xuất phát: đi / nhảy (CanMove), thang (nối mọi mặt chạm thang), bậc có assist hợp lệ
    public HashSet<TerrainPiece> ReachableSupports()
    {
        var sp = Supports();
        int n = sp.Count;
        var adj = new List<int>[n];
        for (int i = 0; i < n; i++)
        {
            adj[i] = new List<int>();
            for (int j = 0; j < n; j++)
                if (i != j && CanMove(sp[i], sp[j])) adj[i].Add(j);
        }
        foreach (var lad in terrain)
        {
            if (lad.type != TerrainPiece.Ladder) continue;
            float cx = (lad.x0 + lad.x1) * 0.5f;
            var touch = new List<int>();
            for (int i = 0; i < n; i++)
                if (sp[i].top >= lad.bottom - 0.5f && sp[i].top <= lad.top + 0.5f && cx >= sp[i].x0 - 1f && cx <= sp[i].x1 + 1f)
                    touch.Add(i);
            foreach (int i in touch)
                foreach (int j in touch)
                    if (i != j) adj[i].Add(j);
        }
        var floor = FloorPieces();
        for (int k = 1; k < floor.Count; k++)
        {
            var lo = floor[k - 1];
            var hi = floor[k];
            if (Mathf.Abs(hi.x0 - lo.x1) <= 0.01f && !string.IsNullOrEmpty(hi.assist) && HasAssist(lo, hi))
                adj[sp.IndexOf(lo)].Add(sp.IndexOf(hi));
        }

        var seen = new HashSet<int>();
        var todo = new Stack<int>();
        for (int i = 0; i < n; i++)
            if (startX >= sp[i].x0 - 0.01f && startX <= sp[i].x1 + 0.01f && Mathf.Abs(sp[i].top - startY) <= 0.05f && seen.Add(i))
                todo.Push(i);
        while (todo.Count > 0)
            foreach (int j in adj[todo.Pop()])
                if (seen.Add(j)) todo.Push(j);
        var result = new HashSet<TerrainPiece>();
        foreach (int i in seen) result.Add(sp[i]);
        return result;
    }

    // Mép rơi: bước qua mép không còn mặt đứng ngang / cao hơn (thấp hơn > 0.6 coi là rơi)
    private bool IsDropEdge(TerrainPiece s, float edge, int side)
    {
        float probe = edge + side * 0.1f;
        foreach (var t in terrain)
            if (t != s && t.IsSupport && probe >= t.x0 - 0.01f && probe <= t.x1 + 0.01f && t.top >= s.top - 0.6f)
                return false;
        return true;
    }

    // Bán kính vùng nguy hiểm theo x; < 0 = không phải bẫy
    public static float HazardRadius(Placement p)
    {
        if (p.key == "SpikeTrap") return 0.5f;
        if (p.key == "Pendulum") return (p.length > 0f ? p.length : 2.5f) * Mathf.Sin(60f * Mathf.Deg2Rad) + 0.55f; // biên độ 60°, bladeRadius
        return -1f;
    }

    // ---------- bia cung ----------

    // Có chỗ đứng tới được trước cổng (cách 1..BowShotRange, góc ≥ -45°) bắn thẳng trúng một điểm của bia mà không vướng địa hình
    public bool TargetHittable(Placement target, float gateX, HashSet<TerrainPiece> reach)
    {
        float cx = target.x, cy = target.y + target.h, k = BowTargetRadius * 0.9f;
        var aims = new[] { new Vector2(cx, cy), new Vector2(cx, cy + k), new Vector2(cx - k, cy), new Vector2(cx + k, cy), new Vector2(cx, cy - k) };
        foreach (var s in reach)
        {
            if (s.type == TerrainPiece.Crumble) continue;
            for (float x = s.x0 + 0.3f; x <= s.x1 - 0.3f + 0.0001f; x += 0.5f)
            {
                if (x >= gateX - 0.6f) continue;
                var from = new Vector2(x, s.top + BowShoulderHeight);
                foreach (var aim in aims)
                {
                    float dist = Vector2.Distance(from, aim);
                    if (dist > BowShotRange || dist < 1f) continue;
                    if (Mathf.Atan2(aim.y - from.y, Mathf.Abs(aim.x - from.x)) * Mathf.Rad2Deg < -45f) continue;
                    bool blocked = false;
                    foreach (var o in terrain)
                        if (o.type != TerrainPiece.Ladder && SegmentHitsBox(from, aim, Rect.MinMaxRect(o.x0, o.bottom, o.x1, o.top)))
                        {
                            blocked = true;
                            break;
                        }
                    if (!blocked) return true;
                }
            }
        }
        return false;
    }

    // Đoạn a-b cắt phần trong của hộp (thu 0.01 mỗi cạnh: chạm mép không tính) — Liang–Barsky
    public static bool SegmentHitsBox(Vector2 a, Vector2 b, Rect box)
    {
        const float eps = 0.01f;
        float x0 = box.xMin + eps, y0 = box.yMin + eps, x1 = box.xMax - eps, y1 = box.yMax - eps;
        if (x0 >= x1 || y0 >= y1) return false;
        float t0 = 0f, t1 = 1f, dx = b.x - a.x, dy = b.y - a.y;
        float[] p = { -dx, dx, -dy, dy };
        float[] q = { a.x - x0, x1 - a.x, a.y - y0, y1 - a.y };
        for (int i = 0; i < 4; i++)
        {
            if (Mathf.Abs(p[i]) < 1e-9f)
            {
                if (q[i] < 0f) return false;
                continue;
            }
            float t = q[i] / p[i];
            if (p[i] < 0f) t0 = Mathf.Max(t0, t);
            else t1 = Mathf.Min(t1, t);
            if (t0 > t1) return false;
        }
        return true;
    }

    private const float Gate3 = 3f; // chiều cao song sắt cổng

    private bool HasWallAbove(float x, float gateTop)
    {
        foreach (var t in terrain)
            if (t.IsSolid && t.type != TerrainPiece.Ladder && x >= t.x0 && x <= t.x1
                && t.bottom <= gateTop + 0.05f && t.bottom >= gateTop - 0.5f && t.top >= gateTop + 4f)
                return true;
        return false;
    }

    // Khoảng trống dài nhất trong hố [a, b] sau khi trừ các chỗ đặt chân
    private float LargestHole(float a, float b)
    {
        var spans = new List<Vector2>();
        foreach (var p in PlacementsOf("CrumblePlatform"))
            spans.Add(new Vector2(p.x - TerrainPiece.CrumbleHalfWidth, p.x + TerrainPiece.CrumbleHalfWidth));
        foreach (var t in terrain)
            if ((t.type == TerrainPiece.Block || t.type == TerrainPiece.Platform) && t.top < ArenaFloorY + 4f)
                spans.Add(new Vector2(t.x0, t.x1));
        spans.Sort((u, v) => u.x.CompareTo(v.x));
        float cursor = a, largest = 0f;
        foreach (var s in spans)
        {
            if (s.y <= a || s.x >= b) continue;
            largest = Mathf.Max(largest, s.x - cursor);
            cursor = Mathf.Max(cursor, s.y);
        }
        return Mathf.Max(largest, b - cursor);
    }

    private bool HasAssist(TerrainPiece lo, TerrainPiece hi)
    {
        float edge = hi.x0;
        switch (hi.assist)
        {
            case "ladder":
                foreach (var t in terrain)
                    if (t.type == TerrainPiece.Ladder && Mathf.Min(Mathf.Abs(t.x1 - edge), Mathf.Abs(t.x0 - edge)) <= 1.0f
                        && t.bottom <= lo.top + 0.5f && t.top >= hi.top + 0.5f)
                        return true;
                return false;
            case "walljump":
                // khối đứng song song mặt tường, cách 1.5..4 => bật qua lại giữa hai mặt
                foreach (var t in terrain)
                    if ((t.type == TerrainPiece.Block || t.type == TerrainPiece.Wall) && t.top >= hi.top - 1f
                        && edge - t.x1 >= 1.5f && edge - t.x1 <= 4f && t.bottom <= lo.top + MaxStep + 0.5f)
                        return true;
                return false;
            case "stairs":
                foreach (var t in terrain)
                    if ((t.type == TerrainPiece.Block || t.type == TerrainPiece.Platform) && t.x1 >= edge - 4f && t.x0 <= edge
                        && t.top - lo.top <= MaxStep + StepEpsilon && hi.top - t.top <= MaxStep + StepEpsilon) // float: -0.27 - -2.27 > 2
                        return true;
                return false;
            default:
                return false;
        }
    }
}

[Serializable]
public class TerrainPiece
{
    public const string Ground = "ground";     // nền chính (liền mạch, chỗ hở = hố)
    public const string Block = "block";       // khối đặc thêm vào (bậc, gờ, trụ, trần hầm)
    public const string Platform = "platform"; // bục mỏng — bệ một chiều (PlatformEffector2D): nhảy xuyên từ dưới lên
    public const string Wall = "wall";         // tường (layer Wall: bám trượt được, không đứng được trên đỉnh)
    public const string Ladder = "ladder";     // thang (layer Ladder, trigger)
    public const string Crumble = "crumble";   // chỉ dùng nội bộ khi tính tầm với (bục sụp coi như mặt đứng), không có trong json
    public const float CrumbleHalfWidth = 1f;  // CrumblePlatform rộng 2

    public string type;
    public float x0, x1;
    public float top, bottom;
    public string assist; // ground cao hơn bậc trước > MaxStep: "ladder" / "walljump" / "stairs"

    public bool IsSupport => type == Ground || type == Block || type == Platform;
    public bool IsSolid => type != Ladder;
    public float Width => x1 - x0;

    public static bool IsKnownType(string t) => t == Ground || t == Block || t == Platform || t == Wall || t == Ladder;
}

[Serializable]
public class Placement
{
    public string key;      // khoá prefab trong LevelRegistrySO
    public float x;
    public float y;         // mặt đứng bên dưới (đỉnh terrain); CrumblePlatform: đỉnh của chính nó
    public float h;         // cao thêm so với mặt đứng (nhện treo, con lắc, bia, bình máu)
    public float phase;     // SpikeTrap / Pendulum: phaseOffset
    public float length;    // Pendulum: độ dài xích (0 = theo prefab)
    public float eliteChance = -1f; // enemy: < 0 = giữ prefab
    public bool forceElite;
    public int facing;      // -1 = quay trái (ArrowTurret)
    public float dropChance = -1f;  // Crate / Pot: < 0 = giữ prefab
    public string id;
    public string[] links = new string[0]; // BowTarget: id các Gate mở
}
