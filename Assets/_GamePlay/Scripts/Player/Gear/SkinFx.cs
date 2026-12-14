using UnityEngine;

// FX riêng của skin bậc cao (EQ-03) — PlayerController tự gắn khi bộ đang mặc có fx, Configure(None) = tắt hết.
//   Ember: tàn lửa bay lên quanh người (nhiều hơn khi chạy), đánh trúng => tia lửa, bóng mờ dash / slide màu cam.
//   Void : hào quang tím đập nhịp sau lưng, khói hư không, bóng mờ tím cả khi chạy nhanh, đánh trúng => nổ tím (chí mạng to hơn).
// Hạt dựng bằng code (ParticleSystem + chấm tròn mềm sinh lúc chạy, shader Sprites/Default) — không cần asset.
[DisallowMultipleComponent]
public class SkinFx : MonoBehaviour
{
    private struct Look
    {
        public Color trailA, trailB, burstA, burstB, ghost, aura;
        public float trailRate, trailRunRate, trailGravity, trailSize, burstCount, burstSpeed;
        public bool aura_, runGhosts;
    }

    private static readonly Look Ember = new Look
    {
        trailA = new Color(1f, 0.85f, 0.3f), trailB = new Color(1f, 0.3f, 0.05f),
        burstA = new Color(1f, 0.9f, 0.4f), burstB = new Color(1f, 0.35f, 0.05f),
        ghost = new Color(1f, 0.55f, 0.2f, 0.85f),
        trailRate = 7f, trailRunRate = 22f, trailGravity = -0.25f, trailSize = 0.09f,
        burstCount = 12f, burstSpeed = 3.5f,
    };

    private static readonly Look Void = new Look
    {
        trailA = new Color(1f, 0.35f, 0.95f), trailB = new Color(0.35f, 0.1f, 0.6f),
        burstA = new Color(1f, 0.45f, 1f), burstB = new Color(0.45f, 0.15f, 0.85f),
        ghost = new Color(0.7f, 0.35f, 1f, 0.85f), aura = new Color(0.65f, 0.25f, 1f, 0.38f),
        trailRate = 10f, trailRunRate = 18f, trailGravity = -0.06f, trailSize = 0.12f,
        burstCount = 14f, burstSpeed = 3f, aura_ = true, runGhosts = true,
    };

    private const float AuraSize = 2.4f;   // đường kính hào quang (đơn vị)
    private const float AuraPulseHz = 1.6f;

    private PlayerController player;
    private CharacterSpriteLayers layers;
    private ParticleSystem trail, burst;
    private SpriteRenderer aura;
    private Look look;
    private static Sprite dot;
    private static Material material;

    public SkinFxKind Kind { get; private set; }
    public ParticleSystem Trail => trail;
    public SpriteRenderer Aura => aura;

    // Màu vệt bay mũi tên theo FX (alpha 0 = giữ màu gốc)
    public static Color TrailTint(SkinFxKind kind) =>
        kind == SkinFxKind.Ember ? new Color(1f, 0.55f, 0.15f, 0.9f)
        : kind == SkinFxKind.Void ? new Color(0.8f, 0.3f, 1f, 0.9f)
        : new Color(0f, 0f, 0f, 0f);

    public void Configure(SkinFxKind kind)
    {
        Kind = kind;
        if (player == null) player = GetComponent<PlayerController>();
        if (layers == null) layers = GetComponentInChildren<CharacterSpriteLayers>();
        if (kind != SkinFxKind.None && trail == null) Build();
        look = kind == SkinFxKind.Void ? Void : Ember;
        bool on = kind != SkinFxKind.None;
        if (trail != null)
        {
            var main = trail.main;
            main.startColor = new ParticleSystem.MinMaxGradient(look.trailA, look.trailB);
            main.gravityModifier = look.trailGravity;
            main.startSize = new ParticleSystem.MinMaxCurve(look.trailSize * 0.5f, look.trailSize);
            if (on) trail.Play(); else trail.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        if (aura != null) aura.enabled = false;
        if (player != null && player.GhostSpawner != null) player.GhostSpawner.Tint = on ? look.ghost : Color.white;
    }

    private void OnEnable() => Damageable.AnyDamaged += OnAnyDamaged;

    private void OnDisable()
    {
        Damageable.AnyDamaged -= OnAnyDamaged;
        if (aura != null) aura.enabled = false;
    }

    private void OnDestroy()
    {
        if (burst != null) Destroy(burst.gameObject);
    }

    private void Build()
    {
        Transform parent = layers != null ? layers.transform : transform;
        int order = layers != null ? layers.Body.sortingOrder : 0;
        int sortingLayer = layers != null ? layers.Body.sortingLayerID : 0;

        trail = CreateSystem("SkinTrail", parent, sortingLayer, order + 5);
        var main = trail.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.0f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.7f);
        main.maxParticles = 120;
        var shape = trail.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.32f;
        var fade = trail.colorOverLifetime;
        fade.enabled = true;
        fade.color = new ParticleSystem.MinMaxGradient(FadeOut());
        var size = trail.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

        // nổ khi đánh trúng: object riêng ở gốc scene (không bị SortingGroup của nhân vật che)
        burst = CreateSystem("SkinHitBurst", null, sortingLayer, 50);
        var bm = burst.main;
        bm.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
        bm.gravityModifier = 0.6f;
        bm.maxParticles = 200;
        var be = burst.emission;
        be.enabled = false;
        var bf = burst.colorOverLifetime;
        bf.enabled = true;
        bf.color = new ParticleSystem.MinMaxGradient(FadeOut());
        burst.Play();

        var auraGo = new GameObject("SkinAura");
        auraGo.transform.SetParent(parent, false);
        aura = auraGo.AddComponent<SpriteRenderer>();
        aura.sprite = Dot();
        aura.sortingLayerID = sortingLayer;
        aura.sortingOrder = order - 3;
        aura.enabled = false;
    }

