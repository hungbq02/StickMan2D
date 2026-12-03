using UnityEngine;

// Lưỡi rìu con lắc: object này đặt ở điểm treo, xoay góc = amplitude × sin (đúng nhịp con lắc theo độ dài xích).
// Con `blade` (ở đầu xích) gây damage vùng tròn bladeRadius, đẩy theo hướng đang vung. Xích = SpriteRenderer tile (drawMode Tiled).
public class Pendulum : MonoBehaviour
{
    [SerializeField] private float length = 2.5f;
    [SerializeField] private float amplitude = 60f;
    [Tooltip("Chu kỳ (giây) — 0 = theo độ dài xích (2π√(L/g))")]
    [SerializeField] private float period;
    [SerializeField] private float phaseOffset;
    [SerializeField] private Transform blade;
    [SerializeField] private SpriteRenderer chain;
    [Header("Damage")]
    [SerializeField] private AttackDataSO damage;
    [SerializeField] private LayerMask targets;
    [SerializeField] private float bladeRadius = 0.55f;
    [SerializeField] private float hitCooldown = 0.6f;

    private readonly HazardDamage hazard = new HazardDamage();
    private float lastSwing; // dấu góc frame trước: đổi dấu = lưỡi qua điểm thấp nhất => tiếng vút

    private float Period => period > 0f ? period : 2f * Mathf.PI * Mathf.Sqrt(length / 9.81f);

    private void Start() => Layout();

    private void Layout()
    {
        if (blade != null) blade.localPosition = Vector3.down * length;
        if (chain != null)
        {
            chain.drawMode = SpriteDrawMode.Tiled;
            chain.size = new Vector2(chain.size.x, length);
            chain.transform.localPosition = Vector3.down * (length * 0.5f);
        }
    }

    private void Update()
    {
        float w = 2f * Mathf.PI / Period;
        float a = amplitude * Mathf.Sin((Time.time + phaseOffset) * w);
        if (a * lastSwing < 0f) Sfx.Play(SfxId.PendulumWhoosh, blade != null ? blade.position : transform.position);
        lastSwing = a;
        transform.localRotation = Quaternion.Euler(0f, 0f, a);
        if (blade == null) return;
        // đẩy theo hướng vung: nguồn knockback đặt phía sau lưỡi theo chiều chuyển động
        float swingDir = Mathf.Sign(Mathf.Cos((Time.time + phaseOffset) * w));
        Vector2 c = blade.position;
        hazard.Circle(c, bladeRadius, targets, damage, c - (Vector2)transform.right * swingDir, hitCooldown, transform);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Vector3 end = transform.position + transform.rotation * Vector3.down * length;
        Gizmos.DrawLine(transform.position, end);
        Gizmos.DrawWireSphere(end, bladeRadius);
    }
}
