using UnityEngine;

public struct AttackData
{
    public int damage;
    public float knockbackForce;
    public float criticalChance;
    public float criticalMultiplier;
    public float range;
    public AttackEffect effectType;
    public float effectDuration;
    public Vector2 attackerPosition;
    // Phe người tấn công — Damageable cùng phe bỏ qua đòn (không friendly fire). Mặc định Neutral.
    public Team sourceTeam;
    // Roll 1 lần lúc tạo đòn đánh (phía người tấn công) => mọi mục tiêu trúng cùng kết quả, UI/VFX biết là crit
    public bool isCritical;
    // Đòn từ đạn / mũi tên (bia bắn mở cổng chỉ nhận loại này)
    public bool projectile;
    public bool slideDodgeable; // đòn ngang thân: người đang trượt (Damageable.LowProfile) chui qua; false = đòn quét thấp / bẫy / nổ
    // Hiệu ứng trúng đòn theo vũ khí / đòn (null = hiệu ứng mặc định trong PrefabRegistrySO)
    public HitFx hitFx;
    public float hitFxScale;
    public float shake; // rung màn hình khi trúng (CameraShake trauma)
    public float launchUp; // hất tung: vận tốc dọc gán cho mục tiêu (0 = không)
    public float hitStop;  // hit-stop riêng của đòn (0 = mặc định HitFeedback)
    public bool parryable;          // đòn cận chiến của quái: player chạm nút đánh đúng lúc => đỡ (PlayerParry, CB-20)
    public EnemyController attacker; // quái ra đòn (chỉ gán cho đòn cận chiến) — bị choáng khi bị đỡ

    public int FinalDamage => isCritical ? Mathf.RoundToInt(damage * criticalMultiplier) : damage;

    public AttackData(int damage, float knockbackForce, float criticalChance, float criticalMultiplier, float range, float effectDuration, AttackEffect attackEffect, Vector2 attackerPosition)
    {
        this.damage = damage;
        this.knockbackForce = knockbackForce;
        this.criticalChance = criticalChance;
        this.criticalMultiplier = criticalMultiplier;
        this.range = range;
        this.effectDuration = effectDuration;
        this.effectType = attackEffect;
        this.attackerPosition = attackerPosition;
        this.sourceTeam = Team.Neutral;
        this.isCritical = RollCritical(criticalChance);
        this.hitFx = null;
        this.hitFxScale = 1f;
        this.shake = 0f;
        this.launchUp = 0f;
        this.hitStop = 0f;
        this.projectile = false;
        this.slideDodgeable = false;
        this.parryable = false;
        this.attacker = null;
    }

    public AttackData(AttackDataSO dataSO, Vector2 attackerPosition)
        : this(dataSO.damage,
               dataSO.knockbackForce,
               dataSO.criticalChance,
               dataSO.criticalMultiplier,
               dataSO.range,
               dataSO.effectDuration,
               dataSO.attackEffect,
               attackerPosition)
    {
        hitFx = dataSO.hitFx;
        hitFxScale = dataSO.hitFxScale > 0f ? dataSO.hitFxScale : 1f;
        shake = dataSO.shake;
        launchUp = dataSO.launchUp;
        hitStop = dataSO.hitStop;
    }

    private static bool RollCritical(float chance)
    {
        return chance > 0f && Random.value <= chance;
    }
}
