using System.Collections.Generic;
using Kore.Utils.Core;
using UnityEngine;

// Component khác trên enemy (bắn đạn, sinh vùng nguy hiểm, triệu hồi...) nhận mốc trúng của đòn
public interface IEnemyAttackHandler
{
    void OnAttackHit(EnemyController enemy, EnemyAttackSO attack, int hitIndex);
}

// Component trên enemy chặn chọn đòn khi chưa đủ điều kiện riêng (vd pháp sư hộ vệ: không có đồng minh để che)
public interface IEnemyAttackGate
{
    bool CanUse(EnemyController enemy, EnemyAttackSO attack);
}

// Enemy: Patrol -> Chase -> Attack (Telegraph -> Active -> Recovery) -> ..., Hurt khi bị đánh, PhaseChange theo % máu,
// Dead phát animation chết rồi Death mới trả về pool. Chỉ số + đòn lấy từ EnemyDataSO / EnemyAttackSO.
// Animation qua EnemyAnimator (child "Visual"); không có thì state vẫn chạy theo timer.
// Lưu ý thứ tự component: đặt EnemyController TRƯỚC các StatusEffect để khi trúng đòn,
// state Attack thoát (trả màu sprite) trước khi FreezeEffect chụp màu gốc.
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Damageable))]
public class EnemyController : MonoBehaviour
{
    [SerializeField] private EnemyDataSO data;
    [Tooltip("Hitbox mặc định cho đòn có EnemyAttackSO.hitbox trống")]
    [SerializeField] private Hitbox attackHitbox;
    [Tooltip("Hitbox khác, gọi theo tên GameObject (EnemyAttackSO.hitbox)")]
    [SerializeField] private Hitbox[] namedHitboxes;
    [Tooltip("Layer mặt đất + tường (dò mép vực / vật cản phía trước)")]
    [SerializeField] private LayerMask obstacleLayer;
    [SerializeField] private Color windupTint = new Color(1f, 0.35f, 0.35f);
    [Header("Tinh anh (PrefabRegistrySO.elite) — to, nhiều máu, đánh mạnh, viền cam đỏ, rơi bình máu")]
    [SerializeField] private bool forceElite;
    [Tooltip("Xác suất thành tinh anh mỗi lần xuất hiện")]
    [SerializeField, Range(0f, 1f)] private float eliteChance;
    public bool IsElite { get; private set; }
    // Bậc boss theo màn (LV-07, LevelBuilder đặt): nhân máu tối đa + damage đòn; giữ qua OnEnable (boss bật lại khi vào trận)
    private float tierHealth = 1f, tierDamage = 1f;
    public float TierDamage => tierDamage;

    public void SetTier(float healthMultiplier, float damageMultiplier)
    {
        tierHealth = Mathf.Max(0.1f, healthMultiplier);
        tierDamage = Mathf.Max(0.1f, damageMultiplier);
        if (data != null && Health != null)
            Health.SetMaxHealth(Mathf.RoundToInt((IsElite ? data.maxHealth * elite.healthMultiplier : data.maxHealth) * tierHealth));
    }
    // Tạm dừng AI (state machine không chạy) mà không tắt component — vd nhện treo trên trần (CeilingAmbush)
    public bool Suspended { get; set; }
    // Minion do triệu hồi (EnemySummoner gán sau Spawn): chết không rơi đồ (chống cày đồ). Tự xoá khi về pool.
    public bool NoLoot { get; set; }
    public bool IsBoss { get; set; } // BossEncounter đặt: rơi mảnh trang bị kiểu boss (EQ-07)
    private static readonly List<LootRoll> lootRolls = new List<LootRoll>();
    private EliteSettingsSO elite;
    private Vector3 baseScale;

    private StateMachine<EnemyState> machine;
    private Collider2D bodyCollider;
    private SpriteRenderer[] renderers;
    private Color[] baseColors;
    private StunEffect stunEffect;
    private FreezeEffect freezeEffect;
    private Death death;
    private Health targetHealth;
    private Rigidbody2D targetBody;
    private GroundCheck targetGround;
    private float attackGap;                       // attackInterval đã gieo dao động cho lần tới
    private float lastRangedHitTime = float.NegativeInfinity;
    private readonly EnemyHitCounter hitCounter = new EnemyHitCounter();
    private float arenaMinX = float.NegativeInfinity;
    private float arenaMaxX = float.PositiveInfinity;
    private IEnemyAttackHandler[] attackHandlers;
    private IEnemyAttackGate[] attackGates;
    private RigidbodyType2D baseBodyType;
    private float baseGravityScale;
    private float bobPhase;                        // quái bay: lệch nhịp nhấp nhô giữa các con
    private bool flewThisStep;                     // quái bay: state đã tự đặt vận tốc trong bước vật lý này
    private readonly HashSet<IDamageable> contactHits = new HashSet<IDamageable>(); // đòn lao bổ: mỗi mục tiêu trúng 1 lần / đòn
    // Độn thổ: khung thân lúc ẩn (collider tắt => bounds rỗng) tính theo gốc Rigidbody
    private bool[] rendererWasEnabled;
    private float hiddenFeetOffset, hiddenCenterOffsetX, hiddenHalfWidth, hiddenHeight;
    private readonly Dictionary<EnemyAttackSO, float> attackUsedAt = new Dictionary<EnemyAttackSO, float>();
    private bool windup;
    private float fade = 1f;
    private ContactFilter2D obstacleFilter;
    private readonly RaycastHit2D[] castHits = new RaycastHit2D[4];

