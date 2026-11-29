using UnityEngine;

// Cung: giữ nút đánh = kéo dây (lực 0..1 theo BowTuning.fullDrawTime), thả = bắn. Chạm nhanh = mũi yếu bay cầu vồng,
// kéo đầy = mũi thẳng, xuyên nhiều mục tiêu, cắm tường làm bậc. AttackState (trên đất) / AirAttackState (trên không) gọi Update mỗi frame.
// Ngắm: rê ngón cái trên nút đánh (chỉ về hướng muốn bắn, quay người theo phía rê); không rê thì D-pad lên / xuống (trên không),
// trái / phải quay người. Góc được hỗ trợ ngắm nắn về mục tiêu gần hướng ngắm (BowAimAssist) — vạch ngắm, tư thế, mũi tên dùng góc đã nắn.
// Animator phát clip draw / shoot (`{clip}_Bow`, trên không airDraw / airShoot) lấy nhịp; hình đúng góc do BowPoseRenderer thay.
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
    private float aimDeg;        // góc ngắm đã hỗ trợ (độ so với hướng mặt, + = lên)
    private Collider2D aimTarget; // mục tiêu hỗ trợ ngắm đang khoá (null = không)
    private bool dragAimed;       // lần kéo dây này đã ngắm bằng rê ngón cái
    private float dragRawDeg;     // góc thô của lần rê gần nhất — giữ lại khi nhấc ngón (trước khi AttackHeld kịp tắt)
    private int walkDir;          // AttackState báo: đang đi tới (+1) / lùi (-1) / đứng (0) so với hướng mặt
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
    public float AimAngle => aimDeg;
    public Collider2D AimTarget => aimTarget;
    // Trên đất, đang kéo dây hoặc vừa bắn => được đi chậm (AttackState lo vận tốc)
    public bool CanWalk => phase != Phase.None && !airborne;
    public void SetWalk(int dirRelativeToFacing) => walkDir = airborne ? 0 : dirRelativeToFacing;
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
        dragAimed = false;
        StepSerial++;
        PlayDrawClip(0f);
        UpdateAim(); // chạm nhanh (thả ngay frame đầu) vẫn bắn đúng hướng đang rê
    }

    // Đang kéo dây mà chạm đất / rời đất: giữ lực đã kéo, đổi bộ clip
    public void SetAirborne(bool inAir)
    {
        if (airborne == inAir) return;
        airborne = inAir;
        if (phase == Phase.Drawing) PlayDrawClip(DrawClipTime());
    }

    public void Update()
    {
        if (phase == Phase.Drawing)
        {
            UpdateDrawing();
            return;
        }
        if (phase != Phase.Shot) return;
        if (animationController.IsDone())
        {
            phase = Phase.None;
            HidePose();
            return;
        }
        if (player.BowPose != null) player.BowPose.Show(airborne, aimDeg, true, animationController.CurrentNormalizedTime(), walkDir);
    }

    private void UpdateDrawing()
    {
        BowTuning t = Tuning;
        charge = BowMath.Charge(Time.time - drawStart, t.fullDrawTime);
        UpdateAim();
        Vector2 origin = player.AnimationAttack.ArrowOrigin(airborne, aimDeg);

        if (!fullReached && BowMath.IsFull(charge))
        {
            fullReached = true;
            if (player.Fx != null) player.Fx.PlayFullDraw(origin);
        }

        if (player.BowPreview != null)
            player.BowPreview.Show(origin, BowMath.Direction(aimDeg, player.FacingDirection) * BowMath.Speed(charge, t),
                BowMath.Gravity(charge, t), charge, fullReached ? t.fullDrawShake : 0f);
        if (player.BowPose != null) player.BowPose.Show(airborne, aimDeg, false, charge, walkDir);

        if (!player.InputHandler.AttackHeld) Fire();
    }

    // Góc thô từ input (rê ngón cái > D-pad) rồi hỗ trợ ngắm theo lực kéo hiện tại (tốc độ / trọng lực mũi tên)
    private void UpdateAim()
    {
        var input = player.InputHandler;
        BowTuning t = Tuning;
        float raw;
        if (BowMath.AngleFromDrag(input.AimDrag, airborne, t, player.FacingDirection, out raw, out int dragFacing))
        {
            if (dragFacing != player.FacingDirection) player.Flip();
            dragAimed = true;
            dragRawDeg = raw;
        }
        else if (dragAimed && !input.AimDragHeld)
        {
            // Nhấc ngón: AimDragButton xoá Drag ngay, nút đánh nhả muộn hơn 0..1 frame => giữ góc vừa rê, không về D-pad (ngang)
            raw = dragRawDeg;
        }
        else
        {
            int moveX = input.MoveDirectionX; // trái / phải lúc kéo dây = quay người
            if (moveX != 0 && moveX != player.FacingDirection) player.Flip();
            raw = BowMath.AngleFromKeys(input.MoveDirectionY, airborne, t);
        }

        aimDeg = raw;
        aimTarget = null;
        Arrow arrow = Weapon != null ? Weapon.projectile : null;
        if (arrow == null) return;
        Team team = player.Damageable != null ? player.Damageable.Team : Team.Player;
        Vector2 origin = player.AnimationAttack.ArrowOrigin(airborne, raw);
        aimDeg = BowAimAssist.Apply(origin, raw, player.FacingDirection, BowMath.Speed(charge, t), BowMath.Gravity(charge, t), airborne, t,
            arrow.targetLayer, arrow.stickLayer, team, out aimTarget);
    }

    private void Fire()
    {
        lastShotFull = BowMath.IsFull(charge);
        Vector2 origin = player.AnimationAttack.ArrowOrigin(airborne, aimDeg);
        player.AnimationAttack.FireArrow(origin, BowMath.Direction(aimDeg, player.FacingDirection), charge);
        phase = Phase.Shot;
        shotTime = Time.time;
        HidePreview();
        animationController.PlayClip(airborne ? "airShoot" : "shoot", 0f);
        if (player.BowPose != null) player.BowPose.Show(airborne, aimDeg, true, 0f, walkDir);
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
        walkDir = 0;
        HidePreview();
        HidePose();
    }

    private void HidePose()
    {
        if (player.BowPose != null) player.BowPose.Hide();
    }

    private void HidePreview()
    {
        if (player.BowPreview != null) player.BowPreview.Hide();
    }

    // Clip kéo dây dài ≈ fullDrawTime => vị trí trong clip = lực đã kéo (đổi bộ clip đất / không giữa chừng không giật về đầu)
    private float DrawClipTime() => Mathf.Min(charge, 0.99f);

    private void PlayDrawClip(float normalizedTime) => animationController.PlayClip(airborne ? "airDraw" : "draw", normalizedTime);
}
