using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Dựng UI bằng code (menu chính, tạm dừng, cửa hàng nâng cấp): ảnh, chữ, nút, đặt vị trí. Không cần prefab.
public static class UiKit
{
    public static readonly Color Gold = new Color(1f, 0.86f, 0.35f);
    public static readonly Color PanelColor = new Color(0.12f, 0.1f, 0.09f, 0.97f);
    public static readonly Color ButtonColor = new Color(0.35f, 0.22f, 0.05f, 0.95f);
    public static readonly Color DisabledColor = new Color(0.3f, 0.3f, 0.3f, 0.9f);

    public const string SkinResourcePath = "UI/UiSkin";
    private static UiSkinSO skin;
    private static bool skinLoaded;

    /// <summary>Bộ hình UI (AS-11) ở Resources/UI/UiSkin; null => UI màu trơn như cũ.</summary>
    public static UiSkinSO Skin
    {
        get
        {
            if (!skinLoaded)
            {
                skin = Resources.Load<UiSkinSO>(SkinResourcePath);
                skinLoaded = true;
            }
            return skin;
        }
    }

    public static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    public static void Place(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size, float pivotX = 0.5f)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(pivotX, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = position;
    }

    public static Image Image(RectTransform parent, string name, Color color, Sprite sprite = null)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        ((RectTransform)go.transform).SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        if (sprite != null) img.type = UnityEngine.UI.Image.Type.Sliced;
        img.color = color;
        return img;
    }

    /// <summary>Khung 9-slice: viền co theo chiều cao rect (sprite cao H px vẽ vừa chiều cao) — gọi sau khi đặt cỡ.
    /// thin > 1 => viền mỏng hơn (bảng lớn).</summary>
    public static void Frame(Image img, Sprite sprite, float thin = 1f)
    {
        if (img == null || sprite == null) return;
        img.sprite = sprite;
        img.type = UnityEngine.UI.Image.Type.Sliced;
        float h = img.rectTransform.rect.height;
        if (h <= 0f) h = img.rectTransform.sizeDelta.y;
        img.pixelsPerUnitMultiplier = (h > 0f ? sprite.rect.height / h : 1f) * thin;
    }

    /// <summary>Icon giữ tỉ lệ, không nhận chạm.</summary>
    public static Image Icon(RectTransform parent, string name, Sprite sprite, Vector2 anchor, Vector2 position, Vector2 size)
    {
        var img = Image(parent, name, Color.white);
        img.sprite = sprite;
        img.type = UnityEngine.UI.Image.Type.Simple;
        img.preserveAspect = true;
        img.raycastTarget = false;
        Place(img.rectTransform, anchor, position, size);
        return img;
    }

    /// <summary>Icon bên trái nút chữ, nhãn lùi sang phải chừa chỗ icon. sprite null => không làm gì.</summary>
    public static Image AddIcon(Button button, Sprite sprite)
    {
        if (button == null || sprite == null) return null;
        var rt = (RectTransform)button.transform;
        float s = rt.sizeDelta.y * 0.72f;
        var icon = Icon(rt, "Icon", sprite, new Vector2(0f, 0.5f), new Vector2(rt.sizeDelta.y * 0.2f + s * 0.5f, 0f), new Vector2(s, s));
        var label = LabelOf(button);
        if (label != null) label.rectTransform.offsetMin = new Vector2(rt.sizeDelta.y * 0.2f + s, 0f);
        return icon;
    }

    /// <summary>Chữ phủ kín cha (đặt lại bằng Place nếu cần).</summary>
    public static TextMeshProUGUI Text(RectTransform parent, string text, float size, Color color, TMP_FontAsset font = null,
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

    /// <summary>Nút chỉ có icon (icon AS-11 có sẵn nền); sprite null => nút chữ `fallbackLabel` như cũ.</summary>
    public static Button IconButton(RectTransform parent, string name, Sprite icon, string fallbackLabel, Vector2 anchor, Vector2 position,
                                    Vector2 size, Action onClick, TMP_FontAsset font = null, float fontSize = 48f, Color? fallbackColor = null)
    {
        if (icon == null) return Button(parent, name, fallbackLabel, anchor, position, size, onClick, font, fontSize, fallbackColor);
        var img = Image(parent, name, Color.white);
        img.sprite = icon;
        img.type = UnityEngine.UI.Image.Type.Simple;
        img.preserveAspect = true;
        Place(img.rectTransform, anchor, position, size);
        var button = img.gameObject.AddComponent<Button>();
        button.targetGraphic = img;
        if (onClick != null) button.onClick.AddListener(() => onClick());
        return button;
    }

    /// <summary>Nút chữ: nền màu + nhãn; onClick chạy cả khi timeScale = 0 (EventSystem dùng thời gian thật).</summary>
    public static Button Button(RectTransform parent, string name, string label, Vector2 anchor, Vector2 position, Vector2 size,
                                Action onClick, TMP_FontAsset font = null, float fontSize = 48f, Color? color = null)
    {
        var frame = Skin != null ? Skin.button : null;
        var bg = Image(parent, name, color ?? (frame != null ? Color.white : ButtonColor));
        Place(bg.rectTransform, anchor, position, size);
        var button = bg.gameObject.AddComponent<Button>();
        button.targetGraphic = bg;
        if (frame != null)
        {
            Frame(bg, frame);
            UiPressedSprite.Attach(bg, Skin.buttonPressed);
        }
        if (onClick != null) button.onClick.AddListener(() => onClick());
        Text(bg.rectTransform, label, fontSize, Gold, font);
        return button;
    }

    public static TextMeshProUGUI LabelOf(Button button) => button.GetComponentInChildren<TextMeshProUGUI>(true);

    /// <summary>Canvas phủ màn riêng (menu / tạm dừng) — tham chiếu 1920×1080 khớp chiều cao như LevelMessageUI.</summary>
    public static RectTransform OverlayCanvas(string name, int sortingOrder, Transform parent = null)
    {
        var go = new GameObject(name, typeof(RectTransform));
        if (parent != null) go.transform.SetParent(parent, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        go.AddComponent<GraphicRaycaster>();
        return (RectTransform)go.transform;
    }

    /// <summary>3 nút bật / tắt Nhạc + Âm thanh (AudioService) + Rung (Haptics), lưu PlayerPrefs, xếp dọc quanh `y`.</summary>
    public static void AudioToggles(RectTransform parent, float y, TMP_FontAsset font)
    {
        Button music = null, sfx = null, vibe = null;
        Image musicIcon = null, sfxIcon = null, vibeIcon = null;
        void Refresh()
        {
            bool musicOn = AudioService.MusicVolume > 0.001f, sfxOn = AudioService.SfxVolume > 0.001f;
            LabelOf(music).text = musicOn ? "MUSIC: ON" : "MUSIC: OFF";
            LabelOf(sfx).text = sfxOn ? "SOUND: ON" : "SOUND: OFF";
            LabelOf(vibe).text = Haptics.Enabled ? "VIBRATION: ON" : "VIBRATION: OFF";
            if (musicIcon != null) musicIcon.sprite = musicOn ? Skin.musicOn : Skin.musicOff;
            if (sfxIcon != null) sfxIcon.sprite = sfxOn ? Skin.soundOn : Skin.soundOff;
            if (vibeIcon != null) vibeIcon.color = Haptics.Enabled ? Color.white : new Color(1f, 1f, 1f, 0.35f); // chưa có icon rung tắt
        }
        music = Button(parent, "BtnMusic", "", new Vector2(0.5f, 0.5f), new Vector2(0f, y + 120f), new Vector2(520f, 100f), () =>
        {
            AudioService.MusicVolume = AudioService.MusicVolume > 0.001f ? 0f : DefaultMusicVolume;
            Refresh();
        }, font);
        sfx = Button(parent, "BtnSound", "", new Vector2(0.5f, 0.5f), new Vector2(0f, y), new Vector2(520f, 100f), () =>
        {
            AudioService.SfxVolume = AudioService.SfxVolume > 0.001f ? 0f : 1f;
            Refresh();
        }, font);
        vibe = Button(parent, "BtnVibration", "", new Vector2(0.5f, 0.5f), new Vector2(0f, y - 120f), new Vector2(520f, 100f), () =>
        {
            Haptics.Enabled = !Haptics.Enabled;
            if (Haptics.Enabled) Haptics.Pulse(40);
            Refresh();
        }, font);
        if (Skin != null)
        {
            if (Skin.musicOn != null && Skin.musicOff != null) musicIcon = AddIcon(music, Skin.musicOn);
            if (Skin.soundOn != null && Skin.soundOff != null) sfxIcon = AddIcon(sfx, Skin.soundOn);
            vibeIcon = AddIcon(vibe, Skin.vibration);
        }
        Refresh();
    }

    public const float DefaultMusicVolume = 0.7f;

    /// <summary>EventSystem cho scene không có sẵn (menu chính dựng bằng code).</summary>
    public static void EnsureEventSystem()
    {
        if (UnityEngine.EventSystems.EventSystem.current != null ||
            UnityEngine.Object.FindObjectOfType<UnityEngine.EventSystems.EventSystem>() != null) return;
        new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem),
            typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
    }
}
