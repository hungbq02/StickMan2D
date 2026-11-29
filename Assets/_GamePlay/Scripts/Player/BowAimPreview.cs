using UnityEngine;

// Vạch ngắm của cung lúc kéo dây: chấm theo quỹ đạo mũi tên (BowMath.PointAt), dừng ở địa hình.
// Kéo càng đầy vạch càng dài, càng đậm; đầy dây đổi màu nhấn + rung nhẹ hình nhân vật (visual), không đụng vật lý.
// BowAttackHandler gọi Show mỗi frame lúc kéo, Hide khi thả / bị ngắt.
[RequireComponent(typeof(LineRenderer))]
public class BowAimPreview : MonoBehaviour
{
    [Tooltip("Hình nhân vật để rung khi đầy dây (child có SpriteRenderer)")]
    [SerializeField] private Transform visual;
    [SerializeField] private LayerMask blockLayer;
    [Tooltip("Số điểm mẫu của vạch")]
    [SerializeField, Range(4, 40)] private int segments = 18;
    [Tooltip("Thời gian bay vẽ trước (giây) lúc chưa kéo / kéo đầy")]
    [SerializeField] private float minPreviewTime = 0.12f;
    [SerializeField] private float maxPreviewTime = 0.32f;
    [SerializeField] private Color drawColor = new Color(1f, 1f, 1f, 0.35f);
    [SerializeField] private Color fullColor = new Color(0.88f, 0.4f, 0.16f, 0.85f);

    private LineRenderer line;
    private Vector3[] points;
    private Vector3 visualRestPosition;
    private bool shaking;

    private void Awake()
    {
        line = GetComponent<LineRenderer>();
        line.useWorldSpace = true;
        points = new Vector3[segments + 1];
        if (visual != null) visualRestPosition = visual.localPosition;
        Hide();
    }

    public void Show(Vector2 origin, Vector2 velocity, float gravity, float charge, float shake)
    {
        float duration = Mathf.Lerp(minPreviewTime, maxPreviewTime, charge);
        int count = 1;
        points[0] = origin;
        Vector2 prev = origin;
        for (int i = 1; i <= segments; i++)
        {
            Vector2 p = BowMath.PointAt(origin, velocity, gravity, duration * i / segments);
            RaycastHit2D hit = Physics2D.Linecast(prev, p, blockLayer);
            if (hit.collider != null)
            {
                points[count++] = hit.point;
                break;
            }
            points[count++] = p;
            prev = p;
        }
        line.positionCount = count;
        line.SetPositions(points);

        Color c = BowMath.IsFull(charge) ? fullColor : drawColor * new Color(1f, 1f, 1f, 0.5f + 0.5f * charge);
        line.startColor = c;
        line.endColor = new Color(c.r, c.g, c.b, 0f);
        line.enabled = true;

        if (visual != null)
        {
            shaking = shake > 0f;
            visual.localPosition = shaking ? visualRestPosition + (Vector3)(Random.insideUnitCircle * shake) : visualRestPosition;
        }
    }

    public void Hide()
    {
        if (line != null) line.enabled = false;
        if (visual != null && shaking)
        {
            visual.localPosition = visualRestPosition;
            shaking = false;
        }
    }

    private void OnDisable() => Hide();
}