    private static ParticleSystem CreateSystem(string name, Transform parent, int sortingLayer, int order)
    {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.playOnAwake = false;
        main.loop = true;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = Material();
        r.sortingLayerID = sortingLayer;
        r.sortingOrder = order;
        return ps;
    }

    private static Gradient FadeOut()
    {
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.5f), new GradientAlphaKey(0f, 1f) });
        return g;
    }

    private static Material Material()
    {
        if (material != null) return material;
        material = new Material(Shader.Find("Sprites/Default")) { name = "SkinFx" };
        material.mainTexture = Dot().texture;
        return material;
    }

    // chấm tròn mềm 64px (tâm sáng, mép trong suốt)
    private static Sprite Dot()
    {
        if (dot != null) return dot;
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SkinFxDot" };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                float a = Mathf.Clamp01(1f - d);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * a * 255));
            }
        tex.SetPixels32(px);
        tex.Apply();
        dot = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        return dot;
    }

    private Vector3 Center()
    {
        if (player != null && player.Collider != null) return player.Collider.bounds.center;
        return transform.position;
    }

    private void LateUpdate()
    {
        if (Kind == SkinFxKind.None || player == null) return;
        Vector3 c = Center();
        float speed01 = 0f;
        if (player.Rigidbody != null && player.stats != null && player.stats.moveSpeed > 0f)
            speed01 = Mathf.Clamp01(Mathf.Abs(player.Rigidbody.velocity.x) / player.stats.moveSpeed);
        bool visible = layers == null || (layers.Visible && layers.Body.enabled);

        if (trail != null)
        {
            trail.transform.position = c;
            var em = trail.emission;
            em.rateOverTime = visible ? Mathf.Lerp(look.trailRate, look.trailRunRate, speed01) : 0f;
        }
        if (aura != null)
        {
            aura.enabled = look.aura_ && visible;
            if (aura.enabled)
            {
                float p = 0.5f + 0.5f * Mathf.Sin(Time.time * AuraPulseHz * 2f * Mathf.PI);
                aura.transform.position = c;
                aura.transform.localScale = Vector3.one * AuraSize * (0.94f + 0.12f * p);
                Color col = look.aura;
                col.a *= 0.7f + 0.3f * p;
                aura.color = col;
            }
        }
        if (look.runGhosts && speed01 > 0.6f && player.GhostSpawner != null)
            player.GhostSpawner.SpawnFor(0.1f, 0.25f);
    }

    private void OnAnyDamaged(Damageable target, AttackData data, int damage)
    {
        if (Kind == SkinFxKind.None || burst == null || target == null) return;
        if (data.sourceTeam != Team.Player || (player != null && target == player.Damageable)) return;
        Vector3 at = target.TryGetComponent(out Collider2D col) ? col.bounds.center : target.transform.position;
        int count = Mathf.RoundToInt(look.burstCount * (data.isCritical ? 2f : 1f));
        var p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = 0; i < count; i++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            p.position = at + (Vector3)(dir * 0.15f);
            p.velocity = dir * look.burstSpeed * Random.Range(0.5f, data.isCritical ? 1.6f : 1f);
            p.startColor = Color.Lerp(look.burstA, look.burstB, Random.value);
            p.startSize = Random.Range(0.06f, 0.16f);
            burst.Emit(p, 1);
        }
    }
}
