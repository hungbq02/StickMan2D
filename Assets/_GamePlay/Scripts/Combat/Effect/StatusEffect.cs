using System.Collections;
using Kore.Utils.Core;
using UnityEngine;

// Base cho hiệu ứng trạng thái (Stun, Burn, Freeze...): nghe Damageable.OnDamaged, tự bật khi đòn đánh mang
// đúng AttackEffect, đếm thời gian, và luôn dọn trạng thái khi object bị tắt (ObjectPool / chết giữa chừng).
[RequireComponent(typeof(Damageable))]
public abstract class StatusEffect : MonoBehaviour
{
    private Damageable damageable;
    private Coroutine routine;
    private AttachedFx fx;

    public abstract AttackEffect EffectType { get; }
    public bool IsActive { get; private set; }

    protected virtual void Awake()
    {
        damageable = GetComponent<Damageable>();
        damageable.OnDamaged += HandleDamaged;
    }

    protected virtual void OnDestroy()
    {
        if (damageable != null)
            damageable.OnDamaged -= HandleDamaged;
    }

    protected virtual void OnDisable()
    {
        Stop();
    }

    private void HandleDamaged(int damage, AttackData data)
    {
        if (data.effectType != EffectType || data.effectDuration <= 0f) return;
        Apply(data.effectDuration);
    }

    // Trúng lại khi đang có hiệu ứng => làm mới thời gian
    public void Apply(float duration)
    {
        if (!isActiveAndEnabled) return;

        if (routine != null)
            StopCoroutine(routine);
        else
        {
            Begin();
            ShowFx();
        }

        IsActive = true;
        routine = StartCoroutine(Run(duration));
    }

    public void Stop()
    {
        if (routine != null)
        {
            StopCoroutine(routine);
            routine = null;
        }
        if (IsActive)
        {
            IsActive = false;
            HideFx();
            End();
        }
    }

    private IEnumerator Run(float duration)
    {
        yield return Tick(duration);
        routine = null;
        IsActive = false;
        HideFx();
        End();
    }

    // Mặc định: chờ hết thời gian. Hiệu ứng theo tick (Burn) override.
    protected virtual IEnumerator Tick(float duration)
    {
        yield return new WaitForSeconds(duration);
    }

    protected virtual void Begin() { }
    protected virtual void End() { }

    // ---- Hình lặp trong lúc hiệu ứng bật (PL-01): lửa / sao choáng / băng ----

    /// <summary>Prefab hình lặp của hiệu ứng (null = không có hình).</summary>
    protected virtual AttachedFx FxPrefab(PrefabRegistrySO reg) => null;

    /// <summary>Đặt hình theo khung thân (toạ độ thế giới): trả vị trí tâm hình + cỡ.</summary>
    protected virtual void PlaceFx(Bounds body, out Vector3 center, out float scale)
    {
        center = body.center;
        scale = 1f;
    }

    private void ShowFx()
    {
        var reg = Service.Get<PrefabRegistrySO>();
        AttachedFx prefab = reg != null ? FxPrefab(reg) : null;
        if (prefab == null) return;
        PlaceFx(BodyBounds(), out Vector3 center, out float scale);
        fx = AttachedFx.Spawn(prefab, transform, center - transform.position, scale);
    }

    private void HideFx()
    {
        if (fx != null && fx.Target == transform) fx.Release();
        fx = null;
    }

    private Bounds BodyBounds()
    {
        foreach (var c in GetComponents<Collider2D>())
            if (c.enabled && !c.isTrigger) return c.bounds;
        return new Bounds(transform.position + Vector3.up * 0.8f, new Vector3(0.8f, 1.6f, 0f));
    }
}
