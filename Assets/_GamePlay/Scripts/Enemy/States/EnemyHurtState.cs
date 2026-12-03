using UnityEngine;

// Khựng lại khi trúng đòn (knockback vẫn tác dụng), phát animation hit; hết choáng / đóng băng mới hành động tiếp.
// Bị đánh thì luôn "để ý" player => ưu tiên Chase nếu player còn trong loseRange.
public class EnemyHurtState : EnemyState
{
    private float timer;

    public EnemyHurtState(EnemyController enemy) : base(enemy) { }

    public override void Enter()
    {
        timer = Data.hurtDuration;
        enemy.PlayAnim(Data.animHit, restart: true);
    }

    public override void Update()
    {
        timer -= Time.deltaTime;
        if (timer > 0f || !enemy.CanAct) return;

        bool targetNearby = enemy.HasTarget && enemy.TargetEngageable && enemy.TargetDistanceX <= Data.loseRange;
        ChangeState(targetNearby ? (EnemyState)enemy.Chase : enemy.Patrol);
    }
}
