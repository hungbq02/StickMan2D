using System;
using System.Collections.Generic;
using UnityEngine;

// Dữ liệu một màn đọc từ Resources/Levels/<tên scene>.json (JsonUtility).
// File json sinh bởi Docs/levels/build_levels.py — sửa màn ở đó rồi chạy lại, không sửa tay json.
// Toạ độ = toạ độ world. Đấu trường boss dùng lại DemonArena / UnmakerArena có sẵn trong scene (không dời boss)
// nên layout đặt arenaMinX..arenaMaxX trùng tường đấu trường của scene, sàn đấu trường ở ArenaFloorY.
[Serializable]
public class LevelLayout
{
    public const float ArenaFloorY = -2.27f;  // mặt sàn đấu trường boss trong SampleScene (bản sao Level1/Level2)
    public const float MaxStep = 2.0f;        // bậc cao nhất leo bằng nhảy thường (nhảy tối đa ≈ 2.15)
    public const float MaxJumpGap = 3.0f;     // hố rộng nhất nhảy qua khi chạy (≈ 3.3 không dash)
    public const float PlayerPivotHeight = 1.35f; // pivot player cao hơn chân (collider 1.75, offset -0.44)

    public string id;
    public string title;          // dòng lớn lúc vào màn ("LEVEL 1")
    public string subtitle;       // tên màn
    public string nextScene;      // scene nạp sau khi qua màn
    public bool finalLevel;       // qua màn này = thắng game (hiện thông báo rồi nạp nextScene)
    public string boss;           // tên boss giữ lại (khớp tên GameObject boss trong scene: Demon / Unmaker)
    public float arenaMinX, arenaMaxX;
    public float startX, startY;  // y = mặt đứng chỗ xuất phát
    public float exitX, exitY;
    public float deathY;          // rơi thấp hơn => chết (hố)
    public float minX, maxX, minY, maxY; // biên level = biên camera
    public string theme;          // "" = bộ hình gốc, "L2" = bộ hình Art/Environment/L2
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
        if (exitX <= arenaMaxX) Err("cổng ra phải nằm sau đấu trường");
        if (string.IsNullOrEmpty(boss)) Err("thiếu boss");

        foreach (var p in placements)
        {
            if (string.IsNullOrEmpty(p.key)) { Err("placement thiếu key"); continue; }
            if (keyExists != null && !keyExists(p.key)) Err($"key prefab không có trong registry: {p.key}");
            if (p.x < minX || p.x > maxX || p.y + p.h < minY || p.y + p.h > maxY) Err($"{p.key} x={p.x} ngoài biên");
            // CrumblePlatform tự là nền (y = đỉnh của nó); còn lại phải có mặt đứng ở y
            if (p.key != "CrumblePlatform" && SupportAt(p.x, p.y) == null) Err($"{p.key} x={p.x} y={p.y} không có nền bên dưới");
            if (p.x > arenaMinX - 0.5f && p.x < arenaMaxX + 0.5f) Err($"{p.key} x={p.x} nằm trong đấu trường boss");
        }

        // checkpoint: 2..3 đền, đều trước đấu trường, đền cuối gần cửa đấu trường
        var shrines = new List<float>();
        foreach (var p in PlacementsOf("CheckpointShrine")) shrines.Add(p.x);
        shrines.Sort();
        if (shrines.Count < 2 || shrines.Count > 3) Err($"cần 2–3 checkpoint, có {shrines.Count}");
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
        return errors;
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
                        && t.top - lo.top <= MaxStep && hi.top - t.top <= MaxStep)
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
    public const string Platform = "platform"; // bục mỏng
    public const string Wall = "wall";         // tường (layer Wall: bám trượt được, không đứng được trên đỉnh)
    public const string Ladder = "ladder";     // thang (layer Ladder, trigger)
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
