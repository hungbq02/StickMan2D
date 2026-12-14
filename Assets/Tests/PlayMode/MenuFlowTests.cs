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

    private static string SpriteOf(Component root, string name)
    {
        foreach (var img in root.GetComponentsInChildren<UnityEngine.UI.Image>(true))
            if (img.name == name) return img.sprite != null ? img.sprite.name : "(null)";
        return "(missing " + name + ")";
    }

    [UnityTest]
    public IEnumerator Menus_UseUiSkinArt_NotPlainSquares()
    {
        UpgradeStoreIsolation.Unlocked = 1;
        LogAssert.ignoreFailingMessages = true;
        yield return SceneManager.LoadSceneAsync(LevelProgress.MenuScene, LoadSceneMode.Single);
        yield return null;
        LogAssert.ignoreFailingMessages = false;
        var menu = Object.FindObjectOfType<MainMenuUI>();
        Assert.AreEqual("menu_bg", SpriteOf(menu, "Background"));
        Assert.AreEqual("logo", SpriteOf(menu, "Logo"));
        Assert.AreEqual("ui_button", SpriteOf(menu, "BtnPlay"));
        Assert.AreEqual("card_level1", SpriteOf(menu, "BtnLevel1"));
        Assert.AreEqual("card_level2", SpriteOf(menu, "BtnLevel2"));
        Assert.AreEqual("card_level2", SpriteOf(menu, "BtnLevel3"), "màn 3 dùng lại ảnh màn 2 (tô màu)");
        Assert.AreEqual("card_level1", SpriteOf(menu, "BtnLevel4"), "màn 4 dùng lại ảnh màn 1 (tô màu)");
        Assert.AreEqual("ui_btn_locked", SpriteOf(menu, "LockedLevel4"));
        Assert.AreEqual("ui_btn_locked", SpriteOf(menu, "LockedLevel2"), "màn khoá => thanh ổ khoá");

        yield return LoadSample();
        var hud = Object.FindObjectOfType<PlayerHUD>();
        var pause = Object.FindObjectOfType<PauseMenu>(true);
        Assert.AreEqual("icon_pause", SpriteOf(pause, "BtnPause"));
        Assert.AreEqual("ui_panel", SpriteOf(pause, "Box"));
        Assert.AreEqual("icon_play", SpriteOf(pause.transform.Find("PausePanel/Box/BtnResume"), "Icon"));
        Assert.AreEqual("ui_panel", SpriteOf(Object.FindObjectOfType<UpgradeShop>(true), "Box"));
        Assert.AreEqual("icon_up_maxhp", SpriteOf(Object.FindObjectOfType<UpgradeShop>(true).transform.Find("UpgradePanel/Box/TabUpgrades/RowMaxHealth"), "Icon"));
        Assert.AreEqual("ui_tooltip", SpriteOf(hud, "TutorialHint"));
        Assert.AreEqual("ui_combo_badge", SpriteOf(hud, "Badge"));
        Assert.AreEqual("icon_coin", SpriteOf(Object.FindObjectOfType<LootHUD>(true), "CoinIcon"));
    }
}
