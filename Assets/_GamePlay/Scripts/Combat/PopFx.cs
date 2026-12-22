using Kore.Utils.Core;
using UnityEngine;

// Hiệu ứng 1 sprite (loé đỡ đòn...): phóng to nhanh rồi mờ dần, tự Recycle. Không cần chuỗi frame.
[RequireComponent(typeof(SpriteRenderer))]
public class PopFx : MonoBehaviour
{
    [SerializeField] private float duration = 0.3f;
    [SerializeField] private float startScale = 0.5f;
    [SerializeField] private float endScale = 1.3f;

    private SpriteRenderer sr;
    private float time;
    private float size = 1f;

    private void Awake() => sr = GetComponent<SpriteRenderer>();

    public static PopFx Spawn(PopFx prefab, Vector2 point, float scale)
    {
        if (prefab == null) return null;
        var fx = ObjectPool.Spawn(prefab, point, Quaternion.Euler(0f, 0f, Random.Range(-20f, 20f)));
        fx.size = scale;
        fx.Apply(0f);
        return fx;
    }

    private void OnEnable() => time = 0f;

    private void Apply(float t)
    {
        float k = 1f - (1f - t) * (1f - t); // ease out
        float s = size * Mathf.Lerp(startScale, endScale, k);
        transform.localScale = new Vector3(s, s, 1f);
        Color c = sr.color;
        c.a = t < 0.4f ? 1f : 1f - (t - 0.4f) / 0.6f;
        sr.color = c;
    }

    private void Update()
    {
        time += Time.unscaledDeltaTime; // đỡ đòn có HitStop => vẫn chạy
        float t = Mathf.Clamp01(time / duration);
        Apply(t);
        if (t >= 1f) ObjectPool.Recycle(gameObject);
    }
}
