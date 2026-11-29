using UnityEngine;

// Cung: giữ nút đánh = kéo dây (lực 0..1 theo BowTuning.fullDrawTime), thả = bắn. Chạm nhanh = mũi yếu bay cầu vồng,
// kéo đầy = mũi thẳng, xuyên nhiều mục tiêu, cắm tường làm bậc. Hướng ngắm theo D-pad (lên / xuống khi trên không),
// trái / phải đổi hướng mặt trong lúc kéo. AttackState (trên đất) / AirAttackState (trên không) gọi Update mỗi frame.
// Clip: draw / drawUp / shoot / shootUp, trên không airDraw / airDrawUp / airDrawDown / airShoot... (`{clip}_Bow`).
public class BowAttackHandler : IAttackHandler
{
    private enum Phase { None, Drawing, Shot }

    private readonly PlayerController player;
    private readonly AnimationController animationController;

    private Phase phase;
    private float drawStart;
    private float shotTime;
    private float charge;
    private bool airborne;
    private BowAim aim;
    private bool fullReached;
    private bool lastShotFull;
    // Rơi chậm trên không: đã dùng bao nhiêu kể từ lần chạm đất gần nhất
    private float hangUsed;
    private float hangGroundStamp = float.NegativeInfinity;

    public BowAttackHandler(PlayerController player, AnimationController anim)
    {
        this.player = player;
        animationController = anim;
    }

    public bool IsDone => phase == Phase.None;
    public bool IsDrawing => phase == Phase.Drawing;
    public float Charge => charge;
    public BowAim Aim => aim;
    public int CurrentStep => 1;
    public int StepSerial { get; private set; }
    public bool NextStepQueued => false;
    // Luật huỷ: lúc kéo dây Jump / Dash / Slide bỏ dây ngay (mốc = lúc bắt đầu kéo); sau khi bắn theo data mũi vừa bắn
    public AttackDataSO CurrentData
    {
        get
        {
            if (phase == Phase.None) return null;
            WeaponDataSO weapon = Weapon;
            if (phase == Phase.Shot && lastShotFull && weapon != null && weapon.chargedShot != null) return weapon.chargedShot;
            return player.WeaponAttackManager.GetAttackData(WeaponType.Bow, 1);
        }
    }
    public float TimeSinceHit => phase == Phase.Drawing ? Time.time - drawStart : phase == Phase.Shot ? Time.time - shotTime : -1f;

    private WeaponDataSO Weapon => player.WeaponAttackManager.GetWeaponData(WeaponType.Bow);
    private BowTuning Tuning => Weapon != null ? Weapon.bow : DefaultTuning;
    private static readonly BowTuning DefaultTuning = new BowTuning();

    public void Attack() => BeginDraw(!player.GroundCheck.IsGrounded);

    public void BeginDraw(bool inAir)
    {
        phase = Phase.Drawing;
        drawStart = Time.time;
        charge = 0f;
        fullReached = false;
        airborne = inAir;
        aim = BowMath.AimFromInput(player.InputHandler.MoveDirectionY, airborne);
        StepSerial++;
        PlayDrawClip(0f);
    }

    // Đang kéo dây mà chạm đất / rời đất: giữ lực đã kéo, đổi bộ clip
    public void SetAirborne(bool inAir)
    {
        if (airborne == inAir) return;
        airborne = inAir;
        if (!airborne && aim == BowAim.Down) aim = BowAim.Forward;
        if (phase == Phase.Drawing) PlayDrawClip(DrawClipTime());
    }

    public void Update()
    {
        if (phase == Phase.Drawing)
        {
            UpdateDrawing();
            return;
        }
        if (phase == Phase.Shot && animationController.IsDone())
            phase = Phase.None;
    }

