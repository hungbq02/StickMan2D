using Kore.Utils.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

// Dựng màn lúc chạy: scene nào có Resources/Levels/<tên scene>.json thì tạo LevelBuilder (Level1, Level2).
// SampleScene không có json => không đụng tới (PlayMode test dùng SampleScene).
// sceneLoaded chạy sau Awake/OnEnable, trước Start của object trong scene => kịp tắt nội dung cũ, dời player / camera
// trước khi CameraFollow / ParallaxLayer / BossEncounter chạy Start.
public static class LevelBootstrap
{
    public const string LevelResourceFolder = "Levels/";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        LootTable.CoinMultiplier = 1f; // scene không có json (menu, SampleScene) = xu gốc
        var json = Resources.Load<TextAsset>(LevelResourceFolder + scene.name);
        if (json == null) return;
        var layout = LevelLayout.Parse(json.text);
        if (layout == null)
        {
            Debug.LogError($"[LevelBootstrap] không đọc được {LevelResourceFolder}{scene.name}.json");
            return;
        }
        LootTable.CoinMultiplier = layout.CoinMultiplier;
        var registry = LevelRegistrySO.Load();
        if (registry == null)
        {
            Debug.LogError($"[LevelBootstrap] thiếu Resources/{LevelRegistrySO.ResourcePath}.asset");
            return;
        }
        var go = new GameObject("LevelBuilder");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<LevelBuilder>().Build(layout, registry);
    }

    // Nạp màn kế. Bootstrap của scene cũ bị huỷ nhưng Service vẫn giữ tham chiếu => Bootstrap scene mới thấy
    // Service.IsSet<Bootstrap>() và tự huỷ. Gỡ đăng ký trước để Bootstrap scene mới đăng ký lại.
    public static void LoadScene(string sceneName)
    {
        Time.timeScale = 1f;
        Service.Unset<Bootstrap>();
        Service.Unset<PrefabRegistrySO>();
        SceneManager.LoadScene(sceneName);
    }
}
