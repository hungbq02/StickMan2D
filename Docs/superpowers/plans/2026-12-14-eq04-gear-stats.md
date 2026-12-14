# EQ-04 Chỉ số + hiệu ứng bộ trang bị — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Mặc Iron / Ember / Void làm player mạnh lên theo lối chơi riêng (cấp 1..5, EQ-04 mặc định cấp 1, cheat đổi cấp).

**Architecture:** Số liệu ở ScriptableObject `GearStats` (Resources, chỉnh tay); toán thuần ở `GearBonus` (struct, test EditMode). Player áp bonus ở 4 điểm có sẵn: `ModifyDamage`, `ApplyHealthUpgrade`, chỗ tạo `AttackData` (crit + Burn), và hook mới `IDamageModifier` trong `Damageable.TakeDamage` (giảm damage nhận). Hút máu nghe `Damageable.AnyDamaged` (đổi tham số thứ 3 thành máu thật bị trừ).

**Tech Stack:** Unity 2022.3.62f2, C#, NUnit (EditMode `Assets/Tests/EditMode`, PlayMode `Assets/Tests/PlayMode`).

**Spec:** `docs/superpowers/specs/2026-12-14-gear-progression-design.md` (mục Chỉ số bộ + Chi tiết đã chốt + Đã sửa theo review)

## Global Constraints
- Damage / máu dùng `int` mọi nơi; comment tiếng Việt, identifier tiếng Anh.
- Không sửa tay `GearLibrary.asset` (gear.py ghi đè) — chỉ số KHÔNG nằm trong `GearLibrary`.
- Trần: giảm damage nhận ≤ 40%, tỉ lệ Burn ≤ 40%, tỉ lệ chí mạng ≤ 85%.
- Iron cấp 1: +30 máu, giảm 15%; mỗi cấp 2..5: +10 máu, +3%. Đòn ≤ 5% máu tối đa không vào `HurtState`.
- Ember cấp 1: +15% damage, Burn 20% / 3s; mỗi cấp: +4% damage, +5% Burn.
- Void cấp 1: +10% chí mạng, +0.2 hệ số chí mạng, hút 5%; mỗi cấp: +2% chí mạng, +0.1 hệ số, +1% hút máu. Hệ số chí mạng của đòn = max(hệ số vũ khí, 1.5) + bonus.
- Giảm damage: `Mathf.RoundToInt`, tối thiểu 1, chạy SAU blockers (Shield / Parry). Hút máu: theo máu thật bị trừ, chỉ mục tiêu `Team.Enemy`, cộng dồn phần lẻ, không hồi khi player chết, Burn tick không tính.
- Đổi bộ: giữ máu hiện tại kẹp ≤ max mới, không tự hồi; đầu màn / hồi sinh máu đầy = base + UP-01 + bộ.
- Mỗi task xong: `refresh` / batchmode test; cuối: BACKLOG + "Cần play-test" + 1 commit `EQ-04: ...` + push + APK.

## Review Focus
1. Không đồ (`GearSelection.Current == null`) => mọi hệ số trung tính, hành vi y như trước EQ-04 (test `NoGear_IsNeutral`).
2. Đòn có `criticalMultiplier = 0` (`SwordAirAttackData`) khi mặc Void phải gây damage > 0 khi crit (test `Void_PatchesZeroCritMultiplier`).
3. Đập `Breakable` khi mặc Void không hồi máu (test `Lifesteal_IgnoresNonEnemyTargets`).
4. Đòn kết liễu: hút máu không tính phần thừa (quái 3 máu, đòn 50 => hút theo 3) (test `Lifesteal_UsesRealHealthLost`).
5. Đổi bộ Iron -> không đồ khi đang 110/110 máu => 80/80, đổi lại Iron => 80/110 (không hồi) (test `SwitchingSet_DoesNotHeal`).

---

### Task 1: `GearStats` + `GearBonus` (số liệu + toán thuần)

**Files:**
- Create: `Assets/_GamePlay/Scripts/Player/Gear/GearStats.cs` (SO + struct `GearBonus`)
- Create: `Assets/Resources/Gear/GearStats.asset` (YAML tay, `m_Script` guid = guid trong `GearStats.cs.meta` do Unity sinh; chạy refresh trước để có meta) — 3 dòng `iron` / `ember` / `void` với số ở Global Constraints
- Modify: `Assets/_GamePlay/Scripts/Player/Gear/GearSelection.cs` — thêm `public static int Level { get; private set; } = 1;` + `public static void SetLevel(int level)` (kẹp 1..5, bắn `Changed`), `public static GearBonus Bonus` (= `GearStats.Load().For(CurrentId, Level)`)
- Test: `Assets/Tests/EditMode/GearStatsTests.cs`

