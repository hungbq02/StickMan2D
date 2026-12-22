using UnityEngine;

// Toán bay của quái bay (EN-20): điểm lơ lửng quanh mục tiêu, nhấp nhô, vận tốc lái, kiểm đã tới điểm lao.
// Tách khỏi MonoBehaviour để test được (EditMode).
public static class EnemyFlight
{
    // Điểm lơ lửng: cao hơn mục tiêu `height`, ở phía quái đang đứng, khoảng ngang kẹp trong [minDx, maxDx]
    // (đứng ngay trên đầu mục tiêu => chọn phía phải)
    public static Vector2 HoverPoint(Vector2 self, Vector2 target, float height, float minDx, float maxDx)
    {
        float dx = self.x - target.x;
        float side = dx >= 0f ? 1f : -1f;
        float lo = Mathf.Max(0f, minDx);
        float keep = Mathf.Clamp(Mathf.Abs(dx), lo, Mathf.Max(lo, maxDx));
        return new Vector2(target.x + side * keep, target.y + height);
    }

    // Lệch dọc nhấp nhô theo thời gian (phase 0..1 lệch nhịp giữa các con)
    public static float Bob(float time, float amplitude, float frequency, float phase)
    {
        return amplitude * Mathf.Sin((time * frequency + phase) * 2f * Mathf.PI);
    }

    // Vận tốc muốn có để bay tới điểm: tối đa speed, chậm dần trong arriveRadius (không vọt qua rồi quay lại)
    public static Vector2 SteerVelocity(Vector2 from, Vector2 to, float speed, float arriveRadius)
    {
        Vector2 d = to - from;
        float dist = d.magnitude;
        if (dist < 1e-4f || speed <= 0f) return Vector2.zero;
        float s = arriveRadius > 0f ? speed * Mathf.Min(1f, dist / arriveRadius) : speed;
        return d / dist * s;
    }

    // Đã tới / vượt qua điểm lao (theo hướng lao từ start)
    public static bool DivePassed(Vector2 start, Vector2 goal, Vector2 current)
    {
        Vector2 path = goal - start;
        if (path.sqrMagnitude < 1e-6f) return true;
        return Vector2.Dot(goal - current, path) <= 0f;
    }

    // Tốc độ bước lao: không vượt quá phần đường còn lại trong 1 bước vật lý
    public static float DiveSpeed(Vector2 goal, Vector2 current, float speed, float dt)
    {
        if (dt <= 0f) return speed;
        return Mathf.Min(speed, Vector2.Distance(goal, current) / dt);
    }
}
