public interface IAttackHandler
{
    void Attack();
    void Update();
    void Cancel(); //Nếu player bị trúng đòn => bạn chỉ cần gọi attackHandler.Cancel()
    /// <summary>
    /// example:
    /// attackHandler?.Cancel();
    ///stateMachine.ChangeState(new StunState(...));
    /// </summary>
    bool IsDone { get; }

    // Bước đòn đang phát (1..N) và số lần đã bắt đầu một bước (tăng mỗi lần phát đòn mới => AttackState biết để lao tới)
    int CurrentStep { get; }
    int StepSerial { get; }
    // Data đòn đang ra (luật huỷ đòn, lao tới...); null nếu không có
    AttackDataSO CurrentData { get; }
    // Giây kể từ mốc trúng của bước hiện tại (melee: animation event, cung: lúc kéo dây / lúc thả); âm = chưa tới mốc / không đánh
    float TimeSinceHit { get; }
    // Đã xếp hàng đòn kế (melee) — AttackState không huỷ bằng chạy
    bool NextStepQueued { get; }
    // Animation event trúng đòn của bước hiện tại (melee)
    void OnHitFrame();
    // Rời đòn chủ động (ngắt / hết clip) — melee giữ lại bước combo để bấm tiếp trong cửa sổ combo
    void Release();
}
