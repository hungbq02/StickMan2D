using System;
using UnityEngine;

// Bộ trang bị đang mặc (EQ-02) + cấp và chỉ số (EQ-04, GearStats). Trống = không mặc.
// Giữ trong bộ nhớ, nạp lười từ save (GearInventory) lần đầu; Set không ghi save (cheat / test) — mặc thật qua GearInventory.Equip.
public static class GearSelection
{
    private static string current;
    private static int level = 1;

    public static event Action Changed;

    public static string CurrentId
    {
        get
        {
            if (current == null)
            {
                current = GearInventory.LoadEquippedId();
                level = GearInventory.LevelOf(current);
            }
            return current;
        }
    }

    /// <summary>Đọc lại bộ đang mặc từ save (đổi store / nạp save khác).</summary>
    public static void Reload() => Set(GearInventory.LoadEquippedId());

    public static GearSet Current
    {
        get
        {
            string id = CurrentId;
            if (string.IsNullOrEmpty(id)) return null;
            GearLibrary library = GearLibrary.Load();
            return library != null ? library.Find(id) : null;
        }
    }

    public static void Set(string id)
    {
        id ??= "";
        GearSet previous = Current;
        current = id;
        level = GearInventory.LevelOf(id); // cấp đã nâng của bộ (EQ-07); bộ chưa có (cheat) = cấp đã lưu hoặc 1
        Changed?.Invoke(); // người nghe đổi sprite đang hiện sang bộ mới ngay (không còn giữ sprite skin bộ cũ)
        // Đổi bộ => thả skin bộ cũ rồi dọn 1 lần (chỉ lúc đổi, không mỗi frame): texture / atlas bộ cũ ra khỏi RAM
        if (previous != null && previous.id != id)
        {
            previous.ReleaseSkin();
            Resources.UnloadUnusedAssets();
        }
    }

    // Cheat (bản test): không mặc -> bộ 1 -> bộ 2 -> ... -> không mặc, bỏ qua sở hữu, không ghi save
    public static string Cycle()
    {
        GearLibrary library = GearLibrary.Load();
        if (library == null || library.sets.Length == 0) return "";
        int index = -1;
        for (int i = 0; i < library.sets.Length; i++) if (library.sets[i].id == CurrentId) index = i;
        index++;
        Set(index < library.sets.Length ? library.sets[index].id : "");
        return CurrentId;
    }

    // Cấp bộ đang mặc = cấp đã nâng (GearInventory, EQ-07); SetLevel = cheat F5 / test (không ghi save)
    public static int Level
    {
        get { _ = CurrentId; return level; }
    }

    public static void SetLevel(int value)
    {
        value = Mathf.Clamp(value, 1, GearBonus.MaxLevel);
        if (value == Level) return;
        level = value;
        Changed?.Invoke();
    }

    // Hệ số chỉ số của bộ đang mặc ở cấp hiện tại; không đồ / thiếu GearStats => None (trung tính)
    public static GearBonus Bonus
    {
        get { GearStats stats = GearStats.Load(); return stats != null ? stats.For(CurrentId, Level) : GearBonus.None; }
    }

    // Nhãn ngắn cho bản test: "IRON Lv1 · +30 HP -15% TAKEN"; không đồ => "NONE"
    public static string Describe() => Describe(CurrentId, Level);

    public static string Describe(string id, int level)
    {
        GearLibrary library = GearLibrary.Load();
        GearSet set = string.IsNullOrEmpty(id) || library == null ? null : library.Find(id);
        if (set == null) return "NONE";
        return $"{set.displayName} Lv{Mathf.Clamp(level, 1, GearBonus.MaxLevel)} · {StatsText(id, level)}";
    }

    // Chỉ phần chỉ số: "+30 HP -15% TAKEN" (cửa hàng đền dùng)
    public static string StatsText(string id, int level)
    {
        GearStats stats = GearStats.Load();
        GearBonus b = stats != null ? stats.For(id, level) : GearBonus.None;
        var parts = new System.Collections.Generic.List<string>();
        if (b.MaxHealth > 0) parts.Add($"+{b.MaxHealth} HP");
        if (b.DamageTakenMultiplier < 1f) parts.Add($"-{Mathf.RoundToInt((1f - b.DamageTakenMultiplier) * 100f)}% TAKEN");
        if (b.DamageMultiplier > 1f) parts.Add($"+{Mathf.RoundToInt((b.DamageMultiplier - 1f) * 100f)}% DMG");
        if (b.BurnChance > 0f) parts.Add($"{Mathf.RoundToInt(b.BurnChance * 100f)}% BURN");
        if (b.CritChanceAdd > 0f) parts.Add($"+{Mathf.RoundToInt(b.CritChanceAdd * 100f)}% CRIT");
        if (b.Lifesteal > 0f) parts.Add($"{Mathf.RoundToInt(b.Lifesteal * 100f)}% LIFESTEAL");
        return string.Join(" ", parts);
    }

    public static string DisplayName
    {
        get { GearSet s = Current; return s != null ? s.displayName : "NONE"; }
    }
}
