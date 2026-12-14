using NUnit.Framework;

// Tiến độ màn (GS-01): màn 1 luôn mở, qua màn mở màn kế, không khoá lại, kẹp save hỏng.
public class LevelProgressTests
{
    private System.Func<int> load;
    private System.Action<int> save;
    private int stored;

    [SetUp]
    public void SetUp()
    {
        load = LevelProgress.LoadUnlocked;
        save = LevelProgress.SaveUnlocked;
        stored = 1;
        LevelProgress.LoadUnlocked = () => stored;
        LevelProgress.SaveUnlocked = n => stored = n;
    }

    [TearDown]
    public void TearDown()
    {
        LevelProgress.LoadUnlocked = load;
        LevelProgress.SaveUnlocked = save;
    }

    [Test]
    public void FreshSave_OnlyLevel1Open()
    {
        Assert.AreEqual(1, LevelProgress.Unlocked);
        Assert.IsTrue(LevelProgress.IsUnlocked(0));
        Assert.IsFalse(LevelProgress.IsUnlocked(1));
        Assert.AreEqual("Level1", LevelProgress.ContinueScene);
    }

    [Test]
    public void ClearingLevel_UnlocksNext_NeverRelocks()
    {
        LevelProgress.MarkCleared("Level1");
        Assert.AreEqual(2, stored);
        Assert.AreEqual("Level2", LevelProgress.ContinueScene);
        LevelProgress.MarkCleared("Level1"); // chơi lại màn 1
        Assert.AreEqual(2, LevelProgress.Unlocked, "chơi lại màn cũ không đổi tiến độ");
        LevelProgress.MarkCleared("Level2");
        LevelProgress.MarkCleared("Level3");
        Assert.AreEqual("Level4", LevelProgress.ContinueScene);
        for (int i = 3; i < LevelProgress.Levels.Length; i++) LevelProgress.MarkCleared(LevelProgress.Levels[i]); // tới màn cuối => kẹp
        int last = LevelProgress.Levels.Length;
        Assert.AreEqual(last, LevelProgress.Unlocked);
        LevelProgress.MarkCleared("SampleScene");
        Assert.AreEqual(last, stored, "scene không phải màn chơi => bỏ qua");
    }

    [Test]
    public void CorruptSave_IsClamped()
    {
        stored = 99;
        Assert.AreEqual(LevelProgress.Levels.Length, LevelProgress.Unlocked);
        stored = -3;
        Assert.AreEqual(1, LevelProgress.Unlocked);
        Assert.AreEqual(-1, LevelProgress.IndexOf("MainMenu"));
    }
}