    public EnemyDataSO Data => data;
    public EnemyAnimator Anim { get; private set; }
    public Rigidbody2D Rigidbody { get; private set; }
    public Damageable Damageable { get; private set; }
    public Health Health { get; private set; }
    public LayerMask ObstacleLayer => obstacleLayer;
    // x của người ra đòn trúng gần nhất (cả đòn kết liễu: OnDeath chạy trước OnDamaged)
    public float LastHitFromX { get; private set; }
    public Transform Target { get; private set; }
    public int FacingDirection { get; private set; } = 1;
    public float HomeX { get; private set; }
    public float HomeY { get; private set; }
    // Quái bay (EN-20): không trọng lực, không bị vực / mép chặn
    public bool IsFlying => data != null && data.flying;
    // Đang độn thổ (EN-22): không hình, không va chạm thân, không rơi
    public bool Hidden { get; private set; }
    public EnemyBurrow Burrow { get; private set; }
    public float LastAttackTime { get; private set; } = float.NegativeInfinity;
    public int Phase { get; private set; }
    public int PendingPhase { get; private set; }

    public EnemyPatrolState Patrol { get; private set; }
    public EnemyChaseState Chase { get; private set; }
    public EnemyAttackState Attack { get; private set; }
    public EnemyHurtState Hurt { get; private set; }
    public EnemyDeadState Dead { get; private set; }
    public EnemyPhaseChangeState PhaseChange { get; private set; }
    public EnemyTauntState Taunt { get; private set; }

    public EnemyState CurrentState => machine.CurrentState;
    public bool CanAct => (stunEffect == null || !stunEffect.IsStunned) && (freezeEffect == null || !freezeEffect.IsFrozen);

    // Hệ số theo phase hiện tại (enrage / boss phase)
    public float SpeedMultiplier => data.GetPhase(Phase)?.moveSpeedMultiplier ?? 1f;
    public float TempoMultiplier => data.TempoFor(Phase);
    public float RecoveryMultiplier => data.RecoveryFor(Phase);

    // Vừa trúng đạn / mũi tên trong khoảng này => coi là đang bị bắn tỉa (EnemyAttackSO.harassedWeight)
    private const float HarassMemory = 2.5f;
    // Đòn Teleport không hiện ra sát mục tiêu hơn khoảng này
    private const float TeleportMinGap = 1.2f;
    public string IdleAnim
    {
        get
        {
            string over = data.GetPhase(Phase)?.idleAnim;
            return !string.IsNullOrEmpty(over) && Anim != null && Anim.Has(over) ? over : data.animIdle;
        }
    }
    public string RunAnim => Anim != null && Anim.Has(data.animRun) ? data.animRun : data.animWalk;

    private void Awake()
    {
        Rigidbody = GetComponent<Rigidbody2D>();
        Damageable = GetComponent<Damageable>();
        Health = GetComponent<Health>();
        Anim = GetComponentInChildren<EnemyAnimator>();
        bodyCollider = GetComponent<Collider2D>();
        renderers = GetComponentsInChildren<SpriteRenderer>();
        baseColors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
            baseColors[i] = renderers[i].color;
        stunEffect = GetComponent<StunEffect>();
        freezeEffect = GetComponent<FreezeEffect>();
        death = GetComponent<Death>();
        attackHandlers = GetComponentsInChildren<IEnemyAttackHandler>(true);
        attackGates = GetComponentsInChildren<IEnemyAttackGate>(true);
        baseBodyType = Rigidbody.bodyType;
        baseGravityScale = Rigidbody.gravityScale;
        Burrow = new EnemyBurrow(this);
        baseScale = transform.localScale;

        machine = new StateMachine<EnemyState>(name);
        Patrol = new EnemyPatrolState(this);
        Chase = new EnemyChaseState(this);
        Attack = new EnemyAttackState(this);
        Hurt = new EnemyHurtState(this);
        Dead = new EnemyDeadState(this);
        PhaseChange = new EnemyPhaseChangeState(this);
        Taunt = new EnemyTauntState(this);

        Damageable.OnDamaged += HandleDamaged;
        if (Anim != null) Anim.RootShift += ShiftForward;
    }

    private void OnDestroy()
    {
        if (Damageable != null)
            Damageable.OnDamaged -= HandleDamaged;
        if (Anim != null) Anim.RootShift -= ShiftForward;
    }

    private void OnEnable()
    {
        if (data == null)
        {
            Debug.LogError($"[EnemyController] {name} chưa gán EnemyDataSO", this);
            enabled = false;
            return;
        }

        Suspended = false;
        RollElite();
        Health.SetMaxHealth(Mathf.RoundToInt((IsElite ? data.maxHealth * elite.healthMultiplier : data.maxHealth) * tierHealth));
        Health.OnDeath += HandleDeath;
        HomeX = transform.position.x;
        HomeY = transform.position.y;
        LastAttackTime = float.NegativeInfinity;
        attackUsedAt.Clear();
        attackGap = data.attackInterval;
        lastRangedHitTime = float.NegativeInfinity;
        hitCounter.Reset();
        Phase = PendingPhase = 0;
        windup = false;
        fade = 1f;
        ApplyTint();
        if (bodyCollider != null) bodyCollider.enabled = true;
        Rigidbody.bodyType = baseBodyType;
        Rigidbody.gravityScale = IsFlying ? 0f : baseGravityScale;
        if (IsFlying) bobPhase = Random.value;

        // Death chờ hết animation chết + thời gian nằm xác rồi mới trả về pool / tắt
        // (enemy không có clip chết vẫn chờ corpseLinger => kịp vào EnemyDeadState, phát khói)
        if (death != null)
            death.DespawnDelay = (Anim != null && Anim.Has(data.animDeath) ? Anim.GetLength(data.animDeath) : 0f) + data.corpseLinger;

        if (Target == null)
        {
            // TODO(GS-02): lấy player từ game flow / service khi có
            var player = FindObjectOfType<PlayerController>();
            if (player != null) Target = player.transform;
        }
        if (Target != null && targetHealth == null)
            targetHealth = Target.GetComponent<Health>();
        if (Target != null && targetBody == null)
        {
            targetBody = Target.GetComponent<Rigidbody2D>();
            targetGround = Target.GetComponentInChildren<GroundCheck>();
        }
        machine.Initialize(Patrol);
    }

