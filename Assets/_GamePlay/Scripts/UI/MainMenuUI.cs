using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Menu chính (scene MainMenu, GS-01): tên game, PLAY (màn mở sau cùng), chọn màn (khoá tới khi qua màn trước),
// cài đặt âm thanh, số xu, trang bị (EQ-06: mặc / cởi bộ đã có). Dựng toàn bộ bằng code, không cần Bootstrap / Service.
public class MainMenuUI : MonoBehaviour
{
    [SerializeField] private string gameTitle = "STICK FIGURE";
    [SerializeField] private TMP_FontAsset font;

    private GameObject home, levels, settings, gear;

    public bool IsBuilt => home != null;

    private void Start()
    {
        Time.timeScale = 1f;
        UiKit.EnsureEventSystem();
        Build();
    }

    public void Build()
    {
        if (IsBuilt) return;
        var skin = UiKit.Skin;
        var canvas = UiKit.OverlayCanvas("MenuCanvas", 10, transform);
        var bg = UiKit.Image(canvas, "Background", new Color(0.07f, 0.06f, 0.08f, 1f));
        UiKit.Stretch(bg.rectTransform);
        if (skin != null && skin.menuBackground != null)
        {
            // phủ kín màn, giữ tỉ lệ ảnh (cắt bớt mép thừa)
            bg.sprite = skin.menuBackground;
            bg.type = Image.Type.Simple;
            bg.color = Color.white;
            var fit = bg.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = skin.menuBackground.rect.width / skin.menuBackground.rect.height;
        }
        // nội dung trong vùng an toàn (notch), nền vẫn phủ cả màn
        var root = (RectTransform)new GameObject("SafeArea", typeof(RectTransform)).transform;
        root.gameObject.layer = canvas.gameObject.layer;
        root.SetParent(canvas, false);
        UiKit.Stretch(root);
        root.gameObject.AddComponent<SafeAreaPanel>();

        home = Page(root, "Home");
        var homeRt = (RectTransform)home.transform;
        if (skin != null && skin.logo != null)
            UiKit.Icon(homeRt, "Logo", skin.logo, new Vector2(0.5f, 0.5f), new Vector2(0f, 305f), new Vector2(700f, 350f));
        else
        {
            var title = UiKit.Text(homeRt, gameTitle, 150f, UiKit.Gold, font);
            UiKit.Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 300f), new Vector2(1800f, 200f));
        }
        if (skin != null && skin.coin != null)
        {
            // xu góc phải trên (logo chiếm chỗ dòng chữ cũ)
            UiKit.Icon(homeRt, "CoinIcon", skin.coin, new Vector2(1f, 1f), new Vector2(-250f, -70f), new Vector2(80f, 80f));
            var coins = UiKit.Text(homeRt, SaveGame.GetNumOfItem(ItemType.Coin).ToString(), 56f, UiKit.Gold, font,
                TextAlignmentOptions.MidlineLeft);
            UiKit.Place(coins.rectTransform, new Vector2(1f, 1f), new Vector2(-195f, -70f), new Vector2(180f, 80f), pivotX: 0f);
        }
        else
        {
            var coins = UiKit.Text(homeRt, $"Coins: {SaveGame.GetNumOfItem(ItemType.Coin)}", 44f, UiKit.Gold, font);
            UiKit.Place(coins.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 170f), new Vector2(800f, 70f));
        }
        UiKit.Button(homeRt, "BtnPlay", "PLAY", new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(560f, 140f),
            () => Load(LevelProgress.ContinueScene), font, 72f);
        UiKit.Button(homeRt, "BtnLevels", "LEVELS", new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(560f, 120f),
            () => Show(levels), font);
        UiKit.Button(homeRt, "BtnSettings", "SETTINGS", new Vector2(0.5f, 0.5f), new Vector2(0f, -300f), new Vector2(560f, 120f),
            () => Show(settings), font);
        // màn hình trang bị (EQ-06): mặc / cởi bộ đã có, mua chỉ ở đền — góc trái trên
        UiKit.Button(homeRt, "BtnGear", "GEAR", new Vector2(0f, 1f), new Vector2(200f, -70f), new Vector2(300f, 110f),
            () => Show(gear), font);

        levels = Page(root, "Levels");
        var lt = UiKit.Text((RectTransform)levels.transform, "SELECT LEVEL", 90f, UiKit.Gold, font);
        UiKit.Place(lt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 330f), new Vector2(1400f, 130f));
        for (int i = 0; i < LevelProgress.Levels.Length; i++)
        {
            string scene = LevelProgress.Levels[i];
            bool open = LevelProgress.IsUnlocked(i);
            Sprite card = skin != null ? skin.LevelCard(i) : null;
            if (card != null) LevelCard((RectTransform)levels.transform, i, scene, open, card, skin);
            else
            {
                float x = (i - (LevelProgress.Levels.Length - 1) * 0.5f) * 420f;
                var b = UiKit.Button((RectTransform)levels.transform, "Btn" + scene, open ? $"LEVEL {i + 1}" : "LOCKED",
                    new Vector2(0.5f, 0.5f), new Vector2(x, 60f), new Vector2(360f, 260f), () => Load(scene), font, 60f,
                    open ? UiKit.ButtonColor : UiKit.DisabledColor);
                b.interactable = open;
            }
        }
        BackButton(levels);
        if (LevelProgress.Levels.Length > 4) // 2 hàng thẻ => nút BACK xuống thấp hơn
            UiKit.Place((RectTransform)levels.transform.Find("BtnBack"), new Vector2(0.5f, 0.5f), new Vector2(0f, -440f), new Vector2(420f, 110f));

        settings = Page(root, "Settings");
        var st = UiKit.Text((RectTransform)settings.transform, "SETTINGS", 90f, UiKit.Gold, font);
        UiKit.Place(st.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 330f), new Vector2(1400f, 130f));
        UiKit.AudioToggles((RectTransform)settings.transform, 60f, font);
        BackButton(settings);

        gear = Page(root, "Gear");
        var gt = UiKit.Text((RectTransform)gear.transform, "EQUIPMENT", 90f, UiKit.Gold, font);
        UiKit.Place(gt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 400f), new Vector2(1400f, 130f));
        GearPanel.Create((RectTransform)gear.transform, font, null, -510f, new Vector2(-80f, -70f));
        BackButton(gear);
        // nút BACK của trang trang bị nằm dưới thẻ
        UiKit.Place((RectTransform)gear.transform.Find("BtnBack"), new Vector2(0.5f, 0.5f), new Vector2(0f, -430f), new Vector2(420f, 110f));

        Show(home);
    }

    // Thẻ màn: ảnh màn trong khung + thanh tên bên dưới; khoá => ảnh tối + thanh ổ khoá, không bấm được.
    private void LevelCard(RectTransform parent, int index, string scene, bool open, Sprite card, UiSkinSO skin)
    {
        // 2 màn: thẻ 440 cách 500; nhiều màn hơn thì thu nhỏ cho vừa ~1800 (màn 16:9 rộng 1920 theo canvas cao 1080);
        // > 4 màn (Act II) => 2 hàng, thẻ nhỏ hơn, thanh tên thấp hơn
        int count = LevelProgress.Levels.Length;
        bool twoRows = count > 4;
        int cols = twoRows ? (count + 1) / 2 : count;
        int col = twoRows ? index % cols : index;
        float spacing = Mathf.Min(500f, 1800f / cols);
        float width = twoRows ? Mathf.Min(spacing - 60f, 320f) : spacing - 60f;
        float x = (col - (cols - 1) * 0.5f) * spacing;
        float y = twoRows ? (index < cols ? 140f : -150f) : 90f;
        float barHeight = twoRows ? 70f : 100f, barGap = twoRows ? 55f : 80f, labelSize = twoRows ? 44f : 56f;
        var size = new Vector2(width, width * card.rect.height / card.rect.width);
        var frame = UiKit.Image(parent, "Frame" + scene, Color.white);
        UiKit.Place(frame.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x, y), size + new Vector2(40f, 40f));
        frame.raycastTarget = false;
        if (skin.panel != null) UiKit.Frame(frame, skin.panel, PauseMenu.PanelThin);
        else frame.color = UiKit.PanelColor;

        var img = UiKit.Image(parent, "Btn" + scene, (open ? Color.white : new Color(0.6f, 0.6f, 0.62f, 1f)) * skin.LevelCardTint(index));
        img.sprite = card;
        img.type = Image.Type.Simple;
        UiKit.Place(img.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x, y), size);
        var b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        b.onClick.AddListener(() => Load(scene));
        b.interactable = open;

        var barPos = new Vector2(x, y - size.y * 0.5f - barGap);
        if (open || skin.buttonLocked == null)
        {
            var bar = UiKit.Image(parent, "Label" + scene, Color.white);
            UiKit.Place(bar.rectTransform, new Vector2(0.5f, 0.5f), barPos, new Vector2(width - 40f, barHeight));
            bar.raycastTarget = false;
            if (skin.button != null) UiKit.Frame(bar, skin.button);
            else bar.color = UiKit.ButtonColor;
            UiKit.Text(bar.rectTransform, open ? $"LEVEL {index + 1}" : "LOCKED", labelSize, UiKit.Gold, font);
        }
        else
        {
            var bar = UiKit.Icon(parent, "Label" + scene, skin.buttonLocked, new Vector2(0.5f, 0.5f), barPos, new Vector2(width - 40f, barHeight));
            bar.name = "Locked" + scene;
        }
    }

    private static GameObject Page(RectTransform root, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = root.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(root, false);
        UiKit.Stretch(rt);
        return go;
    }

    private void BackButton(GameObject page) =>
        UiKit.Button((RectTransform)page.transform, "BtnBack", "BACK", new Vector2(0.5f, 0.5f), new Vector2(0f, -360f), new Vector2(420f, 110f),
            () => Show(home), font);

    public void Show(GameObject page)
    {
        home.SetActive(page == home);
        levels.SetActive(page == levels);
        settings.SetActive(page == settings);
        gear.SetActive(page == gear);
    }

    private static void Load(string scene) => LevelBootstrap.LoadScene(scene);
}
