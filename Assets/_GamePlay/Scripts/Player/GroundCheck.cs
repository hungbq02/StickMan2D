using UnityEngine;

public class GroundCheck : MonoBehaviour
{
    [Header("Ground Check Settings")]
    public Transform groundCheckPoint;
    public Transform wallCheckPoint;
    public Transform ladderCheckPoint;


    public float checkRadiusGround = 0.2f;
    public float checkRadiusLadder = 0.2f;
    public float wallCheckDistance = 0.2f;

    public LayerMask groundLayer;
    public LayerMask wallLayer;
    public LayerMask ladderLayer;

    public bool IsGrounded { get; private set; }
    public bool IsTouchingWall { get; private set; }
    public bool IsTouchingLadder => CurrentLadder != null;
    // Collider thang đang chạm (null nếu không) — ClimbState dùng để căn giữa / chặn đỉnh thang
    public Collider2D CurrentLadder { get; private set; }
    // Thời điểm gần nhất còn chạm đất (dùng cho coyote time)
    public float LastGroundedTime { get; private set; } = float.NegativeInfinity;

    private PlayerController player;

    void Awake()
    {
        player = GetComponent<PlayerController>();
    }

    // Bệ một chiều đang đứng (chỉ khi không có đất đặc dưới chân) — xuống + nhảy thì rơi xuyên qua (TryDropThrough)
    public Collider2D OneWayUnderfoot { get; private set; }
    private Collider2D dropping;
    private Collider2D droppingSelf;
    private float dropUntil;

    /// <summary>Rơi xuyên bệ một chiều đang đứng: bỏ va chạm với bệ trong `duration` giây. false = không đứng trên bệ một chiều.</summary>
    public bool TryDropThrough(Collider2D self, float duration)
    {
        if (OneWayUnderfoot == null || self == null) return false;
        EndDrop();
        dropping = OneWayUnderfoot;
        droppingSelf = self;
        dropUntil = Time.time + duration;
        Physics2D.IgnoreCollision(self, dropping, true);
        OneWayUnderfoot = null;
        IsGrounded = false;
        LastGroundedTime = float.NegativeInfinity; // không cho coyote jump bật lại lên bệ
        return true;
    }

    private void EndDrop()
    {
        if (dropping != null && droppingSelf != null) Physics2D.IgnoreCollision(droppingSelf, dropping, false);
        dropping = null;
        droppingSelf = null;
    }

    private void OnDisable() => EndDrop();

    void FixedUpdate()
    {
        if (dropping != null && Time.time >= dropUntil) EndDrop();
        IsGrounded = CheckGround();
        IsTouchingWall = CheckWall();
        CurrentLadder = Physics2D.OverlapCircle(ladderCheckPoint.position, checkRadiusLadder, ladderLayer);

        if (IsGrounded)
            LastGroundedTime = Time.time;
    }

    // Bệ một chiều (PlatformEffector2D, LevelBuilder dựng): nhảy xuyên từ dưới lên => chỉ tính là đất khi không đang bay lên
    // và điểm kiểm chân đã ở trên mặt bệ; không bao giờ tính là tường (cạnh bên / mặt dưới bệ không bám trượt được).
    private const float OneWayTopTolerance = 0.05f;
    private const float OneWayMaxRiseSpeed = 0.1f;
    private static readonly Collider2D[] overlapBuffer = new Collider2D[8];
    private static readonly RaycastHit2D[] rayBuffer = new RaycastHit2D[8];

    private bool CheckGround()
    {
        Vector2 point = groundCheckPoint.position;
        int count = Physics2D.OverlapCircle(point, checkRadiusGround, Filter(groundLayer), overlapBuffer);
        float velocityY = player != null && player.Rigidbody != null ? player.Rigidbody.velocity.y : 0f;
        Collider2D oneWay = null;
        for (int i = 0; i < count; i++)
        {
            Collider2D c = overlapBuffer[i];
            if (c == dropping) continue; // đang rơi xuyên
            if (!IsOneWay(c))
            {
                OneWayUnderfoot = null;
                return true;
            }
            if (StandsOnOneWay(point.y, c.bounds.max.y, velocityY)) oneWay = c;
        }
        OneWayUnderfoot = oneWay;
        return oneWay != null;
    }

    private bool CheckWall()
    {
        int count = Physics2D.Raycast(wallCheckPoint.position, Vector2.right * player.FacingDirection, Filter(wallLayer), rayBuffer, wallCheckDistance);
        for (int i = 0; i < count; i++)
            if (!IsOneWay(rayBuffer[i].collider)) return true;
        return false;
    }

    private static ContactFilter2D Filter(LayerMask mask)
    {
        var filter = new ContactFilter2D { useTriggers = Physics2D.queriesHitTriggers };
        filter.SetLayerMask(mask);
        return filter;
    }

    public static bool IsOneWay(Collider2D c) =>
        c != null && c.usedByEffector && c.TryGetComponent(out PlatformEffector2D effector) && effector.enabled && effector.useOneWay;

    // Đứng trên bệ một chiều: điểm kiểm chân không thấp hơn mặt bệ và không đang bay lên (đang xuyên qua từ dưới)
    public static bool StandsOnOneWay(float probeY, float surfaceTop, float velocityY) =>
        probeY >= surfaceTop - OneWayTopTolerance && velocityY <= OneWayMaxRiseSpeed;

    // Vị trí chân (điểm kiểm đất) theo world
    public Vector2 FeetPosition => groundCheckPoint.position;

    // Điểm thấp nhất của vòng kiểm thang — vượt lên trên đỉnh thang là hết "chạm thang"
    public float LadderProbeBottomY => ladderCheckPoint.position.y - checkRadiusLadder;

    // Còn mặt đất phía trước chân (ahead unit theo hướng facing) không — chặn lao / trượt ra khỏi mép vực
    public bool HasGroundAhead(int facing, float ahead = 0.4f)
    {
        Vector2 origin = (Vector2)groundCheckPoint.position + new Vector2(facing * ahead, 0.2f);
        return Physics2D.Raycast(origin, Vector2.down, 0.2f + checkRadiusGround + 0.3f, groundLayer);
    }

    void OnDrawGizmosSelected()
    {
        if (groundCheckPoint != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(groundCheckPoint.position, checkRadiusGround);
        }

        if (ladderCheckPoint != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(ladderCheckPoint.position, checkRadiusLadder);
        }

        if (wallCheckPoint != null)
        {
            // Ngoài Play mode chưa có player => lấy hướng theo transform
            float facing = player != null ? player.FacingDirection : Mathf.Sign(transform.right.x);
            Gizmos.color = Color.red;
            Gizmos.DrawLine(wallCheckPoint.position, wallCheckPoint.position + Vector3.right * facing * wallCheckDistance);
        }
    }
}
