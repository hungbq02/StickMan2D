using System.Collections.Generic;
using UnityEngine;

// Mũi tên của cung. Bay theo parabol (trọng lực theo lực kéo), mũi xoay theo vận tốc.
// Va chạm bằng raycast giữa 2 frame (bay nhanh 30 u/s không xuyên qua mục tiêu mỏng):
// - mục tiêu (targetLayer): gây damage, mỗi mục tiêu 1 lần, hết lượt xuyên thì biến mất;
// - địa hình (stickLayer): mũi kéo đầy cắm vào mặt tường đứng => bật platformCollider (one-way) thành bậc đứng tạm,
//   còn lại biến mất. Số mũi cắm cùng lúc giới hạn (mũi cũ nhất bị thu hồi).
public class Arrow : MonoBehaviour
{
    [SerializeField] private float lifeTime = 4f;
    [Tooltip("Lớp mục tiêu (Enemy)")]
    public LayerMask targetLayer;
    [Tooltip("Lớp địa hình chặn / cho cắm mũi tên (Ground, Wall)")]
    public LayerMask stickLayer;
    [Tooltip("Collider bậc đứng (PlatformEffector2D one-way, layer Ground) — tắt khi đang bay")]
    [SerializeField] private Collider2D platformCollider;
    [Tooltip("Vệt bay — chỉ bật cho mũi kéo đầy")]
    [SerializeField] private TrailRenderer trail;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [Tooltip("Mũi cắm sâu vào tường bao nhiêu (unit)")]
    [SerializeField] private float embedDepth = 0.18f;
    [Tooltip("Tâm bậc đứng cách mặt tường bao nhiêu (unit) — nửa phần đuôi chìa ra")]
    [SerializeField] private float platformReach = 0.22f;
    [Tooltip("Mờ dần trong bao lâu (giây) trước khi mũi cắm biến mất")]
    [SerializeField] private float fadeTime = 0.5f;

    private static readonly List<Arrow> stuckArrows = new List<Arrow>();
    private static readonly RaycastHit2D[] hitBuffer = new RaycastHit2D[8];
    private static readonly RaycastHit2D[] terrainBuffer = new RaycastHit2D[8];

    // Va chạm địa hình đầu tiên trên đường bay; bệ một chiều (bệ màn, mũi tên đang cắm) chỉ chặn khi trúng mặt trên
    // (mũi rơi xuống) — bắn từ dưới lên / ngang qua cạnh thì bay xuyên, không cắm vào mặt dưới bệ.
    public static RaycastHit2D FirstSolidHit(Vector2 from, Vector2 dir, float distance, LayerMask mask)
    {
        int count = Physics2D.RaycastNonAlloc(from, dir, terrainBuffer, distance, mask);
        for (int i = 0; i < count; i++)
        {
            RaycastHit2D hit = terrainBuffer[i];
            if (GroundCheck.IsOneWay(hit.collider) && !BlocksOneWay(hit.normal)) continue;
            return hit;
        }
        return default;
    }

    // Bệ một chiều chỉ chặn khi trúng mặt trên (pháp tuyến hướng lên)
    public static bool BlocksOneWay(Vector2 normal) => normal.y > 0.5f;

    private readonly HashSet<IDamageable> alreadyHit = new HashSet<IDamageable>();
    private AttackData attackData;
    private bool hasAttackData;
    private Vector2 velocity;
    private float gravity;
    private int pierceLeft;
    private bool canStick;
    private bool stuck;
    private float stuckLifetime;
    private int maxStuck;
    private float timer;

    public bool IsStuck => stuck;

    private Sprite baseSprite;
    private Gradient baseTrail;

