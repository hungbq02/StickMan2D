using UnityEngine;

// Choáng: chỉ bật cờ — AI / state machine của chủ đọc IsStunned để ngừng hành động
public class StunEffect : StatusEffect
{
    public override AttackEffect EffectType => AttackEffect.Stun;

    public bool IsStunned => IsActive;

    protected override AttachedFx FxPrefab(PrefabRegistrySO reg) => reg.stunFx;

    // Vòng sao trên đầu, rộng hơn thân một chút (art rộng 3u, cao 1.8u ở cỡ 1)
    protected override void PlaceFx(Bounds body, out Vector3 center, out float scale)
    {
        scale = Mathf.Clamp(Mathf.Max(0.8f, body.size.x * 1.3f) / 3f, 0.25f, 0.7f);
        center = new Vector3(body.center.x, body.max.y + 0.9f * scale * 0.6f, 0f);
    }
}
