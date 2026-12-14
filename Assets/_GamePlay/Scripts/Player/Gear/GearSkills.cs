using System.Collections.Generic;
using UnityEngine;

public enum GearSkill { None, IronWard, EmberSpread, VoidReap }

// EQ-08: kỹ năng của bộ đang mặc ở cấp 5 (PlayerController tự gắn).
// - Iron "Khiên sắt": chặn hoàn toàn 1 đòn mỗi 12s, mọi nguồn. Xét SAU mọi blocker khác (parry đúng lúc không tốn khiên).
//   Vòng sáng quanh người khi sẵn sàng; hồi sinh => sẵn sàng lại.
// - Ember "Lan lửa": quái đang cháy chết (kể cả đòn kết liễu mang Burn, hoặc chết vì tick cháy) => Burn lan sang quái
//   trong bán kính 2u. Lửa lan không lan tiếp (không dây chuyền).
// - Void "Hư không": đòn chí mạng hạ gục quái => hồi 5 máu (độc lập hút máu) + vệt chém tím.
[DisallowMultipleComponent]
public class GearSkills : MonoBehaviour, IDamageBlocker
{
    public const int SkillLevel = 5;
    public const float WardCooldown = 12f;
    public const float SpreadRadius = 2f;
    public const float SpreadFallbackDuration = 3f;
    public const int ReapHeal = 5;

    private static readonly Color WardColor = new Color(0.75f, 0.88f, 1f, 0.75f);
    private static readonly Color SpreadColor = new Color(1f, 0.5f, 0.1f, 0.9f);
    private static readonly Color ReapColor = new Color(0.8f, 0.35f, 1f, 0.95f);

    private PlayerController player;
    private Damageable damageable;
    private CharacterSpriteLayers layers;
    private SpriteRenderer ring;
    private float wardReadyAt;
    private readonly HashSet<BurnEffect> spreadBurns = new HashSet<BurnEffect>();
    private static readonly Collider2D[] hits = new Collider2D[16];
    private static Sprite ringSprite;

    public static GearSkill SkillOf(string setId) =>
        setId == "iron" ? GearSkill.IronWard
        : setId == "ember" ? GearSkill.EmberSpread
        : setId == "void" ? GearSkill.VoidReap
        : GearSkill.None;

    public static string NameOf(GearSkill skill) =>
        skill == GearSkill.IronWard ? "IRON WARD"
        : skill == GearSkill.EmberSpread ? "SPREADING FLAME"
        : skill == GearSkill.VoidReap ? "VOID REAP"
        : "";

    /// <summary>Kỹ năng đang có hiệu lực: bộ đang mặc ở cấp ≥ 5.</summary>
    public static GearSkill Current => GearSelection.Level >= SkillLevel ? SkillOf(GearSelection.CurrentId) : GearSkill.None;

    public bool WardReady => Current == GearSkill.IronWard && Time.time >= wardReadyAt && player != null && !player.IsDead;