    private void OnDisable()
    {
        NoLoot = false;
        if (Health != null) Health.OnDeath -= HandleDeath;
        machine?.Stop();   // Attack.Exit huỷ độn thổ dở
        Burrow?.Cancel();
    }

    private const float HitFlashTime = 0.08f;
    private static readonly Color HitFlashColor = new Color(1f, 0.45f, 0.45f, 1f);
    private float hitFlashUntil;
    private bool hitFlashing;

    private void Update()
    {
        bool flash = Time.time < hitFlashUntil;
        if (IsElite || flash || hitFlashing) ApplyTint(); // viền tinh anh nhấp nháy / nháy trúng đòn (FL-02)
        hitFlashing = flash;
        if (Suspended) return;
        machine.Update();
    }

    private void RollElite()
    {
        var registry = Service.Get<PrefabRegistrySO>();
        elite = registry != null ? registry.elite : null;
        IsElite = elite != null && (forceElite || (eliteChance > 0f && Random.value < eliteChance));
        transform.localScale = IsElite ? baseScale * elite.scaleMultiplier : baseScale;
    }

    // Mảnh trang bị (EQ-07): boss 5..8, tinh anh 50%, quái thường 8% — minion triệu hồi (NoLoot) không rơi
    private void DropShards()
    {
        if (NoLoot) return;
        var registry = Service.Get<PrefabRegistrySO>();
        if (registry == null || registry.gearShardPickup == null) return;
        int count = GearInventory.ShardDrop(IsElite, IsBoss, () => Random.value, (lo, hi) => Random.Range(lo, hi + 1));
        Vector3 at = transform.position + Vector3.up * 0.8f;
        for (int i = 0; i < count; i++)
        {
            Pickup p = ObjectPool.Spawn(registry.gearShardPickup, at, Quaternion.identity);
            p.Pop(LootTable.PopVelocity(i, count, 2.2f, 6.5f));
        }
    }

    private void DropEliteLoot()
    {
        if (!IsElite) return;
        var registry = Service.Get<PrefabRegistrySO>();
        if (registry == null || registry.healthPickup == null) return;
        for (int i = 0; i < elite.healthDrops; i++)
            ObjectPool.Spawn(registry.healthPickup, transform.position + new Vector3((i - (elite.healthDrops - 1) * 0.5f) * 0.4f, 0.5f), Quaternion.identity);
    }

    private void FixedUpdate()
    {
        if (Suspended) return;
        flewThisStep = false;
        machine.FixedUpdate();
        // quái bay không tự đặt vận tốc (khựng, choáng, báo hiệu, đổi phase...) => hãm dần, không trôi mãi vì không trọng lực
        if (IsFlying && !flewThisStep && !Hidden && Health.IsAlive)
            Rigidbody.velocity = Vector2.MoveTowards(Rigidbody.velocity, Vector2.zero, data.flyDeceleration * Time.fixedDeltaTime);
    }

    // Bảng rơi của EnemyDataSO: mỗi món bật ra toả quạt quanh xác rồi rơi xuống đất, hút về player khi lại gần
    private void DropLoot()
    {
        if (NoLoot || data == null || data.drops == null || data.drops.Count == 0) return;
        var registry = Service.Get<PrefabRegistrySO>();
        if (registry == null) return;
        LootTable.Roll(data.drops, () => Random.value, (lo, hi) => Random.Range(lo, hi + 1), lootRolls);
        // xu nhân hệ số màn (EC-01), gộp vào tối đa MaxCoinPickups đồng
        int coins = 0;
        foreach (LootRoll r in lootRolls)
            if (r.kind == LootKind.Coin) coins += r.count;
        coins = LootTable.ScaleCoins(coins, LootTable.CoinMultiplier);
        int coinPieces = LootTable.CoinPieces(coins);
        int total = coinPieces;
        foreach (LootRoll r in lootRolls)
            if (r.kind != LootKind.Coin) total += r.count;
        int i = 0;
        Vector3 at = transform.position + Vector3.up * 0.6f;
        if (registry.coinPickup != null)
            for (int k = 0; k < coinPieces; k++, i++)
            {
                CoinPickup coin = ObjectPool.Spawn(registry.coinPickup, at, Quaternion.identity);
                coin.Value = LootTable.CoinValue(coins, coinPieces, k);
                coin.Pop(LootTable.PopVelocity(i, total, 2.2f, 6f));
            }
        foreach (LootRoll r in lootRolls)
        {
            if (r.kind == LootKind.Coin) continue;
            for (int k = 0; k < r.count; k++, i++)
            {
                Pickup prefab = r.kind == LootKind.Potion ? registry.healthPickup : (Pickup)registry.powerCharmPickup;
                if (prefab == null) continue;
                Pickup p = ObjectPool.Spawn(prefab, at, Quaternion.identity);
                p.Pop(LootTable.PopVelocity(i, total, 2.2f, 6f));
            }
        }
    }

