using UnityEngine;

// Bộ nút cảm ứng (OnScreenStick / OnScreenButton giả lập Gamepad -> cùng action với bàn phím).
// Chỉ hiện trên thiết bị di động; trên PC tắt để virtual gamepad không giành control scheme của bàn phím.
// Hồi chiêu: dựng lúc chạy vòng tối (CooldownOverlay) trên BtnDash / BtnSlide; nút đánh có chấm nhỏ ở góc cho đòn đặc biệt
// (đòn đúng ngữ cảnh: đang dash / slide, giữ lên trên đất, giữ xuống trên không; không thì đòn đặc biệt còn hồi lâu nhất).
public class TouchControls : MonoBehaviour
{
    [Tooltip("Bật trong Editor / PC để thử bằng chuột")]
    [SerializeField] private bool showOnDesktop;

    [Header("Hồi chiêu (dựng lúc chạy, tìm nút theo tên con)")]
    [SerializeField] private string dashButton = "BtnDash";
    [SerializeField] private string slideButton = "BtnSlide";
    [SerializeField] private string attackButton = "BtnAttack";
    [SerializeField] private Color overlayColor = new Color(0f, 0f, 0f, 0.6f);
    [Tooltip("Cỡ chấm hồi chiêu đòn đặc biệt trên nút đánh (tỉ lệ cạnh nút)")]
    [SerializeField, Range(0.2f, 0.6f)] private float specialPipSize = 0.38f;

    private PlayerController player;
    private PlayerStateMachine machine;
    private CooldownOverlay dashOverlay, slideOverlay, specialPip;

    private static readonly PlayerSkill[] Specials =
        { PlayerSkill.DashAttack, PlayerSkill.SlideAttack, PlayerSkill.Launcher, PlayerSkill.Slam };

    private void Awake()
    {
        bool show = Application.isMobilePlatform || showOnDesktop;
        gameObject.SetActive(show);
        if (!show) return;
        dashOverlay = CreateOverlay(dashButton, true);
        slideOverlay = CreateOverlay(slideButton, true);
        specialPip = CreateOverlay(attackButton, false);
    }

    // Start: PlayerController.Awake đã tạo Cooldowns
    private void Start()
    {
        player = FindObjectOfType<PlayerController>();
        if (player != null) machine = player.GetComponent<PlayerStateMachine>();
    }

    private CooldownOverlay CreateOverlay(string buttonName, bool full)
    {
        Transform t = FindChild(transform, buttonName);
        if (t == null)
        {
            Debug.LogWarning($"[TouchControls] Không thấy nút '{buttonName}' — bỏ qua vòng hồi chiêu");
            return null;
        }
        return CooldownOverlay.Create((RectTransform)t, full, specialPipSize, overlayColor);
    }

    private static Transform FindChild(Transform root, string name)
    {
        foreach (Transform child in root)
        {
            if (child.name == name) return child;
            Transform found = FindChild(child, name);
            if (found != null) return found;
        }
        return null;
    }

    private void Update()
    {
        if (player == null || player.Cooldowns == null) return;
        float now = Time.time;
        Show(dashOverlay, PlayerSkill.Dash, now);
        Show(slideOverlay, PlayerSkill.Slide, now);

        if (specialPip == null) return;
        PlayerSkill? special = SpecialToShow(now);
        if (special.HasValue) Show(specialPip, special.Value, now);
        else specialPip.Hide();
    }

    private void Show(CooldownOverlay overlay, PlayerSkill skill, float now)
    {
        if (overlay == null) return;
        var cd = player.Cooldowns;
        overlay.Set(cd.RemainingFraction(skill, now), cd.Remaining(skill, now));
    }

    // Đòn đặc biệt cần báo: chỉ vũ khí cận chiến có đòn đó. Ưu tiên đòn sẽ ra nếu bấm đánh lúc này,
    // không thì đòn còn hồi lâu nhất (vừa đập xong chạm đất vẫn thấy). null = ẩn chấm.
    private PlayerSkill? SpecialToShow(float now)
    {
        WeaponDataSO weapon = player.WeaponAttackManager.GetWeaponData(player.WeaponManager.CurrentType);
        if (weapon == null || weapon.attackStyle != AttackStyle.Melee) return null;

        PlayerSkill? context = null;
        State state = machine != null ? machine.CurrentState : null;
        int dirY = player.InputHandler.MoveDirectionY;
        if (state == player.States.Dash) context = PlayerSkill.DashAttack;
        else if (state == player.States.Slide) context = PlayerSkill.SlideAttack;
        else if (!player.GroundCheck.IsGrounded && dirY < 0) context = PlayerSkill.Slam;
        else if (player.GroundCheck.IsGrounded && dirY > 0) context = PlayerSkill.Launcher;
        if (context.HasValue && Has(weapon, context.Value) && !player.Cooldowns.IsReady(context.Value, now)) return context;

        PlayerSkill? longest = null;
        float best = 0f;
        foreach (PlayerSkill s in Specials)
        {
            if (!Has(weapon, s)) continue;
            float r = player.Cooldowns.Remaining(s, now);
            if (r > best)
            {
                best = r;
                longest = s;
            }
        }
        return longest;
    }

    private static bool Has(WeaponDataSO w, PlayerSkill s)
    {
        switch (s)
        {
            case PlayerSkill.DashAttack: return w.dashAttack != null && w.dashAttack.IsSet;
            case PlayerSkill.SlideAttack: return w.slideAttack != null && w.slideAttack.IsSet;
            case PlayerSkill.Launcher: return w.launcher != null && w.launcher.IsSet;
            case PlayerSkill.Slam: return w.slam != null && w.slam.IsSet;
            default: return false;
        }
    }
}