    /// <summary>Khiên sắt sẵn sàng ngay (hồi sinh / test).</summary>
    public void ResetWard() => wardReadyAt = 0f;

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        damageable = GetComponent<Damageable>();
        layers = GetComponentInChildren<CharacterSpriteLayers>();
    }

    private void OnEnable()
    {
        if (damageable != null) damageable.AddFallbackBlocker(this);
        Damageable.AnyDamaged += OnAnyDamaged;
        BurnEffect.BurnedToDeath += OnBurnedToDeath;
    }

    private void OnDisable()
    {
        if (damageable != null) damageable.RemoveBlocker(this);
        Damageable.AnyDamaged -= OnAnyDamaged;
        BurnEffect.BurnedToDeath -= OnBurnedToDeath;
        if (ring != null) ring.enabled = false;
    }

    // ---------- Iron: khiên sắt ----------
    public bool TryBlock(AttackData data)
    {
        if (!WardReady) return false;
        wardReadyAt = Time.time + WardCooldown;
        Vector2 c = Center();
        LineFx.Spawn(c)?.Ring(0.9f, 0.1f, WardColor, 0.3f);
        LineFx.Spawn(c)?.Rays(8, 0.6f, 0.06f, WardColor, 0.25f);
        Haptics.Pulse(30);
        return true;
    }

    private void LateUpdate()
    {
        bool show = WardReady && (layers == null || (layers.Visible && layers.Body.enabled));
        if (show && ring == null) BuildRing();
        if (ring == null) return;
        ring.enabled = show;
        if (!show) return;
        float p = 0.5f + 0.5f * Mathf.Sin(Time.time * 2f * Mathf.PI * 1.2f);
        ring.transform.position = Center();
        ring.transform.localScale = Vector3.one * (1.9f + 0.1f * p);
        Color col = WardColor;
        col.a *= 0.55f + 0.45f * p;
        ring.color = col;
    }

    private void BuildRing()
    {
        var go = new GameObject("IronWardRing");
        go.transform.SetParent(layers != null ? layers.transform : transform, false);
        ring = go.AddComponent<SpriteRenderer>();
        ring.sprite = RingSprite();
        if (layers != null)
        {
            ring.sortingLayerID = layers.Body.sortingLayerID;
            ring.sortingOrder = layers.Body.sortingOrder + 4;
        }
    }

    // vòng tròn rỗng mềm 128px (đường kính 1 đơn vị)
    private static Sprite RingSprite()
    {
        if (ringSprite != null) return ringSprite;
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "IronWardRing" };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.88f) / 0.08f);
                float glow = Mathf.Clamp01(1f - Mathf.Abs(d - 0.8f) / 0.2f) * 0.25f;
                px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Max(a, glow) * 255));
            }
        tex.SetPixels32(px);
        tex.Apply();
        ringSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        return ringSprite;
    }

    // ---------- Ember + Void: khi hạ quái ----------
    private void OnAnyDamaged(Damageable target, AttackData data, int healthLost)
    {
        if (data.sourceTeam != Team.Player || target == null || healthLost <= 0) return;
        if (target.GetComponent<EnemyController>() == null) return;
        Health targetHealth = target.GetComponent<Health>();
        if (targetHealth == null || targetHealth.IsAlive) return; // chỉ đòn kết liễu
        GearSkill skill = Current;
        if (skill == GearSkill.EmberSpread)
        {
            BurnEffect burn = target.GetComponent<BurnEffect>();
            bool burning = data.effectType == AttackEffect.Burn
                           || (burn != null && burn.IsActive && !spreadBurns.Contains(burn));
            if (burning) Spread(target.gameObject);
        }
        else if (skill == GearSkill.VoidReap && data.isCritical && player != null && !player.IsDead)
        {
            player.Health.Heal(ReapHeal);
            Vector2 at = target.TryGetComponent(out Collider2D col) ? (Vector2)col.bounds.center : (Vector2)target.transform.position;
            int facing = at.x >= transform.position.x ? 1 : -1;
            LineFx.Spawn(at)?.Arc(0.9f, 0.14f, ReapColor, 0.3f, facing);
            LineFx.Spawn(at)?.Streaks(3, 1.4f, 0.5f, 0.07f, ReapColor, 0.25f, facing);
            Sfx.Play(SfxId.PickupHealth, transform.position);
        }
    }

    private void OnBurnedToDeath(BurnEffect burn)
    {
        if (burn == null || Current != GearSkill.EmberSpread) return;
        if (burn.GetComponent<EnemyController>() == null || spreadBurns.Contains(burn)) return;
        Spread(burn.gameObject);
    }

    /// <summary>Lan Burn từ quái vừa chết sang quái còn sống trong SpreadRadius. Trả số quái bị lan.</summary>
    public int Spread(GameObject source)
    {
        spreadBurns.RemoveWhere(b => b == null || !b.IsActive);
        Vector2 at = source.TryGetComponent(out Collider2D sc) ? (Vector2)sc.bounds.center : (Vector2)source.transform.position;
        float duration = GearSelection.Bonus.BurnDuration > 0f ? GearSelection.Bonus.BurnDuration : SpreadFallbackDuration;
        int count = Physics2D.OverlapCircleNonAlloc(at, SpreadRadius, hits, LayerMask.GetMask("Enemy"));
        int spread = 0;
        for (int i = 0; i < count; i++)
        {
            EnemyController enemy = hits[i].GetComponentInParent<EnemyController>();
            if (enemy == null || enemy.gameObject == source || !enemy.isActiveAndEnabled) continue;
            Health h = enemy.GetComponent<Health>();
            BurnEffect burn = enemy.GetComponent<BurnEffect>();
            if (h == null || !h.IsAlive || burn == null || spreadBurns.Contains(burn)) continue;
            if (burn.IsActive) continue; // đang cháy thật: giữ nguyên (vẫn lan tiếp được khi chết)
            burn.Apply(duration);
            spreadBurns.Add(burn);
            spread++;
        }
        LineFx.Spawn(at)?.Ring(SpreadRadius, 0.08f, SpreadColor, 0.35f, 0.5f);
        return spread;
    }

    private Vector2 Center() =>
        player != null && player.Collider != null ? (Vector2)player.Collider.bounds.center : (Vector2)transform.position;
}
