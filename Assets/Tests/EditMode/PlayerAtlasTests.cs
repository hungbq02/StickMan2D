#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.U2D;

// PF-01: mọi sprite player (Animator + bộ hình cung / đi bộ + mũi tên) phải nằm trong atlas PlayerSprites
// (Tools/ArtPipeline/player_atlas.py sinh) và có Mesh Type = Tight — Full Rect đóng gói cả canvas 512 => atlas vô dụng.
public class PlayerAtlasTests
{
    private const string AtlasPath = "Assets/_GamePlay/Art/Player/PlayerSprites.spriteatlas";

    private static readonly string[] Sources =
    {
        "Assets/_GamePlay/Anim/AnimatorPlayer.controller",
        "Assets/_GamePlay/Data/BowPoseSet.asset",
        "Assets/_GamePlay/Data/WalkBodySet.asset",
        "Assets/_GamePlay/Data/MeleeWalkSet.asset",
        "Assets/_GamePlay/Prefabs/Arrow.prefab",
    };

    private static List<string> PlayerSpritePaths()
    {
        var paths = new HashSet<string>();
        foreach (string src in Sources)
            foreach (string dep in AssetDatabase.GetDependencies(src, true))
                if (dep.EndsWith(".png") && AssetDatabase.LoadAssetAtPath<Sprite>(dep) != null) paths.Add(dep);
        Assert.Greater(paths.Count, 300, "quét được quá ít sprite player — đường dẫn nguồn sai?");
        return paths.OrderBy(p => p).ToList();
    }

    [Test]
    public void EveryPlayerSprite_IsTightAndPackedInPlayerAtlas()
    {
        var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(AtlasPath);
        Assert.IsNotNull(atlas, "thiếu " + AtlasPath + " (chạy Tools/ArtPipeline/player_atlas.py)");
        SpriteAtlasUtility.PackAtlases(new[] { atlas }, EditorUserBuildSettings.activeBuildTarget, false);

        var notTight = new List<string>();
        var notPacked = new List<string>();
        var sources = new HashSet<Texture2D>();
        foreach (string path in PlayerSpritePaths())
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            if (settings.spriteMeshType != SpriteMeshType.Tight) notTight.Add(path);
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (!atlas.CanBindTo(sprite)) notPacked.Add(path);
            sources.Add(AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        }
        Assert.IsEmpty(notTight, "sprite player chưa Tight (chạy lại player_atlas.py): " + string.Join(", ", notTight));
        Assert.IsEmpty(notPacked, "sprite player ngoài atlas (thêm thư mục vào FOLDERS của player_atlas.py): " + string.Join(", ", notPacked));
        LogMemory(atlas, sources);
    }

    // Số đo (không assert): texture nguồn rời vs trang atlas. Bộ nhớ trong Editor theo format của build target đang chọn.
    private static void LogMemory(SpriteAtlas atlas, HashSet<Texture2D> sources)
    {
        long srcBytes = sources.Sum(t => Profiler.GetRuntimeMemorySizeLong(t));
        long srcPixels = sources.Sum(t => (long)t.width * t.height);
        Texture2D[] pages = PreviewTextures(atlas);
        long pageBytes = pages.Sum(t => Profiler.GetRuntimeMemorySizeLong(t));
        long pagePixels = pages.Sum(t => (long)t.width * t.height);
        string fmt = sources.Count > 0 ? sources.First().format.ToString() : "-";
        string pfmt = pages.Length > 0 ? pages[0].format.ToString() : "-";
        string msg = $"[PF-01] nguồn: {sources.Count} texture {fmt}, {srcPixels / 1048576f:F1} Mpx, Profiler {srcBytes / 1048576f:F1} MB" +
                     $" | atlas: {pages.Length} trang {string.Join(",", pages.Select(t => t.width + "x" + t.height))} {pfmt}," +
                     $" {pagePixels / 1048576f:F1} Mpx, Profiler {pageBytes / 1048576f:F1} MB (ASTC 4x4 = 1 B/px)";
        Debug.Log(msg);
        TestContext.Out.WriteLine(msg);
    }

    // SpriteAtlasExtensions.GetPreviewTextures là internal (trang atlas đã pack trong Editor)
    private static Texture2D[] PreviewTextures(SpriteAtlas atlas)
    {
        MethodInfo m = typeof(SpriteAtlasExtensions).GetMethod("GetPreviewTextures", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        if (m != null && m.Invoke(null, new object[] { atlas }) is Texture2D[] pages) return pages;
        var clones = new Sprite[atlas.spriteCount];
        atlas.GetSprites(clones);
        Texture2D[] fromClones = clones.Where(s => s != null).Select(s => s.texture).Distinct().ToArray();
        foreach (Sprite s in clones) if (s != null) Object.DestroyImmediate(s);
        return fromClones;
    }
}
#endif