    private void HandleDeath()
    {
        DropEliteLoot();
        DropLoot();
        DropShards();
        // Death không có delay có thể đã tắt object trước khi tới đây
        if (isActiveAndEnabled)
            machine.ChangeState(Dead);
    }

    private void HandleDamaged(int damage, AttackData attackData)
    {
        LastHitFromX = attackData.attackerPosition.x;
        if (attackData.projectile) lastRangedHitTime = Time.time;
        hitFlashUntil = Time.time + HitFlashTime;
        hitFlashing = true; // Update sau khi hết nháy chắc chắn tô lại màu thường (kể cả frame dài nhảy qua cả lúc nháy)
        ApplyTint();
        if (!isActiveAndEnabled || !Health.IsAlive) return;
        EnemyState current = machine.CurrentState;
        if (current == Dead || current == PhaseChange) return;

        // Qua ngưỡng máu của phase mới => chuyển phase (ngắt cả đòn đang ra)
        int phase = data.PhaseForHealth(Health.Max > 0 ? (float)Health.Current / Health.Max : 1f);
        if (phase > Phase)
        {
            PendingPhase = phase;
            machine.ChangeState(PhaseChange);
            return;
        }

        // Bị dồn đòn liên tục => phản (bỏ khựng)
        if (TryCounter(current, attackData.attackerPosition.x)) return;

        bool flinch = data.flinch == EnemyFlinch.Always
                      || (data.flinch == EnemyFlinch.NotWhileAttacking && current != Attack);
        if (!flinch) return;

        // Bị đánh từ sau lưng => quay lại
        FaceTowards(attackData.attackerPosition.x);
        machine.ChangeState(Hurt);
    }

    // Đủ counterHits lần trúng trong counterWindow => ra counterAttack ngay (không khựng). Chỉ khi đang không ra đòn
    // (đuổi / khựng / hồi sức), đòn phản hết cooldown và dùng được tại chỗ (tầm, phase, độ cao — bị bắn từ xa không phản).
    private bool TryCounter(EnemyState current, float attackerX)
    {
        EnemyAttackSO counter = data.counterAttack;
        if (counter == null || data.counterHits <= 0) return false;
        bool free = current == Chase || current == Hurt || (current == Attack && Attack.InRecovery);
        bool can = free && CanAct && IsOffCooldown(counter) && CanUseNow(counter);
        if (!hitCounter.Register(Time.time, data.counterHits, data.counterWindow, data.counterCooldown, can)) return false;

        FaceTowards(attackerX);
        if (data.counterInvulnerable > 0f) Damageable.SetInvulnerable(data.counterInvulnerable);
        StartAttack(counter);
        return true;
    }

    public void ChangeState(EnemyState state) => machine.ChangeState(state);

    public void EnterPhase(int phase)
    {
        Phase = phase;
        ApplyTint();
    }

    // ---- Target ----

    // Player đã chết (đang chờ hồi sinh) thì không còn là mục tiêu => enemy quay về tuần tra
    public bool HasTarget => Target != null && Target.gameObject.activeInHierarchy && (targetHealth == null || targetHealth.IsAlive);

    // Mục tiêu vừa bị hạ (để taunt)
    public bool TargetDefeated => Target != null && targetHealth != null && !targetHealth.IsAlive;

    public float TargetDistanceX => HasTarget ? Mathf.Abs(Target.position.x - transform.position.x) : float.PositiveInfinity;

    public bool TargetSameLevel => HasTarget && Mathf.Abs(Target.position.y - transform.position.y) <= data.maxHeightDifference;

    // Đánh được mục tiêu ở độ cao hiện tại: cùng tầm cao, hoặc có đòn heightReach với tới (chống đứng trên gờ né boss)
    public bool TargetEngageable => TargetSameLevel
        || (HasTarget && Mathf.Abs(Target.position.y - transform.position.y) <= EnemyAttackSelector.MaxHeightReach(data.attacks, Phase));

    public bool CanSeeTarget => TargetEngageable && TargetDistanceX <= data.detectRange;

    // Mục tiêu đang trên không: theo GroundCheck của player, không có thì theo vận tốc dọc
    public bool TargetAirborne
    {
        get
        {
            if (!HasTarget) return false;
            if (targetGround != null) return !targetGround.IsGrounded;
            return targetBody != null && Mathf.Abs(targetBody.velocity.y) > 0.5f;
        }
    }

    // Tình huống hiện tại để chọn đòn (tầm, độ cao, phase, trên không / ở trên / sau lưng / bị bắn tỉa)
    public EnemyAttackContext AttackContext()
    {
        var ctx = EnemyAttackContext.At(TargetDistanceX, Phase);
        if (!HasTarget) return ctx;
        float dx = Target.position.x - transform.position.x;
        ctx.heightDiff = Target.position.y - transform.position.y;
        ctx.sameLevelHeight = data.maxHeightDifference;
        ctx.airborne = TargetAirborne;
        ctx.behind = dx * FacingDirection < -0.3f;
        ctx.harassed = Time.time - lastRangedHitTime <= HarassMemory;
        return ctx;
    }

