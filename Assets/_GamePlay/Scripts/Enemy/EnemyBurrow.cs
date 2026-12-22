using Kore.Utils.Core;
using UnityEngine;

// Đòn độn thổ (EnemyAttackMovement.Burrow, EN-22) — chạy trong pha Active của EnemyAttackState:
// Sink (phát attackAnim) -> Travel (ẩn: không hình, không va chạm thân => hitbox / mũi tên / assist không thấy, body Kinematic
// nên không rơi; bò theo mặt đất tới x của mục tiêu với moveSpeed, tối đa burrowMaxTime, dừng trước tường / mép vực; gò đất chạy theo)
// -> Warn (vệt nứt tại chỗ burrowWarnTime) -> trồi lên (hiện lại; EnemyAttackState phát emergeAnim + đếm mốc trúng).
// Bị ngắt bất kỳ lúc nào (chết, choáng, đổi phase, tắt / về pool: EnemyAttackState.Exit) => Cancel trả lại hình + va chạm.
public class EnemyBurrow
{
    public enum Stage { None, Sink, Travel, Warn }

    private const float DefaultSinkTime = 0.4f; // thiếu clip chui xuống

    private readonly EnemyController enemy;
    private EnemyAttackSO attack;
    private float timer;
    private float travelTime;
    private bool stopTravel;
    private AttachedFx mound;
    private AttachedFx warning;

    public Stage Current { get; private set; }
    public bool Busy => Current != Stage.None;

    public EnemyBurrow(EnemyController enemy)
    {
        this.enemy = enemy;
    }

    // Bước ngang tới targetX, tối đa maxStep; arrived = đã vào trong arriveDistance (không vượt qua đích)
    public static float StepTowards(float x, float targetX, float maxStep, float arriveDistance, out bool arrived)
    {
        float dx = targetX - x;
        if (Mathf.Abs(dx) <= Mathf.Max(0f, arriveDistance))
        {
            arrived = true;
            return x;
        }
        float step = Mathf.Min(Mathf.Abs(dx), Mathf.Max(0f, maxStep));
        float next = x + Mathf.Sign(dx) * step;
        arrived = Mathf.Abs(targetX - next) <= Mathf.Max(0f, arriveDistance);
        return next;
    }

    public void Begin(EnemyAttackSO burrowAttack)
    {
        Cancel();
        attack = burrowAttack;
        Current = Stage.Sink;
        float clip = enemy.AnimLength(attack.attackAnim);
        timer = attack.burrowSinkTime > 0f ? attack.burrowSinkTime : (clip > 0f ? clip : DefaultSinkTime);
        enemy.PlayAnim(attack.attackAnim, restart: true);
    }

    // Gọi mỗi frame trong pha Active; trả về true đúng frame vừa trồi lên
    public bool Update(float dt)
    {
        switch (Current)
        {
            case Stage.Sink:
                timer -= dt;
                if (timer <= 0f) BeginTravel();
                break;
            case Stage.Travel:
                travelTime += dt;
                if (stopTravel || travelTime >= attack.burrowMaxTime) BeginWarn();
                break;
            case Stage.Warn:
                timer -= dt;
                if (timer <= 0f)
                {
                    Emerge();
                    return true;
                }
                break;
        }
        return false;
    }

    public void FixedUpdate(float dt)
    {
        if (Current != Stage.Travel)
        {
            if (Current == Stage.Sink) enemy.SetVelocityX(0f);
            return;
        }
        if (stopTravel) return;
        if (!enemy.HasTarget)
        {
            stopTravel = true;
            return;
        }
        float x = enemy.Rigidbody.position.x;
        float next = StepTowards(x, enemy.Target.position.x, attack.moveSpeed * enemy.SpeedMultiplier * dt,
                                 attack.burrowArriveDistance, out bool arrived);
        if (!Mathf.Approximately(next, x))
        {
            enemy.FaceTowards(next);
            if (!enemy.MoveHidden(next - x)) stopTravel = true; // tường / mép vực
        }
        if (arrived) stopTravel = true;
    }

    // Bị ngắt / object tắt: hiện lại, bật va chạm, thu gò đất / vệt nứt. Gọi lặp an toàn.
    public void Cancel()
    {
        ReleaseFx();
        if (enemy.Hidden) enemy.SetHidden(false);
        Current = Stage.None;
    }

    private void BeginTravel()
    {
        Current = Stage.Travel;
        travelTime = 0f;
        stopTravel = false;
        enemy.SetHidden(true);
        var reg = Service.Get<PrefabRegistrySO>();
        if (reg != null) mound = AttachedFx.Spawn(reg.burrowMoundFx, enemy.transform, Vector3.zero, 1f);
    }

    private void BeginWarn()
    {
        Current = Stage.Warn;
        timer = attack.burrowWarnTime;
        ReleaseMound();
        var reg = Service.Get<PrefabRegistrySO>();
        if (reg != null) warning = AttachedFx.Spawn(reg.burrowWarnFx, enemy.transform, Vector3.zero, 1f);
    }

    private void Emerge()
    {
        ReleaseFx();
        enemy.SetHidden(false);
        Current = Stage.None;
        if (enemy.HasTarget) enemy.FaceTowards(enemy.Target.position.x);
    }

    private void ReleaseFx()
    {
        ReleaseMound();
        if (warning != null && warning.Target == enemy.transform) warning.Release();
        warning = null;
    }

    private void ReleaseMound()
    {
        if (mound != null && mound.Target == enemy.transform) mound.Release();
        mound = null;
    }
}
