using System;
using System.Collections.Generic;
using UnityEngine;

// Bảng tra cho LevelBuilder: khoá placement (json) -> prefab, + hình dựng terrain / nền theo theme.
// Asset: Resources/Levels/LevelRegistry.asset (nạp bằng Resources.Load, không cần gán vào scene).
[CreateAssetMenu(fileName = "LevelRegistry", menuName = "StickFigure/Level Registry")]
public class LevelRegistrySO : ScriptableObject
{
    public const string ResourcePath = "Levels/LevelRegistry";

    [Serializable]
    public class Entry
    {
        public string key;
        public GameObject prefab;
        [Tooltip("Dời pivot so với mặt đứng (pivot giữa hình: + nửa chiều cao; CrumblePlatform: - từ đỉnh xuống tâm)")]
        public float yOffset;
    }

    // Theme chỉ đổi bầu trời (draw mode Simple) + tô màu: ground/far/mid của Art/Environment/L2 đang import
    // Mesh Type = Tight nên không tile được trên SpriteRenderer Tiled (muốn dùng thì đổi Full Rect trong Unity).
    [Serializable]
    public class Theme
    {
        public string name;
        public Sprite sky;
        public Color groundTint = Color.white;
        public Color farTint = Color.white;
        public Color midTint = Color.white;
        public Color fill = new Color(0.07f, 0.05f, 0.11f, 1f);
    }

    public Entry[] prefabs = new Entry[0];

    [Header("Terrain")]
    public Sprite ground;      // dải mặt đất (tile ngang)
    public Sprite wall;        // tường (tile dọc)
    public Sprite ladder;
    public Sprite solid;       // ô trắng 1 màu: thân khối, hố
    public Sprite exitGate;
    public Color fill = new Color(0.07f, 0.05f, 0.11f, 1f);
    public Color pit = new Color(0.01f, 0.01f, 0.02f, 1f);

    public Theme[] themes = new Theme[0];

    public Entry Find(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        foreach (var e in prefabs)
            if (e != null && e.key == key) return e;
        return null;
    }

    public bool Has(string key)
    {
        var e = Find(key);
        return e != null && e.prefab != null;
    }

    public Theme FindTheme(string themeName)
    {
        if (string.IsNullOrEmpty(themeName)) return null;
        foreach (var t in themes)
            if (t != null && t.name == themeName) return t;
        return null;
    }

    public IEnumerable<string> Keys()
    {
        foreach (var e in prefabs) if (e != null) yield return e.key;
    }

    public static LevelRegistrySO Load() => Resources.Load<LevelRegistrySO>(ResourcePath);
}
