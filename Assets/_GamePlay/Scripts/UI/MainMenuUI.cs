using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Menu chính (scene MainMenu, GS-01): tên game, PLAY (màn mở sau cùng), chọn màn (khoá tới khi qua màn trước),
// cài đặt âm thanh, số xu. Dựng toàn bộ bằng code, không cần Bootstrap / Service.
public class MainMenuUI : MonoBehaviour
{
    [SerializeField] private string gameTitle = "STICK FIGURE";
    [SerializeField] private TMP_FontAsset font;

    private GameObject home, levels, settings;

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
        var root = UiKit.OverlayCanvas("MenuCanvas", 10, transform);
        var bg = UiKit.Image(root, "Background", new Color(0.07f, 0.06f, 0.08f, 1f));
        UiKit.Stretch(bg.rectTransform);

        home = Page(root, "Home");
        var title = UiKit.Text((RectTransform)home.transform, gameTitle, 150f, UiKit.Gold, font);
        UiKit.Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 300f), new Vector2(1800f, 200f));
        var coins = UiKit.Text((RectTransform)home.transform, $"Coins: {SaveGame.GetNumOfItem(ItemType.Coin)}", 44f, UiKit.Gold, font);
        UiKit.Place(coins.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 170f), new Vector2(800f, 70f));
        UiKit.Button((RectTransform)home.transform, "BtnPlay", "PLAY", new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(560f, 140f),
            () => Load(LevelProgress.ContinueScene), font, 72f);
        UiKit.Button((RectTransform)home.transform, "BtnLevels", "LEVELS", new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(560f, 120f),
            () => Show(levels), font);
        UiKit.Button((RectTransform)home.transform, "BtnSettings", "SETTINGS", new Vector2(0.5f, 0.5f), new Vector2(0f, -300f), new Vector2(560f, 120f),
            () => Show(settings), font);

        levels = Page(root, "Levels");
        var lt = UiKit.Text((RectTransform)levels.transform, "SELECT LEVEL", 90f, UiKit.Gold, font);
        UiKit.Place(lt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 330f), new Vector2(1400f, 130f));
        for (int i = 0; i < LevelProgress.Levels.Length; i++)
        {
            string scene = LevelProgress.Levels[i];
            bool open = LevelProgress.IsUnlocked(i);
            float x = (i - (LevelProgress.Levels.Length - 1) * 0.5f) * 420f;
            var b = UiKit.Button((RectTransform)levels.transform, "Btn" + scene, open ? $"LEVEL {i + 1}" : "LOCKED",
                new Vector2(0.5f, 0.5f), new Vector2(x, 60f), new Vector2(360f, 260f), () => Load(scene), font, 60f,
                open ? UiKit.ButtonColor : UiKit.DisabledColor);
            b.interactable = open;
        }
        BackButton(levels);

        settings = Page(root, "Settings");
        var st = UiKit.Text((RectTransform)settings.transform, "SETTINGS", 90f, UiKit.Gold, font);
        UiKit.Place(st.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 330f), new Vector2(1400f, 130f));
        UiKit.AudioToggles((RectTransform)settings.transform, 60f, font);
        BackButton(settings);

        Show(home);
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
    }

    private static void Load(string scene) => LevelBootstrap.LoadScene(scene);
}
