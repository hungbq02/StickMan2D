using System;

// Kỹ năng có hồi chiêu. Thêm giá trị mới ở cuối (mảng trong SkillCooldowns đánh theo số).
public enum PlayerSkill
{
    Dash,
    Slide,
    DashAttack,  // đánh lúc đang dash (WeaponDataSO.dashAttack)
    SlideAttack, // đánh lúc đang slide (WeaponDataSO.slideAttack)
    Launcher,    // lên + đánh trên đất (WeaponDataSO.launcher)
    Slam,        // xuống + đánh trên không (WeaponDataSO.slam)
}

// Hồi chiêu của player — C# thuần, thời gian truyền vào (now) để test không cần Unity.
// Mốc hồi tính từ lúc DÙNG kỹ năng. Thời lượng đọc lại mỗi lần Start (chỉnh PlayerStatsSO lúc chạy có hiệu lực ngay).
// Hồi chiêu chung mọi vũ khí: đổi vũ khí không làm mới (chống đổi vũ khí để spam đòn đặc biệt).
public class SkillCooldowns
{
    public static readonly int Count = Enum.GetValues(typeof(PlayerSkill)).Length;

    private readonly Func<PlayerSkill, float> durationOf;
    private readonly float[] readyAt = new float[Count];
    private readonly float[] duration = new float[Count]; // thời lượng của lần dùng gần nhất (tính phần còn lại)

    public SkillCooldowns(Func<PlayerSkill, float> durationOf)
    {
        this.durationOf = durationOf;
        ResetAll();
    }

    // Bắt đầu hồi chiêu (gọi lúc kỹ năng thực sự được dùng). Thời lượng ≤ 0 = không hồi chiêu.
    public void Start(PlayerSkill skill, float now)
    {
        int i = (int)skill;
        float d = durationOf != null ? durationOf(skill) : 0f;
        if (d <= 0f)
        {
            readyAt[i] = float.NegativeInfinity;
            duration[i] = 0f;
            return;
        }
        readyAt[i] = now + d;
        duration[i] = d;
    }

    public bool IsReady(PlayerSkill skill, float now) => now >= readyAt[(int)skill];

    // Số giây còn lại (0 khi sẵn sàng)
    public float Remaining(PlayerSkill skill, float now)
    {
        float r = readyAt[(int)skill] - now;
        return r > 0f ? r : 0f;
    }

    // Phần còn lại 0..1 (1 = vừa dùng, 0 = sẵn sàng) — cho vòng tối trên nút
    public float RemainingFraction(PlayerSkill skill, float now)
    {
        float d = duration[(int)skill];
        if (d <= 0f) return 0f;
        float f = Remaining(skill, now) / d;
        return f > 1f ? 1f : f;
    }

    // Mọi kỹ năng sẵn sàng (hồi sinh)
    public void ResetAll()
    {
        for (int i = 0; i < Count; i++)
        {
            readyAt[i] = float.NegativeInfinity;
            duration[i] = 0f;
        }
    }
}
