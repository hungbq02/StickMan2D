using UnityEngine;

// 1 đòn theo EnemyAttackSO: Telegraph (tư thế báo hiệu + tô màu) -> Active (animation đòn, các mốc trúng,
// lao / lùi / dịch chuyển) -> Recovery (đứng yên) -> Chase. Bị choáng / đóng băng giữa chừng => Hurt.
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
        bool moving = stage == Stage.Active && activeTime >= attack.moveStart && activeTime <= attack.moveEnd;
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
