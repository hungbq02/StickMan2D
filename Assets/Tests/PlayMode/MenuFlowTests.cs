using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// Menu chính / tạm dừng / gợi ý lần đầu (GS-01, TU-01).
public class MenuFlowTests
{
    [TearDown]
    public void TearDown() => Time.timeScale = 1f;

    private static IEnumerator LoadSample()
    {
        LogAssert.ignoreFailingMessages = true;
        yield return SceneManager.LoadSceneAsync("SampleScene", LoadSceneMode.Single);
        yield return null;
        LogAssert.ignoreFailingMessages = false;
        foreach (var e in Object.FindObjectsOfType<EnemyController>()) e.gameObject.SetActive(false);
    }

    [UnityTest]
    public IEnumerator Pause_StopsTime_ResumeRestores_NotOverShop()
    {
        yield return LoadSample();
        var pause = Object.FindObjectOfType<PauseMenu>(true);
        Assert.IsNotNull(pause, "PlayerHUD dựng PauseMenu");
        pause.Open();
        Assert.IsTrue(pause.IsOpen);
        Assert.AreEqual(0f, Time.timeScale);
        pause.Close();
        Assert.IsFalse(pause.IsOpen);
        Assert.AreEqual(1f, Time.timeScale);

        Time.timeScale = 0f; // vd cửa hàng đang mở
        pause.Open();
        Assert.IsFalse(pause.IsOpen, "không mở chồng khi game đã dừng");
        Time.timeScale = 1f;
    }

    [UnityTest]
    public IEnumerator TutorialHint_ShowsOnce_WhenBowEquipped()
    {
        UpgradeStoreIsolation.SeenHints.Clear();
        yield return LoadSample();
        var hints = Object.FindObjectOfType<TutorialHints>(true);
        Assert.IsNotNull(hints, "PlayerHUD dựng TutorialHints");
        var player = Object.FindObjectOfType<PlayerController>();
        player.WeaponManager.SetWeaponType(WeaponType.Bow);
        yield return null;
        yield return null;
        StringAssert.Contains("BOW", hints.Current ?? "", "gợi ý cung hiện");
        Assert.IsTrue(UpgradeStoreIsolation.SeenHints.Contains("bow"), "đánh dấu đã xem");

        yield return LoadSample(); // vào lại màn: không hiện lại
        hints = Object.FindObjectOfType<TutorialHints>(true);
        Object.FindObjectOfType<PlayerController>().WeaponManager.SetWeaponType(WeaponType.Bow);
        yield return null;
        yield return null;
        Assert.IsFalse((hints.Current ?? "").Contains("BOW"), "gợi ý chỉ hiện 1 lần");
    }

    [UnityTest]
    public IEnumerator MainMenu_Builds_LevelButtonsFollowProgress()
    {
        UpgradeStoreIsolation.Unlocked = 1;
        LogAssert.ignoreFailingMessages = true;
        yield return SceneManager.LoadSceneAsync(LevelProgress.MenuScene, LoadSceneMode.Single);
        yield return null;
        LogAssert.ignoreFailingMessages = false;
        var menu = Object.FindObjectOfType<MainMenuUI>();
        Assert.IsNotNull(menu);
        Assert.IsTrue(menu.IsBuilt);
        UnityEngine.UI.Button level1 = null, level2 = null; // trang LEVELS dựng sẵn nhưng đang ẩn
        foreach (var b in menu.GetComponentsInChildren<UnityEngine.UI.Button>(true))
        {
            if (b.name == "BtnLevel1") level1 = b;
            if (b.name == "BtnLevel2") level2 = b;
        }
        Assert.IsNotNull(level1);
        Assert.IsNotNull(level2);
        Assert.IsTrue(level1.interactable, "màn 1 luôn mở");
        Assert.IsFalse(level2.interactable, "màn 2 khoá khi chưa qua màn 1");
    }
}