    public bool ReachesTargetHeight(EnemyAttackSO attack) => EnemyAttackSelector.ReachesHeight(attack, AttackContext());

    // ---- Attack selection ----

    // Lúc mọi đòn còn cooldown, Chase chờ ở tầm gần nhất của các đòn trong phase
    public float ShortestReach => EnemyAttackSelector.ShortestReach(data.attacks, Phase);

    // Dùng được ngay: hết khoảng nghỉ chung giữa 2 đòn + hết cooldown riêng của đòn
    public bool IsAttackReady(EnemyAttackSO attack)
    {
        return Time.time - LastAttackTime >= attackGap * TempoMultiplier && IsOffCooldown(attack);
    }

    public bool IsOffCooldown(EnemyAttackSO attack)
    {
        // đòn lùi mà sau lưng (phía xa mục tiêu) là tường / vực => chỉ lướt tại chỗ, không dùng
        if (attack.movement == EnemyAttackMovement.Retreat && HasTarget
            && IsBlocked(transform.position.x >= Target.position.x ? 1 : -1))
            return false;
        // điều kiện riêng của component (vd hộ vệ cần đồng minh để che)
        for (int i = 0; i < attackGates.Length; i++)
            if (!attackGates[i].CanUse(this, attack)) return false;
        return !attackUsedAt.TryGetValue(attack, out float t) || Time.time - t >= attack.cooldown * TempoMultiplier;
    }

    // Đòn dùng được ngay (tầm, phase, cooldown) hoặc null
    // (lọc độ cao: mục tiêu lệch quá maxHeightDifference chỉ còn đòn có heightReach)
    public EnemyAttackSO ChooseAttack()
    {
        if (!HasTarget) return null;
        return EnemyAttackSelector.Choose(data.attacks, AttackContext(), IsAttackReady, Random.value);
    }

    // Đòn tiếp theo định dùng (hết cooldown riêng, bỏ qua tầm) — Chase tiến tới tầm của nó
    public EnemyAttackSO PlanAttack()
    {
        return EnemyAttackSelector.Choose(data.attacks, AttackContext(), IsOffCooldown, Random.value, ignoreRange: true);
    }

    // Đòn nối sau `from` (bỏ khoảng nghỉ chung, vẫn theo cooldown riêng) hoặc null
    public EnemyAttackSO ChooseFollowUp(EnemyAttackSO from)
    {
        if (from == null || !HasTarget) return null;
        float chance = EnemyAttackSelector.FollowUpChance(from, data.ChainBonusFor(Phase));
        if (chance <= 0f) return null;
        return EnemyAttackSelector.ChooseFollowUp(from, AttackContext(), IsOffCooldown, chance, Random.value, Random.value);
    }

    // Đòn dùng được ngay tại chỗ với tình huống hiện tại (tầm, độ cao, phase), không xét cooldown
    public bool CanUseNow(EnemyAttackSO attack)
    {
        return attack != null && HasTarget && attack.IsUsableAt(TargetDistanceX, Phase) && ReachesTargetHeight(attack);
    }

    public void StartAttack(EnemyAttackSO attack, int chainDepth = 0)
    {
        Attack.Setup(attack, chainDepth);
        machine.ChangeState(Attack);
    }

    public void MarkAttackUsed(EnemyAttackSO attack)
    {
        LastAttackTime = Time.time;
        if (attack != null) attackUsedAt[attack] = Time.time;
        if (data.attackIntervalJitter > 0f)
            attackGap = EnemyAttackSelector.JitteredInterval(data.attackInterval, data.attackIntervalJitter, Random.value);
    }

    // Mốc trúng thứ hitIndex của đòn: chém bằng hitbox (nếu đòn có damage) + báo cho các handler (đạn, vùng nguy hiểm...)
    public void ExecuteHit(EnemyAttackSO attack, int hitIndex)
    {
        if (attack.damage != null)
        {
            Hitbox hitbox = GetHitbox(attack.hitbox);
            if (hitbox != null)
            {
                AttackData data = MeleeAttackData(attack);
                // lao bổ: mốc trúng dùng chung tập "đã trúng" với va chạm lúc lao (ExecuteContactHit) => 1 lần / đòn
                if (attack.movement == EnemyAttackMovement.Dive) hitbox.CheckHit(data, FacingDirection, contactHits);
                else hitbox.CheckHit(data, FacingDirection);
            }
        }
        for (int i = 0; i < attackHandlers.Length; i++)
            attackHandlers[i].OnAttackHit(this, attack, hitIndex);
    }

    // Đòn chạm thân (lao bổ): kiểm hitbox của đòn mỗi bước vật lý, mỗi mục tiêu trúng 1 lần / đòn (ResetContactHits lúc ra đòn)
    public int ExecuteContactHit(EnemyAttackSO attack)
    {
        if (attack == null || attack.damage == null) return 0;
        Hitbox hitbox = GetHitbox(attack.hitbox);
        return hitbox != null ? hitbox.CheckHit(MeleeAttackData(attack), FacingDirection, contactHits) : 0;
    }

    public void ResetContactHits() => contactHits.Clear();

    private AttackData MeleeAttackData(EnemyAttackSO attack)
    {
        AttackData data = CreateAttackData(attack.damage);
        data.slideDodgeable = !attack.lowAttack;
        data.parryable = true; // đạn / vùng nguy hiểm / nổ không đỡ được
        data.attacker = this;
        return data;
    }