**Interfaces — Produces:**
- `[Serializable] class GearStatRow { string setId; int maxHealth, maxHealthPerLevel; float damageTaken, damageTakenPerLevel (giảm, 0.15 = 15%); float damage, damagePerLevel; float burnChance, burnChancePerLevel, burnDuration; float critChance, critChancePerLevel, critMultiplier, critMultiplierPerLevel; float lifesteal, lifestealPerLevel; }`
- `class GearStats : ScriptableObject { const string ResourcePath = "Gear/GearStats"; GearStatRow[] rows; static GearStats Load(); GearBonus For(string setId, int level); }`
- `struct GearBonus { int MaxHealth; float DamageTakenMultiplier (1 - giảm, ≥ 0.6); float DamageMultiplier; float BurnChance (≤ 0.4); float BurnDuration; float CritChanceAdd; float CritMultiplierAdd; float Lifesteal; static GearBonus None; int ReduceIncoming(int dmg) (RoundToInt, ≥1 khi dmg>0); float CritChance(float weapon) (min(weapon + add, 0.85) nếu add>0, giữ nguyên nếu add==0); float CritMultiplier(float weapon) (add>0 ? max(weapon,1.5)+add : weapon) }`

- [ ] **Step 1: Viết test EditMode** `GearStatsTests`: `NoGear_IsNeutral` (`For(null,1)` == `None`: MaxHealth 0, multipliers 1, chance 0); `Iron_Level1_And_Level5` (30 / 0.85 ; 70 / 0.73); `Ember_Level5` (damage 1.31, burn 0.40); `Caps` (row giả giảm 0.9 => multiplier 0.6; crit 0.5+0.9 => 0.85); `ReduceIncoming_RoundsNormally` (4 => 3 ở 15%, 6 => 5, 1 => 1, 0 => 0); `Void_PatchesZeroCritMultiplier` (`CritMultiplier(0)` == 1.7 ở cấp 1; `CritMultiplier(2)` == 2.2).
- [ ] **Step 2:** chạy batchmode EditMode lọc `GearStatsTests` — FAIL (chưa có type).
- [ ] **Step 3:** cài `GearStats.cs`, `GearSelection.Level/SetLevel/Bonus`, tạo asset.
- [ ] **Step 4:** chạy lại — PASS.

### Task 2: Áp bonus vào player (máu, damage, nhận damage, crit, Burn, hút máu)

**Files:**
- Create: `Assets/_GamePlay/Scripts/Health/IDamageModifier.cs` — `interface IDamageModifier { int ModifyIncoming(int damage, AttackData data); }`
- Modify: `Assets/_GamePlay/Scripts/Health/Damageable.cs` — `SetModifier(IDamageModifier m)` (1 slot); trong `TakeDamage` sau vòng blockers: `finalDamage = modifier?.ModifyIncoming(finalDamage, attackData) ?? finalDamage`; đo `int lost = before - health.Current` và truyền `lost` (không phải finalDamage) làm tham số 3 của `AnyDamaged` (kiểm mọi chỗ nghe `AnyDamaged` — `ComboHUD` — vẫn đúng nghĩa "đếm trúng")
- Create: `Assets/_GamePlay/Scripts/Player/Gear/GearCombat.cs` — MonoBehaviour trên Player (PlayerController tự `AddComponent` nếu thiếu): implement `IDamageModifier` (dùng `GearSelection.Bonus.ReduceIncoming`), nghe `Damageable.AnyDamaged` cho hút máu (lọc `data.sourceTeam == Team.Player`, `target.Team == Team.Enemy`, `effect tick` không đi qua `TakeDamage` nên tự loại; tích `float pending`, `Heal((int)pending)`), `public static void ApplyTo(ref AttackData a)` (crit: `a.criticalChance = bonus.CritChance(a.criticalChance)`, `a.criticalMultiplier = bonus.CritMultiplier(a.criticalMultiplier)`, roll lại `a.isCritical` bằng hàm roll của `AttackData` (đổi `RollCritical` thành `internal static` nếu đang private); Burn: nếu `a` chưa có effect và `Random.value < bonus.BurnChance` => effect Burn, duration `bonus.BurnDuration`)
- Modify: `Assets/_GamePlay/Scripts/Player/PlayerAnimationAttack.cs` — gọi `GearCombat.ApplyTo(ref attackInfo)` cuối `TryCreateAttackData` và `ApplyTo(ref attack)` trong FireArrow sau `ModifyDamage` (dòng ~80)
- Modify: `Assets/_GamePlay/Scripts/Player/PlayerController.cs` — `ModifyDamage`: nhân `GearSelection.Bonus.DamageMultiplier` sau Upgrades, trước `Power.Apply` (giữ sàn `Mathf.Max`); `ApplyHealthUpgrade` → `newMax = base + Upgrades.BonusMaxHealth + GearSelection.Bonus.MaxHealth`, chỉ hồi phần thêm khi nguyên nhân là UP-01 (tách `ApplyMaxHealth(bool healAdded)`; `ApplyGear` gọi với `false` => kẹp); trong `Awake` áp bộ TRƯỚC `SetMaxHealth(refill)` để đầu màn đầy; `HandleDamaged`: bỏ qua Hurt khi set có `DamageTakenMultiplier < 1` (Iron) và `damage <= Health.Max * 0.05f`
- Test: `Assets/Tests/PlayMode/GearStatsPlayTests.cs` (dùng `UpgradeStoreIsolation`, gọi `GearSelection.Set` / `SetLevel`, TearDown `Set("")` + `SetLevel(1)`)

