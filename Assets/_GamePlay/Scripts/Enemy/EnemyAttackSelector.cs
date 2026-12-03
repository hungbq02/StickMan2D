using System;
using System.Collections.Generic;

// Tình huống lúc chọn đòn: khoảng cách, độ cao, phase + các cờ ứng biến (mục tiêu trên không / ở trên / sau lưng / vừa bắn tỉa).
// Mặc định (At) = chỉ theo tầm + phase, không lọc độ cao, mọi hệ số 1 => giống cách chọn cũ.
public struct EnemyAttackContext
{
    // Mục tiêu cao hơn chân enemy quá khoảng này = "ở trên" (aboveWeight)
    public const float AboveHeight = 1f;

    public float distanceX;
    public float heightDiff;      // y mục tiêu - y enemy
    public float sameLevelHeight; // |heightDiff| <= giá trị này thì đòn nào cũng với tới (EnemyDataSO.maxHeightDifference)
    public int phase;
    public bool airborne;
    public bool behind;
    public bool harassed;

    public bool Above => heightDiff > AboveHeight;

    public static EnemyAttackContext At(float distanceX, int phase)
    {
        return new EnemyAttackContext { distanceX = distanceX, phase = phase, sameLevelHeight = float.PositiveInfinity };
    }
}

// Chọn đòn: lọc theo tầm / độ cao / phase / cooldown riêng từng đòn, rồi random theo weight × hệ số tình huống.
// Tách khỏi MonoBehaviour để test được (EditMode).
public static class EnemyAttackSelector
{
    // isReady(attack): đòn đã hết cooldown chưa. random01: số ngẫu nhiên [0, 1).
    // ignoreRange = true: lên kế hoạch đòn tiếp theo — bỏ qua tầm xa nhất (Chase sẽ tiến lại), nhưng vẫn loại đòn có
    // tầm tối thiểu > khoảng cách hiện tại (tiến lại gần không bao giờ dùng được) và đòn lùi.
    public static EnemyAttackSO Choose(IReadOnlyList<EnemyAttackSO> attacks, float distanceX, int phase,
                                       Func<EnemyAttackSO, bool> isReady, float random01, bool ignoreRange = false)
    {
        return Choose(attacks, EnemyAttackContext.At(distanceX, phase), isReady, random01, ignoreRange);
    }

    public static EnemyAttackSO Choose(IReadOnlyList<EnemyAttackSO> attacks, EnemyAttackContext ctx,
                                       Func<EnemyAttackSO, bool> isReady, float random01, bool ignoreRange = false)
    {
        if (attacks == null) return null;
        float total = 0f;
        for (int i = 0; i < attacks.Count; i++)
        {
            EnemyAttackSO a = attacks[i];
            if (IsCandidate(a, ctx, isReady, ignoreRange)) total += SituationalWeight(a, ctx);
        }
        if (total <= 0f) return null;

        float pick = random01 * total;
        EnemyAttackSO last = null;
        for (int i = 0; i < attacks.Count; i++)
        {
            EnemyAttackSO a = attacks[i];
            if (!IsCandidate(a, ctx, isReady, ignoreRange)) continue;
            float w = SituationalWeight(a, ctx);
            if (w <= 0f) continue;
            last = a;
            pick -= w;
            if (pick < 0f) return a;
        }
        return last; // random01 sát 1 + sai số float
    }

    // weight của đòn × các hệ số tình huống đang đúng
    public static float SituationalWeight(EnemyAttackSO a, EnemyAttackContext ctx)
    {
        if (a == null) return 0f;
        float w = a.weight;
        if (ctx.airborne) w *= a.airborneWeight;
        if (ctx.Above) w *= a.aboveWeight;
        if (ctx.behind) w *= a.behindWeight;
        if (ctx.harassed) w *= a.harassedWeight;
        return Math.Max(0f, w);
    }

    // Với tới độ cao của mục tiêu: trong maxHeightDifference chung, hoặc trong heightReach riêng của đòn
    public static bool ReachesHeight(EnemyAttackSO a, EnemyAttackContext ctx)
    {
        return a != null && Math.Abs(ctx.heightDiff) <= Math.Max(ctx.sameLevelHeight, a.heightReach);
    }

    // heightReach lớn nhất trong các đòn tấn công của phase (0 = không đòn nào đánh được mục tiêu lệch độ cao)
    public static float MaxHeightReach(IReadOnlyList<EnemyAttackSO> attacks, int phase)
    {
        float max = 0f;
        if (attacks != null)
            for (int i = 0; i < attacks.Count; i++)
                if (IsOffensive(attacks[i], phase)) max = Math.Max(max, attacks[i].heightReach);
        return max;
    }

    // Xác suất nối đòn: chỉ đòn có khai báo nối (followUpChance > 0) mới được cộng thêm theo phase
    public static float FollowUpChance(EnemyAttackSO from, float phaseBonus)
    {
        if (from == null || from.followUpChance <= 0f || from.followUps == null || from.followUps.Length == 0) return 0f;
        return Math.Min(1f, Math.Max(0f, from.followUpChance + phaseBonus));
    }

    // Đòn nối ngay sau `from` (dùng được tại chỗ: tầm, độ cao, phase, isReady) hoặc null.
    // rollChance quyết định có nối không (< chance), rollPick chọn ứng viên theo weight × tình huống.
    public static EnemyAttackSO ChooseFollowUp(EnemyAttackSO from, EnemyAttackContext ctx, Func<EnemyAttackSO, bool> isReady,
                                               float chance, float rollChance, float rollPick)
    {
        if (from == null || from.followUps == null || from.followUps.Length == 0 || rollChance >= chance) return null;
        return Choose(from.followUps, ctx, isReady, rollPick);
    }

    // Khoảng nghỉ chung giữa 2 đòn dao động ± jitter (tỉ lệ) quanh giá trị gốc: random01 = 0 -> ngắn nhất, 1 -> dài nhất
    public static float JitteredInterval(float baseInterval, float jitter, float random01)
    {
        if (jitter <= 0f) return baseInterval;
        return Math.Max(0f, baseInterval * (1f + jitter * (2f * random01 - 1f)));
    }

    // Tầm gần nhất trong các đòn tấn công của phase (bỏ đòn lùi) — lúc mọi đòn còn cooldown, enemy chờ ở tầm này
    public static float ShortestReach(IReadOnlyList<EnemyAttackSO> attacks, int phase)
    {
        float min = float.PositiveInfinity;
        if (attacks != null)
        {
            for (int i = 0; i < attacks.Count; i++)
            {
                EnemyAttackSO a = attacks[i];
                if (IsOffensive(a, phase)) min = Math.Min(min, a.maxRange);
            }
        }
        return float.IsPositiveInfinity(min) ? 0f : min;
    }

    private static bool IsOffensive(EnemyAttackSO a, int phase)
    {
        return a != null && a.weight > 0f && a.movement != EnemyAttackMovement.Retreat && phase >= a.minPhase && phase <= a.maxPhase;
    }

    private static bool IsCandidate(EnemyAttackSO a, EnemyAttackContext ctx, Func<EnemyAttackSO, bool> isReady, bool ignoreRange)
    {
        if (a == null || a.weight <= 0f) return false;
        bool fits = ignoreRange ? IsOffensive(a, ctx.phase) && ctx.distanceX >= a.minRange : a.IsUsableAt(ctx.distanceX, ctx.phase);
        return fits && ReachesHeight(a, ctx) && (isReady == null || isReady(a));
    }
}