    public AttackData CreateAttackData(AttackDataSO so)
    {
        var attackData = new AttackData(so, transform.position);
        attackData.sourceTeam = Damageable.Team;
        if (IsElite) attackData.damage = Mathf.RoundToInt(attackData.damage * elite.damageMultiplier);
        if (tierDamage != 1f) attackData.damage = Mathf.RoundToInt(attackData.damage * tierDamage);
        return attackData;
    }

    /// <summary>Bị player đỡ đòn (CB-20): choáng (đang ra đòn thì bị ngắt — CanAct false).</summary>
    public void Parried(float stunDuration)
    {
        if (stunEffect != null && Health != null && Health.IsAlive) stunEffect.Apply(stunDuration);
    }

    public Hitbox GetHitbox(string hitboxName)
    {
        if (string.IsNullOrEmpty(hitboxName)) return attackHitbox;
        if (namedHitboxes != null)
            foreach (Hitbox h in namedHitboxes)
                if (h != null && h.name == hitboxName) return h;
        Debug.LogWarning($"[EnemyController] {name} không có hitbox '{hitboxName}'", this);
        return attackHitbox;
    }

    // ---- Animation ----

    public void PlayAnim(string anim, bool restart = false)
    {
        if (Anim != null) Anim.Play(anim, restart);
    }

    public float AnimLength(string anim) => Anim != null ? Anim.GetLength(anim) : 0f;

    // ---- Movement ----

    // deadZone: mục tiêu lệch ngang ít hơn khoảng này thì giữ hướng (player đứng sát / nhảy qua đầu không làm lật liên tục)
    public void FaceTowards(float x, float deadZone = 0.01f)
    {
        float dx = x - transform.position.x;
        if (Mathf.Abs(dx) > deadZone && Mathf.Sign(dx) != FacingDirection)
            Flip();
    }

    public void Flip()
    {
        FacingDirection *= -1;
        transform.Rotate(0f, 180f, 0f);
    }

    public void SetVelocityX(float x)
    {
        Rigidbody.velocity = new Vector2(x, Rigidbody.velocity.y);
    }

    // Đi theo hướng mặt; trả về false (và đứng lại) nếu phía trước là vực hoặc vật cản
    public bool MoveForward(float speed) => MoveTowardsDirection(FacingDirection, speed);

    // Đi theo hướng bất kỳ (lùi không quay mặt); trả về false nếu hướng đó bị chặn
    public bool MoveTowardsDirection(int direction, float speed)
    {
        if (IsBlocked(direction))
        {
            SetVelocityX(0f);
            return false;
        }
        SetVelocityX(direction * speed);
        return true;
    }

    public bool IsBlockedAhead() => IsBlocked(FacingDirection);

    public bool IsBlocked(int direction)
    {
        Bounds b = bodyCollider.bounds;
        float frontX = b.center.x + direction * (b.extents.x + 0.05f);

        // Vật cản trên cả chiều cao thân (quét hình collider; bỏ mặt đất / trần: pháp tuyến gần thẳng đứng)
        obstacleFilter.SetLayerMask(obstacleLayer);
        obstacleFilter.useTriggers = false;
        int n = bodyCollider.Cast(Vector2.right * direction, obstacleFilter, castHits, 0.15f);
        for (int i = 0; i < n; i++)
            if (Mathf.Abs(castHits[i].normal.x) > 0.5f) return true;
        if (IsFlying) return false; // quái bay không sợ vực

        // Không còn đất phía trước chân => mép vực
        Vector2 groundOrigin = new Vector2(frontX, b.min.y + 0.1f);
        return !Physics2D.Raycast(groundOrigin, Vector2.down, 0.6f, obstacleLayer);
    }

    // Root shift cuối clip: dời theo hướng mặt (âm = lùi), dừng trước tường và mép vực
    public void ShiftForward(float distance)
    {
        if (!Health.IsAlive || Hidden || Mathf.Approximately(distance, 0f)) return;
        int dir = distance > 0f ? FacingDirection : -FacingDirection;
        float allowed = Mathf.Abs(distance);
        // dò mọi thứ thân này va chạm được (tường, player, enemy / bia khác) — dời vào trong thân khác sẽ bị physics đẩy giật ra
        obstacleFilter.SetLayerMask(Physics2D.GetLayerCollisionMask(gameObject.layer) | obstacleLayer);
        obstacleFilter.useTriggers = false;
        int n = bodyCollider.Cast(Vector2.right * dir, obstacleFilter, castHits, allowed);
        for (int i = 0; i < n; i++)
            if (Mathf.Abs(castHits[i].normal.x) > 0.5f)
                allowed = Mathf.Min(allowed, Mathf.Max(0f, castHits[i].distance - 0.02f));
        // còn đất dưới chân ở điểm đến (không đẩy rơi khỏi mép)
        Bounds b = bodyCollider.bounds;
        while (!IsFlying && allowed > 0.05f && !Physics2D.Raycast(new Vector2(b.center.x + dir * allowed, b.min.y + 0.1f), Vector2.down, 0.6f, obstacleLayer))
            allowed -= 0.1f;
        if (allowed <= 0.01f) return;
        TeleportToX(transform.position.x + dir * allowed);
    }

    // ---- Đấu trường (BossEncounter đặt khi vào trận) ----

    // Mép trong của tường đấu trường; ±vô cực = phía đó không có tường
    public void SetArena(float minX, float maxX)
    {
        arenaMinX = minX;
        arenaMaxX = maxX;
    }

