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

    void FixedUpdate()
    {
        IsGrounded = Physics2D.OverlapCircle(groundCheckPoint.position, checkRadiusGround, groundLayer);
        IsTouchingWall = Physics2D.Raycast(wallCheckPoint.position, Vector2.right * player.FacingDirection, wallCheckDistance, wallLayer);
        CurrentLadder = Physics2D.OverlapCircle(ladderCheckPoint.position, checkRadiusLadder, ladderLayer);

        if (IsGrounded)
            LastGroundedTime = Time.time;
    }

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
