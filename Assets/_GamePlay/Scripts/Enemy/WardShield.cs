using System.Collections.Generic;
using UnityEngine;

// Khiên hộ vệ trên 1 quái (EN-21): chặn MỌI đòn (IDamageBlocker => Damageable.OnBlocked, không mất máu / knockback).
// EnemyWardCaster giữ và gỡ (Release) khi hết hạn / pháp sư trúng đòn, chết, tắt. Quái được che về pool rồi bật lại => tự gỡ.
public class WardShield : IDamageBlocker
{
    private static readonly HashSet<Damageable> warded = new HashSet<Damageable>();

    private AttachedFx fx;

    public EnemyController Target { get; private set; }
    public bool Active => Target != null;

    public static bool IsWarded(Damageable damageable) => damageable != null && warded.Contains(damageable);

    public void Apply(EnemyController target, AttachedFx fxPrefab, float fxScale)
    {
        Release();
        if (target == null || target.Damageable == null) return;
        Target = target;
        target.Damageable.AddBlocker(this);
        target.Damageable.OnRespawned += Release;
        warded.Add(target.Damageable);
        if (fxPrefab != null)
        {
            Bounds b = target.BodyBounds;
            fx = AttachedFx.Spawn(fxPrefab, target.transform, b.center - target.transform.position,
                                  fxScale * Mathf.Max(0.6f, b.size.y / 2f));
        }
    }

    public bool TryBlock(AttackData attackData) => Active;

    public void Release()
    {
        if (Target == null) return;
        Damageable d = Target.Damageable;
        if (d != null)
        {
            d.RemoveBlocker(this);
            d.OnRespawned -= Release;
            warded.Remove(d);
        }
        if (fx != null && fx.Target == Target.transform) fx.Release();
        fx = null;
        Target = null;
    }
}
