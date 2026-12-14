using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Cửa hàng nâng cấp ở đền checkpoint (UP-01, PlayerHUD dựng lúc chạy): đứng ở đền đã thắp => hiện nút "UPGRADE";
// bấm (PC: phím U) => bảng phủ tối, dừng game (timeScale 0), 4 dòng nâng cấp (tên, hiệu ứng, cấp, giá / MAX).
// Mua = PlayerUpgrades.TryBuy (trừ xu trong Wallet, lưu SaveGame). Rời đền / chết => tự đóng.
// Tab GEAR (EQ-05): 3 dòng bộ trang bị — mua (GearInventory.TryBuy, tự mặc) / EQUIP / REMOVE / khoá kèm cách mở.
public class UpgradeShop : MonoBehaviour
{
    private static readonly UpgradeType[] Types =
        { UpgradeType.MaxHealth, UpgradeType.PotionCapacity, UpgradeType.Damage, UpgradeType.Cooldown };

    private class Row
    {
        public UpgradeType type;
        public string gearId; // dòng bộ trang bị (tab GEAR, EQ-05); null = dòng nâng cấp
        public TextMeshProUGUI level;
        public TextMeshProUGUI price;
        public Image buyBackground;
        public Image priceCoin;
        public Button buy;
    }

    private PlayerController player;
    private GameObject openButton;
    private GameObject panel;
    private TextMeshProUGUI coinsText;
    private bool coinsIcon; // có icon xu => chỉ hiện số
    private Row[] rows;
    private Row[] gearRows;
    private GameObject upgradeTab, gearTab;
    private Image upgradeTabButton, gearTabButton;
    private TMP_FontAsset font;
    private float savedTimeScale = 1f;

    public bool IsOpen => panel != null && panel.activeSelf;
    public bool GearTabShown => gearTab != null && gearTab.activeSelf;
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
        var skin = UiKit.Skin;
        if (buttonSprite == null && skin != null) buttonSprite = skin.button;
        var btnBg = UiKit.Image(rt, "BtnUpgrade", buttonSprite != null && skin != null && buttonSprite == skin.button
            ? Color.white : new Color(0.35f, 0.22f, 0.05f, 0.92f), buttonSprite);
        UiKit.Place(btnBg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(340f, 96f));
        if (buttonSprite != null) UiKit.Frame(btnBg, buttonSprite);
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

