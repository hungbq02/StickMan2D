using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Dựng scene MainMenu (camera + MainMenuUI; UI tự dựng lúc chạy) và đặt nó đứng đầu Build Settings.
// Menu Tools/Levels/Build Main Menu Scene; batchmode: -executeMethod MainMenuSceneBuilder.Build
public static class MainMenuSceneBuilder
{
    public const string ScenePath = "Assets/Scenes/MainMenu.unity";

    [MenuItem("Tools/Levels/Build Main Menu Scene")]
    public static void Build()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        cam.tag = "MainCamera";
        var c = cam.GetComponent<Camera>();
        c.orthographic = true;
        c.clearFlags = CameraClearFlags.SolidColor;
        c.backgroundColor = new Color(0.07f, 0.06f, 0.08f, 1f);
        cam.transform.position = new Vector3(0f, 0f, -10f);
        new GameObject("MainMenu", typeof(MainMenuUI));
        EditorSceneManager.SaveScene(scene, ScenePath);

        var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
        scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
        AssetDatabase.SaveAssets();
        Debug.Log($"[MainMenuSceneBuilder] saved {ScenePath}, build scenes: {string.Join(", ", scenes.Select(s => s.path))}");
    }
}
