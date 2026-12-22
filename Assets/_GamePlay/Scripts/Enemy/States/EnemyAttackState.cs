using UnityEngine;

// 1 đòn theo EnemyAttackSO: Telegraph (tư thế báo hiệu + tô màu) -> Active (animation đòn, các mốc trúng,
// lao / lùi / dịch chuyển / lao bổ / độn thổ) -> Recovery (đứng yên; quái bay bay về điểm lơ lửng) -> Chase.
// Bị choáng / đóng băng giữa chừng => Hurt.
public class EnemyAttackState : EnemyState
{
    private enum Stage { Telegraph, Active, Recovery }

    private EnemyAttackSO attack;
    private Stage stage;
    private float timer;
    private float activeTime;
    private float activeDuration;
    private int nextHit;
    private bool teleported;
    private float poseTime = -1f;     // >= 0: đang giữ tư thế lấy đà của clip đòn tại thời điểm này
    private float telegraphTotal;
    private int chainDepth;           // 0 = đòn mở đầu, n = đòn nối thứ n
    private bool feintPending;        // đã gieo trúng đòn nhử: tới feintAt thì đổi sang feintInto
    private EnemyAttackSO followUp;   // đòn nối định ra khi hết khoảng nghỉ ngắn (Recovery)
    private Vector2 diveStart, diveGoal; // lao bổ: điểm đầu + điểm đích chốt lúc hết báo hiệu
    private bool diveDone;
    private bool burrowing;           // độn thổ: đang chui / bò ngầm / báo hiệu (mốc trúng chưa đếm)

    public EnemyAttackSO Current => attack;
    public bool IsActiveStage => stage == Stage.Active;
    public bool InRecovery => stage == Stage.Recovery;

    public EnemyAttackState(EnemyController enemy) : base(enemy) { }

    public void Setup(EnemyAttackSO attackSO, int depth = 0)
    {
        attack = attackSO;
        chainDepth = depth;
    }

    public override void Enter()
    {
        Begin(allowFeint: true);
    }

    private void Begin(bool allowFeint)
    {
        followUp = null;
        feintPending = allowFeint && attack.feintInto != null && attack.feintInto != attack
                       && attack.feintChance > 0f && attack.telegraphTime > 0f && Random.value < attack.feintChance;
        stage = Stage.Telegraph;
        nextHit = 0;
        teleported = false;
        timer = attack.telegraphTime * enemy.TempoMultiplier;
        telegraphTotal = timer;
        poseTime = -1f;
        enemy.SetVelocityX(0f);
        if (enemy.HasTarget)
            enemy.FaceTowards(enemy.Target.position.x);
        enemy.SetWindupTint(attack.tintTelegraph); // đòn nhử có thể đổi sang đòn không tô
        var anim = enemy.Anim;
        if (anim != null && anim.Has(attack.telegraphAnim))
            enemy.PlayAnim(attack.telegraphAnim, restart: true);
        else if (timer > 0f && attack.telegraphPoseFrame >= 0 && anim != null && anim.Has(attack.attackAnim))
        {
            // đứng ở tư thế lấy đà của chính clip đòn thay vì idle => thấy rõ đòn sắp ra, không "nháy" từ idle sang đòn
            poseTime = anim.FrameTime(attack.attackAnim, attack.telegraphPoseFrame);
            anim.Hold(attack.attackAnim, poseTime);
        }
        else
            enemy.PlayAnim(enemy.IdleAnim);

        if (timer <= 0f)
            BeginActive();
    }

