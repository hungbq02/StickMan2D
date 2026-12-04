// Hành động có thể huỷ phần thu đòn
public enum CancelAction { Jump, Dash, Slide, Move }

// Luật huỷ đòn theo data từng đòn (AttackDataSO): chỉ sau mốc trúng, mỗi hành động có độ trễ / cờ cho phép riêng.
public static class AttackCancel
{
    // Mặc định khi đòn không có data (giống giá trị mặc định của AttackDataSO)
    public const float DefaultActionDelay = 0f;
    public const float DefaultMoveDelay = 0.08f;
    public const float DefaultChainDelay = 0.06f;

    // sinceHit < 0 = chưa tới mốc trúng
    public static bool Allows(AttackDataSO data, CancelAction action, float sinceHit)
    {
        // lướt huỷ được cả lúc đang vung (trước mốc trúng) để né đòn; hành động khác chỉ sau mốc trúng
        if (sinceHit < 0f) return action == CancelAction.Dash && (data == null || data.cancelIntoDash);
        switch (action)
        {
            case CancelAction.Jump: return (data == null || data.cancelIntoJump) && sinceHit >= ActionDelay(data);
            case CancelAction.Dash: return (data == null || data.cancelIntoDash) && sinceHit >= ActionDelay(data);
            case CancelAction.Slide: return (data == null || data.cancelIntoSlide) && sinceHit >= ActionDelay(data);
            default: return sinceHit >= (data != null ? data.moveCancelDelay : DefaultMoveDelay);
        }
    }

    public static float ChainDelay(AttackDataSO data) => data != null ? data.comboChainDelay : DefaultChainDelay;

    private static float ActionDelay(AttackDataSO data) => data != null ? data.actionCancelDelay : DefaultActionDelay;
}
