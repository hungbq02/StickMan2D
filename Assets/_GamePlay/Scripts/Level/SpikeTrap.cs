using UnityEngine;

// Bẫy gai theo nhịp: thụt (downTime) -> báo hiệu rung + nhô nửa (warnTime) -> trồi (upTime, gây damage + hất lên mọi thứ trong vùng) -> thụt.
// phaseOffset lệch nhịp giữa các bẫy cạnh nhau. Damage phe Neutral (trúng cả enemy).
public class SpikeTrap : MonoBehaviour
{
    [SerializeField] private SpriteRenderer spikes;
    [SerializeField] private Sprite retracted, mid, extended;
    [SerializeField] private float downTime = 1.6f;
    [SerializeField] private float warnTime = 0.45f;
    [SerializeField] private float upTime = 0.9f;
    [SerializeField] private float phaseOffset;
    [SerializeField] private float warnShake = 0.025f;
    [Header("Damage")]
    [SerializeField] private AttackDataSO damage;
    [SerializeField] private LayerMask targets;
    [Tooltip("Vùng gây damage (local, tâm + kích thước) khi gai trồi")]
    [SerializeField] private Vector2 hitCenter = new Vector2(0f, 0.3f);
    [SerializeField] private Vector2 hitSize = new Vector2(0.9f, 0.5f);

    private readonly HazardDamage hazard = new HazardDamage();
    private Vector3 spikesRest;

    public bool IsUp { get; private set; }

    private void Awake()
    {
        if (spikes != null) spikesRest = spikes.transform.localPosition;
    }

    private void Update()
    {
        float cycle = downTime + warnTime + upTime;
        float t = Mathf.Repeat(Time.time + phaseOffset, cycle);
        bool warn = t >= downTime && t < downTime + warnTime;
        bool wasUp = IsUp;
        IsUp = t >= downTime + warnTime;
        if (IsUp && !wasUp) Sfx.Play(SfxId.Spike, transform.position); // gai vừa trồi
        if (spikes != null)
        {
            spikes.sprite = IsUp ? extended : warn ? mid : retracted;
            spikes.transform.localPosition = spikesRest + (warn ? (Vector3)(Random.insideUnitCircle * warnShake) : Vector3.zero);
        }
        if (!IsUp) return;
        Vector2 c = transform.TransformPoint(hitCenter);
        hazard.Box(c, hitSize, 0f, targets, damage, c + Vector2.down, upTime, transform); // nguồn dưới chân => hất lên
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(transform.TransformPoint(hitCenter), hitSize);
    }
}
