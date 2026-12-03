using UnityEngine;

// Loé trắng (bóng đặc theo hình sprite) trên mục tiêu trúng đòn đặc biệt. Gắn lúc chạy vào mục tiêu (không đặt trên prefab):
// thêm 1 SpriteRenderer con phủ lên renderer thân, chép sprite / lật / sorting mỗi LateUpdate, mờ dần trong `duration`.
// Không đổi màu renderer thân => không đụng EnemyController (nơi duy nhất đổi màu sprite enemy).
// Shader: Resources/FX/SpriteFlash (tô màu đặc, giữ alpha của sprite). Thiếu shader => bỏ qua.
[DisallowMultipleComponent]
public class HitFlash : MonoBehaviour
{
    private const string ShaderPath = "FX/SpriteFlash";
    private static Material sharedMaterial;
    private static bool shaderMissing;

    private SpriteRenderer source;
    private SpriteRenderer overlay;
    private float duration, remain;
    private Color color = Color.white;

    /// <summary>Loé trên object chứa `target` (vd Damageable của enemy). duration tính theo Time.deltaTime (khựng cùng hit-stop).</summary>
    public static void Flash(Component target, float duration, Color color)
    {
        if (target == null || duration <= 0f || !Application.isPlaying) return;
        HitFlash flash = target.GetComponent<HitFlash>();
        if (flash == null) flash = target.gameObject.AddComponent<HitFlash>();
        flash.Play(duration, color);
    }

    private void Play(float time, Color c)
    {
        if (!EnsureOverlay()) return;
        duration = time;
        remain = time;
        color = c;
        overlay.enabled = true;
        Sync();
    }

    private bool EnsureOverlay()
    {
        if (overlay != null && source != null) return true;
        if (sharedMaterial == null)
        {
            if (shaderMissing) return false;
            Shader shader = Resources.Load<Shader>(ShaderPath);
            if (shader == null)
            {
                shaderMissing = true;
                Debug.LogWarning("[HitFlash] Thiếu shader Resources/" + ShaderPath);
                return false;
            }
            sharedMaterial = new Material(shader);
        }
        source = FindBodyRenderer();
        if (source == null) return false;
        var go = new GameObject("HitFlashOverlay");
        go.transform.SetParent(source.transform, false);
        overlay = go.AddComponent<SpriteRenderer>();
        overlay.sharedMaterial = sharedMaterial;
        overlay.enabled = false;
        return true;
    }

    // Renderer thân = renderer đang bật có sprite lớn nhất (bỏ qua viền / bóng / lớp phủ nhỏ)
    private SpriteRenderer FindBodyRenderer()
    {
        SpriteRenderer best = null;
        float bestArea = 0f;
        foreach (SpriteRenderer r in GetComponentsInChildren<SpriteRenderer>())
        {
            if (r == overlay || !r.enabled || r.sprite == null) continue;
            Vector3 s = r.bounds.size;
            float area = s.x * s.y;
            if (area > bestArea)
            {
                bestArea = area;
                best = r;
            }
        }
        return best;
    }

    private void LateUpdate()
    {
        if (overlay == null || !overlay.enabled) return;
        remain -= Time.deltaTime;
        if (remain <= 0f || source == null)
        {
            overlay.enabled = false;
            return;
        }
        Sync();
    }

    private void Sync()
    {
        overlay.sprite = source.sprite;
        overlay.flipX = source.flipX;
        overlay.flipY = source.flipY;
        overlay.sortingLayerID = source.sortingLayerID;
        overlay.sortingOrder = source.sortingOrder + 1;
        Color c = color;
        // giữ trắng gần trọn thời gian rồi tắt nhanh — đọc rõ trên màn nhỏ
        float k = duration > 0f ? Mathf.Clamp01(remain / duration) : 0f;
        c.a *= Mathf.Sqrt(k) * (source.enabled ? source.color.a : 0f);
        overlay.color = c;
    }

    private void OnDisable()
    {
        remain = 0f;
        if (overlay != null) overlay.enabled = false;
    }
}
