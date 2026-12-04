using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Cửa hàng nâng cấp ở đền checkpoint (UP-01, PlayerHUD dựng lúc chạy): đứng ở đền đã thắp => hiện nút "UPGRADE";
// bấm (PC: phím U) => bảng phủ tối, dừng game (timeScale 0), 4 dòng nâng cấp (tên, hiệu ứng, cấp, giá / MAX).
// Mua = PlayerUpgrades.TryBuy (trừ xu trong Wallet, lưu SaveGame). Rời đền / chết => tự đóng.
public class UpgradeShop : MonoBehaviour
{
    private static readonly UpgradeType[] Types =
        { UpgradeType.MaxHealth, UpgradeType.PotionCapacity, UpgradeType.Damage, UpgradeType.Cooldown };

    private class Row
    {
        public UpgradeType type;
        public TextMeshProUGUI level;
        public TextMeshProUGUI price;
        public Image buyBackground;
        public Button buy;
    }

    private PlayerController player;
    private GameObject openButton;
    private GameObject panel;
    private TextMeshProUGUI coinsText;
    private Row[] rows;
    private TMP_FontAsset font;
    private float savedTimeScale = 1f;

    public bool IsOpen => panel != null && panel.activeSelf;
    public bool CanOpen => player != null && !player.IsDead && player.Upgrades != null
                           && CheckpointShrine.Nearby != null && CheckpointShrine.Nearby.IsActive;

