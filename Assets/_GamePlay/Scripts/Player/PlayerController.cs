using UnityEngine;

[RequireComponent(typeof(PlayerInputHandler))]
[RequireComponent(typeof(PlayerStateMachine))]
[RequireComponent(typeof(WeaponManager))]
[RequireComponent(typeof(WeaponAttackManager))]
public class PlayerController : MonoBehaviour
{
    public Animator animator;
    [SerializeField] private PlayerStatsSO statsData;
    public PlayerStatsSO stats => statsData;

    public PlayerInputHandler InputHandler { get; private set; }
    public GroundCheck GroundCheck { get; private set; }
    public Rigidbody2D Rigidbody { get; private set; }
    public CapsuleCollider2D Collider { get; private set; }
    // Animation player, Animation combat
    public AnimationController AnimationController { get; private set; }
    public GhostSpriteSpawner GhostSpawner { get; private set; }
    public PlayerAnimationAttack AnimationAttack { get; private set; }

    // Get/Set WeaponType hiện tại
    public WeaponManager WeaponManager { get; private set; }
    // Get/Set AttackData hiện tại
    public WeaponAttackManager WeaponAttackManager { get; private set; }

    public IAttackHandler MeleeHandler { get; private set; }
    public BowAttackHandler BowHandler { get; private set; }
    public BowAimPreview BowPreview { get; private set; }
    public BowPoseRenderer BowPose { get; private set; }
    public MeleeWalkRenderer MeleeWalk { get; private set; }
    public PlayerFx Fx { get; private set; }

    public PlayerStates States { get; private set; }
    private PlayerStateMachine stateMachine;

    public int FacingDirection { get; private set; } = 1; // 1 = right, -1 = left
    public int LastWallJumpDirection { get; set; } = 0; // 0 = reset, 1 = right, -1 = left

    public bool CanDash { get; private set; } = true;

    // Hồi chiêu dash / slide / đòn đặc biệt (thời lượng: stats.*Cooldown). Hồi sinh => sẵn sàng hết
    public SkillCooldowns Cooldowns { get; private set; }
    public bool SkillReady(PlayerSkill skill) => Cooldowns.IsReady(skill, Time.time);
    public void StartCooldown(PlayerSkill skill) => Cooldowns.Start(skill, Time.time);
    public PotionPouch Potions { get; private set; }
    // Hất tung trúng => mở (PlayerAnimationAttack); AirAttackState lấy 1 lần => chuỗi đánh trên không
    public ComboWindow AirCombo { get; } = new ComboWindow();
    // Rơi đồ: xu trong lượt chơi (chưa lưu) + bùa sức mạnh (×damage có thời hạn, áp ở PlayerAnimationAttack)
    public Wallet Coins { get; private set; } = new Wallet();
    public PlayerUpgrades Upgrades { get; private set; }
    public PlayerParry Parry { get; private set; }
    public GearSkills Skills { get; private set; }
    /// <summary>Đang ở AttackState (ra đòn trên đất) — gợi ý hướng dẫn đọc.</summary>
    public bool IsAttacking => stateMachine != null && stateMachine.CurrentState is AttackState;
    /// <summary>Nơi lưu xu + nâng cấp; test PlayMode thay bằng MemoryUpgradeStore để không đụng save thật.</summary>
    public static System.Func<IUpgradeStore> UpgradeStoreFactory = () => new SaveGameUpgradeStore();
    private int baseMaxHealth;

    // Máu tối đa = gốc + nâng cấp (UP-01) + bộ trang bị (EQ-04)
    private int TargetMaxHealth => baseMaxHealth + Upgrades.BonusMaxHealth + GearSelection.Bonus.MaxHealth;

    // Mua thêm máu tối đa: nâng trần + hồi đúng phần vừa thêm
    private void ApplyHealthUpgrade() => ApplyMaxHealth(true);