        var skin = UiKit.Skin;
        var box = UiKit.Image(dim.rectTransform, "Box", new Color(0.12f, 0.1f, 0.09f, 0.97f));
        UiKit.Place(box.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300f, 760f));
        if (skin != null && skin.panel != null) { UiKit.Frame(box, skin.panel, PauseMenu.PanelThin); box.color = Color.white; }

        var title = UiKit.Text(box.rectTransform, "SHRINE UPGRADES", 60f, new Color(1f, 0.86f, 0.35f), font);
        UiKit.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1000f, 90f));

        coinsText = UiKit.Text(box.rectTransform, "", 48f, new Color(1f, 0.86f, 0.35f), font);
        UiKit.Place(coinsText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(800f, 70f));
        if (skin != null && skin.coin != null)
        {
            // icon xu + số (căn trái sau icon)
            UiKit.Icon(box.rectTransform, "CoinIcon", skin.coin, new Vector2(0.5f, 1f), new Vector2(-40f, -150f), new Vector2(70f, 70f));
            UiKit.Place(coinsText.rectTransform, new Vector2(0.5f, 1f), new Vector2(10f, -150f), new Vector2(400f, 70f), pivotX: 0f);
            coinsText.alignment = TextAlignmentOptions.MidlineLeft;
            coinsIcon = true;
        }

        // 2 tab: nâng cấp / bộ trang bị (EQ-05), nút tab góc trái trên cạnh số xu
        upgradeTab = Container(box.rectTransform, "TabUpgrades");
        gearTab = Container(box.rectTransform, "TabGear");
        upgradeTabButton = UiKit.Button(box.rectTransform, "BtnTabUpgrades", "UPGRADES", new Vector2(0f, 1f), new Vector2(190f, -150f),
            new Vector2(260f, 80f), () => ShowTab(false), font, 34f).GetComponent<Image>();
        gearTabButton = UiKit.Button(box.rectTransform, "BtnTabGear", "GEAR", new Vector2(0f, 1f), new Vector2(440f, -150f),
            new Vector2(200f, 80f), () => ShowTab(true), font, 34f).GetComponent<Image>();

        rows = new Row[Types.Length];
        for (int i = 0; i < Types.Length; i++) rows[i] = BuildRow((RectTransform)upgradeTab.transform, Types[i], -260f - i * 125f);
        gearRows = new Row[GearInventory.Offers.Length];
        for (int i = 0; i < gearRows.Length; i++)
            gearRows[i] = BuildGearRow((RectTransform)gearTab.transform, GearInventory.Offers[i].id, -260f - i * 125f);
        ShowTab(false);

        var close = UiKit.Image(box.rectTransform, "BtnClose", new Color(0.45f, 0.12f, 0.1f, 1f));
        UiKit.Place(close.rectTransform, new Vector2(1f, 1f), new Vector2(-75f, -75f), new Vector2(90f, 90f));
        if (skin != null && skin.buttonRound != null)
        {
            close.sprite = skin.buttonRound;
            close.type = Image.Type.Simple;
            close.preserveAspect = true;
            close.color = Color.white;
        }
        close.gameObject.AddComponent<Button>().onClick.AddListener(Close);
        UiKit.Text(close.rectTransform, "X", 54f, Color.white, font);
    }

    private static GameObject Container(RectTransform box, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = box.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(box, false);
        UiKit.Stretch(rt);
        return go;
    }

    private Row BuildRow(RectTransform box, UpgradeType type, float y)
    {
        var skin = UiKit.Skin;
        var row = BuildRowCore(box, "Row" + type, skin != null ? skin.UpgradeIcon(type) : null, Title(type), Effect(type), y,
            () => Buy(type));
        row.type = type;
        return row;
    }

    // Dòng bộ trang bị: tên bộ + chỉ số cấp 1; nút = giá / EQUIP / REMOVE / cách mở khoá
    private Row BuildGearRow(RectTransform box, string id, float y)
    {
        GearLibrary library = GearLibrary.Load();
        GearSet set = library != null ? library.Find(id) : null;
        string title = (set != null ? set.displayName : id.ToUpperInvariant()) + " SET";
        var row = BuildRowCore(box, "Gear_" + id, null, title, GearSelection.StatsText(id, 1), y, () => GearAction(id));
        row.gearId = id;
        return row;
    }

    private Row BuildRowCore(RectTransform box, string name, Sprite icon, string titleText, string effectText, float y,
                             UnityEngine.Events.UnityAction onClick)
    {
        var row = new Row();
        var skin = UiKit.Skin;
        var bg = UiKit.Image(box, name, new Color(1f, 1f, 1f, 0.06f));
        UiKit.Place(bg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(1180f, 110f));

        // icon đầu dòng (có icon => chữ lùi sang phải)
        float textX = 40f;
        if (icon != null)
        {
            UiKit.Icon(bg.rectTransform, "Icon", icon, new Vector2(0f, 0.5f), new Vector2(60f, 0f), new Vector2(92f, 92f));
            textX = 125f;
        }
        var title = UiKit.Text(bg.rectTransform, titleText, 44f, Color.white, font, TextAlignmentOptions.MidlineLeft);
        UiKit.Place(title.rectTransform, new Vector2(0f, 0.5f), new Vector2(textX, 14f), new Vector2(520f, 60f), pivotX: 0f);
        var effect = UiKit.Text(bg.rectTransform, effectText, 30f, new Color(0.75f, 0.75f, 0.75f), font, TextAlignmentOptions.MidlineLeft);
        UiKit.Place(effect.rectTransform, new Vector2(0f, 0.5f), new Vector2(textX, -28f), new Vector2(520f, 44f), pivotX: 0f);

        row.level = UiKit.Text(bg.rectTransform, "", 40f, Color.white, font);
        UiKit.Place(row.level.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(140f, 0f), new Vector2(220f, 70f));

        row.buyBackground = UiKit.Image(bg.rectTransform, "BtnBuy", Color.white);
        UiKit.Place(row.buyBackground.rectTransform, new Vector2(1f, 0.5f), new Vector2(-150f, 0f), new Vector2(240f, 84f));
        row.buy = row.buyBackground.gameObject.AddComponent<Button>();
        row.buy.onClick.AddListener(onClick);
        row.price = UiKit.Text(row.buyBackground.rectTransform, "", 40f, Color.white, font);
        if (skin != null && skin.button != null)
        {
            row.buy.targetGraphic = row.buyBackground;
            UiKit.Frame(row.buyBackground, skin.button);
            UiPressedSprite.Attach(row.buyBackground, skin.buttonPressed);
            if (skin.coin != null)
            {
                // giá = icon xu + số; MAX => ẩn icon
                row.priceCoin = UiKit.Icon(row.buyBackground.rectTransform, "Coin", skin.coin, new Vector2(0f, 0.5f), new Vector2(58f, 0f),
                    new Vector2(54f, 54f));
                row.price.rectTransform.offsetMin = new Vector2(80f, 0f);
            }
        }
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

    public void ShowTab(bool gear)
    {
        upgradeTab.SetActive(!gear);
        gearTab.SetActive(gear);
        // tab đang chọn sáng, tab kia mờ
        upgradeTabButton.color = gear ? new Color(0.55f, 0.55f, 0.55f, 1f) : Color.white;
        gearTabButton.color = gear ? Color.white : new Color(0.55f, 0.55f, 0.55f, 1f);
        if (IsOpen) Refresh();
    }

    /// <summary>Bấm nút dòng bộ: đang bán => mua (tự mặc); đã có => mặc; đang mặc => cởi. true = có thay đổi.</summary>
    public bool GearAction(string id)
    {
        if (player == null) return false;
        bool ok;
        switch (GearInventory.State(id))
        {
            case GearOfferState.ForSale:
                ok = GearInventory.TryBuy(id, player.Coins);
                if (ok) Sfx.Play(SfxId.PickupCoin, player.transform.position);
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
        if (coinsIcon) coinsText.SetText("{0}", coins);
        else coinsText.SetText("Coins: {0}", coins);
        foreach (var row in rows)
        {
            int level = player.Upgrades.Level(row.type);
            int cost = player.Upgrades.NextCost(row.type);
            row.level.SetText("Lv {0}/{1}", level, UpgradeTable.MaxLevel(row.type));
            bool max = cost < 0;
            bool affordable = !max && coins >= cost;
            row.price.text = max ? "MAX" : cost.ToString();
            row.buy.interactable = affordable;
            if (row.buyBackground.sprite != null)
            {
                // khung AS-11: đủ xu = sáng, thiếu xu = giá đỏ, MAX = khung mờ không icon xu
                row.buyBackground.color = max ? new Color(0.55f, 0.55f, 0.55f, 1f) : Color.white;
                row.price.color = max ? new Color(0.8f, 0.8f, 0.8f) : affordable ? UiKit.Gold : new Color(1f, 0.45f, 0.35f);
                if (row.priceCoin != null)
                {
                    row.priceCoin.gameObject.SetActive(!max);
                    row.price.rectTransform.offsetMin = new Vector2(max ? 0f : 80f, 0f);
                }
            }
            else
                row.buyBackground.color = max ? new Color(0.3f, 0.3f, 0.3f, 1f)
                    : affordable ? new Color(0.2f, 0.5f, 0.15f, 1f) : new Color(0.35f, 0.2f, 0.15f, 1f);
        }
        foreach (var row in gearRows) RefreshGear(row, coins);
    }

    private void RefreshGear(Row row, int coins)
    {
        GearOfferState state = GearInventory.State(row.gearId);
        bool worn = state == GearOfferState.Owned && GearSelection.CurrentId == row.gearId;
        int price = GearInventory.Price(row.gearId);
        bool sale = state == GearOfferState.ForSale;
        bool affordable = sale && coins >= price;
        row.level.fontSize = 32f;
        row.level.text = worn ? "EQUIPPED" : state == GearOfferState.Owned ? "OWNED" : "";
        row.price.fontSize = sale ? 40f : 32f;
        row.price.text = sale ? price.ToString() : state == GearOfferState.Owned ? (worn ? "REMOVE" : "EQUIP")
            : GearInventory.UnlockHint(row.gearId);
        row.buy.interactable = state == GearOfferState.Owned || affordable;
        bool locked = state == GearOfferState.Locked;
        if (row.priceCoin != null) row.priceCoin.gameObject.SetActive(sale);
        if (row.priceCoin != null) row.price.rectTransform.offsetMin = new Vector2(sale ? 80f : 0f, 0f);
        if (row.buyBackground.sprite != null)
        {
            row.buyBackground.color = locked ? new Color(0.55f, 0.55f, 0.55f, 1f) : Color.white;
            row.price.color = locked ? new Color(0.8f, 0.8f, 0.8f) : !sale || affordable ? UiKit.Gold : new Color(1f, 0.45f, 0.35f);
        }
        else
            row.buyBackground.color = locked ? new Color(0.3f, 0.3f, 0.3f, 1f)
                : !sale || affordable ? new Color(0.2f, 0.5f, 0.15f, 1f) : new Color(0.35f, 0.2f, 0.15f, 1f);
    }

    private void OnDisable() => Close();

    private void OnDestroy()
    {
        Close();
        if (player != null && player.Coins != null) player.Coins.Changed -= OnCoinsChanged;
    }
}
