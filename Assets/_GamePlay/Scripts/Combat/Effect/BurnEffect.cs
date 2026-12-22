using System;
using System.Collections;
using UnityEngine;

// Cháy: trừ máu theo tick trong suốt thời gian hiệu ứng (đi thẳng vào Health, không qua blocker/popup)
public class BurnEffect : StatusEffect
{
    [SerializeField] private float tickInterval = 1f;
    [SerializeField] private int damagePerTick = 5;

    private Health health;

    public override AttackEffect EffectType => AttackEffect.Burn;

    /// <summary>Tick cháy hạ gục chủ (EQ-08 Lan lửa nghe).</summary>
    public static event Action<BurnEffect> BurnedToDeath;

    protected override void Awake()
    {
        base.Awake();
        health = GetComponent<Health>();
    }

    protected override AttachedFx FxPrefab(PrefabRegistrySO reg) => reg.burnFx;

    // Ngọn lửa ~nửa thân, đứng ở nửa dưới thân (art lửa cao 3u ở cỡ 1)
    protected override void PlaceFx(Bounds body, out Vector3 center, out float scale)
    {
        scale = Mathf.Clamp(body.size.y * 0.5f / 3f, 0.15f, 0.6f);
        center = new Vector3(body.center.x, body.min.y + 1.5f * scale + body.size.y * 0.05f, 0f);
    }

    protected override IEnumerator Tick(float duration)
    {
        float timer = 0f;
        while (timer < duration)
        {
            bool wasAlive = health.IsAlive;
            health.TakeDamage(damagePerTick);
            if (wasAlive && !health.IsAlive)
            {
                BurnedToDeath?.Invoke(this);
                yield break;
            }
            yield return new WaitForSeconds(tickInterval);
            timer += tickInterval;
        }
    }
}
