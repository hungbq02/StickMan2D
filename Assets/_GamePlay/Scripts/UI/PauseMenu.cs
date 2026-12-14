using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Tạm dừng (GS-01, PlayerHUD dựng lúc chạy): nút "II" góc phải trên (PC: Esc) => dừng game, bảng RESUME / RESTART /
// âm thanh / MAIN MENU. Không mở khi game đã dừng vì việc khác (cửa hàng nâng cấp).
public class PauseMenu : MonoBehaviour
{
    private GameObject pauseButton;
    private GameObject panel;
    private TMP_FontAsset font;
    private float savedTimeScale = 1f;

    public const float PanelThin = 2.5f; // viền bảng ui_panel mỏng lại cho chữ tiêu đề không đè

    public bool IsOpen => panel != null && panel.activeSelf;

    public static PauseMenu Create(RectTransform parent, TMP_FontAsset font)
    {
        var go = new GameObject("PauseMenu", typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        UiKit.Stretch(rt);
        var menu = go.AddComponent<PauseMenu>();
        menu.font = font;

        var skin = UiKit.Skin;
        var btn = UiKit.IconButton(rt, "BtnPause", skin != null ? skin.pause : null, "II", new Vector2(1f, 1f), new Vector2(-90f, -80f),
            new Vector2(120f, 120f), menu.Open, font, 56f, new Color(0f, 0f, 0f, 0.45f));
        menu.pauseButton = btn.gameObject;

        var dim = UiKit.Image(rt, "PausePanel", new Color(0f, 0f, 0f, 0.7f)); // chặn chạm xuống nút cảm ứng
        UiKit.Stretch(dim.rectTransform);
        menu.panel = dim.gameObject;
        var box = UiKit.Image(dim.rectTransform, "Box", UiKit.PanelColor);
        UiKit.Place(box.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(800f, 960f));
        if (skin != null && skin.panel != null) { UiKit.Frame(box, skin.panel, PanelThin); box.color = Color.white; }
        var b = box.rectTransform;
        var title = UiKit.Text(b, "PAUSED", 80f, UiKit.Gold, font);
        UiKit.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(700f, 100f));
        var resume = UiKit.Button(b, "BtnResume", "RESUME", new Vector2(0.5f, 0.5f), new Vector2(0f, 300f), new Vector2(520f, 110f), menu.Close, font);
        var restart = UiKit.Button(b, "BtnRestart", "RESTART", new Vector2(0.5f, 0.5f), new Vector2(0f, 180f), new Vector2(520f, 110f), Restart, font);
        UiKit.AudioToggles(b, -60f, font); // 3 nút cách 120, không chồng lên RESTART
        var toMenu = UiKit.Button(b, "BtnMenu", "MAIN MENU", new Vector2(0.5f, 0.5f), new Vector2(0f, -340f), new Vector2(520f, 110f), ToMenu, font);
        if (skin != null)
        {
            UiKit.AddIcon(resume, skin.play);
            UiKit.AddIcon(restart, skin.restart);
            UiKit.AddIcon(toMenu, skin.home);
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // bản test: đổi bộ trang bị + cấp (EQ-02 / EQ-04) trên điện thoại — chưa có cửa hàng / kho đồ (EQ-05 / EQ-06)
        UnityEngine.UI.Button gearButton = null;
        gearButton = UiKit.Button(dim.rectTransform, "BtnGear", "GEAR: " + GearSelection.Describe(), new Vector2(0f, 1f),
            new Vector2(340f, -80f), new Vector2(620f, 100f),
            () => { GearSelection.Cycle(); UiKit.LabelOf(gearButton).text = "GEAR: " + GearSelection.Describe(); }, font, 30f);
        UiKit.Button(dim.rectTransform, "BtnGearLevel", "LV+", new Vector2(0f, 1f), new Vector2(740f, -80f), new Vector2(150f, 100f),
            () => { GearSelection.SetLevel(GearSelection.Level % GearBonus.MaxLevel + 1); UiKit.LabelOf(gearButton).text = "GEAR: " + GearSelection.Describe(); }, font, 36f);
#endif
        menu.panel.SetActive(false);
        return menu;
    }

    private void Update()
    {
        if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
        if (IsOpen) Close();
        else Open();
    }

    public void Open()
    {
        if (IsOpen || Time.timeScale <= 0f) return; // đang dừng vì cửa hàng
        savedTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        panel.SetActive(true);
        pauseButton.SetActive(false);
    }

    public void Close()
    {
        if (!IsOpen) return;
        panel.SetActive(false);
        pauseButton.SetActive(true);
        Time.timeScale = savedTimeScale > 0f ? savedTimeScale : 1f;
    }

    private static void Restart() => LevelBootstrap.LoadScene(SceneManager.GetActiveScene().name);

    public static void ToMenu()
    {
        if (Application.CanStreamedLevelBeLoaded(LevelProgress.MenuScene)) LevelBootstrap.LoadScene(LevelProgress.MenuScene);
        else Restart();
    }

    private void OnDisable() => Close();
}
