using UnityEngine;

// Khiên thủ: khiên tháp chặn MỌI đòn đến từ phía trước (không cần đang ra đòn) khi còn đứng vững (không choáng / đóng băng).
// Mũi tên kéo đầy (đòn projectile có damage ≥ pierceDamage) xuyên khiên. Đánh từ sau lưng / trên đầu thì trúng.
[RequireComponent(typeof(EnemyController))]
public class TowerShield : MonoBehaviour, IDamageBlocker
{
    [Tooltip("Đòn từ đạn / mũi tên có damage từ mức này trở lên xuyên khiên (mũi kéo đầy = 24)")]
    [SerializeField] private int pierceDamage = 20;
    [Tooltip("Đòn đến từ cao hơn tâm khiên quá mức này (đập từ trên xuống) không bị chặn")]
    [SerializeField] private float overheadHeight = 1.4f;

    private EnemyController enemy;
    private Damageable damageable;

    private void Awake()
    {
        enemy = GetComponent<EnemyController>();
        damageable = GetComponent<Damageable>();
    }

    private void OnEnable() => damageable.AddBlocker(this);
    private void OnDisable() => damageable.RemoveBlocker(this);

    public bool TryBlock(AttackData attackData)
    {
        if (!enemy.CanAct || enemy.CurrentState == enemy.Dead) return false;
        if (attackData.projectile && attackData.damage >= pierceDamage) return false;
        Vector2 d = attackData.attackerPosition - (Vector2)enemy.transform.position;
        if (d.y > overheadHeight) return false;
        return Mathf.Approximately(d.x, 0f) || Mathf.Sign(d.x) == enemy.FacingDirection;
    }
}
