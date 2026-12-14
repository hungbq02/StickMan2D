using System;

// Tiến độ màn (GS-01): danh sách màn theo thứ tự, màn đã mở (lưu SaveGame). Màn 1 luôn mở; qua màn N => mở N+1.
public static class LevelProgress
{
    public const string MenuScene = "MainMenu";
    public static readonly string[] Levels = { "Level1", "Level2", "Level3", "Level4", "Level5", "Level6", "Level7", "Level8" };
    private const string UnlockedKey = "level.unlocked";

    // Lưu trữ (test thay bằng biến bộ nhớ)
    public static Func<int> LoadUnlocked = () => SaveGame.GetNumber(UnlockedKey, 1);
    public static Action<int> SaveUnlocked = n => SaveGame.SetNumber(UnlockedKey, n);

    /// <summary>Số màn đã mở (1..Levels.Length).</summary>
    public static int Unlocked => Math.Max(1, Math.Min(Levels.Length, LoadUnlocked()));

    /// <summary>Vị trí màn trong danh sách (0..), -1 nếu không phải màn chơi.</summary>
    public static int IndexOf(string scene) => Array.IndexOf(Levels, scene);

    public static bool IsUnlocked(int index) => index >= 0 && index < Unlocked;

    /// <summary>Màn "Tiếp tục" = màn mở sau cùng.</summary>
    public static string ContinueScene => Levels[Unlocked - 1];

    /// <summary>Qua màn => mở màn kế (không bao giờ khoá lại).</summary>
    public static void MarkCleared(string scene)
    {
        int i = IndexOf(scene);
        if (i < 0) return;
        int next = Math.Min(Levels.Length, i + 2);
        if (next > Unlocked) SaveUnlocked(next);
    }
}