    // Đổi bộ / cấp bộ: chỉ đổi trần, giữ máu hiện tại (kẹp ≤ trần mới) — không hồi, chặn lách hồi máu
    private void ApplyMaxHealth(bool healAdded)
    {
        if (Health == null || Upgrades == null) return;
        int newMax = TargetMaxHealth;
        int added = newMax - Health.Max;
        if (added == 0) return;
        Health.SetMaxHealth(newMax, false);
        if (added > 0 && healAdded) Health.Heal(added);
    }

    /// <summary>Damage đòn của player sau nâng cấp (UP-01) và bùa sức mạnh.</summary>
    public int ModifyDamage(int damage)
    {
        if (damage <= 0) return damage;
        float upgraded = (Upgrades != null ? damage * Upgrades.DamageMultiplier : damage) * GearSelection.Bonus.DamageMultiplier;
        return Power.Apply(Mathf.Max(damage, Mathf.RoundToInt(upgraded)), Time.time);
    }
    public DamageBuff Power { get; } = new DamageBuff();
    // Player đang bật trong scene (vật phẩm rơi tìm để hút về) — 1 player mỗi scene
    public static PlayerController Active { get; private set; }

    private void OnEnable() => Active = this;

    private void OnDisable()
    {
        if (Active == this) Active = null;
    }

    /// <summary>Uống 1 bình trong túi (nút bình máu / phím H). false = hết bình, đang hồi, đầy máu hoặc đã chết.</summary>
    public bool TryUsePotion()
    {
        if (Health == null || IsDead) return false;
        int heal = Potions.Use(Health.Current, Health.Max, Time.time);
        if (heal <= 0) return false;
        Health.Heal(heal);
        Sfx.Play(SfxId.PickupHealth, transform.position);
        return true;
    }

    public Damageable Damageable { get; private set; }
    public Health Health { get; private set; }
    private StunEffect stunEffect;
    public bool IsStunned => stunEffect != null && stunEffect.IsStunned;
    public bool IsDead => Health != null && !Health.IsAlive;

    // Điểm hồi sinh — mặc định vị trí xuất phát; checkpoint (GS-02) gọi SetSpawnPoint
    private Vector2 spawnPoint;

    // Coyote time: cho phép nhảy trong thời gian ngắn sau khi rời mặt đất mà chưa nhảy
    private bool coyoteAvailable;
    public bool CanGroundJump =>
        GroundCheck.IsGrounded ||
        (coyoteAvailable && Time.time - GroundCheck.LastGroundedTime <= stats.coyoteTime);

    // Kích thước collider ban đầu
    private Vector2 originalSizeCollider;
    private Vector2 originalOffsetCollider;

