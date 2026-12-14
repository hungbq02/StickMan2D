using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Màn hình trang bị (EQ-06): 3 thẻ bộ (chân dung riêng Resources/Gear/Portraits/<set> — KHÔNG nạp GearSkin, tên + cấp,
// chỉ số so với bộ đang mặc: xanh = hơn, đỏ = mất, trắng = như cũ; nút mua / EQUIP / REMOVE / cách mở khoá).
// Dùng ở tab GEAR của cửa hàng đền (mua được, trừ xu của player) và trang GEAR ở menu chính (chỉ mặc / cởi).
public class GearPanel : MonoBehaviour
{
    public static readonly Color Better = new Color(0.45f, 0.95f, 0.45f);
    public static readonly Color Worse = new Color(1f, 0.45f, 0.35f);

    private class Card
    {
        public string id;
        public Image frame;
        public TextMeshProUGUI name;
        public TextMeshProUGUI stats;
        public Image buttonBg;
        public Button button;
        public TextMeshProUGUI label;
        public Image coin;
        public Button upgrade;      // EQ-07: nâng cấp bằng xu + mảnh (chỉ ở đền)
        public TextMeshProUGUI upgradeLabel;
    }

    private readonly List<Card> cards = new List<Card>();
    private System.Func<Wallet> wallet; // null = menu chính (không mua)
    private TMP_FontAsset font;
    private TextMeshProUGUI shardsText;

    public bool CanBuy => wallet != null;

    // centerY = tâm thẻ, tính từ mép trên của parent
    // shardsAt = chỗ hiện số mảnh (neo góc phải trên của parent)
    public static GearPanel Create(RectTransform parent, TMP_FontAsset font, System.Func<Wallet> wallet, float centerY, Vector2 shardsAt)
    {
        var go = new GameObject("GearPanel", typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        UiKit.Stretch(rt);
        var panel = go.AddComponent<GearPanel>();
        panel.font = font;
        panel.wallet = wallet;
        panel.shardsText = UiKit.Text(rt, "", 40f, new Color(0.55f, 0.85f, 1f), font, TextAlignmentOptions.MidlineRight);
        UiKit.Place(panel.shardsText.rectTransform, new Vector2(1f, 1f), shardsAt, new Vector2(260f, 70f), pivotX: 1f);
        for (int i = 0; i < GearInventory.Offers.Length; i++)
            panel.cards.Add(panel.BuildCard(rt, GearInventory.Offers[i].id, (i - (GearInventory.Offers.Length - 1) * 0.5f) * 410f, centerY));
        panel.Refresh();
        return panel;
    }

    private void OnEnable()
    {
        GearSelection.Changed += Refresh;
        Refresh();
    }

    private void OnDisable() => GearSelection.Changed -= Refresh;

    private Card BuildCard(RectTransform root, string id, float x, float y)
    {
        var skin = UiKit.Skin;
        var card = new Card { id = id };
        card.frame = UiKit.Image(root, "Card_" + id, new Color(1f, 1f, 1f, 0.08f));
        UiKit.Place(card.frame.rectTransform, new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(380f, 510f));
        var rt = card.frame.rectTransform;

        Sprite portrait = Resources.Load<Sprite>("Gear/Portraits/" + id);
        if (portrait != null) UiKit.Icon(rt, "Portrait", portrait, new Vector2(0.5f, 1f), new Vector2(0f, -85f), new Vector2(150f, 150f));

        card.name = UiKit.Text(rt, "", 36f, Color.white, font);
        UiKit.Place(card.name.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -185f), new Vector2(360f, 44f));
        card.stats = UiKit.Text(rt, "", 22f, Color.white, font);
        UiKit.Place(card.stats.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -275f), new Vector2(360f, 120f));
        card.stats.richText = true;
        card.stats.enableAutoSizing = true; // thêm dòng kỹ năng cấp 5 (EQ-08) vẫn vừa khung
        card.stats.fontSizeMin = 14f;
        card.stats.fontSizeMax = 22f;

        card.buttonBg = UiKit.Image(rt, "BtnGear", Color.white);
        UiKit.Place(card.buttonBg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -380f), new Vector2(300f, 70f));
        card.button = card.buttonBg.gameObject.AddComponent<Button>();
        card.button.targetGraphic = card.buttonBg;
        card.button.onClick.AddListener(() => Act(id));
        card.label = UiKit.Text(card.buttonBg.rectTransform, "", 32f, UiKit.Gold, font);
        if (skin != null && skin.button != null)
        {
            UiKit.Frame(card.buttonBg, skin.button);
            UiPressedSprite.Attach(card.buttonBg, skin.buttonPressed);
            if (skin.coin != null)
                card.coin = UiKit.Icon(card.buttonBg.rectTransform, "Coin", skin.coin, new Vector2(0f, 0.5f), new Vector2(70f, 0f),
                    new Vector2(48f, 48f));
        }
        var up = UiKit.Button(rt, "BtnUpgrade", "", new Vector2(0.5f, 1f), new Vector2(0f, -460f), new Vector2(300f, 70f),
            () => Upgrade(id), font, 22f);
        card.upgrade = up;
        card.upgradeLabel = UiKit.LabelOf(up);
        return card;
    }

    /// <summary>Nâng bộ lên cấp kế (chỉ ở đền): trừ xu player + mảnh. true = đã nâng.</summary>
    public bool Upgrade(string id)
    {
        Wallet w = wallet?.Invoke();
        bool ok = w != null && GearInventory.TryUpgrade(id, w);
        if (ok && PlayerController.Active != null) Sfx.Play(SfxId.PickupCoin, PlayerController.Active.transform.position);
        Refresh();
        return ok;
    }

    /// <summary>Bấm nút thẻ: đang bán (chỉ ở đền) => mua + tự mặc; đã có => mặc; đang mặc => cởi. true = có thay đổi.</summary>
    public bool Act(string id)
    {
        Wallet w = wallet?.Invoke();
        bool ok;
        switch (GearInventory.State(id))
        {
            case GearOfferState.ForSale:
                ok = w != null && GearInventory.TryBuy(id, w);
                if (ok && PlayerController.Active != null) Sfx.Play(SfxId.PickupCoin, PlayerController.Active.transform.position);
                break;
            case GearOfferState.Owned:
                ok = GearInventory.Equip(GearSelection.CurrentId == id ? "" : id);
                break;
            default:
                ok = false;
                break;
        }
        Refresh();
        return ok;
    }

    public void Refresh()
    {
        if (cards.Count == 0) return;
        Wallet w = wallet?.Invoke();
        int coins = w != null ? w.Count : 0;
        string worn = GearSelection.CurrentId;
        GearStats table = GearStats.Load();
        GearBonus wornBonus = table != null ? table.For(worn, GearSelection.Level) : GearBonus.None;
        int shards = GearInventory.Shards;
        if (shardsText != null) shardsText.text = $"SHARDS {shards}";
        GearLibrary library = GearLibrary.Load();
        foreach (var c in cards)
        {
            GearSet set = library != null ? library.Find(c.id) : null;
            GearOfferState state = GearInventory.State(c.id);
            bool isWorn = state == GearOfferState.Owned && worn == c.id;
            int level = isWorn ? GearSelection.Level : GearInventory.LevelOf(c.id);
            c.name.text = $"{(set != null ? set.displayName : c.id.ToUpperInvariant())} Lv{level}";
            GearBonus bonus = table != null ? table.For(c.id, level) : GearBonus.None;
            c.stats.text = CompareText(bonus, isWorn ? bonus : wornBonus) + "\n" + SkillText(c.id, level);

            int price = GearInventory.Price(c.id);
            bool sale = state == GearOfferState.ForSale;
            bool buyHere = sale && CanBuy;
            bool affordable = buyHere && coins >= price;
            c.label.text = state == GearOfferState.Owned ? (isWorn ? "REMOVE" : "EQUIP")
                : buyHere ? price.ToString() : sale ? "AT SHRINE" : GearInventory.UnlockHint(c.id);
            c.label.color = state == GearOfferState.Owned || affordable ? UiKit.Gold
                : buyHere ? Worse : new Color(0.8f, 0.8f, 0.8f);
            c.button.interactable = state == GearOfferState.Owned || affordable;
            if (c.coin != null) c.coin.gameObject.SetActive(buyHere);
            c.label.rectTransform.offsetMin = new Vector2(buyHere && c.coin != null ? 90f : 0f, 0f);
            if (c.buttonBg.sprite != null) c.buttonBg.color = state == GearOfferState.Locked ? new Color(0.55f, 0.55f, 0.55f, 1f) : Color.white;
            else c.buttonBg.color = state == GearOfferState.Locked ? UiKit.DisabledColor : UiKit.ButtonColor;
            // nâng cấp (EQ-07): chỉ bộ đã có; giá xu + mảnh, MAX ở cấp 5; menu chính => "UPGRADE AT SHRINE"
            var (upCoins, upShards) = GearInventory.UpgradeCost(c.id);
            bool owned = state == GearOfferState.Owned;
            c.upgrade.gameObject.SetActive(owned);
            bool canUp = owned && CanBuy && upCoins >= 0 && coins >= upCoins && shards >= upShards;
            c.upgrade.interactable = canUp;
            c.upgradeLabel.text = upCoins < 0 ? "MAX LEVEL" : !CanBuy ? "UPGRADE AT SHRINE"
                : $"UPGRADE {upCoins} COINS + {upShards} SHARDS";
            c.upgradeLabel.color = canUp ? UiKit.Gold : new Color(0.8f, 0.8f, 0.8f);
            // thẻ đang mặc: nền vàng nhạt
            c.frame.color = isWorn ? new Color(1f, 0.86f, 0.35f, 0.25f) : new Color(1f, 1f, 1f, 0.08f);
        }
    }

    /// <summary>Dòng kỹ năng cấp 5 (EQ-08): đạt cấp => vàng, chưa => xám "LV5: ...".</summary>
    public static string SkillText(string id, int level)
    {
        string name = GearSkills.NameOf(GearSkills.SkillOf(id));
        if (name.Length == 0) return "";
        return level >= GearSkills.SkillLevel ? $"<color=#FFD24D>SKILL: {name}</color>" : $"<color=#8C8C8C>LV5: {name}</color>";
    }

    /// <summary>Chỉ số thẻ so với bộ đang mặc: dòng xanh = bộ này hơn, đỏ "-..." = bỏ bộ đang mặc thì mất, trắng = như nhau.</summary>
    public static string CompareText(GearBonus card, GearBonus worn)
    {
        var lines = new List<string>();
        Line(lines, card.MaxHealth, worn.MaxHealth, v => $"{v:0} HP");
        Line(lines, (1f - card.DamageTakenMultiplier) * 100f, (1f - worn.DamageTakenMultiplier) * 100f, v => $"{v:0}% TAKEN", true);
        Line(lines, (card.DamageMultiplier - 1f) * 100f, (worn.DamageMultiplier - 1f) * 100f, v => $"{v:0}% DMG");
        Line(lines, card.BurnChance * 100f, worn.BurnChance * 100f, v => $"{v:0}% BURN");
        Line(lines, card.CritChanceAdd * 100f, worn.CritChanceAdd * 100f, v => $"{v:0}% CRIT");
        Line(lines, card.Lifesteal * 100f, worn.Lifesteal * 100f, v => $"{v:0}% LIFESTEAL");
        return string.Join("\n", lines);
    }

    // giảm damage nhận hiện dấu "-" (giảm là tốt), chỉ số khác dấu "+"
    private static void Line(List<string> lines, float c, float w, System.Func<float, string> fmt, bool minusIsGood = false)
    {
        c = Mathf.Round(c); w = Mathf.Round(w);
        if (c <= 0f && w <= 0f) return;
        string good = minusIsGood ? "-" : "+";
        if (c <= 0f)
        {
            lines.Add($"<color=#{ColorUtility.ToHtmlStringRGB(Worse)}>{(minusIsGood ? "+" : "-")}{fmt(w)}</color>");
            return;
        }
        string text = good + fmt(c);
        lines.Add(c > w ? $"<color=#{ColorUtility.ToHtmlStringRGB(Better)}>{text}</color>"
            : c < w ? $"<color=#{ColorUtility.ToHtmlStringRGB(Worse)}>{text}</color>" : text);
    }
}