    public static UpgradeShop Create(RectTransform parent, PlayerController player, TMP_FontAsset font, Sprite buttonSprite)
    {
        var go = new GameObject("UpgradeShop", typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        Stretch(rt);

        var shop = go.AddComponent<UpgradeShop>();
        shop.player = player;
        shop.font = font;

        // nút mở: giữa trên màn (dưới thanh máu boss — đền không nằm trong đấu trường)
        var btnBg = NewImage(rt, "BtnUpgrade", buttonSprite, new Color(0.35f, 0.22f, 0.05f, 0.92f));
        Place(btnBg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(340f, 96f));
        btnBg.gameObject.AddComponent<Button>().onClick.AddListener(shop.Open);
        shop.NewText(btnBg.rectTransform, "UPGRADE", 46f, new Color(1f, 0.86f, 0.35f));
        shop.openButton = btnBg.gameObject;
        shop.openButton.SetActive(false);

        shop.BuildPanel(rt);
        shop.panel.SetActive(false);
        if (player != null && player.Coins != null) player.Coins.Changed += shop.OnCoinsChanged;
        return shop;
    }

    private void BuildPanel(RectTransform root)
    {
        var dim = NewImage(root, "UpgradePanel", null, new Color(0f, 0f, 0f, 0.7f)); // chặn chạm xuống nút cảm ứng
        Stretch(dim.rectTransform);
        panel = dim.gameObject;

        var box = NewImage(dim.rectTransform, "Box", null, new Color(0.12f, 0.1f, 0.09f, 0.97f));
        Place(box.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300f, 820f));

        var title = NewText(box.rectTransform, "SHRINE UPGRADES", 60f, new Color(1f, 0.86f, 0.35f));
        Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1000f, 90f));

        coinsText = NewText(box.rectTransform, "", 48f, new Color(1f, 0.86f, 0.35f));
        Place(coinsText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(800f, 70f));

        rows = new Row[Types.Length];
        for (int i = 0; i < Types.Length; i++) rows[i] = BuildRow(box.rectTransform, Types[i], -260f - i * 125f);

        var close = NewImage(box.rectTransform, "BtnClose", null, new Color(0.45f, 0.12f, 0.1f, 1f));
        Place(close.rectTransform, new Vector2(1f, 1f), new Vector2(-60f, -60f), new Vector2(90f, 90f));
        close.gameObject.AddComponent<Button>().onClick.AddListener(Close);
        NewText(close.rectTransform, "X", 54f, Color.white);
    }

    private Row BuildRow(RectTransform box, UpgradeType type, float y)
    {
        var row = new Row { type = type };
        var bg = NewImage(box, "Row" + type, null, new Color(1f, 1f, 1f, 0.06f));
        Place(bg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(1180f, 110f));

        var name = NewText(bg.rectTransform, Title(type), 44f, Color.white, TextAlignmentOptions.MidlineLeft);
        Place(name.rectTransform, new Vector2(0f, 0.5f), new Vector2(40f, 14f), new Vector2(520f, 60f), pivotX: 0f);
        var effect = NewText(bg.rectTransform, Effect(type), 30f, new Color(0.75f, 0.75f, 0.75f), TextAlignmentOptions.MidlineLeft);
        Place(effect.rectTransform, new Vector2(0f, 0.5f), new Vector2(40f, -28f), new Vector2(520f, 44f), pivotX: 0f);

        row.level = NewText(bg.rectTransform, "", 40f, Color.white);
        Place(row.level.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(140f, 0f), new Vector2(220f, 70f));

        row.buyBackground = NewImage(bg.rectTransform, "BtnBuy", null, Color.white);
        Place(row.buyBackground.rectTransform, new Vector2(1f, 0.5f), new Vector2(-150f, 0f), new Vector2(240f, 84f));
        row.buy = row.buyBackground.gameObject.AddComponent<Button>();
        row.buy.onClick.AddListener(() => Buy(type));
        row.price = NewText(row.buyBackground.rectTransform, "", 40f, Color.white);
        return row;
    }

    public static string Title(UpgradeType t)
    {
        switch (t)
        {
            case UpgradeType.MaxHealth: return "Max Health";
            case UpgradeType.PotionCapacity: return "Potion Pouch";
            case UpgradeType.Damage: return "Damage";
            default: return "Cooldown";
        }
    }

    public static string Effect(UpgradeType t)
    {
        switch (t)
        {
            case UpgradeType.MaxHealth: return $"+{UpgradeTable.HealthPerLevel} HP per level";
            case UpgradeType.PotionCapacity: return "+1 potion slot per level";
            case UpgradeType.Damage: return $"+{Mathf.RoundToInt(UpgradeTable.DamagePerLevel * 100f)}% damage per level";
            default: return $"-{Mathf.RoundToInt(UpgradeTable.CooldownPerLevel * 100f)}% skill cooldown per level";
        }
    }

    private void Update()
    {
        bool can = CanOpen;
        if (IsOpen)
        {
            if (!can) Close();
            else if (Keyboard.current != null && (Keyboard.current.uKey.wasPressedThisFrame || Keyboard.current.escapeKey.wasPressedThisFrame)) Close();
            return;
        }
        if (openButton.activeSelf != can) openButton.SetActive(can);
        if (can && Keyboard.current != null && Keyboard.current.uKey.wasPressedThisFrame) Open();
    }

    public void Open()
    {
        if (IsOpen || !CanOpen) return;
        savedTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        panel.SetActive(true);
        openButton.SetActive(false);
        Refresh();
    }

    public void Close()
    {
        if (!IsOpen) return;
        panel.SetActive(false);
        Time.timeScale = savedTimeScale > 0f ? savedTimeScale : 1f;
    }

    public bool Buy(UpgradeType type)
    {
        if (player == null || player.Upgrades == null) return false;
        bool ok = player.Upgrades.TryBuy(type, player.Coins);
        if (ok) Sfx.Play(SfxId.PickupCoin, player.transform.position);
        Refresh();
        return ok;
    }

    private void OnCoinsChanged(int _) { if (IsOpen) Refresh(); }

    private void Refresh()
    {
        if (player == null || player.Upgrades == null) return;
        int coins = player.Coins.Count;
        coinsText.SetText("Coins: {0}", coins);
        foreach (var row in rows)
        {
            int level = player.Upgrades.Level(row.type);
            int cost = player.Upgrades.NextCost(row.type);
            row.level.SetText("Lv {0}/{1}", level, UpgradeTable.MaxLevel(row.type));
            bool max = cost < 0;
            bool affordable = !max && coins >= cost;
            row.price.text = max ? "MAX" : cost.ToString();
            row.buy.interactable = affordable;
            row.buyBackground.color = max ? new Color(0.3f, 0.3f, 0.3f, 1f)
                : affordable ? new Color(0.2f, 0.5f, 0.15f, 1f) : new Color(0.35f, 0.2f, 0.15f, 1f);
        }
    }

    private void OnDisable() => Close();

    private void OnDestroy()
    {
        Close();
        if (player != null && player.Coins != null) player.Coins.Changed -= OnCoinsChanged;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    private static void Place(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size, float pivotX = 0.5f)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(pivotX, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = position;
    }

    private static Image NewImage(RectTransform parent, string name, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        ((RectTransform)go.transform).SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        if (sprite != null) img.type = Image.Type.Sliced;
        img.color = color;
        return img;
    }

    private TextMeshProUGUI NewText(RectTransform parent, string text, float size, Color color,
                                    TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        var go = new GameObject("Text", typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        Stretch(rt);
        var t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.raycastTarget = false;
        t.alignment = align;
        t.fontStyle = FontStyles.Bold;
        t.fontSize = size;
        t.color = color;
        t.enableWordWrapping = false;
        t.outlineWidth = 0.2f;
        t.outlineColor = Color.black;
        t.text = text;
        return t;
    }
}
