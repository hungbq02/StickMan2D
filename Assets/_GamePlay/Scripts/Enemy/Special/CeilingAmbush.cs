using UnityEngine;

// Nhện bám trần: lúc đầu treo trên sợi tơ (AI tạm dừng — EnemyController.Suspended, kinematic, anim `hang`), sợi tơ vẽ từ điểm bám tới thân.
// Player đi vào khoảng ngang triggerRange bên dưới (hoặc nhện bị đánh) => thả rơi (anim `drop`), chạm đất bật AI lại.
[RequireComponent(typeof(EnemyController))]
public class CeilingAmbush : MonoBehaviour
{
    [SerializeField] private float triggerRange = 1.6f;
    [Tooltip("Sợi tơ: SpriteRenderer drawMode Tiled, pivot giữa")]
    [SerializeField] private SpriteRenderer silk;
    [SerializeField] private float silkLength = 6f;
    [SerializeField] private string hangAnim = "hang";
    [SerializeField] private string dropAnim = "drop";

    private EnemyController enemy;
    private Damageable damageable; // tự lấy: OnEnable có thể chạy trước EnemyController.Awake
    private Vector3 anchor;
    private bool hanging;
    private Transform player;

    private void Awake()
    {
        enemy = GetComponent<EnemyController>();
        damageable = GetComponent<Damageable>();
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
    }

    private void Hang()
    {
        if (!hanging) return;
        enemy.Suspended = true;
        enemy.Rigidbody.bodyType = RigidbodyType2D.Kinematic;
        enemy.Rigidbody.velocity = Vector2.zero;
        enemy.PlayAnim(hangAnim, true);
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
        enemy.Rigidbody.bodyType = RigidbodyType2D.Dynamic;
        enemy.PlayAnim(dropAnim, true);
        enemy.Suspended = false; // AI nhận lại (rơi xuống rồi Patrol / Chase như enemy thường)
    }
}
