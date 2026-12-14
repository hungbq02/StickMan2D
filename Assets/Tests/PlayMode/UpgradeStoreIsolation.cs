using NUnit.Framework;

// Mọi PlayMode test dùng kho xu / nâng cấp / tiến độ màn / gợi ý trong bộ nhớ: không đọc nâng cấp đã mua khi chơi thử
// (damage / máu lệch), không ghi xu, màn đã mở, gợi ý đã xem trong test vào save thật.
[SetUpFixture]
public class UpgradeStoreIsolation
{
    private System.Func<IUpgradeStore> previous;
    private System.Func<int> loadUnlocked;
    private System.Action<int> saveUnlocked;
    private System.Func<string, bool> isSeen;
    private System.Action<string> markSeen;
    private string gear;
    private int gearLevel;
    private IGearStore gearStore;

    public static int Unlocked = 1;
    public static readonly System.Collections.Generic.HashSet<string> SeenHints = new System.Collections.Generic.HashSet<string>();

    [OneTimeSetUp]
    public void Isolate()
    {
        previous = PlayerController.UpgradeStoreFactory;
        PlayerController.UpgradeStoreFactory = () => new MemoryUpgradeStore();
        loadUnlocked = LevelProgress.LoadUnlocked;
        saveUnlocked = LevelProgress.SaveUnlocked;
        LevelProgress.LoadUnlocked = () => Unlocked;
        LevelProgress.SaveUnlocked = n => Unlocked = n;
        isSeen = TutorialHints.IsSeen;
        markSeen = TutorialHints.MarkSeen;
        TutorialHints.IsSeen = SeenHints.Contains;
        TutorialHints.MarkSeen = id => SeenHints.Add(id);
        // bộ trang bị đang mặc trên máy (PlayerPrefs) không được làm lệch damage / máu của test khác
        gear = GearSelection.CurrentId;
        gearLevel = GearSelection.Level;
        // kho bộ trang bị trong bộ nhớ: mua / mặc / Void rơi trong test không ghi vào save thật
        gearStore = GearInventory.Store;
        GearInventory.Store = new MemoryGearStore();
        GearSelection.Set("");
        GearSelection.SetLevel(1);
    }

    [OneTimeTearDown]
    public void Restore()
    {
        PlayerController.UpgradeStoreFactory = previous;
        LevelProgress.LoadUnlocked = loadUnlocked;
        LevelProgress.SaveUnlocked = saveUnlocked;
        TutorialHints.IsSeen = isSeen;
        TutorialHints.MarkSeen = markSeen;
        GearInventory.Store = gearStore;
        GearSelection.Set(gear);
        GearSelection.SetLevel(gearLevel);
    }
}