**Interfaces — Consumes:** `GearSelection.Bonus`, `GearBonus.*` (Task 1).

- [ ] **Step 1: Viết test PlayMode** `GearStatsPlayTests`: `Iron_AddsMaxHealth_FullAtSpawn` (max = base+30, Current == Max sau load scene); `Iron_ReducesIncoming_AfterShield` (đòn 20 => mất 17; parry đúng lúc vẫn chặn hết); `Iron_SmallHit_NoHurtState` (đòn 4 không vào Hurt; đòn 20 vào Hurt); `Ember_MultipliesDamage` (`ModifyDamage(100)` == 115 không đồ UP-01); `Ember_BurnChance_AppliesBurn` (SetLevel 5 + seed `Random.InitState`, 50 đòn vào bia => số đòn có Burn trong 12..28); `Void_RaisesCrit_AndCaps` (`ApplyTo` trên AttackData chance 0.5 => 0.6 cấp 1, cấp 5 0.68; chance 0.8 => 0.85); `Void_PatchesZeroCritMultiplier` (AttackData từ `SwordAirAttackData`, ép crit => FinalDamage > 0); `Lifesteal_UsesRealHealthLost` (quái 3 máu, đòn 50, player 50/100 => +0 rồi tích; quái 100 máu đòn 40 => +2); `Lifesteal_IgnoresNonEnemyTargets` (đập `Breakable` => máu không đổi); `SwitchingSet_DoesNotHeal` (Review Focus 5); `NoGear_SameAsBefore` (ModifyDamage / máu / AttackData giữ nguyên).
- [ ] **Step 2:** chạy batchmode PlayMode lọc `GearStatsPlayTests` — FAIL.
- [ ] **Step 3:** cài theo Files ở trên.
- [ ] **Step 4:** chạy lại — PASS; chạy TOÀN BỘ EditMode + PlayMode (không hồi quy: `HealthDamageTests`, `ComboHUD`, `GearPlayTests`, `UpgradeShop`) — PASS. Khôi phục `runInBackground: 0` nếu batchmode đổi.

### Task 3: Bản test hiện chỉ số + cheat cấp, tài liệu, commit, APK

**Files:**
- Modify: `Assets/_GamePlay/Scripts/UI/PauseMenu.cs` — nhãn nút GEAR: `"GEAR: IRON Lv1 · +30 HP -15% DMG"` (hàm `GearSelection.Describe()` trả chuỗi ngắn theo `Bonus`; không đồ => `"GEAR: NONE"`); nút nhỏ cạnh: `LV+` vòng 1..5 (`SetLevel`)
- Modify: `Assets/_GamePlay/Scripts/Debug/DebugCheatPanel.cs` — F5: `SetLevel(Level % 5 + 1)` + log
- Modify: `CLAUDE.md` (mục Trang bị: thêm 1 dòng EQ-04 — số ở `Resources/Gear/GearStats.asset`, hook `IDamageModifier` / `GearCombat.ApplyTo` / `AnyDamaged` = máu thật bị trừ), `BACKLOG.md` (mục EQ-04 + dòng "Cần play-test": cảm giác Iron trâu / Ember cháy / Void crit + hút máu, đòn nhỏ Iron không khựng, đổi bộ không hồi máu)
- Test: `Assets/Tests/EditMode/GearStatsTests.cs` thêm `Describe_ShowsStats` (Iron cấp 1 chứa "+30 HP" và "-15%")

- [ ] **Step 1:** thêm test `Describe_ShowsStats` — FAIL; cài `Describe` + UI + F5 — PASS.
- [ ] **Step 2:** toàn bộ EditMode + PlayMode batchmode — PASS (ghi số pass/total).
- [ ] **Step 3:** commit `EQ-04: ...` (chỉ file của task, không ProjectSettings / AnimatorPlayer.controller / EnemyConcepts / Epic Toon FX / CURRENT_TASK.md) + `git push origin main`.
- [ ] **Step 4:** build APK batchmode (script tạm `TempApkBuild`, sao lưu + khôi phục ProjectSettings / EditorSettings, xoá script) → `Builds/StickFigure_<ngày>.apk`.
