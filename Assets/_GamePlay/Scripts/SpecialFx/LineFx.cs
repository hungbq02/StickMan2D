using UnityEngine;

// Hiệu ứng nét vẽ bằng LineRenderer (không cần sprite / prefab): vòng sóng chấn, tia toả, vệt tốc độ, vòng cung chém.
// Tạo từ khuôn runtime (GameObject tắt, DontDestroyOnLoad) + ObjectPool => không Instantiate mỗi lần.
// Chạy theo Time.deltaTime: hit-stop làm nét "đứng hình" cùng cú đánh rồi mới toả tiếp.
public class LineFx : MonoBehaviour
{
    public enum Shape { Ring, Rays, Streaks, Arc }

    private const int MaxLines = 8;
    private const int RingPoints = 28;
    private const int ArcPoints = 14;
    private const int SortingOrder = 200; // trên nhân vật / enemy

    private static GameObject template;
    private static Material material;

    private LineRenderer[] lines;
    private readonly float[] seeds = new float[MaxLines];
    private Shape shape;
    private float duration, age, size, width, flatten, baseAngle, spread;
    private int count, facing;
    private Color color;

    /// <summary>Lấy 1 nét từ pool tại điểm `pos`. Ngoài Play mode trả null.</summary>
    public static LineFx Spawn(Vector2 pos)
    {
        if (!Application.isPlaying) return null;
        if (template == null)
        {
            template = new GameObject("[LineFx]");
            template.SetActive(false); // khuôn tắt: Awake chỉ chạy ở bản sao
            template.AddComponent<LineFx>();
            DontDestroyOnLoad(template);
        }
        GameObject go = ObjectPool.Spawn(template, pos, Quaternion.identity);
        return go != null ? go.GetComponent<LineFx>() : null;
    }

