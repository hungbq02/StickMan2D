using TMPro;
using UnityEngine;
using UnityEngine.UI;

// HUD rơi đồ (PlayerHUD dựng lúc chạy, dưới tên vũ khí): icon xu + số xu (nảy nhẹ khi tăng) và icon bùa sức mạnh
// (chỉ hiện khi đang có bùa; vòng tối lớn dần + số giây còn lại). Nghe Wallet.Changed, bùa đọc mỗi frame (rẻ).
public class LootHUD : MonoBehaviour
{
    private PlayerController player;
    private TextMeshProUGUI coinText;
    private RectTransform coinIcon;
    private GameObject buffRoot;
    private CooldownOverlay buffOverlay;
    private TextMeshProUGUI buffText;
    private int shownBuffSeconds = -1;
    private float punch;

    public static LootHUD Create(RectTransform parent, PlayerController player, Vector2 anchoredPosition, float height,
                                 Sprite coinSprite, Sprite charmSprite, Sprite buffBackground, TMP_FontAsset font)
    {
        var go = new GameObject("LootHUD", typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = new Vector2(height * 7f, height);
        rt.anchoredPosition = anchoredPosition;

        var hud = go.AddComponent<LootHUD>();
        hud.player = player;

        Image coin = NewImage(rt, "CoinIcon", coinSprite, new Vector2(0f, 0f), new Vector2(height, height));
        hud.coinIcon = coin.rectTransform;

        var textGo = new GameObject("CoinText", typeof(RectTransform));
        textGo.layer = go.layer;
        var trt = (RectTransform)textGo.transform;
        trt.SetParent(rt, false);
        trt.anchorMin = trt.anchorMax = new Vector2(0f, 0.5f);
        trt.pivot = new Vector2(0f, 0.5f);
        trt.sizeDelta = new Vector2(height * 3f, height);
        trt.anchoredPosition = new Vector2(height * 1.15f, 0f);
        hud.coinText = textGo.AddComponent<TextMeshProUGUI>();
        if (font != null) hud.coinText.font = font;
        hud.coinText.raycastTarget = false;
        hud.coinText.alignment = TextAlignmentOptions.MidlineLeft;
        hud.coinText.fontStyle = FontStyles.Bold;
        hud.coinText.fontSize = height * 0.7f;
        hud.coinText.color = new Color(1f, 0.86f, 0.35f);
        hud.coinText.enableWordWrapping = false;
        hud.coinText.outlineWidth = 0.25f;
        hud.coinText.outlineColor = Color.black;

        // icon bùa: nền tròn + hình bùa, vòng thời gian phủ lên
        Image buffBg = NewImage(rt, "PowerBuff", buffBackground, new Vector2(height * 3.6f, 0f), new Vector2(height * 1.2f, height * 1.2f));
        buffBg.color = new Color(0.25f, 0.08f, 0.04f, 0.85f);
        hud.buffRoot = buffBg.gameObject;
        NewImage(buffBg.rectTransform, "Icon", charmSprite, Vector2.zero, new Vector2(height * 0.95f, height * 0.95f), centered: true);
        hud.buffOverlay = CooldownOverlay.Create(buffBg.rectTransform, true, 1f, new Color(0f, 0f, 0f, 0.55f));
        hud.buffOverlay.transform.SetAsLastSibling();
        // số giây còn lại bên phải icon (không đè lên hình bùa)
        var secGo = new GameObject("Seconds", typeof(RectTransform));
        secGo.layer = go.layer;
        var srt = (RectTransform)secGo.transform;
        srt.SetParent(buffBg.rectTransform, false);
        srt.anchorMin = srt.anchorMax = new Vector2(1f, 0.5f);
        srt.pivot = new Vector2(0f, 0.5f);
        srt.sizeDelta = new Vector2(height * 1.6f, height);
        srt.anchoredPosition = new Vector2(height * 0.15f, 0f);
        hud.buffText = secGo.AddComponent<TextMeshProUGUI>();
        if (font != null) hud.buffText.font = font;
        hud.buffText.raycastTarget = false;
        hud.buffText.alignment = TextAlignmentOptions.MidlineLeft;
        hud.buffText.fontStyle = FontStyles.Bold;
        hud.buffText.fontSize = height * 0.55f;
        hud.buffText.color = new Color(1f, 0.55f, 0.3f);
        hud.buffText.enableWordWrapping = false;
        hud.buffText.outlineWidth = 0.25f;
        hud.buffText.outlineColor = Color.black;
        hud.buffRoot.SetActive(false);

        if (player != null) player.Coins.Changed += hud.HandleCoins;
        hud.coinText.SetText("{0}", player != null ? player.Coins.Count : 0);
        return hud;
    }

    private static Image NewImage(RectTransform parent, string name, Sprite sprite, Vector2 pos, Vector2 size, bool centered = false)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = centered ? new Vector2(0.5f, 0.5f) : new Vector2(0f, 0.5f);
        rt.pivot = centered ? new Vector2(0.5f, 0.5f) : new Vector2(0f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
        return img;
    }

    private void OnDestroy()
    {
        if (player != null) player.Coins.Changed -= HandleCoins;
    }

    private void HandleCoins(int count)
    {
        coinText.SetText("{0}", count);
        punch = 1f;
    }

    private void Update()
    {
        if (punch > 0f)
        {
            punch = Mathf.Max(0f, punch - Time.unscaledDeltaTime * 6f);
            coinIcon.localScale = Vector3.one * (1f + 0.3f * punch);
        }
        if (player == null) return;
        float now = Time.time;
        bool active = player.Power.IsActive(now);
        if (buffRoot.activeSelf != active) buffRoot.SetActive(active);
        if (!active) return;
        // vòng tối lớn dần khi bùa sắp hết; remaining 0 => overlay không vẽ số (số ở buffText)
        buffOverlay.Set(Mathf.Max(0.001f, 1f - player.Power.RemainingFraction(now)), 0f);
        int sec = Mathf.CeilToInt(player.Power.Remaining(now));
        if (sec != shownBuffSeconds)
        {
            shownBuffSeconds = sec;
            buffText.SetText("x{0:1} {1}s", player.Power.Multiplier(now), sec);
        }
    }
}