    // Điểm hiện ra của đòn Teleport: theo teleportMode, kẹp trong đấu trường (trừ nửa thân), trước tường, trên đất
    public float ResolveTeleportX(EnemyAttackSO attack)
    {
        float selfX = transform.position.x;
        if (!HasTarget) return selfX;
        float half = bodyCollider != null ? bodyCollider.bounds.extents.x + 0.1f : 0.5f;
        float x = EnemyBlink.ResolveX(attack.teleportMode, selfX, Target.position.x, attack.moveSpeed,
                                      arenaMinX + half, arenaMaxX - half, TeleportMinGap, Random.value);
        return ClampToReachable(x);
    }

    // Không xuyên tường (tia ngang ở giữa thân) và còn đất dưới chân ở điểm đến; không tìm được thì đứng yên
    private float ClampToReachable(float x)
    {
        if (bodyCollider == null) return x;
        Bounds b = bodyCollider.bounds;
        float selfX = transform.position.x;
        float dx = x - selfX;
        if (Mathf.Abs(dx) < 0.01f) return selfX;
        int dir = dx > 0f ? 1 : -1;
        RaycastHit2D[] hits = Physics2D.RaycastAll(b.center, Vector2.right * dir, Mathf.Abs(dx) + b.extents.x, obstacleLayer);
        foreach (RaycastHit2D h in hits) // theo khoảng cách tăng dần
        {
            if (h.collider == null || h.collider.isTrigger || Mathf.Abs(h.normal.x) <= 0.5f) continue;
            float limit = h.point.x - dir * (b.extents.x + 0.05f);
            if ((limit - x) * dir < 0f) x = limit;
            break;
        }
        if (IsFlying) return x; // quái bay không cần đất dưới chân
        for (int i = 0; i < 16; i++)
        {
            if ((x - selfX) * dir <= 0f) break;
            if (Physics2D.Raycast(new Vector2(x, b.min.y + 0.1f), Vector2.down, 0.6f, obstacleLayer)) return x;
            x -= dir * 0.25f;
        }
        return selfX;
    }

    // Dịch chuyển tức thời (đòn Teleport); giữ nguyên độ cao
    public void TeleportToX(float x)
    {
        Rigidbody.position = new Vector2(x, Rigidbody.position.y);
        transform.position = new Vector3(x, transform.position.y, transform.position.z);
    }

    // ---- Bay (EN-20) ----

    private const float FlyArriveRadius = 0.6f; // chậm dần khi còn cách điểm đến chừng này

    // Nhấp nhô hiện tại (unit)
    public float Bob => IsFlying ? EnemyFlight.Bob(Time.time, data.bobAmplitude, data.bobFrequency, bobPhase) : 0f;

    // Điểm lơ lửng: có mục tiêu => trên đầu / cạnh mục tiêu (hoverHeight, hoverMin..MaxDistance), không => chỗ xuất phát; + nhấp nhô
    public Vector2 HoverPoint()
    {
        Vector2 p = HasTarget
            ? EnemyFlight.HoverPoint(Rigidbody.position, Target.position, data.hoverHeight, data.hoverMinDistance, data.hoverMaxDistance)
            : new Vector2(HomeX, HomeY);
        return p + Vector2.up * Bob;
    }

    // Bay tới điểm (tăng / giảm tốc theo flyAcceleration, chậm dần khi gần tới); tường / đất chặn bằng va chạm vật lý
    public void FlyTowards(Vector2 point, float speed)
    {
        flewThisStep = true;
        Vector2 want = EnemyFlight.SteerVelocity(Rigidbody.position, point, speed, FlyArriveRadius);
        Rigidbody.velocity = Vector2.MoveTowards(Rigidbody.velocity, want, data.flyAcceleration * Time.fixedDeltaTime);
    }

    // Giữ độ cao (đi tuần): chỉ đặt vận tốc dọc, ngang do MoveForward
    public void HoldAltitude(float y, float maxSpeed)
    {
        flewThisStep = true;
        float vy = Mathf.Clamp((y - Rigidbody.position.y) * 3f, -maxSpeed, maxSpeed);
        Rigidbody.velocity = new Vector2(Rigidbody.velocity.x, vy);
    }

    public void SetFlightVelocity(Vector2 velocity)
    {
        flewThisStep = true;
        Rigidbody.velocity = velocity;
    }

    // Lao bổ: bay thẳng start -> goal; trả về false (đứng lại) khi tới / vượt goal hoặc thân sắp chạm đất / tường
    public bool DiveStep(Vector2 start, Vector2 goal, float speed)
    {
        Vector2 pos = Rigidbody.position;
        if (EnemyFlight.DivePassed(start, goal, pos))
        {
            SetFlightVelocity(Vector2.zero);
            return false;
        }
        Vector2 dir = (goal - start).normalized; // hướng chốt lúc ra đòn, không bẻ lái
        float v = EnemyFlight.DiveSpeed(goal, pos, speed, Time.fixedDeltaTime);
        obstacleFilter.SetLayerMask(obstacleLayer);
        obstacleFilter.useTriggers = false;
        if (bodyCollider != null && bodyCollider.Cast(dir, obstacleFilter, castHits, v * Time.fixedDeltaTime + 0.05f) > 0)
        {
            SetFlightVelocity(Vector2.zero);
            return false;
        }
        SetFlightVelocity(dir * v);
        return true;
    }

    // ---- Độn thổ (EN-22) ----

