using System.Collections.Generic;
using UnityEngine;

// Loại đòn đặc biệt cần "juice" riêng (PlayerAnimationAttack xác định, PlayerFx phát).
public enum SpecialKind
{
    None = 0,
    DashAttack = 1,
    SlideAttack = 2,
    Launcher = 3,
    Slam = 4,
    Dive = 5,
    Finisher = 6,
    ChargedShot = 7,
    Heavy = 8,    // giữ nút qua hết combo
    AirCombo = 9, // chuỗi đánh trên không sau hất tung
}

// Thông số juice của 1 loại đòn (thời lượng < 0.3s để đọc rõ trên mobile mà không rối)
public struct ComboFxProfile
{
    public float flash;      // giây loé trắng trên mục tiêu trúng
    public float punch;      // tỉ lệ zoom camera khi trúng (0 = không)
    public int rays;         // số tia toả ở điểm trúng
    public float raySize;    // độ dài tia (unit)
    public float raySpread;  // quạt tia (độ), 360 = toả đều
    public float rayAngle;   // góc giữa quạt (độ, theo hướng mặt: 0 = phía trước, 90 = lên)
    public Color color;
}

// Juice cho đòn đặc biệt bằng code: loé trắng mục tiêu (HitFlash), zoom-punch camera (CameraPunch),
// nét LineRenderer (LineFx): vệt tốc độ, vòng cung hất, sóng chấn, tia toả. Hit-stop / rung màn hình giữ nguyên ở HitFeedback / AttackData.
public static class ComboFx
{
    private static readonly Color White = new Color(1f, 1f, 1f, 0.95f);

    public static ComboFxProfile For(SpecialKind kind)
    {
        switch (kind)
        {
            case SpecialKind.DashAttack:
                return new ComboFxProfile { flash = 0.10f, punch = 0.035f, rays = 6, raySize = 0.9f, raySpread = 110f, rayAngle = 0f, color = new Color(0.75f, 0.95f, 1f, 0.95f) };
            case SpecialKind.SlideAttack:
                return new ComboFxProfile { flash = 0.08f, punch = 0.025f, rays = 5, raySize = 0.75f, raySpread = 100f, rayAngle = 25f, color = new Color(0.8f, 0.92f, 1f, 0.95f) };
            case SpecialKind.Launcher:
                return new ComboFxProfile { flash = 0.10f, punch = 0.04f, rays = 5, raySize = 1.0f, raySpread = 70f, rayAngle = 80f, color = new Color(1f, 0.9f, 0.5f, 0.95f) };
            case SpecialKind.Slam:
                return new ComboFxProfile { flash = 0.12f, punch = 0.06f, rays = 8, raySize = 1.2f, raySpread = 150f, rayAngle = 90f, color = new Color(1f, 0.75f, 0.4f, 0.95f) };
            case SpecialKind.Dive:
                return new ComboFxProfile { flash = 0.08f, punch = 0.025f, rays = 4, raySize = 0.7f, raySpread = 120f, rayAngle = -30f, color = White };
            case SpecialKind.Finisher:
                return new ComboFxProfile { flash = 0.12f, punch = 0.045f, rays = 8, raySize = 1.1f, raySpread = 360f, rayAngle = 0f, color = new Color(1f, 0.95f, 0.7f, 0.95f) };
            case SpecialKind.Heavy:
                return new ComboFxProfile { flash = 0.14f, punch = 0.06f, rays = 8, raySize = 1.3f, raySpread = 140f, rayAngle = 0f, color = new Color(1f, 0.6f, 0.3f, 0.95f) };
            case SpecialKind.AirCombo:
                return new ComboFxProfile { flash = 0.08f, punch = 0.02f, rays = 4, raySize = 0.7f, raySpread = 90f, rayAngle = 60f, color = new Color(1f, 0.9f, 0.6f, 0.95f) };
            case SpecialKind.ChargedShot:
                return new ComboFxProfile { flash = 0.10f, punch = 0.03f, rays = 7, raySize = 1.0f, raySpread = 60f, rayAngle = 0f, color = new Color(0.75f, 1f, 0.85f, 0.95f) };
            default:
                return default;
        }
    }

    /// <summary>Góc thế giới (độ) của một góc "theo hướng mặt": lật ngang khi quay trái.</summary>
    public static float WorldAngle(float facingAngle, int facing) => facing >= 0 ? facingAngle : 180f - facingAngle;

    // ---- lúc ra đòn (chưa cần trúng) ----

