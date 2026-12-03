using System.Collections.Generic;
using UnityEngine;

// Vũng lửa sau khi bom nổ: tồn tại `duration` giây, mỗi `tickInterval` gây damage (data có effect Burn) cho mục tiêu đứng trong vùng.
public class FirePool : MonoBehaviour
{
    [SerializeField] private float duration = 3f;
    [SerializeField] private float tickInterval = 0.5f;
    [SerializeField] private Vector2 size = new Vector2(1.4f, 0.5f);
    [SerializeField] private LayerMask targetLayer;
    [SerializeField] private SpriteRenderer body;

    private readonly Dictionary<IDamageable, float> lastTick = new Dictionary<IDamageable, float>();
    private AttackData data;
    private float age;

    public void Arm(AttackData attack)
    {
        data = attack;
        age = 0f;
        lastTick.Clear();
        Sfx.Play(SfxId.FireLoop, transform.position);
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (body != null) body.color = new Color(1f, 1f, 1f, Mathf.Clamp01((duration - age) / 0.4f));
        if (age >= duration) { ObjectPool.Recycle(gameObject); return; }
        foreach (var col in Physics2D.OverlapBoxAll((Vector2)transform.position + Vector2.up * size.y * 0.5f, size, 0f, targetLayer))
        {
            var t = col.GetComponentInParent<IDamageable>();
            if (t == null || (lastTick.TryGetValue(t, out float last) && Time.time - last < tickInterval)) continue;
            lastTick[t] = Time.time;
            AttackData d = data;
            d.attackerPosition = (Vector2)transform.position + Vector2.down;
            t.TakeDamage(d);
        }
    }
}
