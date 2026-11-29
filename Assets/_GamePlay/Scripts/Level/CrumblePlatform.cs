using Kore.Utils.Core;
using UnityEngine;

// Sàn sụp: player đứng lên (chạm từ trên) => rung shakeTime rồi sụp (tắt collider + hình, văng mảnh), respawnTime sau hiện lại.
// Collider nằm layer Ground để GroundCheck coi là đất.
[RequireComponent(typeof(Collider2D))]
public class CrumblePlatform : MonoBehaviour
{
    [SerializeField] private SpriteRenderer body;
    [SerializeField] private Sprite[] debris = new Sprite[0];
    [SerializeField] private float shakeTime = 0.5f;
    [SerializeField] private float respawnTime = 3f;
    [SerializeField] private float shakeAmount = 0.04f;

    private Collider2D col;
    private Vector3 bodyRest;
    private float timer;
    private enum Phase { Solid, Shaking, Gone }
    private Phase phase;

    public bool IsSolid => phase != Phase.Gone;

    private void Awake()
    {
        col = GetComponent<Collider2D>();
        if (body != null) bodyRest = body.transform.localPosition;
    }

    private void OnCollisionStay2D(Collision2D c)
    {
        if (phase != Phase.Solid || c.collider.GetComponentInParent<PlayerController>() == null) return;
        foreach (var p in c.contacts)
            if (p.normal.y < -0.5f) // pháp tuyến từ player hướng xuống sàn => đứng trên
            {
                phase = Phase.Shaking;
                timer = shakeTime;
                return;
            }
    }

    private void Update()
    {
        if (phase == Phase.Solid) return;
        timer -= Time.deltaTime;
        if (phase == Phase.Shaking)
        {
            if (body != null) body.transform.localPosition = bodyRest + (Vector3)(Random.insideUnitCircle * shakeAmount);
            if (timer <= 0f) Crumble();
        }
        else if (timer <= 0f) Restore();
    }

    private void Crumble()
    {
        phase = Phase.Gone;
        timer = respawnTime;
        col.enabled = false;
        if (body != null) { body.enabled = false; body.transform.localPosition = bodyRest; }
        var registry = Service.Get<PrefabRegistrySO>();
        if (registry == null || registry.debris == null) return;
        foreach (Sprite s in debris)
            ObjectPool.Spawn(registry.debris, transform.position + (Vector3)Random.insideUnitCircle * 0.4f, Quaternion.identity)
                .Launch(s, new Vector2(Random.Range(-1.5f, 1.5f), Random.Range(0f, 1.5f)));
    }

    private void Restore()
    {
        phase = Phase.Solid;
        col.enabled = true;
        if (body != null) body.enabled = true;
    }
}