    /// <summary>Lướt vào đòn (dash / slide attack): vệt tốc độ phía sau thân. center = tâm thân.</summary>
    public static void SpeedLines(Vector2 center, int facing, bool low)
    {
        Color c = new Color(1f, 1f, 1f, 0.8f);
        Vector2 at = center + (low ? Vector2.down * 0.35f : Vector2.zero);
        LineFx fx = LineFx.Spawn(at);
        if (fx != null) fx.Streaks(low ? 4 : 6, 0.9f, low ? 0.45f : 0.9f, 0.06f, c, 0.22f, facing);
    }

    /// <summary>Vào đòn nặng: vòng tụ lực co về thân + tia ngắn phía trước. center = tâm thân.</summary>
    public static void ChargeBurst(Vector2 center, int facing)
    {
        ComboFxProfile p = For(SpecialKind.Heavy);
        LineFx ring = LineFx.Spawn(center);
        if (ring != null) ring.Ring(0.9f, 0.08f, p.color, 0.16f);
        LineFx rays = LineFx.Spawn(center + new Vector2(0.3f * facing, 0f));
        if (rays != null) rays.Rays(5, 0.8f, 0.08f, p.color, 0.16f, WorldAngle(0f, facing), 60f);
    }

    /// <summary>Hất tung: vòng cung chém quét từ dưới lên phía trước.</summary>
    public static void LaunchArc(Vector2 center, int facing)
    {
        ComboFxProfile p = For(SpecialKind.Launcher);
        LineFx fx = LineFx.Spawn(center + new Vector2(0.25f * facing, 0.1f));
        if (fx != null) fx.Arc(0.85f, 0.16f, p.color, 0.2f, facing);
    }

    /// <summary>Đập chạm đất: 2 vòng sóng dẹt trên mặt đất + tia bụi bắn lên + zoom-punch.</summary>
    public static void Shockwave(Vector2 feet, float radius)
    {
        ComboFxProfile p = For(SpecialKind.Slam);
        float r = Mathf.Max(0.5f, radius);
        LineFx outer = LineFx.Spawn(feet + Vector2.up * 0.05f);
        if (outer != null) outer.Ring(r * 1.15f, 0.14f, p.color, 0.28f, 0.3f);
        LineFx inner = LineFx.Spawn(feet + Vector2.up * 0.05f);
        if (inner != null) inner.Ring(r * 0.7f, 0.1f, White, 0.2f, 0.3f);
        LineFx rays = LineFx.Spawn(feet);
        if (rays != null) rays.Rays(p.rays, p.raySize, 0.1f, p.color, 0.2f, 90f, p.raySpread);
        CameraPunch.Zoom(p.punch, 0.25f);
    }

    /// <summary>Thả mũi kéo đầy: tia nón phía trước + vòng nhỏ ở đầu cung.</summary>
    public static void ChargedRelease(Vector2 origin, Vector2 direction)
    {
        ComboFxProfile p = For(SpecialKind.ChargedShot);
        float deg = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        LineFx rays = LineFx.Spawn(origin);
        if (rays != null) rays.Rays(p.rays, p.raySize, 0.07f, p.color, 0.18f, deg, p.raySpread);
        LineFx ring = LineFx.Spawn(origin);
        if (ring != null) ring.Ring(0.45f, 0.07f, White, 0.16f);
        CameraPunch.Zoom(p.punch, 0.16f);
    }

    // ---- lúc trúng ----

    /// <summary>Đòn `kind` trúng các mục tiêu: loé trắng từng mục tiêu, tia toả ở mục tiêu đầu, zoom-punch 1 lần.</summary>
    public static void Impact(SpecialKind kind, IEnumerable<IDamageable> targets, int facing)
    {
        if (kind == SpecialKind.None || targets == null) return;
        ComboFxProfile p = For(kind);
        bool any = false;
        foreach (IDamageable target in targets)
        {
            var comp = target as Component;
            if (comp == null) continue;
            HitFlash.Flash(comp, p.flash, Color.white);
            if (!any) Burst(p, Center(comp), facing);
            any = true;
        }
        if (any) CameraPunch.Zoom(p.punch, 0.18f);
    }

    private static void Burst(ComboFxProfile p, Vector2 at, int facing)
    {
        LineFx rays = LineFx.Spawn(at);
        if (rays != null) rays.Rays(p.rays, p.raySize, 0.09f, p.color, 0.18f, WorldAngle(p.rayAngle, facing), p.raySpread);
        LineFx ring = LineFx.Spawn(at);
        if (ring != null) ring.Ring(p.raySize * 0.55f, 0.06f, White, 0.14f);
    }

    private static Vector2 Center(Component c)
    {
        var col = c.GetComponent<Collider2D>();
        return col != null && col.enabled ? (Vector2)col.bounds.center : (Vector2)c.transform.position;
    }
}
