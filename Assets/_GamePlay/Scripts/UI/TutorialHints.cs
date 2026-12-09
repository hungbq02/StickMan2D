using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// Gợi ý lần đầu (TU-01, PlayerHUD dựng lúc chạy): dải chữ giữa trên màn, mỗi gợi ý hiện 1 lần trong đời save
// (SaveGame bool "tut.<id>"), lần lượt từng cái. Kích hoạt khi: ra đòn cận chiến đầu tiên (đòn nặng), hất tung trúng
// (combo trên không), cầm cung, có bình máu đầu tiên, đứng ở đền (cửa hàng nâng cấp), lần đầu dính đòn cận chiến đỡ được (parry).
public class TutorialHints : MonoBehaviour
{
    public const float ShowSeconds = 4.5f;
    private const float Fade = 0.3f;

    public static readonly (string id, string text)[] Hints =
    {
        ("heavy", "Keep holding ATTACK through the combo for a HEAVY finisher"),
        ("aircombo", "Launched! JUMP + ATTACK now for an AIR COMBO"),
        ("bow", "BOW: hold ATTACK to draw, drag your thumb to aim, release to shoot"),
        ("potion", "Potion stored - tap the potion button to heal"),
        ("shrine", "Shrine lit! Tap UPGRADE to spend your coins"),
        ("parry", "Tap ATTACK just before an enemy strike lands to PARRY and stun it"),
    };

    // Lưu "đã xem" (test thay bằng bộ nhớ)
    public static Func<string, bool> IsSeen = id => SaveGame.GetBool("tut." + id);
    public static Action<string> MarkSeen = id => SaveGame.SetBool("tut." + id, true);

    private PlayerController player;
    private CanvasGroup group;
    private TextMeshProUGUI label;
    private readonly Queue<string> queue = new Queue<string>();
    private readonly HashSet<string> queued = new HashSet<string>();
    private float shownAt = float.NegativeInfinity;
    private bool showing;

    public string Current => showing ? label.text : null;

    public static TutorialHints Create(RectTransform parent, PlayerController player, TMP_FontAsset font)
    {
        var bg = UiKit.Image(parent, "TutorialHint", new Color(0f, 0f, 0f, 0.6f));
        bg.raycastTarget = false;
        UiKit.Place(bg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -280f), new Vector2(1500f, 100f));
        if (UiKit.Skin != null && UiKit.Skin.tooltip != null)
        {
            UiKit.Frame(bg, UiKit.Skin.tooltip);
            bg.color = Color.white;
        }
        var hints = bg.gameObject.AddComponent<TutorialHints>();
        hints.player = player;
        hints.group = bg.gameObject.AddComponent<CanvasGroup>();
        hints.group.alpha = 0f;
        hints.group.blocksRaycasts = false;
        hints.label = UiKit.Text(bg.rectTransform, "", 44f, Color.white, font);
        if (player != null && player.Damageable != null) player.Damageable.OnDamaged += hints.OnPlayerDamaged;
        return hints;
    }

    private void OnPlayerDamaged(int damage, AttackData data)
    {
        if (data.parryable) Trigger("parry");
    }

    private void OnDestroy()
    {
        if (player != null && player.Damageable != null) player.Damageable.OnDamaged -= OnPlayerDamaged;
    }

    /// <summary>Xếp gợi ý vào hàng nếu chưa xem / chưa xếp.</summary>
    public void Trigger(string id)
    {
        if (queued.Contains(id) || IsSeen(id)) return;
        foreach (var h in Hints)
        {
            if (h.id != id) continue;
            queued.Add(id);
            queue.Enqueue(id);
            return;
        }
    }

    private void Update()
    {
        if (player != null) Detect();
        float now = Time.unscaledTime;
        if (showing)
        {
            float t = now - shownAt;
            group.alpha = t < Fade ? t / Fade : t > ShowSeconds - Fade ? Mathf.Max(0f, (ShowSeconds - t) / Fade) : 1f;
            if (t >= ShowSeconds) { showing = false; group.alpha = 0f; }
            return;
        }
        if (queue.Count == 0) return;
        string id = queue.Dequeue();
        foreach (var h in Hints) if (h.id == id) label.text = h.text;
        MarkSeen(id);
        shownAt = now;
        showing = true;
    }

    private void Detect()
    {
        if (player.IsDead) return;
        var weapon = player.WeaponManager != null ? player.WeaponManager.CurrentType : WeaponType.Fighter;
        if (player.IsAttacking && weapon != WeaponType.Bow) Trigger("heavy");
        if (player.AirCombo.IsOpen(Time.time)) Trigger("aircombo");
        if (weapon == WeaponType.Bow) Trigger("bow");
        if (player.Potions != null && player.Potions.Count > 0) Trigger("potion");
        if (CheckpointShrine.Nearby != null && CheckpointShrine.Nearby.IsActive) Trigger("shrine");
    }
}
