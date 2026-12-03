using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Dòng chữ lớn giữa màn (tên màn lúc vào, "LEVEL COMPLETE", "VICTORY"). Tự dựng Canvas lúc chạy, không cần prefab.
// Chạy theo thời gian thật (không bị chậm khi boss chết làm chậm thời gian).
public class LevelMessageUI : MonoBehaviour
{
    private TextMeshProUGUI title;
    private TextMeshProUGUI subtitle;
    private CanvasGroup group;
    private Coroutine routine;

    public static LevelMessageUI Create(Transform parent)
    {
        var go = new GameObject("LevelMessageUI", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        var ui = go.AddComponent<LevelMessageUI>();
        ui.group = go.AddComponent<CanvasGroup>();
        ui.group.alpha = 0f;
        ui.group.blocksRaycasts = false;
        ui.group.interactable = false;
        ui.title = ui.MakeText("Title", 96f, new Vector2(0f, 160f));
        ui.subtitle = ui.MakeText("Subtitle", 48f, new Vector2(0f, 70f));
        return ui;
    }

    private TextMeshProUGUI MakeText(string objName, float size, Vector2 pos)
    {
        var go = new GameObject(objName, typeof(RectTransform));
        go.transform.SetParent(transform, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(1600f, size * 1.4f);
        rt.anchoredPosition = pos;
        var text = go.AddComponent<TextMeshProUGUI>();
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = size;
        text.fontStyle = FontStyles.Bold;
        text.color = Color.white;
        text.outlineWidth = 0.2f;
        text.outlineColor = new Color32(0, 0, 0, 255);
        text.raycastTarget = false;
        return text;
    }

    // hold <= 0 => giữ tới khi gọi Show khác
    public void Show(string main, string sub, float hold)
    {
        title.text = main ?? "";
        subtitle.text = sub ?? "";
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(Run(hold));
    }

    private IEnumerator Run(float hold)
    {
        const float fade = 0.35f;
        for (float t = 0f; t < fade; t += Time.unscaledDeltaTime)
        {
            group.alpha = t / fade;
            yield return null;
        }
        group.alpha = 1f;
        if (hold <= 0f) yield break;
        yield return new WaitForSecondsRealtime(hold);
        for (float t = 0f; t < fade; t += Time.unscaledDeltaTime)
        {
            group.alpha = 1f - t / fade;
            yield return null;
        }
        group.alpha = 0f;
        routine = null;
    }
}
