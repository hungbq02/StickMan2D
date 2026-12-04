using UnityEngine;

// Vật phẩm nhặt được (bình máu / xu / bùa): bật ra (Pop) -> rơi theo trọng lực tới khi chạm đất (raycast Ground) -> lơ lửng nhấp nhô;
// sau magnetDelay, player ở trong magnetRadius và còn nhận được món này => bay hút về player rồi nhặt. Chạm trigger cũng nhặt.
// Lớp con quyết định nhặt được không (WantsCollect: hút hay không) và hiệu ứng khi nhặt (Collect: true = đã dùng => về pool).
[RequireComponent(typeof(Collider2D))]
public abstract class Pickup : MonoBehaviour
{
    private const int GroundMask = 1 << 8;
    private const int BlockMask = (1 << 8) | (1 << 10); // Ground | Wall chặn bay ngang

    [SerializeField] private float bobAmplitude = 0.08f;
    [SerializeField] private float bobSpeed = 3f;
    [Tooltip("Sau khi rơi ra bao lâu mới nhặt được (tránh nhặt ngay lúc vừa vỡ thùng)")]
    [SerializeField] private float pickupDelay = 0.25f;
    [Header("Rơi")]
    [SerializeField] private float gravity = 22f;
    [Tooltip("Tâm vật phẩm nằm cao hơn mặt đất ngần này")]
    [SerializeField] private float restHeight = 0.25f;
    [Header("Hút về player")]
    [SerializeField] private float magnetRadius = 3f;
    [SerializeField] private float magnetDelay = 0.45f;
    [SerializeField] private float magnetAcceleration = 40f;
    [SerializeField] private float magnetMaxSpeed = 16f;
    [SerializeField] private float collectDistance = 0.35f;

    private Vector2 velocity;
    private Vector3 basePos;
    private float age, spawnY, magnetSpeed;
    private bool landed, magnet;

    protected virtual void OnEnable()
    {
        GetComponent<Collider2D>().isTrigger = true;
        age = 0f;
        velocity = Vector2.zero;
        landed = false;
        magnet = false;
        magnetSpeed = 0f;
        basePos = transform.position;
        spawnY = transform.position.y;
    }

    /// <summary>Bật ra với vận tốc này (gọi ngay sau ObjectPool.Spawn).</summary>
    public void Pop(Vector2 launchVelocity)
    {
        velocity = launchVelocity;
        landed = false;
    }

    /// <summary>Player còn nhận được món này không (không => không hút, nằm chờ).</summary>
    protected abstract bool WantsCollect(PlayerController player);

    /// <summary>Áp hiệu ứng nhặt; true = đã dùng (về pool).</summary>
    protected abstract bool Collect(PlayerController player);

    public bool IsMagnetized => magnet;

    private void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        PlayerController player = PlayerController.Active;
        bool usable = player != null && !player.IsDead && WantsCollect(player);

        if (!magnet && usable && age >= magnetDelay
            && ((Vector2)transform.position - PlayerCenter(player)).sqrMagnitude <= magnetRadius * magnetRadius)
            magnet = true;

        if (magnet)
        {
            if (!usable)
            {
                magnet = false; // player chết / hết nhận (vd túi vừa đầy) => rơi lại xuống đất
                landed = false;
                velocity = Vector2.zero;
            }
            else
            {
                magnetSpeed = Mathf.Min(magnetMaxSpeed, magnetSpeed + magnetAcceleration * dt);
                Vector2 target = PlayerCenter(player);
                transform.position = Vector2.MoveTowards(transform.position, target, magnetSpeed * dt);
                if (((Vector2)transform.position - target).sqrMagnitude <= collectDistance * collectDistance) TryCollect(player);
                return;
            }
        }

        if (landed)
        {
            // đất dưới chân biến mất (sàn sụp) => rơi tiếp
            if (!Physics2D.Raycast(basePos, Vector2.down, restHeight + 0.1f, GroundMask))
            {
                landed = false;
                transform.position = basePos;
                return;
            }
            transform.position = basePos + Vector3.up * (Mathf.Sin(age * bobSpeed) * bobAmplitude);
            return;
        }
        Fall(dt);
    }

    private void Fall(float dt)
    {
        Vector2 pos = transform.position;
        velocity.y -= gravity * dt;
        velocity.x *= Mathf.Max(0f, 1f - 1.5f * dt);
        float dx = velocity.x * dt;
        if (dx != 0f && Physics2D.Raycast(pos, new Vector2(Mathf.Sign(dx), 0f), Mathf.Abs(dx) + 0.15f, BlockMask))
        {
            velocity.x = 0f;
            dx = 0f;
        }
        float dy = velocity.y * dt;
        if (dy < 0f)
        {
            RaycastHit2D hit = Physics2D.Raycast(pos, Vector2.down, -dy + restHeight, GroundMask);
            if (hit.collider != null)
            {
                basePos = new Vector3(pos.x + dx, hit.point.y + restHeight, transform.position.z);
                transform.position = basePos;
                landed = true;
                velocity = Vector2.zero;
                return;
            }
        }
        transform.position = new Vector3(pos.x + dx, pos.y + dy, transform.position.z);
        if (transform.position.y < spawnY - 30f) ObjectPool.Recycle(gameObject); // rơi xuống vực
    }

    private static Vector2 PlayerCenter(PlayerController player) =>
        player.Collider != null ? (Vector2)player.Collider.bounds.center : (Vector2)player.transform.position;

    private void OnTriggerStay2D(Collider2D other)
    {
        if (age < pickupDelay) return;
        var player = other.GetComponentInParent<PlayerController>();
        if (player == null || player.IsDead) return;
        TryCollect(player);
    }

    private void TryCollect(PlayerController player)
    {
        if (!gameObject.activeSelf) return;
        if (Collect(player)) ObjectPool.Recycle(gameObject);
    }
}
