using System;
using Kore.Utils.Core;
using UnityEngine;

// Đỡ đòn (CB-20): chạm nút đánh ngay trước khi đòn cận chiến của quái trúng (đọc tư thế báo hiệu của quái)
// => chặn hết damage (IDamageBlocker), hit-stop, rung, quái bị choáng `parryStunDuration`. Không áp cho cung,
// đạn / vùng nguy hiểm / nổ (AttackData.parryable chỉ gán cho đòn cận chiến), quái phía sau lưng.
// PlayerController tự gắn lúc chạy (không cần sửa scene).
public class PlayerParry : MonoBehaviour, IDamageBlocker
{
    private PlayerController player;
    private PlayerInputHandler input;
    private ParryWindow window;
    private float seenPress = float.NegativeInfinity;

    /// <summary>Đỡ thành công (bộ đếm combo, gợi ý nghe).</summary>
    public event Action<AttackData> Parried;
    public int ParryCount { get; private set; }

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        input = GetComponent<PlayerInputHandler>();
        window = new ParryWindow(0.2f, 0.45f);
    }

    private void OnEnable()
    {
        if (player != null && player.Damageable != null) player.Damageable.AddBlocker(this);
    }

    private void OnDisable()
    {
        if (player != null && player.Damageable != null) player.Damageable.RemoveBlocker(this);
    }

    private void Update()
    {
        if (input != null && input.LastAttackPressTime > seenPress)
        {
            seenPress = input.LastAttackPressTime;
            NotePress(seenPress);
        }
    }

    /// <summary>1 lần chạm nút đánh (Update đọc từ input; test gọi thẳng).</summary>
    public void NotePress(float time)
    {
        if (player != null && player.stats != null)
        {
            window.Window = player.stats.parryWindow;
            window.Lockout = player.stats.parryLockout;
        }
        window.Press(time);
    }

    public bool TryBlock(AttackData data)
    {
        if (!data.parryable || data.attacker == null || player == null || player.IsDead) return false;
        if (player.WeaponManager != null && player.WeaponManager.CurrentType == WeaponType.Bow) return false;
        float dx = data.attacker.transform.position.x - transform.position.x;
        if (Mathf.Abs(dx) > 0.4f && Mathf.Sign(dx) != player.FacingDirection) return false; // sau lưng
        if (!window.TryParry(Time.time)) return false;

        ParryCount++;
        var stats = player.stats;
        data.attacker.Parried(stats != null ? stats.parryStunDuration : 1.2f);
        HitStop.Request(stats != null ? stats.parryHitStop : 0.12f);
        CameraShake.Add(0.3f);
        Haptics.Pulse(35);
        player.Damageable.SetInvulnerable(0.25f); // các mốc trúng sát nhau của cùng đòn không xuyên qua
        SpawnFlash(data.attacker.transform.position);
        Parried?.Invoke(data);
        return true;
    }

    // Loé sáng giữa player và quái, ngang ngực (PL-01; art 5u ở cỡ 1)
    private void SpawnFlash(Vector3 attackerPos)
    {
        var reg = Service.Get<PrefabRegistrySO>();
        if (reg == null || reg.parryFx == null) return;
        Vector3 me = transform.position;
        float dx = Mathf.Clamp(attackerPos.x - me.x, -0.6f, 0.6f);
        float chest = player != null && player.Collider != null ? player.Collider.bounds.center.y : me.y + 0.8f;
        PopFx.Spawn(reg.parryFx, new Vector2(me.x + dx, chest), 1.4f / 5f);
    }
}