    void Awake()
    {
        GroundCheck = GetComponentInChildren<GroundCheck>();
        Rigidbody = GetComponent<Rigidbody2D>();
        Collider = GetComponent<CapsuleCollider2D>();
        InputHandler = GetComponent<PlayerInputHandler>();
        stateMachine = GetComponent<PlayerStateMachine>();
        WeaponManager = GetComponent<WeaponManager>();
        WeaponAttackManager = GetComponent<WeaponAttackManager>();
        AnimationController = GetComponentInChildren<AnimationController>();
        GhostSpawner = GetComponentInChildren<GhostSpriteSpawner>();
        AnimationAttack = GetComponentInChildren<PlayerAnimationAttack>();
        BowPreview = GetComponentInChildren<BowAimPreview>();
        BowPose = GetComponentInChildren<BowPoseRenderer>();
        MeleeWalk = GetComponentInChildren<MeleeWalkRenderer>();
        Fx = GetComponent<PlayerFx>();
        Damageable = GetComponent<Damageable>();
        Health = GetComponent<Health>();
        stunEffect = GetComponent<StunEffect>();
        spawnPoint = transform.position;
        // nâng cấp mua ở đền (UP-01) + xu đã lưu: nạp trước khi dựng hồi chiêu / túi bình (đọc hệ số qua lambda)
        IUpgradeStore store = UpgradeStoreFactory != null ? UpgradeStoreFactory() : new SaveGameUpgradeStore();
        Upgrades = new PlayerUpgrades(store);
        Coins = new Wallet(store.Coins);
        Coins.Changed += c => store.Coins = c;
        Cooldowns = new SkillCooldowns(skill => stats != null ? stats.CooldownOf(skill) * Upgrades.CooldownMultiplier : 0f);
        Potions = new PotionPouch(() => stats != null ? stats.potionCapacity + Upgrades.BonusPotionSlots : 0,
            () => stats != null ? stats.potionUseCooldown : 0f);
        if (Health != null)
        {
            baseMaxHealth = Health.Max;
            Health.SetMaxHealth(TargetMaxHealth); // đầu màn đầy máu, gồm cả máu của bộ đang mặc
        }
        Upgrades.Changed += ApplyHealthUpgrade;
        Parry = GetComponent<PlayerParry>();
        if (Parry == null) Parry = gameObject.AddComponent<PlayerParry>(); // đỡ đòn (CB-20), không cần sửa scene
        GearCombat gearCombat = GetComponent<GearCombat>();
        if (gearCombat == null) gearCombat = gameObject.AddComponent<GearCombat>(); // chỉ số bộ trang bị (EQ-04)
        if (Damageable != null) Damageable.SetModifier(gearCombat);
        Skills = GetComponent<GearSkills>();
        if (Skills == null) Skills = gameObject.AddComponent<GearSkills>(); // kỹ năng bộ cấp 5 (EQ-08), sau PlayerParry

        originalSizeCollider = Collider.size;
        originalOffsetCollider = Collider.offset;

        WeaponManager.OnWeaponChanged += HandleWeaponChanged;
        if (Damageable != null)
            Damageable.OnDamaged += HandleDamaged;
        if (Health != null)
            Health.OnDeath += HandleDeath;

        MeleeHandler = new MeleeAttackHandler(this, AnimationController);
        BowHandler = new BowAttackHandler(this, AnimationController);

        States = new PlayerStates(stateMachine, this);

        spriteLayers = GetComponentInChildren<CharacterSpriteLayers>();
        GearSelection.Changed += ApplyGear;
        ApplyGear();
    }

    // Trang bị mặc lên hình (EQ-02) / skin (EQ-03) theo bộ đã chọn; skin bậc cao kèm FX riêng (SkinFx)
    private CharacterSpriteLayers spriteLayers;
    private SkinFx skinFx;
    private void ApplyGear()
    {
        GearSet set = GearSelection.Current;
        if (spriteLayers != null) spriteLayers.Gear = set;
        SkinFxKind fx = set != null ? set.fx : SkinFxKind.None;
        if (skinFx == null && fx != SkinFxKind.None) skinFx = gameObject.AddComponent<SkinFx>();
        if (skinFx != null) skinFx.Configure(fx);
        ApplyMaxHealth(false);
    }

    private void OnDestroy()
    {
        GearSelection.Changed -= ApplyGear;
        if (WeaponManager != null)
            WeaponManager.OnWeaponChanged -= HandleWeaponChanged;
        if (Damageable != null)
            Damageable.OnDamaged -= HandleDamaged;
        if (Health != null)
            Health.OnDeath -= HandleDeath;
    }

    void Start()
    {
        stateMachine.Initialize(States.Idle);
    }

    void Update()
    {
        stateMachine.CurrentState?.Update();
    }

    void FixedUpdate()
    {
        stateMachine.CurrentState?.FixedUpdate();
    }

    public void CheckIfShouldFlip(float xInput)
    {
        if (xInput != 0 && Mathf.Sign(xInput) != FacingDirection)
        {
            Flip();
        }
    }

    public void Flip()
    {
        FacingDirection *= -1;
        transform.Rotate(0f, 180f, 0f);
    }

