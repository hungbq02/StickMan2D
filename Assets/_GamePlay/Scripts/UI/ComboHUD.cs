using TMPro;
using UnityEngine;

// Bộ đếm combo trên HUD (CB-21, PlayerHUD dựng): số đòn liên tiếp trúng quái (≥ 2 mới hiện) góc phải trên dưới nút tạm dừng,
// nảy mỗi đòn; mốc 10 / 20 / 30... thưởng xu (+N bay lên). Đỡ đòn (PlayerParry) cũng tính 1. Player trúng đòn => đứt combo.
public class ComboHUD : MonoBehaviour
{
    public const float Window = 2.5f;

    private PlayerController player;
    private RectTransform countRect;
    private TextMeshProUGUI countText, rewardText;
    private CanvasGroup group;
    private float punch, rewardShownAt = float.NegativeInfinity;

    public ComboTracker Tracker { get; } = new ComboTracker(Window);

    public static ComboHUD Create(RectTransform parent, PlayerController player, TMP_FontAsset font)
    {
        var go = new GameObject("ComboHUD", typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        UiKit.Place(rt, new Vector2(1f, 1f), new Vector2(-60f, -260f), new Vector2(420f, 200f), pivotX: 1f);
        var hud = go.AddComponent<ComboHUD>();
        hud.player = player;
        hud.group = go.AddComponent<CanvasGroup>();
        hud.group.alpha = 0f;
        hud.group.blocksRaycasts = false;

        var skin = UiKit.Skin;
        float countX = 0f;
        if (skin != null && skin.comboBadge != null)
        {
            countX = -55f; // số lùi vào trong khung (mép phải huy hiệu xiên)
            // nền huy hiệu sau số combo (vạch tốc độ bên trái, số nằm trong phần khung bên phải)
            var badge = UiKit.Image(rt, "Badge", Color.white, skin.comboBadge);
            badge.type = UnityEngine.UI.Image.Type.Simple;
            badge.preserveAspect = true;
            badge.raycastTarget = false;
            UiKit.Place(badge.rectTransform, new Vector2(1f, 1f), new Vector2(40f, -55f), new Vector2(540f, 137f), pivotX: 1f);
        }
        hud.countText = UiKit.Text(rt, "", 110f, UiKit.Gold, font, TextAlignmentOptions.Right);
        hud.countRect = hud.countText.rectTransform;
        UiKit.Place(hud.countRect, new Vector2(1f, 1f), new Vector2(countX, -55f), new Vector2(420f, 120f), pivotX: 1f);
        var hits = UiKit.Text(rt, "HITS", 40f, Color.white, font, TextAlignmentOptions.Right);
        UiKit.Place(hits.rectTransform, new Vector2(1f, 1f), new Vector2(0f, -135f), new Vector2(420f, 50f), pivotX: 1f);
        hud.rewardText = UiKit.Text(rt, "", 46f, UiKit.Gold, font, TextAlignmentOptions.Right);
        UiKit.Place(hud.rewardText.rectTransform, new Vector2(1f, 1f), new Vector2(0f, -200f), new Vector2(420f, 60f), pivotX: 1f);
        hud.rewardText.alpha = 0f;

        Damageable.AnyDamaged += hud.OnAnyDamaged;
        if (player != null)
        {
            if (player.Damageable != null) player.Damageable.OnDamaged += hud.OnPlayerHurt;
            if (player.Parry != null) player.Parry.Parried += hud.OnParried;
        }
        return hud;
    }

    private void OnDestroy()
    {
        Damageable.AnyDamaged -= OnAnyDamaged;
        if (player == null) return;
        if (player.Damageable != null) player.Damageable.OnDamaged -= OnPlayerHurt;
        if (player.Parry != null) player.Parry.Parried -= OnParried;
    }

    private void OnAnyDamaged(Damageable target, AttackData data, int damage)
    {
        if (data.sourceTeam != Team.Player || target == null || target.GetComponent<EnemyController>() == null) return;
        Hit();
    }

    private void OnParried(AttackData _) => Hit();

    private void OnPlayerHurt(int damage, AttackData data) => Tracker.Break();

    private void Hit()
    {
        int reward = Tracker.Register(Time.time);
        punch = 1f;
        if (Tracker.Count >= 2) countText.SetText("{0}", Tracker.Count);
        if (reward <= 0 || player == null) return;
        player.Coins.Add(reward);
        Sfx.Play(SfxId.PickupCoin, player.transform.position);
        rewardText.text = reward == 1 ? "+1 coin" : $"+{reward} coins";
        rewardShownAt = Time.unscaledTime;
    }

    private void Update()
    {
        Tracker.Tick(Time.time);
        float target = Tracker.Count >= 2 ? 1f : 0f;
        group.alpha = Mathf.MoveTowards(group.alpha, target, Time.unscaledDeltaTime * (target > 0f ? 10f : 3f));
        punch = Mathf.MoveTowards(punch, 0f, Time.unscaledDeltaTime * 6f);
        countRect.localScale = Vector3.one * (1f + 0.35f * punch * punch);
        float r = Time.unscaledTime - rewardShownAt;
        rewardText.alpha = r < 1.5f ? 1f - r / 1.5f : 0f;
        rewardText.rectTransform.anchoredPosition = new Vector2(0f, -200f - Mathf.Min(r, 1.5f) * 25f); // trôi xuống, không đè chữ HITS
    }
}
