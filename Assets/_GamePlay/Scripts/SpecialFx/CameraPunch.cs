using UnityEngine;

// Cú "đấm" zoom camera: thu orthographicSize vào nhanh rồi trả về (đòn đặc biệt trúng / sóng chấn).
// Tự gắn vào Camera.main lúc gọi lần đầu (không đặt trên prefab). Chạy sau CameraFollow / CameraShake (execution order cao)
// và chỉ cộng / trừ phần chênh của chính nó mỗi frame => không đè lên cỡ camera do chỗ khác đặt.
[DefaultExecutionOrder(10000)]
[RequireComponent(typeof(Camera))]
public class CameraPunch : MonoBehaviour
{
    private Camera cam;
    private float strength;   // tỉ lệ thu nhỏ tối đa (0.05 = 5% cỡ camera)
    private float duration;
    private float t = 1f;     // 0..1 tiến độ; 1 = không punch
    private float applied;    // phần đã cộng vào orthographicSize

    /// <param name="amount">Tỉ lệ zoom vào (0.03–0.06 là vừa)</param>
    /// <param name="time">Tổng thời gian (giây thật)</param>
    public static void Zoom(float amount, float time = 0.2f)
    {
        if (amount <= 0f || !Application.isPlaying) return;
        Camera main = Camera.main;
        if (main == null || !main.orthographic) return;
        CameraPunch punch = main.GetComponent<CameraPunch>();
        if (punch == null) punch = main.gameObject.AddComponent<CameraPunch>();
        punch.Kick(amount, time);
    }

    /// <summary>Độ thu 0..1 theo tiến độ: vào nhanh trong 15% đầu, trả về êm (bậc 2).</summary>
    public static float Curve(float t)
    {
        if (t <= 0f || t >= 1f) return 0f;
        const float attack = 0.15f;
        if (t < attack) return t / attack;
        float k = 1f - (t - attack) / (1f - attack);
        return k * k;
    }

    private void Awake() => cam = GetComponent<Camera>();

    private void Kick(float amount, float time)
    {
        // punch mới không yếu hơn phần còn lại của punch đang chạy
        float current = strength * Curve(t);
        strength = Mathf.Max(amount, current);
        duration = Mathf.Max(0.05f, time);
        t = 0f;
    }

    private void LateUpdate()
    {
        if (cam == null) return;
        float baseSize = cam.orthographicSize - applied;
        float target = 0f;
        if (t < 1f)
        {
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / duration); // vẫn chạy trong hit-stop
            target = -baseSize * strength * Curve(t);
        }
        if (Mathf.Approximately(target, applied)) return;
        cam.orthographicSize = baseSize + target;
        applied = target;
    }

    private void OnDisable()
    {
        if (cam != null) cam.orthographicSize -= applied;
        applied = 0f;
        t = 1f;
    }
}
