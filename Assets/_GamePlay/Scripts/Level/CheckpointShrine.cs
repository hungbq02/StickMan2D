using UnityEngine;

// Đền checkpoint: player chạm trigger => thắp lửa (đổi sprite + bật SpriteSequence lửa), lưu điểm hồi sinh (PlayerController.SetSpawnPoint)
// và hồi healFraction máu tối đa. Mỗi đền chỉ kích hoạt 1 lần (chạm lại không hồi máu nữa).
[RequireComponent(typeof(Collider2D))]
public class CheckpointShrine : MonoBehaviour
{
    [SerializeField] private SpriteRenderer body;
    [SerializeField] private Sprite unlitSprite;
    [SerializeField] private Sprite litSprite;
    [Tooltip("Lửa trên đền (tắt tới khi thắp)")]
    [SerializeField] private GameObject flame;
    [Tooltip("Điểm hồi sinh (trống = vị trí đền)")]
    [SerializeField] private Transform respawnPoint;
    [SerializeField, Range(0f, 1f)] private float healFraction = 0.5f;
    [SerializeField] private HitFx activateFx;

    public bool IsActive { get; private set; }

    private void Awake()
    {
        GetComponent<Collider2D>().isTrigger = true;
        SetLit(false);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (IsActive) return;
        var player = other.GetComponentInParent<PlayerController>();
        if (player == null || player.IsDead) return;
        Activate(player);
    }

    public void Activate(PlayerController player)
    {
        IsActive = true;
        SetLit(true);
        Sfx.Play(SfxId.Checkpoint, transform.position);
        player.SetSpawnPoint(respawnPoint != null ? (Vector2)respawnPoint.position : (Vector2)transform.position);
        if (player.Health != null) player.Health.Heal(Mathf.CeilToInt(player.Health.Max * healFraction));
        if (activateFx != null) ObjectPool.Spawn(activateFx, transform.position, Quaternion.identity).Init(1, 1f);
    }

    private void SetLit(bool lit)
    {
        if (body != null) body.sprite = lit ? litSprite : unlitSprite;
        if (flame != null) flame.SetActive(lit);
    }
}
