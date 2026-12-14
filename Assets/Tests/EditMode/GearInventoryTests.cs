using NUnit.Framework;
using UnityEngine;

// EQ-05: giành bộ — Iron bán ở đền 30 xu, Ember 80 xu sau khi qua Level2, Void chỉ trao khi hạ boss cuối; lưu sở hữu + bộ đang mặc.
public class GearInventoryTests
{
    private IGearStore savedStore;
    private System.Func<int> savedLoadUnlocked;
    private string savedGear;
    private MemoryGearStore store;
    private int unlocked;

    [SetUp]
    public void SetUp()
    {
        savedGear = GearSelection.CurrentId;
        savedStore = GearInventory.Store;
        savedLoadUnlocked = LevelProgress.LoadUnlocked;
        store = new MemoryGearStore();
        GearInventory.Store = store;
        unlocked = 1;
        LevelProgress.LoadUnlocked = () => unlocked;
        GearSelection.Set("");
    }

    [TearDown]
    public void TearDown()
    {
        GearInventory.Store = savedStore;
        LevelProgress.LoadUnlocked = savedLoadUnlocked;
        GearSelection.Set(savedGear);
    }

    [Test]
    public void NewSave_NothingOwned_IronForSale_EmberAndVoidLocked()
    {
        Assert.IsFalse(GearInventory.Owns("iron"));
        Assert.AreEqual(GearOfferState.ForSale, GearInventory.State("iron"));
        Assert.AreEqual(GearOfferState.Locked, GearInventory.State("ember"));
        Assert.AreEqual(GearOfferState.Locked, GearInventory.State("void"));
        Assert.AreEqual(30, GearInventory.Price("iron"));
        Assert.AreEqual(80, GearInventory.Price("ember"));
        Assert.AreEqual(-1, GearInventory.Price("void"), "Void không bán");
    }

    [Test]
    public void Ember_ForSale_AfterClearingLevel2()
    {
        unlocked = 2;
        Assert.AreEqual(GearOfferState.Locked, GearInventory.State("ember"));
        unlocked = 3;
        Assert.AreEqual(GearOfferState.ForSale, GearInventory.State("ember"));
    }

    [Test]
    public void Buy_Iron_NeedsThirtyCoins_ThenOwnedAndEquipped()
    {
        var wallet = new Wallet(29);
        Assert.IsFalse(GearInventory.TryBuy("iron", wallet));
        Assert.AreEqual(29, wallet.Count);
        Assert.IsFalse(GearInventory.Owns("iron"));

        wallet.Add(1);
        Assert.IsTrue(GearInventory.TryBuy("iron", wallet));
        Assert.AreEqual(0, wallet.Count);
        Assert.IsTrue(GearInventory.Owns("iron"));
        Assert.AreEqual(GearOfferState.Owned, GearInventory.State("iron"));
        Assert.AreEqual("iron", GearSelection.CurrentId, "mua xong tự mặc");
        Assert.AreEqual(1, store.Equipped, "bộ đang mặc được lưu");
    }

    [Test]
    public void Buy_Owned_DoesNotCharge()
    {
        var wallet = new Wallet(100);
        Assert.IsTrue(GearInventory.TryBuy("iron", wallet));
        Assert.IsFalse(GearInventory.TryBuy("iron", wallet));
        Assert.AreEqual(70, wallet.Count);
    }

    [Test]
    public void Buy_LockedEmber_Fails_EvenWithCoins()
    {
        var wallet = new Wallet(500);
        Assert.IsFalse(GearInventory.TryBuy("ember", wallet));
        Assert.AreEqual(500, wallet.Count);
        unlocked = 3;
        Assert.IsTrue(GearInventory.TryBuy("ember", wallet));
        Assert.AreEqual(420, wallet.Count);
    }

    [Test]
    public void Buy_Void_AlwaysFails()
    {
        unlocked = 4;
        var wallet = new Wallet(9999);
        Assert.IsFalse(GearInventory.TryBuy("void", wallet));
        Assert.IsFalse(GearInventory.TryBuy("nope", wallet));
        Assert.AreEqual(9999, wallet.Count);
    }

    [Test]
    public void Equip_RequiresOwnership_AndPersists()
    {
        Assert.IsFalse(GearInventory.Equip("ember"));
        Assert.AreEqual("", GearSelection.CurrentId);
        GearInventory.Grant("ember");
        Assert.IsTrue(GearInventory.Equip("ember"));
        Assert.AreEqual("ember", GearSelection.CurrentId);
        Assert.AreEqual(2, store.Equipped);
        Assert.IsTrue(GearInventory.Equip(""), "cởi đồ luôn được");
        Assert.AreEqual("", GearSelection.CurrentId);
        Assert.AreEqual(0, store.Equipped);
    }

    [Test]
    public void Grant_Twice_SecondFalse()
    {
        Assert.IsTrue(GearInventory.Grant("void"));
        Assert.IsFalse(GearInventory.Grant("void"));
        Assert.IsTrue(GearInventory.Owns("void"));
        Assert.AreEqual(GearOfferState.Owned, GearInventory.State("void"));
        Assert.IsFalse(GearInventory.Grant("nope"));
    }

    [Test]
    public void Load_EquippedButNotOwned_IsNone()
    {
        store.Equipped = 3; // void, chưa sở hữu
        Assert.AreEqual("", GearInventory.LoadEquippedId());
        store.Owned = 1 << 2;
        Assert.AreEqual("void", GearInventory.LoadEquippedId());
        store.Equipped = 99;
        Assert.AreEqual("", GearInventory.LoadEquippedId(), "số lạ => không đồ");
    }

    [Test]
    public void Load_LegacyPrefsKey_KeptOnlyIfOwned_AndDeleted()
    {
        string old = PlayerPrefs.GetString(GearInventory.LegacyKey, null);
        try
        {
            PlayerPrefs.SetString(GearInventory.LegacyKey, "ember");
            Assert.AreEqual("", GearInventory.LoadEquippedId(), "save cũ chưa sở hữu => không đồ");
            Assert.IsFalse(PlayerPrefs.HasKey(GearInventory.LegacyKey), "đọc xong xoá key cũ");

            GearInventory.Grant("ember");
            PlayerPrefs.SetString(GearInventory.LegacyKey, "ember");
            Assert.AreEqual("ember", GearInventory.LoadEquippedId());
            Assert.AreEqual(2, store.Equipped, "chuyển sang save mới");
        }
        finally
        {
            if (old != null) PlayerPrefs.SetString(GearInventory.LegacyKey, old);
            else PlayerPrefs.DeleteKey(GearInventory.LegacyKey);
        }
    }

    [Test]
    public void Set_DoesNotPersist_CheatBypassesOwnership()
    {
        GearSelection.Set("void");
        Assert.AreEqual("void", GearSelection.CurrentId, "cheat mặc được bộ chưa có");
        Assert.AreEqual(0, store.Equipped, "cheat không ghi save");
        Assert.AreEqual(0, store.Owned);
    }

    [Test]
    public void Reload_ReadsEquippedFromStore()
    {
        GearInventory.Grant("iron");
        store.Equipped = 1;
        GearSelection.Reload();
        Assert.AreEqual("iron", GearSelection.CurrentId);
    }

    [Test]
    public void UnlockHint_DescribesHowToGet()
    {
        Assert.AreEqual("CLEAR LV2", GearInventory.UnlockHint("ember"));
        Assert.AreEqual("FINAL BOSS", GearInventory.UnlockHint("void"));
    }
}
