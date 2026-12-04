using UnityEngine;

public class MeleeAttackHandler : IAttackHandler
{
    private readonly PlayerController player;
    private readonly AnimationController animationController;

    private float comboTimer;
    private int comboStep = 0;
    private int comboMaxStep = 0; // số đòn combo của vũ khí lúc bắt đầu đánh (WeaponDataSO.comboSteps)
    private bool isAttacking = false;
    // Bấm đòn kế trước frame trúng của đòn hiện tại => xếp hàng, ra đòn kế ngay khi đòn này trúng
    private bool comboQueued;
    private bool hitDone;
    private float hitTime;

    // Bước gần nhất (giữ lại khi rời đòn chủ động) — bấm lại trong cửa sổ combo thì đánh tiếp bước sau
    private int lastStep;
    private float lastStepStartTime = float.NegativeInfinity;
    private WeaponType lastWeapon;
    // Đòn đặc biệt đang ra (dash attack / slide attack / hất tung / đòn nặng): data riêng, 1 đòn lẻ không nối combo
    private AttackDataSO specialData;
    // Rời combo bằng dash / slide hoặc vừa xong đòn đặc biệt => tới mốc này Attack() vẫn nối tiếp bước combo (bỏ qua cửa sổ thường)
    private float comboGraceUntil = float.NegativeInfinity;
    // Đòn cuối combo: nút đánh được giữ liên tục từ đầu đòn (nhả 1 lần là mất quyền ra đòn nặng của đòn này)
    private bool heldThroughStep;

    public bool IsDone => !isAttacking;
    public int CurrentStep => comboStep;
    public int StepSerial { get; private set; }
    public AttackDataSO CurrentData => !isAttacking ? null
        : specialData != null ? specialData : player.WeaponAttackManager.GetAttackData(lastWeapon, comboStep);
    public bool IsSpecial => isAttacking && specialData != null;
    public float TimeSinceHit => isAttacking && hitDone ? Time.time - hitTime : -1f;
    public bool NextStepQueued => comboQueued;

    // Thời gian cho phép để bấm tiếp combo (tính từ lúc bắt đầu bước đòn)
    private float ComboWindow => player.stats.attackComboCooldown;

    public MeleeAttackHandler(PlayerController player, AnimationController anim)
    {
        this.player = player;
        this.animationController = anim;
    }

    // Bước combo khi bắt đầu đánh: tiếp bước sau nếu vừa rời đòn trước còn trong cửa sổ combo, không thì về 1
    // graced = còn trong thời gian ân hạn (rời bằng dash / slide, sau đòn đặc biệt) => không xét cửa sổ combo
    public static int NextComboStep(int lastStep, float sinceLastStepStart, float comboWindow, int maxStep, bool graced = false)
    {
        if (lastStep > 0 && lastStep < maxStep && (graced || sinceLastStepStart <= comboWindow))
            return lastStep + 1;
        return 1;
    }

    // Đòn cuối combo đang giữ nút: ra đòn nặng khi tới mốc nối đòn (đã trúng + đủ trễ, giữ đủ holdTime) hoặc hết clip mà vẫn giữ
    public static bool WantsHeavy(int step, int maxStep, bool heavySet, bool heldThroughStep, float heldFor, float holdTime,
                                  bool chainReady, bool clipDone)
    {
        if (!heavySet || maxStep <= 0 || step != maxStep || !heldThroughStep) return false;
        return clipDone || (chainReady && heldFor >= holdTime);
    }

    // Giữ bước combo thêm `seconds` giây kể từ bây giờ (gọi khi rời đòn bằng dash / slide)
    public void HoldCombo(float seconds)
    {
        if (lastStep <= 0 || seconds <= 0f) return;
        comboGraceUntil = Mathf.Max(comboGraceUntil, Time.time + seconds);
    }

