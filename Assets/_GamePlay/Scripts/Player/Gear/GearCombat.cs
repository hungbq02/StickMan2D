using UnityEngine;

// EQ-04: hiệu ứng chiến đấu của bộ đang mặc (PlayerController tự gắn).
// - Giảm damage nhận (Iron): IDamageModifier của Damageable player, chạy sau khiên / đỡ đòn.
// - Hút máu (Void): theo máu THẬT bị trừ của quái (Damageable.AnyDamaged), cộng dồn phần lẻ. Burn tick đi thẳng
//   vào Health nên không tính; đập thùng / hũ / bia (không phải quái) không hút.
// - Chí mạng (Void) + Burn (Ember): ApplyTo lúc tạo AttackData của player (roll 1 lần mỗi đòn).
public class GearCombat : MonoBehaviour, IDamageModifier
{
    private Health health;
    private float pendingHeal;

    private void Awake() => health = GetComponent<Health>();
    private void OnEnable() => Damageable.AnyDamaged += OnAnyDamaged;
    private void OnDisable() => Damageable.AnyDamaged -= OnAnyDamaged;

    public int ModifyIncoming(int damage, AttackData data) => GearSelection.Bonus.ReduceIncoming(damage);

    private void OnAnyDamaged(Damageable target, AttackData data, int healthLost)
    {
        if (data.sourceTeam != Team.Player || target == null || healthLost <= 0) return;
        if (target.GetComponent<EnemyController>() == null) return;
        float lifesteal = GearSelection.Bonus.Lifesteal;
        if (lifesteal <= 0f || health == null || !health.IsAlive) return;
        pendingHeal += healthLost * lifesteal;
        int heal = (int)pendingHeal;
        if (heal <= 0) return;
        pendingHeal -= heal;
        health.Heal(heal);
    }

    public static void ApplyTo(ref AttackData attack) => ApplyTo(ref attack, GearSelection.Bonus);

    // Chí mạng: tỉ lệ cộng thêm (trần GearBonus.MaxCritChance), hệ số = max(vũ khí, 1.5) + bonus => roll lại 1 lần.
    // Burn: chỉ khi đòn chưa có hiệu ứng.
    public static void ApplyTo(ref AttackData attack, GearBonus bonus)
    {
        if (bonus.CritChanceAdd > 0f || bonus.CritMultiplierAdd > 0f)
        {
            attack.criticalChance = bonus.CritChance(attack.criticalChance);
            attack.criticalMultiplier = bonus.CritMultiplier(attack.criticalMultiplier);
            attack.isCritical = attack.criticalChance > 0f && Random.value <= attack.criticalChance;
        }
        if (bonus.BurnChance > 0f && attack.effectType == AttackEffect.None && Random.value < bonus.BurnChance)
        {
            attack.effectType = AttackEffect.Burn;
            attack.effectDuration = bonus.BurnDuration;
        }
    }
}
