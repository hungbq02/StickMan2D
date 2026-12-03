using UnityEngine;

// Lính ném bom: ở mốc trúng của đòn có `bombAttack` => ném EnemyBomb theo quỹ đạo vòng cầu rơi đúng chỗ mục tiêu sau flightTime giây.
public class EnemyBombThrower : MonoBehaviour, IEnemyAttackHandler
{
    [SerializeField] private EnemyAttackSO bombAttack;
    [SerializeField] private EnemyBomb bomb;
    [SerializeField] private Transform hand;
    [SerializeField] private AttackDataSO explosionDamage;
    [SerializeField] private AttackDataSO fireDamage;
    [SerializeField] private float flightTime = 0.9f;
    [SerializeField] private float gravity = 20f; // khớp EnemyBomb.gravity

    public void OnAttackHit(EnemyController enemy, EnemyAttackSO attack, int hitIndex)
    {
        if (attack != bombAttack || bomb == null || explosionDamage == null) return;
        Vector2 from = hand != null ? (Vector2)hand.position : (Vector2)enemy.transform.position + Vector2.up;
        Vector2 to = enemy.HasTarget ? (Vector2)enemy.Target.position : from + Vector2.right * enemy.FacingDirection * 5f;
        float t = Mathf.Max(0.3f, flightTime);
        Vector2 v = new Vector2((to.x - from.x) / t, (to.y - from.y + 0.5f * gravity * t * t) / t);
        AttackData? fire = fireDamage != null ? enemy.CreateAttackData(fireDamage) : (AttackData?)null;
        ObjectPool.Spawn(bomb, from, Quaternion.identity).Launch(v, enemy.CreateAttackData(explosionDamage), fire);
        Sfx.Play(SfxId.BombThrow, from);
    }
}
