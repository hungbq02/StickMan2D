using UnityEngine;

// Nhện bám trần: lúc đầu treo LỘN NGƯỢC trên sợi tơ (AI tạm dừng — EnemyController.Suspended, kinematic, anim `hang` lật dọc: thân trên, chân buông
// xuống; sprite pivot ở chân nên hình lật nằm dưới gốc => collider dời xuống theo), sợi tơ vẽ từ điểm bám tới lưng (= gốc object).
// Player đi vào khoảng ngang triggerRange bên dưới (hoặc nhện bị đánh) => thả rơi (anim `drop`), chạm đất bật AI lại.
[RequireComponent(typeof(EnemyController))]
public class CeilingAmbush : MonoBehaviour
{
    [SerializeField] private float triggerRange = 1.6f;
    [Tooltip("Sợi tơ: SpriteRenderer drawMode Tiled, pivot giữa")]
    [SerializeField] private SpriteRenderer silk;
    [Tooltip("Độ dài tơ tối đa; có trần (ceilingMask) gần hơn thì tơ dừng ở mặt dưới trần")]
    [SerializeField] private float silkLength = 6f;
    [Tooltip("Lớp coi là trần để bám tơ (0 = Ground + Wall)")]
    [SerializeField] private LayerMask ceilingMask;
    [SerializeField] private string hangAnim = "hang";
    [SerializeField] private string dropAnim = "drop";

    private EnemyController enemy;
    private Damageable damageable; // tự lấy: OnEnable có thể chạy trước EnemyController.Awake
    private SpriteRenderer body;
    private Collider2D bodyCollider;
    private Vector2 colliderOffset;
    private float bodyHeight;
    private bool flipped;
    private Vector3 anchor;
    private bool hanging;
    private Transform player;

    private void Awake()
    {
        enemy = GetComponent<EnemyController>();
        damageable = GetComponent<Damageable>();
        body = GetComponent<SpriteRenderer>();
        bodyCollider = GetComponent<Collider2D>();
        if (bodyCollider != null)
        {
            colliderOffset = bodyCollider.offset;
            bodyHeight = bodyCollider.bounds.size.y > 0f ? bodyCollider.bounds.size.y : 1f;
            if (bodyCollider is CapsuleCollider2D cap) bodyHeight = cap.size.y;
        }
    }

    private void OnEnable()
    {
        anchor = transform.position + Vector3.up * silkLength;
        hanging = true;
        damageable.OnDamaged += HandleDamaged;
        Invoke(nameof(Hang), 0f); // sau EnemyController.OnEnable
    }

    private void OnDisable()
    {
        damageable.OnDamaged -= HandleDamaged;
        if (silk != null) silk.enabled = false;
        SetFlipped(false);
    }

    private void Hang()
    {
        if (!hanging) return;
        anchor = FindAnchor(); // chạy sau 1 frame: collider địa hình dựng lúc load màn đã vào physics
        enemy.Suspended = true;
        enemy.Rigidbody.bodyType = RigidbodyType2D.Kinematic;
        enemy.Rigidbody.velocity = Vector2.zero;
        enemy.PlayAnim(hangAnim, true);
        SetFlipped(true);
    }

    // Điểm bám tơ: mặt dưới trần gần nhất phía trên (mái thấp), không có thì treo silkLength
    private Vector3 FindAnchor()
    {
        int mask = ceilingMask.value != 0 ? ceilingMask.value : LayerMask.GetMask("Ground", "Wall");
        RaycastHit2D hit = Physics2D.Raycast(transform.position, Vector2.up, silkLength, mask);
        return hit.collider != null ? new Vector3(transform.position.x, hit.point.y, transform.position.z)
                                    : transform.position + Vector3.up * silkLength;
    }

    // Lật hình + dời collider xuống vùng hình lật (giữ chỗ trúng đòn khớp hình)
    private void SetFlipped(bool on)
    {
        if (flipped == on) return;
        flipped = on;
        if (body != null) body.flipY = on;
        if (bodyCollider != null) bodyCollider.offset = on ? colliderOffset + Vector2.down * bodyHeight : colliderOffset;
    }

    private void HandleDamaged(int damage, AttackData data) { if (hanging) Drop(); }

    private void Update()
    {
        if (silk != null)
        {
            silk.enabled = hanging;
            if (hanging)
            {
                float len = anchor.y - transform.position.y;
                silk.size = new Vector2(silk.size.x, len);
                silk.transform.position = new Vector3(transform.position.x, transform.position.y + len * 0.5f, transform.position.z);
            }
        }
        if (!hanging) return;
        if (player == null) { var pc = FindObjectOfType<PlayerController>(); if (pc != null) player = pc.transform; }
        if (player != null && Mathf.Abs(player.position.x - transform.position.x) <= triggerRange && player.position.y < transform.position.y)
            Drop();
    }

    private void Drop()
    {
        hanging = false;
        // bỏ lật: hạ gốc xuống 1 thân để hình đứng thẳng nằm đúng chỗ hình lật vừa hiện (không nhảy lên)
        if (flipped)
        {
            SetFlipped(false);
            Vector2 p = enemy.Rigidbody.position + Vector2.down * bodyHeight;
            enemy.Rigidbody.position = p;
            transform.position = p;
        }
        enemy.Rigidbody.bodyType = RigidbodyType2D.Dynamic;
        enemy.PlayAnim(dropAnim, true);
        enemy.Suspended = false; // AI nhận lại (rơi xuống rồi Patrol / Chase như enemy thường)
    }
}
