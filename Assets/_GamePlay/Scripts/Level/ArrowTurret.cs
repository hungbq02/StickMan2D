using UnityEngine;

// Tháp bắn tên gắn tường: player trong tầm, phía trước, không bị địa hình che => mỗi `interval` giây báo hiệu (mắt sáng, sprite fire)
// rồi bắn EnemyProjectile theo hướng mặt (lật bằng scale.x âm). Phá được (Damageable + Health) => sprite vỡ, ngừng bắn.
[RequireComponent(typeof(Damageable), typeof(Health))]
public class ArrowTurret : MonoBehaviour
{
    [SerializeField] private SpriteRenderer body;
    [SerializeField] private Sprite idleSprite, fireSprite, brokenSprite;
    [SerializeField] private EnemyProjectile projectile;
    [SerializeField] private AttackDataSO projectileDamage;
    [SerializeField] private Transform muzzle;
    [SerializeField] private float range = 9f;
    [SerializeField] private float interval = 2.2f;
    [SerializeField] private float telegraph = 0.35f;
    [SerializeField] private float firstDelay = 0.8f;
    [SerializeField] private LayerMask blockLayer;

    private Health health;
    private Transform player;
    private float timer;
    private bool broken;

    private int Facing => transform.lossyScale.x >= 0f ? 1 : -1;

    private void Awake()
    {
        health = GetComponent<Health>();
        health.OnDeath += HandleDeath;
        timer = firstDelay;
    }

    private void OnDestroy()
    {
        if (health != null) health.OnDeath -= HandleDeath;
    }

    private void Update()
    {
        if (broken) return;
        if (player == null)
        {
            var pc = FindObjectOfType<PlayerController>();
            if (pc == null) return;
            player = pc.transform;
        }
        bool inSight = CanSee();
        if (!inSight)
        {
            timer = Mathf.Max(timer, telegraph); // mất dấu thì báo hiệu lại từ đầu khi thấy
            if (body != null) body.sprite = idleSprite;
            return;
        }
        timer -= Time.deltaTime;
        if (body != null) body.sprite = timer <= telegraph ? fireSprite : idleSprite;
        if (timer > 0f) return;
        Fire();
        timer = interval;
    }

    private bool CanSee()
    {
        Vector2 from = muzzle != null ? (Vector2)muzzle.position : (Vector2)transform.position;
        Vector2 to = (Vector2)player.position + Vector2.up * 0.8f;
        Vector2 d = to - from;
        if (d.x * Facing <= 0f || d.magnitude > range || Mathf.Abs(d.y) > 2.5f) return false;
        return Physics2D.Linecast(from, to, blockLayer).collider == null;
    }

    private void Fire()
    {
        if (projectile == null || projectileDamage == null) return;
        Vector2 from = muzzle != null ? (Vector2)muzzle.position : (Vector2)transform.position;
        var p = ObjectPool.Spawn(projectile, from, Quaternion.identity);
        var data = new AttackData(projectileDamage, from) { sourceTeam = Team.Enemy };
        p.Launch(Vector2.right * Facing, data);
    }

    private void HandleDeath()
    {
        broken = true;
        if (body != null) body.sprite = brokenSprite;
        foreach (var c in GetComponents<Collider2D>()) c.enabled = false;
    }
}
