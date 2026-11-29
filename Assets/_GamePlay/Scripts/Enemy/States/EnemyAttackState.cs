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

    public EnemyAttackSO Current => attack;
    public bool IsActiveStage => stage == Stage.Active;

    public EnemyAttackState(EnemyController enemy) : base(enemy) { }

    public void Setup(EnemyAttackSO attackSO)
    {
        attack = attackSO;
    }

    public override void Enter()
    {
        stage = Stage.Telegraph;
        nextHit = 0;
        teleported = false;
        timer = attack.telegraphTime * enemy.TempoMultiplier;
        telegraphTotal = timer;
        poseTime = -1f;
        enemy.SetVelocityX(0f);
        if (enemy.HasTarget)
            enemy.FaceTowards(enemy.Target.position.x);
        if (attack.tintTelegraph)
            enemy.SetWindupTint(true);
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
                if (timer <= 0f) BeginActive();
                break;

            case Stage.Active:
                activeTime += Time.deltaTime;
                if (attack.movement == EnemyAttackMovement.Teleport && !teleported && activeTime >= attack.moveStart)
                    TeleportBehindTarget();
                while (attack.hitTimes != null && nextHit < attack.hitTimes.Length && activeTime >= attack.hitTimes[nextHit])
                    enemy.ExecuteHit(attack, nextHit++);
                if (activeTime >= activeDuration)
                    BeginRecovery();
                break;

            case Stage.Recovery:
                timer -= Time.deltaTime;
                if (timer <= 0f)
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

    private void BeginRecovery()
    {
        stage = Stage.Recovery;
        timer = attack.recoveryTime;
        enemy.SetVelocityX(0f);
        enemy.PlayAnim(enemy.IdleAnim);
    }

    // Mục tiêu ở phía trước và đã đủ gần => thôi lao
    private bool ReachedTarget()
    {
        if (!enemy.HasTarget) return false;
        float dx = (enemy.Target.position.x - enemy.transform.position.x) * enemy.FacingDirection;
        return dx >= 0f && dx <= attack.lungeStopDistance;
    }

    private void TeleportBehindTarget()
    {
        teleported = true;
        if (!enemy.HasTarget) return;
        float targetX = enemy.Target.position.x;
        float side = Mathf.Sign(targetX - enemy.transform.position.x);
        if (side == 0f) side = enemy.FacingDirection;
        enemy.TeleportToX(targetX + side * attack.moveSpeed);
        enemy.FaceTowards(targetX);
    }
}