    private void Awake()
    {
        if (material == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null) material = new Material(shader);
        }
        lines = new LineRenderer[MaxLines];
        for (int i = 0; i < MaxLines; i++)
        {
            var child = new GameObject("Line" + i);
            child.transform.SetParent(transform, false);
            LineRenderer lr = child.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.sharedMaterial = material;
            lr.numCapVertices = 2;
            lr.sortingOrder = SortingOrder;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            lines[i] = lr;
        }
    }

    private void OnDisable()
    {
        if (lines == null) return;
        foreach (LineRenderer lr in lines) lr.enabled = false;
    }

    // ---- cấu hình (gọi ngay sau Spawn) ----

    /// <summary>Vòng sóng chấn nở ra. flatten &lt; 1 = dẹt theo chiều dọc (sóng lan trên mặt đất).</summary>
    public LineFx Ring(float radius, float lineWidth, Color c, float time, float flattenY = 1f)
    {
        return Setup(Shape.Ring, 1, radius, lineWidth, c, time, 1, 0f, 360f, flattenY);
    }

    /// <summary>Tia toả từ tâm: rayCount tia trong quạt `spreadDeg` quanh góc `angleDeg` (360 = toả đều).</summary>
    public LineFx Rays(int rayCount, float length, float lineWidth, Color c, float time, float angleDeg = 0f, float spreadDeg = 360f)
    {
        return Setup(Shape.Rays, rayCount, length, lineWidth, c, time, 1, angleDeg, spreadDeg, 1f);
    }

    /// <summary>Vệt tốc độ ngang phía sau (ngược hướng mặt), trải trong chiều cao `height`.</summary>
    public LineFx Streaks(int lineCount, float length, float height, float lineWidth, Color c, float time, int facingDir)
    {
        return Setup(Shape.Streaks, lineCount, length, lineWidth, c, time, facingDir, 0f, height, 1f);
    }

    /// <summary>Vòng cung chém quét từ dưới lên phía trước (hất tung), bán kính `radius`.</summary>
    public LineFx Arc(float radius, float lineWidth, Color c, float time, int facingDir)
    {
        return Setup(Shape.Arc, 1, radius, lineWidth, c, time, facingDir, 0f, 0f, 1f);
    }

    private LineFx Setup(Shape s, int n, float sz, float w, Color c, float time, int dir, float angle, float spreadValue, float flat)
    {
        shape = s;
        count = Mathf.Clamp(n, 1, MaxLines);
        size = sz;
        width = w;
        color = c;
        duration = Mathf.Max(0.01f, time);
        facing = dir >= 0 ? 1 : -1;
        baseAngle = angle;
        spread = spreadValue;
        flatten = flat;
        age = 0f;
        for (int i = 0; i < MaxLines; i++)
        {
            seeds[i] = Random.value;
            lines[i].enabled = i < count;
        }
        Draw(0f);
        return this;
    }

    private void Update()
    {
        age += Time.deltaTime;
        float t = age / duration;
        if (t >= 1f)
        {
            ObjectPool.Recycle(gameObject);
            return;
        }
        Draw(t);
    }

    private static float EaseOut(float t) => 1f - (1f - t) * (1f - t) * (1f - t);

    private void Draw(float t)
    {
        float e = EaseOut(t);
        Color c = color;
        c.a *= 1f - t * t;
        switch (shape)
        {
            case Shape.Ring: DrawRing(e, t, c); break;
            case Shape.Rays: DrawRays(e, t, c); break;
            case Shape.Streaks: DrawStreaks(e, t, c); break;
            case Shape.Arc: DrawArc(t, c); break;
        }
    }

    private void DrawRing(float e, float t, Color c)
    {
        LineRenderer lr = lines[0];
        lr.loop = true;
        lr.positionCount = RingPoints;
        float r = size * (0.15f + 0.85f * e);
        for (int i = 0; i < RingPoints; i++)
        {
            float a = i * Mathf.PI * 2f / RingPoints;
            lr.SetPosition(i, new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r * flatten, 0f));
        }
        SetStyle(lr, width * (1f - t), width * (1f - t), c, c);
    }

    private void DrawRays(float e, float t, Color c)
    {
        bool full = spread >= 359f;
        for (int i = 0; i < count; i++)
        {
            LineRenderer lr = lines[i];
            lr.loop = false;
            lr.positionCount = 2;
            float k = count > 1 ? (full ? (float)i / count : (float)i / (count - 1) - 0.5f) : 0f;
            float deg = baseAngle + (full ? k * 360f : k * spread) + (seeds[i] - 0.5f) * (full ? 360f / count * 0.5f : 10f);
            Vector3 dir = new Vector3(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad), 0f);
            float len = size * (0.7f + 0.3f * seeds[i]);
            float inner = len * (0.1f + 0.75f * e);
            float outer = len * (0.35f + 0.65f * e);
            lr.SetPosition(0, dir * inner);
            lr.SetPosition(1, dir * outer);
            Color tail = c;
            tail.a = 0f;
            SetStyle(lr, width * (1f - t) * 0.3f, width * (1f - t), tail, c);
        }
    }

    private void DrawStreaks(float e, float t, Color c)
    {
        for (int i = 0; i < count; i++)
        {
            LineRenderer lr = lines[i];
            lr.loop = false;
            lr.positionCount = 2;
            float y = count > 1 ? ((float)i / (count - 1) - 0.5f) * spread : 0f;
            y += (seeds[i] - 0.5f) * spread * 0.2f;
            float start = (0.1f + 0.4f * seeds[i]) * size;       // lệch xuất phát mỗi vệt
            float back = start + size * 1.2f * e;                 // trôi về phía sau
            float len = size * (0.6f + 0.4f * seeds[i]) * (1f - t * 0.6f);
            lr.SetPosition(0, new Vector3(-facing * back, y, 0f));
            lr.SetPosition(1, new Vector3(-facing * (back + len), y, 0f));
            Color tail = c;
            tail.a = 0f;
            SetStyle(lr, width * (1f - t), width * 0.2f, c, tail);
        }
    }

    // Cung từ -70° (dưới, phía trước) lên +110° (trên đầu): đầu quét nhanh, đuôi đuổi theo rồi tắt
    private void DrawArc(float t, Color c)
    {
        LineRenderer lr = lines[0];
        lr.loop = false;
        lr.positionCount = ArcPoints;
        const float from = -70f, to = 110f;
        float head = Mathf.Lerp(from, to, EaseOut(Mathf.Clamp01(t * 1.8f)));
        float tailDeg = Mathf.Lerp(from, head, Mathf.Clamp01(t * 1.2f));
        for (int i = 0; i < ArcPoints; i++)
        {
            float deg = Mathf.Lerp(tailDeg, head, (float)i / (ArcPoints - 1));
            float rad = deg * Mathf.Deg2Rad;
            lr.SetPosition(i, new Vector3(Mathf.Cos(rad) * size * facing, Mathf.Sin(rad) * size, 0f));
        }
        Color tail = c;
        tail.a = 0f;
        SetStyle(lr, 0f, width * (1f - t * 0.5f), tail, c);
    }

    private static void SetStyle(LineRenderer lr, float startWidth, float endWidth, Color startColor, Color endColor)
    {
        lr.startWidth = Mathf.Max(0f, startWidth);
        lr.endWidth = Mathf.Max(0f, endWidth);
        lr.startColor = startColor;
        lr.endColor = endColor;
    }
}