    private void UpdateDrawing()
    {
        var input = player.InputHandler;
        BowTuning t = Tuning;

        // Trái / phải lúc kéo dây = quay người (ngắm phía sau)
        int moveX = input.MoveDirectionX;
        if (moveX != 0 && moveX != player.FacingDirection) player.Flip();

        BowAim newAim = BowMath.AimFromInput(input.MoveDirectionY, airborne);
        charge = BowMath.Charge(Time.time - drawStart, t.fullDrawTime);
        if (newAim != aim)
        {
            aim = newAim;
            PlayDrawClip(DrawClipTime());
        }

        if (!fullReached && BowMath.IsFull(charge))
        {
            fullReached = true;
            if (player.Fx != null) player.Fx.PlayFullDraw(player.AnimationAttack.ArrowOrigin(aim));
        }

        if (player.BowPreview != null)
            player.BowPreview.Show(player.AnimationAttack.ArrowOrigin(aim), BowMath.Direction(aim, player.FacingDirection, t) * BowMath.Speed(charge, t),
                BowMath.Gravity(charge, t), charge, fullReached ? t.fullDrawShake : 0f);

        if (!input.AttackHeld) Fire();
    }

    private void Fire()
    {
        lastShotFull = BowMath.IsFull(charge);
        player.AnimationAttack.FireArrow(aim, charge);
        phase = Phase.Shot;
        shotTime = Time.time;
        HidePreview();
        animationController.PlayClip(ClipName(shoot: true), 0f);
    }

    // Trên không lúc kéo dây (AirAttackState.FixedUpdate): rơi chậm, hãm đà lên / ngang — tổng airHangTime mỗi lần rời đất
    public void ApplyAirHang(Rigidbody2D body)
    {
        if (phase != Phase.Drawing) return;
        BowTuning t = Tuning;
        float grounded = player.GroundCheck.LastGroundedTime;
        if (grounded > hangGroundStamp)
        {
            hangGroundStamp = grounded;
            hangUsed = 0f;
        }
        if (hangUsed >= t.airHangTime) return;
        hangUsed += Time.fixedDeltaTime;

        Vector2 v = body.velocity;
        v.x *= 0.9f;
        // Bước vật lý sau FixedUpdate còn cộng trọng lực 1 nhịp => kẹp cao hơn đúng chừng đó để tốc độ thật = airHangFallSpeed
        float gravityStep = -Physics2D.gravity.y * body.gravityScale * Time.fixedDeltaTime;
        float minVy = -t.airHangFallSpeed + gravityStep;
        if (v.y > 0f) v.y *= 0.8f;
        else if (v.y < minVy) v.y = minVy;
        body.velocity = v;
    }

    public void OnHitFrame() { }

    // Rời đòn (hết clip / ngắt chủ động) và bị ngắt (Hurt / đổi vũ khí / chết): đang kéo dây thì bỏ, không bắn
    public void Release() => Stop();

    public void Cancel() => Stop();

    private void Stop()
    {
        phase = Phase.None;
        HidePreview();
    }

    private void HidePreview()
    {
        if (player.BowPreview != null) player.BowPreview.Hide();
    }

    // Clip kéo dây dài ≈ fullDrawTime => vị trí trong clip = lực đã kéo (đổi hướng ngắm giữa chừng không giật về đầu)
    private float DrawClipTime() => Mathf.Min(charge, 0.99f);

    private void PlayDrawClip(float normalizedTime) => animationController.PlayClip(ClipName(shoot: false), normalizedTime);

    // [trên không][bắn][hướng ngắm Forward / Up / Down] — trên đất không ngắm xuống (dùng clip ngang)
    private static readonly string[,,] ClipNames =
    {
        { { "draw", "drawUp", "draw" }, { "shoot", "shootUp", "shoot" } },
        { { "airDraw", "airDrawUp", "airDrawDown" }, { "airShoot", "airShootUp", "airShootDown" } },
    };

    private string ClipName(bool shoot) => ClipNames[airborne ? 1 : 0, shoot ? 1 : 0, (int)aim];
}
