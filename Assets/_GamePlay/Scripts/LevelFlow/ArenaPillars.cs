using Kore.Utils.Core;
using UnityEngine;

// Cột đá chặn hai đầu đấu trường boss (màn dựng từ json, LevelBuilder tạo): bình thường chìm dưới sàn, collider tắt.
// BossEncounter.Started => trồi lên (ease-out + lắc ngang nhẹ, rung camera); Ended (boss chết hẳn / player chết => trận reset)
// => hạ xuống, chìm hết mới tắt collider. Cột = Rigidbody2D kinematic (MovePosition) layer Wall như tường đấu trường cũ.
// Hình (tile tường) vẽ sau lớp đất (order thấp hơn) => phần còn dưới sàn bị đất che.
public class ArenaPillars : MonoBehaviour
{
    [SerializeField] private float riseTime = 0.55f;
    [SerializeField] private float sinkTime = 0.8f;
    [SerializeField] private float riseShake = 0.2f;
    [SerializeField] private float landShake = 0.12f;
    [Tooltip("Biên độ lắc ngang lúc đang trồi / hạ (unit)")]
    [SerializeField] private float wobble = 0.05f;
    [SerializeField] private float wobbleFrequency = 45f;

    [Tooltip("Bụi ở chân cột lúc đang trồi / hạ: mỗi ngần này giây 1 đợt")]
    [SerializeField] private float dustInterval = 0.12f;

    private BossEncounter encounter;
    private HitFx dust;
    private float floorY, nextDust;
    private Rigidbody2D[] bodies = new Rigidbody2D[0];
    private Vector2[] raisedPositions = new Vector2[0];
    private float travel;
    private float progress;  // 0 = chìm hẳn, 1 = lên hết
    private int direction;   // +1 đang trồi, -1 đang hạ, 0 đứng yên

    public float Progress => progress;
    public bool Raised => progress >= 1f;
    public bool Solid { get; private set; }
    public int Count => bodies.Length;

    // pillars: cột đặt ở vị trí đã trồi hết; travel: quãng chìm xuống (≥ chiều cao cột để giấu hết)
    public void Init(BossEncounter bossEncounter, Rigidbody2D[] pillars, float travelDistance)
    {
        encounter = bossEncounter;
        bodies = pillars ?? new Rigidbody2D[0];
        travel = travelDistance;
        raisedPositions = new Vector2[bodies.Length];
        for (int i = 0; i < bodies.Length; i++)
        {
            raisedPositions[i] = bodies[i].transform.position;
            bodies[i].bodyType = RigidbodyType2D.Kinematic;
            bodies[i].interpolation = RigidbodyInterpolation2D.Interpolate;
        }
        progress = 0f;
        direction = 0;
        SetSolid(false);
        Apply(true);
    }

    // Bụi bốc ở chân cột (mặt sàn floorY) suốt lúc cột di chuyển; prefab null => không bụi
    public void SetDust(HitFx prefab, float floor)
    {
        dust = prefab;
        floorY = floor;
    }

    private void SpawnDust()
    {
        if (dust == null || Time.time < nextDust) return;
        nextDust = Time.time + dustInterval;
        for (int i = 0; i < bodies.Length; i++)
        {
            if (bodies[i] == null) continue;
            var fx = ObjectPool.Spawn(dust, new Vector2(raisedPositions[i].x + Random.Range(-0.35f, 0.35f), floorY), Quaternion.identity);
            fx.Init(i == 0 ? -1 : 1, Random.Range(0.9f, 1.3f));
        }
    }

    private void OnEnable()
    {
        BossEncounter.Started += HandleStarted;
        BossEncounter.Ended += HandleEnded;
    }

    private void OnDisable()
    {
        BossEncounter.Started -= HandleStarted;
        BossEncounter.Ended -= HandleEnded;
    }

    private void HandleStarted(BossEncounter e)
    {
        if (e != encounter || direction > 0 || Raised) return;
        direction = 1;
        SetSolid(true);
        CameraShake.Add(riseShake);
        Sfx.Play(SfxId.GateOpen, transform.position);
    }

    private void HandleEnded(BossEncounter e)
    {
        if (e != encounter || (direction <= 0 && progress <= 0f)) return;
        direction = -1;
    }

    private void FixedUpdate()
    {
        if (direction == 0) return;
        SpawnDust();
        float duration = direction > 0 ? riseTime : sinkTime;
        progress = Mathf.Clamp01(progress + direction * Time.fixedDeltaTime / Mathf.Max(0.01f, duration));
        if (direction > 0 && progress >= 1f)
        {
            direction = 0;
            CameraShake.Add(landShake);
        }
        else if (direction < 0 && progress <= 0f)
        {
            direction = 0;
            SetSolid(false);
        }
        Apply(false);
    }

    private void Apply(bool teleport)
    {
        float drop = SunkOffset(progress, travel);
        float shake = direction != 0 ? Mathf.Sin(Time.time * wobbleFrequency) * wobble : 0f;
        for (int i = 0; i < bodies.Length; i++)
        {
            if (bodies[i] == null) continue;
            Vector2 p = raisedPositions[i] + new Vector2(shake, -drop);
            if (teleport)
            {
                bodies[i].position = p;
                bodies[i].transform.position = p;
            }
            else bodies[i].MovePosition(p);
        }
    }

    private void SetSolid(bool on)
    {
        Solid = on;
        foreach (var body in bodies)
        {
            if (body == null) continue;
            foreach (var c in body.GetComponentsInChildren<Collider2D>()) c.enabled = on;
            foreach (var r in body.GetComponentsInChildren<Renderer>()) r.enabled = on;
        }
    }

    // Độ chìm so với vị trí đã trồi: progress 0 => travel (chìm hẳn), 1 => 0. Ease-out bậc 3: vọt nhanh rồi chậm lại ở đỉnh.
    public static float SunkOffset(float progress, float travel)
    {
        float t = Mathf.Clamp01(progress);
        float eased = 1f - (1f - t) * (1f - t) * (1f - t);
        return travel * (1f - eased);
    }
}
