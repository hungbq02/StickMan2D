using UnityEngine;

// Bình máu rơi từ thùng / enemy tinh anh: nảy nhẹ lên rồi lơ lửng nhấp nhô, player chạm => hồi máu rồi về pool.
[RequireComponent(typeof(Collider2D))]
public class HealthPickup : MonoBehaviour
{
    [SerializeField] private int heal = 25;
    [SerializeField] private float bobAmplitude = 0.08f;
    [SerializeField] private float bobSpeed = 3f;
    [Tooltip("Sau khi rơi ra bao lâu mới nhặt được (tránh nhặt ngay lúc vừa vỡ thùng)")]
    [SerializeField] private float pickupDelay = 0.25f;

    private Vector3 basePos;
    private float age;

    private void OnEnable()
    {
        basePos = transform.position;
        age = 0f;
        GetComponent<Collider2D>().isTrigger = true;
    }

    private void Update()
    {
        age += Time.deltaTime;
        transform.position = basePos + Vector3.up * (Mathf.Sin(age * bobSpeed) * bobAmplitude);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (age < pickupDelay) return;
        var player = other.GetComponentInParent<PlayerController>();
        if (player == null || player.IsDead || player.Health == null) return;
        if (player.Health.Current >= player.Health.Max) return; // đầy máu thì để lại
        player.Health.Heal(heal);
        Sfx.Play(SfxId.PickupHealth, transform.position);
        ObjectPool.Recycle(gameObject);
    }
}
