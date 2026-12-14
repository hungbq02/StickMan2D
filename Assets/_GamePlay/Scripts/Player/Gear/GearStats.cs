using System;
using UnityEngine;

// EQ-04: chỉ số mỗi bộ trang bị theo cấp (1..5). Asset Resources/Gear/GearStats (chỉnh tay khi cân bằng —
// KHÔNG nằm trong GearLibrary.asset vì gear.py ghi đè file đó). Cấp 1 = giá trị gốc, mỗi cấp 2..5 cộng *PerLevel.
[Serializable]
public class GearStatRow
{
    public string setId;
    public int maxHealth, maxHealthPerLevel;
    public float damageTaken, damageTakenPerLevel;   // giảm damage nhận (0.15 = 15%)
    public float damage, damagePerLevel;             // thêm damage gây ra (0.15 = +15%)
    public float burnChance, burnChancePerLevel;     // tỉ lệ đòn trúng gây Burn
    public float burnDuration;
    public float critChance, critChancePerLevel;     // cộng vào tỉ lệ chí mạng của đòn
    public float critMultiplier, critMultiplierPerLevel; // cộng vào hệ số chí mạng
    public float lifesteal, lifestealPerLevel;       // phần máu thật bị trừ của quái hồi cho player
}

[CreateAssetMenu(menuName = "StickFigure/Gear Stats", fileName = "GearStats")]
public class GearStats : ScriptableObject
{
    public const string ResourcePath = "Gear/GearStats";
    public GearStatRow[] rows = new GearStatRow[0];

    private static GearStats cached;
    public static GearStats Load() => cached != null ? cached : cached = Resources.Load<GearStats>(ResourcePath);

    public GearBonus For(string setId, int level)
    {
        if (string.IsNullOrEmpty(setId) || rows == null) return GearBonus.None;
        foreach (GearStatRow row in rows)
            if (row != null && row.setId == setId) return GearBonus.From(row, level);
        return GearBonus.None;
    }
}

// Hệ số đã tính cho 1 bộ ở 1 cấp (đã kẹp trần). None = không đồ: mọi hệ số trung tính.
public readonly struct GearBonus
{
    public const int MaxLevel = 5;
    public const float MaxDamageReduction = 0.4f, MaxBurnChance = 0.4f, MaxCritChance = 0.85f;
    public const float MinCritMultiplier = 1.5f; // đòn có hệ số chí mạng 0 / thấp (vd SwordAirAttack) vẫn có ý nghĩa khi Void cộng thêm

    public readonly int MaxHealth;
    public readonly float DamageTakenMultiplier, DamageMultiplier, BurnChance, BurnDuration;
    public readonly float CritChanceAdd, CritMultiplierAdd, Lifesteal;

    public static readonly GearBonus None = new GearBonus(0, 1f, 1f, 0f, 0f, 0f, 0f, 0f);

    public GearBonus(int maxHealth, float damageTakenMultiplier, float damageMultiplier, float burnChance, float burnDuration,
        float critChanceAdd, float critMultiplierAdd, float lifesteal)
    {
        MaxHealth = maxHealth; DamageTakenMultiplier = damageTakenMultiplier; DamageMultiplier = damageMultiplier;
        BurnChance = burnChance; BurnDuration = burnDuration; CritChanceAdd = critChanceAdd;
        CritMultiplierAdd = critMultiplierAdd; Lifesteal = lifesteal;
    }

    public static GearBonus From(GearStatRow r, int level)
    {
        int n = Mathf.Clamp(level, 1, MaxLevel) - 1; // số cấp cộng thêm
        float reduce = Mathf.Clamp(r.damageTaken + r.damageTakenPerLevel * n, 0f, MaxDamageReduction);
        return new GearBonus(
            r.maxHealth + r.maxHealthPerLevel * n,
            1f - reduce,
            1f + r.damage + r.damagePerLevel * n,
            Mathf.Clamp(r.burnChance + r.burnChancePerLevel * n, 0f, MaxBurnChance),
            r.burnDuration,
            r.critChance + r.critChancePerLevel * n,
            r.critMultiplier + r.critMultiplierPerLevel * n,
            r.lifesteal + r.lifestealPerLevel * n);
    }

    // Damage nhận sau giảm: làm tròn thường (làm tròn lên khiến đòn nhỏ không giảm), đòn > 0 tối thiểu 1
    public int ReduceIncoming(int damage)
    {
        if (damage <= 0 || DamageTakenMultiplier >= 1f) return damage;
        return Mathf.Max(1, Mathf.RoundToInt(damage * DamageTakenMultiplier));
    }

    public float CritChance(float weapon) => CritChanceAdd > 0f ? Mathf.Min(weapon + CritChanceAdd, MaxCritChance) : weapon;

    public float CritMultiplier(float weapon) => CritMultiplierAdd > 0f ? Mathf.Max(weapon, MinCritMultiplier) + CritMultiplierAdd : weapon;

    public bool IsNeutral => MaxHealth == 0 && DamageTakenMultiplier >= 1f && DamageMultiplier == 1f && BurnChance <= 0f
                             && CritChanceAdd <= 0f && CritMultiplierAdd <= 0f && Lifesteal <= 0f;
}
