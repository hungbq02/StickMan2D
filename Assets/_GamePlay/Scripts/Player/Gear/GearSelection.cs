using System;
using UnityEngine;

// Bộ trang bị đang mặc (EQ-02) + cấp và chỉ số (EQ-04, GearStats). Lưu PlayerPrefs, trống = không mặc.
public static class GearSelection
{
    private const string Key = "gear.set";

    public static event Action Changed;

    public static string CurrentId => PlayerPrefs.GetString(Key, "");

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
        PlayerPrefs.SetString(Key, id);
        Changed?.Invoke(); // người nghe đổi sprite đang hiện sang bộ mới ngay (không còn giữ sprite skin bộ cũ)
        // Đổi bộ => thả skin bộ cũ rồi dọn 1 lần (chỉ lúc đổi, không mỗi frame): texture / atlas bộ cũ ra khỏi RAM
        if (previous != null && previous.id != id)
        {
            previous.ReleaseSkin();
            Resources.UnloadUnusedAssets();
        }
    }

    // Không mặc -> bộ 1 -> bộ 2 -> ... -> không mặc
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

    // Cấp bộ đang mặc (EQ-04: chỉ đổi bằng cheat, mặc định 1; nâng cấp bằng mảnh + lưu ở EQ-07)
    public static int Level { get; private set; } = 1;

    public static void SetLevel(int level)
    {
        level = Mathf.Clamp(level, 1, GearBonus.MaxLevel);
        if (level == Level) return;
        Level = level;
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
        GearStats stats = GearStats.Load();
        GearBonus b = stats != null ? stats.For(id, level) : GearBonus.None;
        GearLibrary library = GearLibrary.Load();
        GearSet set = string.IsNullOrEmpty(id) || library == null ? null : library.Find(id);
        if (set == null) return "NONE";
        var parts = new System.Collections.Generic.List<string>();
        if (b.MaxHealth > 0) parts.Add($"+{b.MaxHealth} HP");
        if (b.DamageTakenMultiplier < 1f) parts.Add($"-{Mathf.RoundToInt((1f - b.DamageTakenMultiplier) * 100f)}% TAKEN");
        if (b.DamageMultiplier > 1f) parts.Add($"+{Mathf.RoundToInt((b.DamageMultiplier - 1f) * 100f)}% DMG");
        if (b.BurnChance > 0f) parts.Add($"{Mathf.RoundToInt(b.BurnChance * 100f)}% BURN");
        if (b.CritChanceAdd > 0f) parts.Add($"+{Mathf.RoundToInt(b.CritChanceAdd * 100f)}% CRIT");
        if (b.Lifesteal > 0f) parts.Add($"{Mathf.RoundToInt(b.Lifesteal * 100f)}% LIFESTEAL");
        return $"{set.displayName} Lv{Mathf.Clamp(level, 1, GearBonus.MaxLevel)} · {string.Join(" ", parts)}";
    }

    public static string DisplayName
    {
        get { GearSet s = Current; return s != null ? s.displayName : "NONE"; }
    }
}