    // Skin bộ đồ đang mặc (EQ-03): sprite mũi tên của bộ + màu vệt bay theo FX; null = mũi tên gốc
    public void ApplySkin(GearSet gear)
    {
        if (spriteRenderer != null)
        {
            if (baseSprite == null) baseSprite = spriteRenderer.sprite;
            Sprite skin = gear != null ? gear.SkinOf(baseSprite) : null;
            spriteRenderer.sprite = skin != null ? skin : baseSprite;
        }
        if (trail != null)
        {
            if (baseTrail == null) baseTrail = trail.colorGradient;
            Color tint = SkinFx.TrailTint(gear != null ? gear.fx : SkinFxKind.None);
            if (tint.a <= 0f) trail.colorGradient = baseTrail;
            else
            {
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(tint, 0f), new GradientColorKey(tint, 1f) },
                          new[] { new GradientAlphaKey(tint.a, 0f), new GradientAlphaKey(0f, 1f) });
                trail.colorGradient = g;
            }
        }
    }

    private void OnEnable()
    {
        timer = 0f;
        stuck = false;
        alreadyHit.Clear();
        if (platformCollider != null) platformCollider.enabled = false;
        if (spriteRenderer != null) spriteRenderer.color = Color.white;
        GearSelection.Changed += Reskin;
    }

    // Đổi bộ khi mũi tên còn bay / cắm => đổi skin theo, không giữ sprite skin bộ cũ (để bộ cũ được giải phóng)
    private void Reskin() => ApplySkin(GearSelection.Current);

    private void OnDisable()
    {
        GearSelection.Changed -= Reskin;
        if (spriteRenderer != null && baseSprite != null) spriteRenderer.sprite = baseSprite; // trong pool không giữ sprite skin
        hasAttackData = false; // pool tái dùng không mang data lần bắn trước
        stuckArrows.Remove(this);
        if (trail != null) trail.Clear();
    }

    // full: mũi kéo đầy (vệt bay, được cắm tường)
    public void Launch(Vector2 launchVelocity, float launchGravity, AttackData data, int pierce, bool full, BowTuning tuning)
    {
        velocity = launchVelocity;
        gravity = launchGravity;
        attackData = data;
        attackData.projectile = true;
        hasAttackData = true;
        pierceLeft = Mathf.Max(1, pierce);
        canStick = full && tuning.stickToWalls;
        stuckLifetime = tuning.stuckLifetime;
        maxStuck = Mathf.Max(1, tuning.maxStuckArrows);
        if (trail != null)
        {
            trail.Clear();
            trail.emitting = full;
        }
        FaceVelocity();
    }

    private void Update()
    {
        timer += Time.deltaTime;
        if (stuck)
        {
            UpdateStuck();
            return;
        }
        if (timer >= lifeTime)
        {
            ObjectPool.Recycle(gameObject);
            return;
        }

        float dt = Time.deltaTime;
        velocity += Vector2.down * gravity * dt;
        Vector2 from = transform.position;
        Vector2 step = velocity * dt;
        float distance = step.magnitude;
        if (distance <= 0f) return;
        Vector2 dir = step / distance;

        // Địa hình chặn trước => chỉ tính mục tiêu nằm trước điểm chạm
        RaycastHit2D wall = FirstSolidHit(from, dir, distance, stickLayer);
        float travel = wall.collider != null ? wall.distance : distance;

        if (HitTargets(from, dir, travel)) return;

        if (wall.collider != null)
        {
            HitWall(wall, dir);
            return;
        }
        transform.position = from + step;
        FaceVelocity();
    }

    // Trả true nếu mũi tên đã hết lượt xuyên (đã thu hồi)
    private bool HitTargets(Vector2 from, Vector2 dir, float distance)
    {
        if (!hasAttackData) return false;
        int count = Physics2D.RaycastNonAlloc(from, dir, hitBuffer, distance, targetLayer);
        // RaycastNonAlloc trả theo khoảng cách tăng dần
        for (int i = 0; i < count; i++)
        {
            IDamageable target = hitBuffer[i].collider.GetComponentInParent<IDamageable>();
            if (target == null || !alreadyHit.Add(target)) continue;
            AttackData hit = attackData;
            hit.attackerPosition = hitBuffer[i].point - dir; // knockback theo hướng bay
            target.TakeDamage(hit);
            pierceLeft--;
            if (pierceLeft <= 0)
            {
                ObjectPool.Recycle(gameObject);
                return true;
            }
        }
        return false;
    }

    private void HitWall(RaycastHit2D hit, Vector2 dir)
    {
        // Chỉ cắm vào mặt tường gần thẳng đứng (không cắm xuống sàn / trần)
        if (!canStick || Mathf.Abs(hit.normal.x) < 0.7f)
        {
            Sfx.Play(SfxId.ArrowHitWall, hit.point);
            ObjectPool.Recycle(gameObject);
            return;
        }
        stuck = true;
        timer = 0f;
        Sfx.Play(SfxId.ArrowStick, hit.point);
        // Nằm ngang, mũi hướng vào tường, đuôi chìa ra làm bậc
        Vector2 into = new Vector2(-Mathf.Sign(hit.normal.x), 0f);
        transform.position = hit.point + into * embedDepth;
        transform.rotation = Quaternion.Euler(0f, 0f, into.x > 0f ? 0f : 180f);
        if (trail != null) trail.emitting = false;
        if (platformCollider != null)
        {
            // Effector one-way lấy "lên" theo rotation của object => bậc luôn đặt thẳng, ngay ngoài mặt tường
            platformCollider.transform.SetPositionAndRotation(hit.point + hit.normal * platformReach, Quaternion.identity);
            platformCollider.enabled = true;
        }

        stuckArrows.Add(this);
        while (stuckArrows.Count > maxStuck)
        {
            Arrow oldest = stuckArrows[0];
            stuckArrows.RemoveAt(0);
            if (oldest != null) ObjectPool.Recycle(oldest.gameObject);
        }
    }

    private void UpdateStuck()
    {
        float remain = stuckLifetime - timer;
        if (remain <= 0f)
        {
            ObjectPool.Recycle(gameObject);
            return;
        }
        if (spriteRenderer != null && remain < fadeTime)
            spriteRenderer.color = new Color(1f, 1f, 1f, remain / fadeTime);
    }

    private void FaceVelocity()
    {
        if (velocity.sqrMagnitude < 0.0001f) return;
        float angle = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }
}
