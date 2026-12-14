# EQ-05 Giành bộ trang bị — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:executing-plans. Steps use checkbox (`- [ ]`).

**Goal:** Bộ trang bị phải giành được: Iron mua ở đền 30 xu, Ember 80 xu sau khi qua Level2, Void rơi khi hạ boss màn cuối lần đầu; sở hữu + bộ đang mặc lưu SaveGame.

**Architecture:** `GearInventory` (static, thuần logic, store thay được như `LevelProgress`) giữ bitmask sở hữu + bộ đang mặc trong `IGearStore` (`SaveGameGearStore` dùng `SaveNumber.GearOwned/GearEquipped` mới ở cuối enum). `GearSelection` chuyển sang giữ bộ đang mặc trong bộ nhớ (nạp lười từ `GearInventory` lần đầu); `GearSelection.Set` = không ghi save (cheat F4 / test), `GearInventory.Equip` = kiểm sở hữu + ghi save. Cửa hàng đền thêm tab GEAR (3 dòng). `LevelBuilder` nghe `Health.OnDeath` của boss khi `layout.finalLevel` => `GearInventory.Grant("void")` + thông báo.

**Tech Stack:** Unity 2022.3, C#, NUnit (EditMode + PlayMode batchmode).

**Spec:** `docs/superpowers/specs/2026-12-14-gear-progression-design.md` (mục EQ-05 + "Chi tiết đã chốt").

## Global Constraints
- Giá: Iron 30, Ember 80; Ember mở bán khi `LevelProgress.Unlocked >= 3`; Void không bán, chỉ `Grant` ở `Health.OnDeath` boss màn `finalLevel` (không dùng `BossEncounter.Ended`).
- `SaveNumber` chỉ thêm ở cuối: `GearOwned` (bit 0 iron, 1 ember, 2 void), `GearEquipped` (0 = không, 1..3 = iron/ember/void).
- Save cũ: PlayerPrefs `gear.set` => mặc lại chỉ khi đã sở hữu, xoá key sau khi đọc.
- Cheat F4 / nút GEAR bản test mở hết bộ, KHÔNG ghi save.
- Mua xong => tự mặc (ghi save). Test PlayMode dùng store bộ nhớ (`UpgradeStoreIsolation`).

## Review Focus
- Bộ đang mặc trong save nhưng không sở hữu (save sửa tay / bit lệch) => về không đồ — test `Load_EquippedButNotOwned_IsNone`.
- Mua lại bộ đã có => không trừ xu — test `Buy_Owned_DoesNotCharge`.
- Boss màn không phải màn cuối chết => không trao Void — test PlayMode `NonFinalBoss_DoesNotGrantVoid`.
- Hạ boss cuối lần 2 => không thông báo lại — test `Grant_Twice_SecondFalse`.
- Cheat đổi bộ không lọt vào save — test `Set_DoesNotPersist`.

---

### Task 1: GearInventory + store + GearSelection trong bộ nhớ
**Files:** Create `Assets/_GamePlay/Scripts/Player/Gear/GearInventory.cs`; Modify `GearSelection.cs`, `Framework/SaveGame.cs` (enum cuối); Test `Assets/Tests/EditMode/GearInventoryTests.cs`.
**Produces:** `interface IGearStore { int Owned {get;set;} int Equipped {get;set;} }`, `MemoryGearStore`, `SaveGameGearStore`; `GearInventory`: `IGearStore Store {get;set;}`, `GearOffer[] Offers` (`id, price, bit`), `enum GearOfferState { Locked, ForSale, Owned }`, `State(id)`, `Owns(id)`, `TryBuy(id, Wallet)`, `Grant(id) -> bool`, `Equip(id) -> bool`, `LoadEquippedId() -> string`, `UnlockHint(id)`; `GearSelection.Reload()`.
- [ ] Test RED: nothing owned / Iron ForSale / Ember Locked < 3, ForSale ≥ 3 / Void Locked; Buy 29 fail, 30 ok + equipped + coins 0; Buy owned no charge; Buy ember locked fail; Buy void fail; Equip unowned fail; Grant twice; Load equipped-not-owned => ""; legacy key migration; `Set` does not write store.
- [ ] Implement, run EditMode => pass.

### Task 2: Tab GEAR ở đền + trao Void ở boss cuối
**Files:** Modify `Scripts/UI/UpgradeShop.cs`, `Scripts/LevelFlow/LevelBuilder.cs`, `Assets/Tests/PlayMode/UpgradeStoreIsolation.cs`; Test `Assets/Tests/PlayMode/GearUnlockPlayTests.cs`.
- [ ] `UpgradeShop`: 2 tab UPGRADES / GEAR; `BuyGear(id)` / `EquipGear(id)` (public, test gọi); dòng gear: giá / EQUIP / EQUIPPED / khoá ("CLEAR LV2", "FINAL BOSS").
- [ ] `LevelBuilder.Build`: `finalLevel && Encounter != null` => `Boss.Health.OnDeath += GrantFinalReward` => `Grant("void")` true thì `message.Show("VOID SET", "Equip it at a shrine", 3f)`.
- [ ] Isolation: `GearInventory.Store = new MemoryGearStore()` + khôi phục.
- [ ] PlayMode: `Shop_GearTab_BuyIron_EquipsAndAddsHealth`, `FinalBoss_Death_GrantsVoid_Once` (Level4), `NonFinalBoss_DoesNotGrantVoid` (Level2).
- [ ] Chạy EditMode + PlayMode, BACKLOG (EQ-05 + Cần play-test), CLAUDE.md, commit `EQ-05 ...`, push, APK.