    public override void Update()
    {
        if (!enemy.CanAct)
        {
            ChangeState(enemy.Hurt);
            return;
        }

        switch (stage)
        {
            case Stage.Telegraph:
                timer -= Time.deltaTime;
                if (poseTime >= 0f && enemy.Anim != null)
                {
                    enemy.Anim.Hold(attack.attackAnim, poseTime);
                    enemy.Anim.SetShake(attack.telegraphShake * TelegraphProgress(timer, telegraphTotal));
                }
                if (feintPending && TelegraphProgress(timer, telegraphTotal) >= attack.feintAt)
                {
                    feintPending = false;
                    if (TryFeint()) break;
                }
                if (timer <= 0f) BeginActive();
                break;

            case Stage.Active:
                if (burrowing)
                {
                    if (enemy.Burrow.Update(Time.deltaTime)) BeginEmerge();
                    break;
                }
                activeTime += Time.deltaTime;
                if (attack.movement == EnemyAttackMovement.Teleport && !teleported && activeTime >= attack.moveStart)
                    Teleport();
                while (attack.hitTimes != null && nextHit < attack.hitTimes.Length && activeTime >= attack.hitTimes[nextHit])
                    enemy.ExecuteHit(attack, nextHit++);
                if (activeTime >= activeDuration)
                    BeginRecovery();
                break;

            case Stage.Recovery:
                timer -= Time.deltaTime;
                if (timer > 0f) break;
                if (followUp != null)
                {
                    EnemyAttackSO next = followUp;
                    followUp = null;
                    // vẫn dùng được (player chưa ra khỏi tầm / độ cao) => nối; không thì hồi sức nốt phần còn lại
                    if (enemy.CanUseNow(next) && enemy.IsOffCooldown(next))
                    {
                        enemy.StartAttack(next, chainDepth + 1);
                        break;
                    }
                    timer = Mathf.Max(0f, attack.recoveryTime * enemy.RecoveryMultiplier - attack.followUpDelay);
                    if (timer > 0f) break;
                }
                ChangeState(enemy.HasTarget ? (EnemyState)enemy.Chase : enemy.Patrol);
                break;
        }
    }

    public override void FixedUpdate()
    {
        if (burrowing)
        {
            enemy.Burrow.FixedUpdate(Time.fixedDeltaTime);
            return;
        }
        bool moving = stage == Stage.Active && activeTime >= attack.moveStart && activeTime <= attack.moveEnd;
        if (stage == Stage.Active && attack.movement == EnemyAttackMovement.Dive)
        {
            DiveFixedUpdate(moving);
            return;
        }
        if (stage == Stage.Recovery && enemy.IsFlying)
        {
            enemy.FlyTowards(enemy.HoverPoint(), Data.chaseSpeed * enemy.SpeedMultiplier); // bay lên lại chỗ lơ lửng
            return;
        }
        if (moving && attack.movement == EnemyAttackMovement.Lunge && !ReachedTarget())
            enemy.MoveForward(attack.moveSpeed * enemy.SpeedMultiplier);
        else if (moving && attack.movement == EnemyAttackMovement.Retreat)
            enemy.MoveTowardsDirection(-enemy.FacingDirection, attack.moveSpeed * enemy.SpeedMultiplier);
        else
            enemy.SetVelocityX(0f);
    }

    // 0 → 1 theo tiến độ báo hiệu (rung tăng dần)
    public static float TelegraphProgress(float timeLeft, float total)
    {
        return total > 0f ? Mathf.Clamp01(1f - timeLeft / total) : 1f;
    }

    public override void Exit()
    {
        // bị ngắt lúc đang dưới đất (chết, choáng, đổi phase, tắt / về pool) => hiện lại, bật va chạm
        if (burrowing)
        {
            burrowing = false;
            enemy.Burrow.Cancel();
        }
        if (enemy.Anim != null) enemy.Anim.SetShake(0f);
        enemy.SetWindupTint(false);
        // Bị ngắt lúc đang báo hiệu (Hurt / phase) => vẫn tính cooldown để không ra lại ngay
        if (stage == Stage.Telegraph)
            enemy.MarkAttackUsed(attack);
    }

    private void BeginActive()
    {
        stage = Stage.Active;
        activeTime = 0f;
        enemy.SetWindupTint(false);
        enemy.MarkAttackUsed(attack);
        enemy.ResetContactHits();
        if (attack.movement == EnemyAttackMovement.Burrow)
        {
            if (enemy.Anim != null) enemy.Anim.SetShake(0f);
            poseTime = -1f;
            burrowing = true;
            enemy.Burrow.Begin(attack); // phát attackAnim (chui xuống); mốc trúng đếm từ lúc trồi lên
            return;
        }
        if (attack.movement == EnemyAttackMovement.Dive) LockDive();
        if (poseTime >= 0f && enemy.Anim != null)
        {
            // chạy tiếp clip từ tư thế lấy đà: mốc trúng / thời lượng vẫn tính theo thời gian clip
            enemy.Anim.SetShake(0f);
            enemy.Anim.PlayFrom(attack.attackAnim, poseTime);
            activeTime = poseTime;
            poseTime = -1f;
        }
        else
            enemy.PlayAnim(attack.attackAnim, restart: true);
        activeDuration = attack.ResolveActiveDuration(enemy.AnimLength(attack.attackAnim));
    }

