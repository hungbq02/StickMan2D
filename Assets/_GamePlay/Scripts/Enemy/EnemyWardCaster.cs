using System;
using System.Collections.Generic;
using Kore.Utils.Core;
using UnityEngine;

// Pháp sư hộ vệ (EN-21): đòn có EnemyAttackSO.ward => ở mốc trúng dựng khiên (WardShield) cho quái đồng minh gần nhất
// trong `range` (còn sống, cùng phe, chưa có khiên, không phải pháp sư hộ vệ khác). Mỗi pháp sư giữ 1 khiên một lúc;
// khiên mất khi pháp sư trúng đòn (OnDamaged) / chết / tắt, quái được che chết / tắt, hoặc sau `duration`.
// Là IEnemyAttackGate: không có đồng minh hợp lệ (hoặc đang giữ khiên) thì đòn ward không được chọn.
[RequireComponent(typeof(EnemyController))]
public class EnemyWardCaster : MonoBehaviour, IEnemyAttackHandler, IEnemyAttackGate
{
    [Tooltip("Tầm tìm đồng minh (unit, tính từ gốc tới gốc)")]
    [SerializeField] private float range = 6f;
    [Tooltip("Khiên tự tan sau chừng này giây")]
    [SerializeField] private float duration = 10f;
    [Tooltip("Layer tìm đồng minh (0 = layer của chính quái)")]
    [SerializeField] private LayerMask allyLayer;
    [Tooltip("Cỡ vòng khiên (PrefabRegistrySO.wardFx) — nhân thêm theo chiều cao thân quái được che")]
    [SerializeField] private float fxScale = 1f;

    private static readonly Collider2D[] Buffer = new Collider2D[16];
    private static readonly List<EnemyController> Candidates = new List<EnemyController>();
    private static readonly Func<EnemyController, Vector2> PositionOf = e => e.transform.position;

    private readonly WardShield shield = new WardShield();
    private EnemyController self;
    private Damageable damageable; // tự lấy: OnEnable có thể chạy trước EnemyController.Awake
    private Health health;
    private Func<EnemyController, bool> isValidAlly;
    private float endsAt;

    public EnemyController Warded => shield.Target;

    private void Awake()
    {
        self = GetComponent<EnemyController>();
        damageable = GetComponent<Damageable>();
        health = GetComponent<Health>();
        isValidAlly = IsValidAlly;
    }

    private void OnEnable()
    {
        damageable.OnDamaged += HandleDamaged;
        health.OnDeath += EndWard;
    }

    private void OnDisable()
    {
        damageable.OnDamaged -= HandleDamaged;
        health.OnDeath -= EndWard;
        EndWard();
    }

    private void Update()
    {
        if (!shield.Active) return;
        EnemyController t = shield.Target;
        if (Time.time >= endsAt || !t.isActiveAndEnabled || !t.Health.IsAlive) EndWard();
    }

    public bool CanUse(EnemyController enemy, EnemyAttackSO attack)
    {
        return attack == null || !attack.ward || (!shield.Active && FindTarget() != null);
    }

    public void OnAttackHit(EnemyController enemy, EnemyAttackSO attack, int hitIndex)
    {
        if (attack == null || !attack.ward || shield.Active) return;
        EnemyController target = FindTarget();
        if (target == null) return;
        var reg = Service.Get<PrefabRegistrySO>();
        shield.Apply(target, reg != null ? reg.wardFx : null, fxScale);
        endsAt = Time.time + duration;
    }

    public void EndWard() => shield.Release();

    private void HandleDamaged(int damage, AttackData attackData) => EndWard();

    // Đồng minh gần nhất hợp lệ trong tầm, hoặc null
    public EnemyController FindTarget()
    {
        int mask = allyLayer.value != 0 ? allyLayer.value : 1 << gameObject.layer;
        int n = Physics2D.OverlapCircleNonAlloc(transform.position, range, Buffer, mask);
        Candidates.Clear();
        for (int i = 0; i < n; i++)
        {
            EnemyController e = Buffer[i] != null ? Buffer[i].GetComponentInParent<EnemyController>() : null;
            if (e != null && !Candidates.Contains(e)) Candidates.Add(e);
        }
        EnemyController picked = PickTarget(transform.position, Candidates, PositionOf, isValidAlly, range);
        Candidates.Clear();
        return picked;
    }

    private bool IsValidAlly(EnemyController e)
    {
        return e != self && e.isActiveAndEnabled && e.Health != null && e.Health.IsAlive && e.CurrentState != e.Dead
               && e.Damageable.Team == damageable.Team && !WardShield.IsWarded(e.Damageable)
               && e.GetComponent<EnemyWardCaster>() == null;
    }

    // Ứng viên hợp lệ gần nhất (khoảng cách 2D <= range), hoặc null. Tách riêng để test (EditMode).
    public static T PickTarget<T>(Vector2 self, IReadOnlyList<T> candidates, Func<T, Vector2> position, Func<T, bool> valid,
                                  float range) where T : class
    {
        if (candidates == null) return null;
        T best = null;
        float bestSq = range * range;
        for (int i = 0; i < candidates.Count; i++)
        {
            T c = candidates[i];
            if (c == null || (valid != null && !valid(c))) continue;
            float sq = (position(c) - self).sqrMagnitude;
            if (sq > bestSq) continue;
            if (best == null || sq < (position(best) - self).sqrMagnitude)
                best = c;
        }
        return best;
    }
}