    // Ẩn: tắt hình + va chạm thân (hitbox / mũi tên / assist không thấy), body Kinematic (không rơi). false = trả lại như cũ.
    public void SetHidden(bool hidden)
    {
        if (Hidden == hidden) return;
        Hidden = hidden;
        if (hidden)
        {
            Bounds b = BodyBounds;
            Vector2 root = Rigidbody.position;
            hiddenFeetOffset = b.min.y - root.y;
            hiddenCenterOffsetX = b.center.x - root.x;
            hiddenHalfWidth = b.extents.x;
            hiddenHeight = b.size.y;
            if (rendererWasEnabled == null || rendererWasEnabled.Length != renderers.Length)
                rendererWasEnabled = new bool[renderers.Length];
        }
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            if (hidden)
            {
                rendererWasEnabled[i] = renderers[i].enabled;
                renderers[i].enabled = false;
            }
            else renderers[i].enabled = rendererWasEnabled[i];
        }
        if (bodyCollider != null) bodyCollider.enabled = !hidden;
        Rigidbody.velocity = Vector2.zero;
        Rigidbody.bodyType = hidden ? RigidbodyType2D.Kinematic : baseBodyType;
    }

    // Bò ngầm dx theo mặt đất (đang ẩn, dò bằng tia theo khung thân lúc chui xuống); false = tường / mép vực chặn, đứng yên
    public bool MoveHidden(float dx)
    {
        if (!Hidden || Mathf.Approximately(dx, 0f)) return true;
        int dir = dx > 0f ? 1 : -1;
        Vector2 pos = Rigidbody.position;
        float feet = pos.y + hiddenFeetOffset;
        float centerX = pos.x + hiddenCenterOffsetX;

        // tường: 2 tia ngang (gần chân + giữa thân)
        float reach = hiddenHalfWidth + Mathf.Abs(dx) + 0.05f;
        if (WallAhead(new Vector2(centerX, feet + 0.3f), dir, reach)
            || WallAhead(new Vector2(centerX, feet + Mathf.Max(0.3f, hiddenHeight * 0.6f)), dir, reach))
            return false;

        // còn đất dưới mép trước ở điểm đến
        float nextCenterX = centerX + dx;
        if (!Physics2D.Raycast(new Vector2(nextCenterX + dir * (hiddenHalfWidth + 0.05f), feet + 0.1f), Vector2.down, 0.6f, obstacleLayer))
            return false;

        // bám mặt đất (bậc / dốc thấp)
        RaycastHit2D ground = Physics2D.Raycast(new Vector2(nextCenterX, feet + 0.5f), Vector2.down, 1.2f, obstacleLayer);
        float y = ground.collider != null ? ground.point.y - hiddenFeetOffset : pos.y;
        var p = new Vector2(pos.x + dx, y);
        Rigidbody.position = p;
        transform.position = new Vector3(p.x, p.y, transform.position.z);
        return true;
    }

    private bool WallAhead(Vector2 origin, int dir, float distance)
    {
        RaycastHit2D hit = Physics2D.Raycast(origin, Vector2.right * dir, distance, obstacleLayer);
        return hit.collider != null && !hit.collider.isTrigger && Mathf.Abs(hit.normal.x) > 0.5f;
    }

    // Khung thân (đọc trước SetCorpse: collider tắt thì bounds rỗng)
    public Bounds BodyBounds => bodyCollider != null ? bodyCollider.bounds : new Bounds(transform.position, Vector3.one);

    // Chết: không va chạm / không rơi nữa, nằm yên tại chỗ
    public void SetCorpse(bool corpse)
    {
        Rigidbody.velocity = Vector2.zero;
        Rigidbody.bodyType = corpse ? RigidbodyType2D.Kinematic : baseBodyType;
        if (bodyCollider != null) bodyCollider.enabled = !corpse;
    }

    // ---- Tint: màu gốc × màu phase × (tô báo hiệu) × độ mờ xác ----

    public void SetWindupTint(bool on)
    {
        windup = on;
        ApplyTint();
    }

    public void SetFade(float alpha)
    {
        fade = alpha;
        ApplyTint();
    }

    private void ApplyTint()
    {
        // xác: bỏ màu phase (enrage) / báo hiệu / viền tinh anh — chỉ còn màu gốc mờ dần (PL-01)
        bool alive = Health == null || Health.IsAlive;
        Color phaseTint = alive && data != null ? data.GetPhase(Phase)?.tint ?? Color.white : Color.white;
        for (int i = 0; i < renderers.Length; i++)
        {
            Color c = baseColors[i] * phaseTint;
            if (windup && alive) c *= windupTint;
            if (Time.time < hitFlashUntil) c *= HitFlashColor;
            if (IsElite && alive) c *= Color.Lerp(Color.white, elite.tint, 0.5f + 0.5f * Mathf.Sin(Time.time * elite.pulseSpeed));
            c.a = baseColors[i].a * fade;
            renderers[i].color = c;
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (data == null) return;
        Vector3 p = Application.isPlaying ? new Vector3(HomeX, transform.position.y) : transform.position;
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(p + Vector3.left * data.patrolDistance, p + Vector3.right * data.patrolDistance);
        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawWireCube(transform.position, new Vector3(data.detectRange * 2f, data.maxHeightDifference * 2f));
        if (data.keepAwayDistance > 0f)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(transform.position, new Vector3(data.keepAwayDistance * 2f, 0.2f));
        }
    }
}