    // Độn thổ xong phần dưới đất: trồi lên = phát emergeAnim, mốc trúng / thời lượng tính từ đây
    private void BeginEmerge()
    {
        burrowing = false;
        activeTime = 0f;
        nextHit = 0;
        enemy.PlayAnim(attack.emergeAnim, restart: true);
        activeDuration = attack.ResolveActiveDuration(enemy.AnimLength(attack.emergeAnim));
    }

    // Lao bổ: chốt điểm đích = vị trí mục tiêu lúc hết báo hiệu (tâm thân lao tới tâm mục tiêu)
    private void LockDive()
    {
        diveDone = false;
        diveStart = enemy.Rigidbody.position;
        if (enemy.HasTarget)
            diveGoal = diveStart + ((Vector2)enemy.Target.position - (Vector2)enemy.BodyBounds.center);
        else
            diveGoal = diveStart + Vector2.right * (enemy.FacingDirection * attack.moveSpeed * Mathf.Max(0f, attack.moveEnd - attack.moveStart));
        enemy.FaceTowards(diveGoal.x);
    }

    private void DiveFixedUpdate(bool moving)
    {
        if (moving && !diveDone)
        {
            diveDone = !enemy.DiveStep(diveStart, diveGoal, attack.moveSpeed * enemy.SpeedMultiplier);
            enemy.ExecuteContactHit(attack);
            return;
        }
        if (activeTime > attack.moveEnd || diveDone)
        {
            // hết lao: đứng lại (quái bay lơ lửng tại chỗ tới Recovery)
            if (enemy.IsFlying) enemy.SetFlightVelocity(Vector2.zero);
            else enemy.SetVelocityX(0f);
        }
        else enemy.SetVelocityX(0f); // trước moveStart: lấy đà tại chỗ
    }

    // Hết pha ra đòn: có đòn nối (gieo theo followUpChance + bonus phase, chưa quá maxChainLength) thì chỉ nghỉ followUpDelay,
    // không thì hồi sức recoveryTime × hệ số phase
    private void BeginRecovery()
    {
        stage = Stage.Recovery;
        followUp = chainDepth < Data.maxChainLength ? enemy.ChooseFollowUp(attack) : null;
        timer = followUp != null ? attack.followUpDelay : attack.recoveryTime * enemy.RecoveryMultiplier;
        enemy.SetVelocityX(0f);
        enemy.PlayAnim(enemy.IdleAnim);
    }

    // Đòn nhử: đang báo hiệu thì đổi sang feintInto (nếu dùng được tại chỗ + hết cooldown) — đòn mới báo hiệu lại từ đầu.
    // Đòn bị bỏ vẫn tính cooldown.
    private bool TryFeint()
    {
        EnemyAttackSO next = attack.feintInto;
        if (!enemy.CanUseNow(next) || !enemy.IsOffCooldown(next)) return false;
        if (enemy.Anim != null) enemy.Anim.SetShake(0f);
        enemy.MarkAttackUsed(attack);
        attack = next;
        Begin(allowFeint: false);
        return true;
    }

    // Mục tiêu ở phía trước và đã đủ gần => thôi lao
    private bool ReachedTarget()
    {
        if (!enemy.HasTarget) return false;
        float dx = (enemy.Target.position.x - enemy.transform.position.x) * enemy.FacingDirection;
        return dx >= 0f && dx <= attack.lungeStopDistance;
    }

    // Hiện ra theo teleportMode (sau lưng / ra xa / ngẫu nhiên), kẹp trong đấu trường + trước tường, rồi quay về mục tiêu
    private void Teleport()
    {
        teleported = true;
        if (!enemy.HasTarget) return;
        enemy.TeleportToX(enemy.ResolveTeleportX(attack));
        enemy.FaceTowards(enemy.Target.position.x);
    }
}
