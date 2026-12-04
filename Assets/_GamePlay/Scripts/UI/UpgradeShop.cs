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
        UiKit.Stretch(rt);

        var shop = go.AddComponent<UpgradeShop>();
        shop.player = player;
        shop.font = font;

        // nút mở: giữa trên màn (dưới thanh máu boss — đền không nằm trong đấu trường)
        var btnBg = UiKit.Image(rt, "BtnUpgrade", new Color(0.35f, 0.22f, 0.05f, 0.92f), buttonSprite);
        UiKit.Place(btnBg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(340f, 96f));
        btnBg.gameObject.AddComponent<Button>().onClick.AddListener(shop.Open);
        UiKit.Text(btnBg.rectTransform, "UPGRADE", 46f, new Color(1f, 0.86f, 0.35f), font);
        shop.openButton = btnBg.gameObject;
        shop.openButton.SetActive(false);

        shop.BuildPanel(rt);
        shop.panel.SetActive(false);
        if (player != null && player.Coins != null) player.Coins.Changed += shop.OnCoinsChanged;
        return shop;
    }

    private void BuildPanel(RectTransform root)
    {
        var dim = UiKit.Image(root, "UpgradePanel", new Color(0f, 0f, 0f, 0.7f)); // chặn chạm xuống nút cảm ứng
        UiKit.Stretch(dim.rectTransform);
        panel = dim.gameObject;

        var box = UiKit.Image(dim.rectTransform, "Box", new Color(0.12f, 0.1f, 0.09f, 0.97f));
        UiKit.Place(box.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300f, 760f));

        var title = UiKit.Text(box.rectTransform, "SHRINE UPGRADES", 60f, new Color(1f, 0.86f, 0.35f), font);
        UiKit.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1000f, 90f));

        coinsText = UiKit.Text(box.rectTransform, "", 48f, new Color(1f, 0.86f, 0.35f), font);
        UiKit.Place(coinsText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(800f, 70f));

        rows = new Row[Types.Length];
        for (int i = 0; i < Types.Length; i++) rows[i] = BuildRow(box.rectTransform, Types[i], -260f - i * 125f);

        var close = UiKit.Image(box.rectTransform, "BtnClose", new Color(0.45f, 0.12f, 0.1f, 1f));
        UiKit.Place(close.rectTransform, new Vector2(1f, 1f), new Vector2(-60f, -60f), new Vector2(90f, 90f));
        close.gameObject.AddComponent<Button>().onClick.AddListener(Close);
        UiKit.Text(close.rectTransform, "X", 54f, Color.white, font);
    }

    private Row BuildRow(RectTransform box, UpgradeType type, float y)
    {
        var row = new Row { type = type };
        var bg = UiKit.Image(box, "Row" + type, new Color(1f, 1f, 1f, 0.06f));
        UiKit.Place(bg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(1180f, 110f));

        var name = UiKit.Text(bg.rectTransform, Title(type), 44f, Color.white, font, TextAlignmentOptions.MidlineLeft);
        UiKit.Place(name.rectTransform, new Vector2(0f, 0.5f), new Vector2(40f, 14f), new Vector2(520f, 60f), pivotX: 0f);
        var effect = UiKit.Text(bg.rectTransform, Effect(type), 30f, new Color(0.75f, 0.75f, 0.75f), font, TextAlignmentOptions.MidlineLeft);
        UiKit.Place(effect.rectTransform, new Vector2(0f, 0.5f), new Vector2(40f, -28f), new Vector2(520f, 44f), pivotX: 0f);

        row.level = UiKit.Text(bg.rectTransform, "", 40f, Color.white, font);
        UiKit.Place(row.level.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(140f, 0f), new Vector2(220f, 70f));

        row.buyBackground = UiKit.Image(bg.rectTransform, "BtnBuy", Color.white);
        UiKit.Place(row.buyBackground.rectTransform, new Vector2(1f, 0.5f), new Vector2(-150f, 0f), new Vector2(240f, 84f));
        row.buy = row.buyBackground.gameObject.AddComponent<Button>();
        row.buy.onClick.AddListener(() => Buy(type));
        row.price = UiKit.Text(row.buyBackground.rectTransform, "", 40f, Color.white, font);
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
            else if (Keyboard.current != null && Keyboard.current.uKey.wasPressedThisFrame) Close();
            return;
        }
        if (openButton.activeSelf != can) openButton.SetActive(can);
        if (can && Keyboard.current != null && Keyboard.current.uKey.wasPressedThisFrame) Open();
    }

    public void Open()
    {
        if (IsOpen || !CanOpen || Time.timeScale <= 0f) return; // đang tạm dừng => không mở chồng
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
}
