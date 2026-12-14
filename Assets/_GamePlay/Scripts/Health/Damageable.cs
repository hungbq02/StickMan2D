using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Health))]
[RequireComponent(typeof(Death))]
public class Damageable : MonoBehaviour, IDamageable
{
    [SerializeField] private Team team = Team.Neutral;
    public Team Team => team;

    private Health health;
    private readonly List<IDamageBlocker> blockers = new List<IDamageBlocker>();

    public event Action<int, AttackData> OnDamaged;
    public event Action<AttackData> OnBlocked;
    /// <summary>Mọi Damageable trúng đòn (bộ đếm combo nghe chung 1 chỗ): (mục tiêu, đòn, damage).</summary>
    public static event Action<Damageable, AttackData, int> AnyDamaged;

    // I-frame: trong thời gian này mọi đòn đánh bị bỏ qua (DoT như Burn trừ thẳng Health nên vẫn tác dụng)
    private float invulnerableUntil;
    public bool IsInvulnerable => Time.time < invulnerableUntil;
    // Đang trượt (thân thấp): đòn AttackData.slideDodgeable bỏ qua. PlayerController đặt theo collider thu thấp.
    public bool LowProfile { get; set; }

    private void Awake()
    {
        health = GetComponent<Health>();
    }

    // Bắn mỗi lần object được bật lại (vd: Spawn từ ObjectPool) — cho các phần đã tắt (khiên vỡ) tự hồi
    public event Action OnRespawned;

    private void OnEnable()
    {
        invulnerableUntil = 0f; // object lấy lại từ pool không giữ i-frame cũ
        OnRespawned?.Invoke();
    }

    public void SetInvulnerable(float duration)
    {
        invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + duration);
    }

    private IDamageModifier modifier;
    public void SetModifier(IDamageModifier damageModifier) => modifier = damageModifier;

    public void AddBlocker(IDamageBlocker blocker)
    {
        if (!blockers.Contains(blocker)) blockers.Add(blocker);
    }

    // Chèn đầu danh sách => xét SAU mọi blocker khác (TakeDamage duyệt ngược), vd khiên sắt của bộ Iron sau đỡ đòn
    public void AddFallbackBlocker(IDamageBlocker blocker)
    {
        if (!blockers.Contains(blocker)) blockers.Insert(0, blocker);
    }

    public void RemoveBlocker(IDamageBlocker blocker)
    {
        blockers.Remove(blocker);
    }

    private bool IsSameTeam(Team sourceTeam)
    {
        return team != Team.Neutral && sourceTeam == team;
    }

    public void TakeDamage(AttackData attackData)
    {
        if (health == null || !health.IsAlive || IsInvulnerable) return;
        if (IsSameTeam(attackData.sourceTeam)) return;
        if (attackData.slideDodgeable && LowProfile) return;

        // Duyệt ngược: blocker có thể tự gỡ (khiên vỡ => SetActive(false)) ngay trong TryBlock
        for (int i = blockers.Count - 1; i >= 0; i--)
        {
            if (blockers[i].TryBlock(attackData))
            {
                OnBlocked?.Invoke(attackData);
                Sfx.Play(SfxId.HitBlock, transform.position);
                return;
            }
        }

        int finalDamage = attackData.FinalDamage;
        if (modifier != null) finalDamage = modifier.ModifyIncoming(finalDamage, attackData);
        int before = health.Current;
        health.TakeDamage(finalDamage);

        // Popup, knockback, effect... nghe OnDamaged (vd: DamagePopupSpawner)
        OnDamaged?.Invoke(finalDamage, attackData);
        AnyDamaged?.Invoke(this, attackData, before - health.Current); // máu THẬT bị trừ (không tính phần thừa khi chết)
        Sfx.Play(attackData.isCritical ? SfxId.HitCrit : SfxId.HitFlesh, transform.position);
    }
}