    public void SetVelocityY(float y)
    {
        Rigidbody.velocity = new Vector2(Rigidbody.velocity.x, y);
    }

    public void SetVelocityX(float x)
    {
        Rigidbody.velocity = new Vector2(x, Rigidbody.velocity.y);
    }

    // Hãm vận tốc ngang về 0 (gọi trong FixedUpdate) — chỉ khi đứng trên đất
    public void BrakeOnGround()
    {
        if (!GroundCheck.IsGrounded) return;
        SetVelocityX(Mathf.MoveTowards(Rigidbody.velocity.x, 0f, stats.groundDeceleration * Time.fixedDeltaTime));
    }

    //Reset direction walljump
    public void ResetWallJumpLock()
    {
        LastWallJumpDirection = 0;
    }

    public void UseDash() => CanDash = false;
    public void ResetDash() => CanDash = true;

    public void RefreshCoyote() => coyoteAvailable = true;
    public void ConsumeCoyote() => coyoteAvailable = false;

    // Thu chiều cao collider (giữ chân ở vị trí cũ), dùng cho slide / đòn trượt => thân thấp: đòn ngang thân bỏ qua
    public void ShrinkColliderHeight(float heightMultiplier)
    {
        if (Damageable != null) Damageable.LowProfile = true;
        Collider.size = new Vector2(originalSizeCollider.x, originalSizeCollider.y * heightMultiplier);
        Collider.offset = new Vector2(originalOffsetCollider.x,
            originalOffsetCollider.y - originalSizeCollider.y * (1 - heightMultiplier) / 2f);
    }

    public void ResetCollider()
    {
        Collider.enabled = true;
        if (Damageable != null) Damageable.LowProfile = false;
        Collider.size = originalSizeCollider;
        Collider.offset = originalOffsetCollider;
    }

    // Trúng đòn => Hurt (rồi Stun nếu đòn có choáng). Đòn bị khiên chặn không tới đây.
    // Health.OnDeath bắn TRƯỚC Damageable.OnDamaged => vào Dead trước, HandleDamaged bỏ qua
    private void HandleDeath()
    {
        if (!isActiveAndEnabled || stateMachine.CurrentState == null) return;
        stateMachine.ChangeState(States.Dead);
        HitStop.Request(0.45f, 0.3f); // chậm hình 1 nhịp khi chết (FL-06)
        Haptics.Pulse(70);
    }

    public void SetSpawnPoint(Vector2 position) => spawnPoint = position;

    // Gọi từ DeadState khi hết respawnDelay
    public void Respawn()
    {
        Rigidbody.position = spawnPoint;
        transform.position = spawnPoint;
        Rigidbody.velocity = Vector2.zero;
        ResetCollider();
        foreach (var effect in GetComponents<StatusEffect>())
            effect.Stop();
        InputHandler.ClearBuffer();
        Cooldowns.ResetAll();
        if (Skills != null) Skills.ResetWard();
        Health.Revive();
        Damageable.SetInvulnerable(stats.invincibilityDuration);
    }

    public const float IronNoFlinchRatio = 0.05f;

    private void HandleDamaged(int damage, AttackData data)
    {
        if (!isActiveAndEnabled || stateMachine.CurrentState == null || IsDead) return;
        Damageable.SetInvulnerable(stats.invincibilityDuration);
        Haptics.Pulse(40);
        // Iron: đòn nhỏ (≤ 5% máu tối đa, không choáng) không làm khựng — lối chơi đứng đánh
        if (GearSelection.Bonus.DamageTakenMultiplier < 1f && data.effectType != AttackEffect.Stun
            && damage <= Health.Max * IronNoFlinchRatio) return;
        stateMachine.ChangeState(States.Hurt);
    }

    private void HandleWeaponChanged(WeaponType weaponType)
    {
        if (stateMachine.CurrentState is AttackState attackState)
        {
            attackState.CancelAttack();
        }
        stateMachine.CurrentState?.OnWeaponChanged(AnimationController);
    }
}