    // Đòn đặc biệt: phát clip attack{clipStep} với data riêng; xong đòn không nối tiếp combo (bấm lại = combo từ 1)
    // Bước combo đang dở (trước đòn đặc biệt) được giữ: xong đòn đặc biệt bấm đánh trong comboResumeGrace => nối tiếp bước sau.
    public void AttackSpecial(SpecialMove move)
    {
        WeaponType weapon = player.WeaponManager.CurrentType;
        int keepStep = weapon == lastWeapon ? lastStep : 0;
        float keepTime = lastStepStartTime;
        specialData = move.data;
        comboMaxStep = 0;
        comboStep = Mathf.Max(1, move.clipStep);
        isAttacking = true;
        StartStep(weapon);
        // không cho Attack() sau đó "đánh tiếp" từ bước của clip mượn — khôi phục bước combo thật
        lastStep = keepStep;
        lastStepStartTime = keepTime;
    }

    public void Attack()
    {
        specialData = null;
        WeaponType weapon = player.WeaponManager.CurrentType;
        comboMaxStep = player.WeaponAttackManager.GetComboStepCount(weapon);
        int resumeFrom = weapon == lastWeapon ? lastStep : 0;
        bool graced = Time.time <= comboGraceUntil;
        comboGraceUntil = float.NegativeInfinity;
        comboStep = NextComboStep(resumeFrom, Time.time - lastStepStartTime, ComboWindow, comboMaxStep, graced);
        isAttacking = true;
        StartStep(weapon);
    }

    private void StartStep(WeaponType weapon)
    {
        comboTimer = ComboWindow;
        comboQueued = false;
        hitDone = false;
        lastStep = comboStep;
        lastStepStartTime = Time.time;
        lastWeapon = weapon;
        heldThroughStep = player.InputHandler.AttackHeld;
        StepSerial++;
        animationController.PlayAttack(weapon, comboStep);
    }

    public void Update()
    {
        if (!isAttacking) return;

        comboTimer -= Time.deltaTime;

        // Bấm tiếp (hoặc đang giữ nút đánh) trong cửa sổ combo => xếp hàng đòn kế
        var input = player.InputHandler;
        if (!input.AttackHeld) heldThroughStep = false;
        if ((input.AttackPressed || input.AttackHeld) && comboTimer > 0 && comboStep < comboMaxStep)
        {
            input.ConsumeAttack();
            comboQueued = true;
        }

        bool clipDone = animationController.IsDone();

        // Giữ nút qua hết combo => đòn nặng kết chuỗi (thay cho rời đòn rồi quay lại đòn 1)
        if (specialData == null)
        {
            SpecialMove heavy = player.WeaponAttackManager.GetWeaponData(lastWeapon)?.heavyAttack;
            bool chainReady = hitDone && Time.time - hitTime >= AttackCancel.ChainDelay(CurrentData);
            if (WantsHeavy(comboStep, comboMaxStep, heavy != null && heavy.IsSet, heldThroughStep,
                    Time.time - lastStepStartTime, player.stats.heavyHoldTime, chainReady, clipDone))
            {
                if (player.AnimationAttack != null) player.AnimationAttack.ActiveOverride = heavy.data;
                AttackSpecial(heavy);
                if (player.Fx != null) player.Fx.PlaySpecialStart();
                return;
            }
        }

        // Ra đòn kế khi đòn hiện tại đã trúng (không cắt ngang trước frame trúng); clip thiếu event => chờ hết clip
        if (comboQueued && ((hitDone && Time.time - hitTime >= AttackCancel.ChainDelay(CurrentData)) || clipDone))
        {
            comboStep++;
            StartStep(player.WeaponManager.CurrentType);
            return;
        }

        // Hết clip => rời đòn ngay (không đứng chờ hết cửa sổ combo); bấm lại kịp thì Attack() đánh tiếp bước sau
        if (clipDone)
        {
            if (specialData != null) HoldCombo(player.stats.comboResumeGrace);
            isAttacking = false;
        }
    }

    public void OnHitFrame()
    {
        if (!isAttacking || hitDone) return;
        hitDone = true;
        hitTime = Time.time;
    }

    public void Release()
    {
        if (isAttacking && specialData != null) HoldCombo(player.stats.comboResumeGrace);
        isAttacking = false;
        comboQueued = false;
        specialData = null;
    }

    public void Cancel()
    {
        isAttacking = false;
        comboQueued = false;
        specialData = null;
        comboStep = 0;
        comboTimer = 0f;
        lastStep = 0;
        comboGraceUntil = float.NegativeInfinity;
    }
}
