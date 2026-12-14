# Đánh giá thiết kế Trang bị (EQ-04..EQ-08)

Tài liệu rà soát các vấn đề về hướng triển khai trong [2026-12-14-gear-progression-design.md](2026-12-14-gear-progression-design.md) đối chiếu với codebase và dữ liệu hiện tại của dự án.

---

## 1. `LevelProgress` không suy ra được "đã qua Level4" (EQ-05)

- **Mô tả trong spec:** *"Người đã qua Level2 / Level4 được mở bán Ember / nhận Void ngay (theo LevelProgress)"*.
- **Thực tế trong code:** `LevelProgress.Unlocked` (`Assets/_GamePlay/Scripts/LevelFlow/LevelProgress.cs`) kẹp trong khoảng `1..4` (`Levels.Length = 4`):
  - Qua `Level1` → `Unlocked = 2`
  - Qua `Level2` → `Unlocked = 3` (phân biệt được đã qua Level2)
  - Qua `Level3` → `Unlocked = 4`
  - Qua `Level4` → `Math.Min(4, 3 + 2) = 4` (giá trị không đổi!)
- **Vấn đề:** Không thể phân biệt giữa người chơi **"vừa mở Level4 (chưa đánh boss)"** và **"đã qua Level4"**. Nếu kiểm tra `Unlocked >= 4`, người vừa qua Level3 sẽ nhận Void miễn phí.
- **Ngoài ra:** Cả `Level2.json` và `Level4.json` đều dùng boss `"Unmaker"`, đồng thời `BossEncounter.Ended` (`Assets/_GamePlay/Scripts/Enemy/BossEncounter.cs`) cũng bắn khi player chết (`Finish()`) và chạy trễ 2–3 giây sau khi boss chết (chờ xác tan). Nếu thoát màn trong lúc này có thể mất thưởng.
- **Đề xuất:**
  - Dùng một cờ lưu riêng (trong `SaveGame`) cho việc hạ boss Level4 lần đầu; save cũ dừng ở `Unlocked == 4` cần hạ lại boss Level4 1 lần để nhận Void.
  - Trao Void ngay khi `Boss.Health.OnDeath` (kèm điều kiện màn cuối `layout.finalLevel` / `"Level4"`).

---

## 2. Chỉ số Crit của Void đụng trần 60% ngay với Fighter & Sword (EQ-04 / EQ-07)

- **Dữ liệu hiện tại (`Assets/_GamePlay/DataCombat/Player/`):**
  - **Fighter** (`FighterAttack1..3Data`, `FighterHeavyData`, `FighterDashAttackData`, `FighterSlideAttackData`, `FighterLauncherData`, `FighterAirComboData`): đã có sẵn `criticalChance = 0.5` (50%), `criticalMultiplier = 2`. (`AirAttack` / `Slam` là `0.4`).
  - **Sword** (`SwordAttack3Data`, `SwordHeavyData`, `SwordDashAttackData`, `SwordAirComboData`): đã có `criticalChance = 0.5`, `criticalMultiplier = 2` (`Attack1/2/Launcher/Slide` là `0.2`). Đặc biệt `SwordAirAttackData` và `SwordSlamData` đang có `criticalChance = 0, criticalMultiplier = 0`.
  - **Bow:** `BowShotData` (`0.05`, `×1.5`), `BowChargedShotData` (`0.15`, `×1.5`).
- **Vấn đề:** Spec đề xuất Void `+15%..+27%` crit, hệ số `max(vũ khí, 1.8)`, **trần 60%**.
  - Với Fighter và các đòn chính của Sword (vốn đã 50% crit, `×2.0`), mặc Void Lv1 (`0.5 + 0.15 = 0.65`) bị kẹp ngay về `0.60` → chỉ tăng được `+10%`, và **nâng cấp Void từ Lv1 lên Lv5 không tăng thêm 1% crit nào** cho các đòn này.
  - Quy tắc `max(vũ khí, 1.8)` rất hữu ích để vá `SwordAirAttackData` / `SwordSlamData` (nếu không khi cộng crit chance, đòn crit với `criticalMultiplier = 0` sẽ gây 0 sát thương), nhưng hệ số không tăng theo cấp khiến Fighter/Sword nâng cấp Void ít cảm nhận được sức mạnh.
- **Đề xuất:** Nâng trần crit (vd 75–85%), giảm base crit của Fighter/Sword trong `DataCombat`, hoặc cho Void tăng `criticalMultiplier` theo cấp.

---

## 3. Thứ tự event của Burn làm "Lan lửa" (EQ-08) hụt khi đòn kết liễu mới gây Burn

- **Thực tế trong code:**
  - Trong `Damageable.TakeDamage` (`Assets/_GamePlay/Scripts/Health/Damageable.cs`), `health.TakeDamage(finalDamage)` chạy **trước** `OnDamaged?.Invoke(...)`.
  - `StatusEffect` (`Assets/_GamePlay/Scripts/Combat/Effect/StatusEffect.cs`) nghe `OnDamaged` để bật `BurnEffect.IsActive`.
- **Vấn đề:** Nếu quái chưa bị Burn trước đó và bị giết ngay bởi 1 đòn roll trúng Burn, tại thời điểm `Health.OnDeath` bắn thì `BurnEffect.IsActive` vẫn là `false` → kỹ năng cấp 5 **"Lan lửa"** sẽ không kích hoạt cho đòn kết liễu.
- **Cân bằng Burn:** `BurnEffect` (`Assets/_GamePlay/Scripts/Combat/Effect/BurnEffect.cs`) hiện gây `5` damage mỗi `1s` (tick đầu ở `t = 0`, kết thúc ở `t = 2s` = tổng **10 damage** không popup). Mức này khá nhỏ so với HP quái màn sau (`KnightData` 220, `DemonData` 450, `UnmakerData` 900) và 2s hơi ngắn để quái kịp chết trong lúc đang cháy.
- **Đề xuất:** Làm rõ trong spec việc "Lan lửa" có xét đòn kết liễu mang `AttackEffect.Burn` hay không, và cân nhắc điều chỉnh thời lượng/tick của Burn khi cân bằng.

---

## 4. Kinh tế xu ở EQ-05 quá đắt so với lượng xu rơi thực tế

- **Ước lượng từ dữ liệu hiện tại (`Assets/Resources/Levels/Level1..4.json` + `Assets/_GamePlay/Data/Enemy/*.asset`):**
  - `Level1` (8 quái + Demon): ~**23 xu**/lượt
  - `Level2` (11 quái + Unmaker): ~**37 xu**/lượt
  - `Level3` (13 quái + Demon): ~**34 xu**/lượt
  - `Level4` (18 quái + Unmaker): ~**49 xu**/lượt
  - **Tổng cả 4 màn ≈ 143 xu** (chưa tính UP-01 trong `UpgradeShop` cũng tiêu xu, max UP-01 tốn 795 xu).
- **Vấn đề:** Dù spec nói sẽ đo kinh tế *"trước EQ-07"*, nhưng **EQ-05** đã đưa giá **Iron = 150 xu, Ember = 400 xu** vào bản chơi thử. Người chơi bình thường qua Level 1–2 sẽ không đủ xu mua Iron để test trải nghiệm giành bộ ở EQ-05.
- **Đề xuất:** Hạ giá tạm ngay từ EQ-05 (hoặc tăng lượng xu rơi) để người chơi mua được Iron ở khoảng cuối Level 1 / đầu Level 2.
  *(Ghi chú thêm về mảnh ở EQ-07: ước tính 1 lượt 4 màn rơi ~32 mảnh — 26 mảnh từ 4 boss, quái thường 8% chỉ góp ~4 mảnh; max 1 bộ cần 30 mảnh nên hiện tại ~1 lượt 4 màn đã đủ max 1 bộ).*

---

## 5. Xung đột "Khiên sắt" (EQ-08) với `PlayerParry` và cách làm tròn damage Iron

- **Thứ tự `IDamageBlocker`:** `Damageable.TakeDamage` duyệt danh sách `blockers` từ cuối về đầu và dừng ở blocker đầu tiên trả `true`. `PlayerParry` (`Assets/_GamePlay/Scripts/Player/PlayerParry.cs`) đăng ký trong `OnEnable`. Nếu Khiên sắt cũng đăng ký bằng `AddBlocker` và chạy trước `PlayerParry`, người chơi bấm **Parry đúng lúc** sẽ bị Khiên sắt "nuốt mất" đòn đánh (mất cooldown 12s của Khiên sắt và quái không bị choáng).
  - **Đề xuất:** Bảo đảm `PlayerParry` luôn kiểm tra trước Khiên sắt (chỉ tiêu thụ Khiên sắt khi không parry).
- **Làm tròn lên (`CeilToInt`) với damage nhỏ:** Các nguồn damage nhỏ như `FirePoolDamage` (`4`) hoặc `ImpBiteDamage` (`6`), khi giảm 15% thành `3.4` / `5.1` → làm tròn lên thành `4` / `6` (tức **giảm 0%**). Nên dùng `Mathf.RoundToInt` (vẫn kẹp `Max(1, ...)`).
- **Khựng (`HurtState`):** `PlayerController.HandleDamaged` luôn chuyển sang `HurtState` (`0.3s` mất điều khiển) bất kể damage lớn hay nhỏ; lối chơi "đứng đánh" của Iron dễ bị ngắt nhịp nếu gặp nguồn damage rỉa máu (vd `FirePool`).

---

## 6. Lỗ hổng kỹ thuật ở Hook Hút máu, Máu đầu màn và Chống lách hồi máu

- **Hút máu (Void) & `Damageable.AnyDamaged`:**
  1. `Damageable.AnyDamaged` (`Assets/_GamePlay/Scripts/Health/Damageable.cs`) hiện truyền `finalDamage` (chưa trừ phần overkill khi quái chết, vì `Health.TakeDamage` không trả về lượng máu thực trừ). Để tính đúng *"không tính phần thừa khi quái chết"*, cần tính `before - health.Current` và truyền số thực trừ này.
  2. `Breakable` (`Assets/_GamePlay/Scripts/Level/Breakable.cs`) cũng dùng `Damageable` và bắn `AnyDamaged` với `sourceTeam = Team.Player`. Listener hút máu và "Hư không" (EQ-08) bắt buộc phải lọc mục tiêu là quái (`Team.Enemy` / `EnemyController`) để tránh **hút máu khi đập thùng/hũ**.
- **Máu đầu màn khi mặc Iron:** Trong `PlayerController.Awake`, `Health.SetMaxHealth` (`refill = true`) chạy trước `ApplyGear()`. Khi gộp bonus HP của bộ đồ vào `ApplyHealthUpgrade()`, cần đảm bảo lúc khởi tạo màn mới máu player đầy (`base + UP-01 + Gear`), không bị lệch thiếu máu lúc spawn.
- **Chống lách hồi máu ở đền:** Thay vì lưu timer 30s (dễ phát sinh edge-case với `Time.timeScale = 0` và đổi scene), khi đổi bộ ở đền chỉ cần **giữ nguyên lượng máu hiện tại (kẹp `<= max mới`) hoặc giữ nguyên tỉ lệ % máu** — không tự hồi máu khi mặc bộ mới (chỉ hồi khi mua nâng cấp UP-01).

---

## 7. Rủi ro RAM ở Màn hình trang bị (EQ-06)

- `GearLibraryTests` (`Assets/Tests/EditMode/GearLibraryTests.cs`) kiểm soát chặt việc `GearLibrary` không tham chiếu sprite skin, và chỉ duy nhất bộ đang mặc nạp `GearSkin` (cùng atlas riêng của bộ đó) vào RAM.
- Spec EQ-06 nêu *"ảnh thẻ = sprite idle frame 0 của bộ (skin) render sẵn"*. Nếu UI gọi `GearSet.SkinOf(...)` cho cả 3 bộ cùng lúc để lấy frame 0 thì **cả 3 atlas skin (`iron`, `ember`, `void`) sẽ bị nạp vào RAM cùng lúc**, phá vỡ tối ưu bộ nhớ của EQ-03.
- **Đề xuất:** Xuất 3 sprite icon/chân dung nhỏ riêng cho UI (hoặc ghép 4 sprite nhỏ của EQ-02 trên thẻ UI), tuyệt đối không load `GearSkin` của các bộ chưa mặc.

---

## 8. Mâu thuẫn nội bộ trong spec & Test cũ bị ảnh hưởng

- **Nơi lưu chỉ số bộ:** Phần *"Thiết kế"* và *"Để lại cho người làm"* vẫn nhắc `GearSet` / `gear.py` ghi số vào `GearLibrary.asset`, trái với phần *"Chi tiết đã chốt"* dùng **`Resources/Gear/GearStats.asset`** tách riêng. Cần xóa phần nhắc `gear.py` vì `Tools/ArtPipeline/gear.py` ghi đè toàn bộ `GearLibrary.asset` mỗi lần chạy.
- **Nút GEAR trên `PauseMenu`:** Phần trên ghi *"Bỏ nút GEAR của bản test khỏi PauseMenu"*, phần dưới ghi *"Bản test: nút GEAR / F4 giữ, bỏ qua sở hữu"*. Nên chốt thống nhất bỏ nút ở `PauseMenu` khi xong EQ-06, chỉ giữ `F4` (và tách cờ cheat khỏi `SaveGame` thật để không làm bẩn save).
- **PlayMode Test cũ (`Assets/Tests/PlayMode/GearPlayTests.cs`):** Đang gọi `GearSelection.Set("iron" / "ember" / "void")` trực tiếp không qua sở hữu. Khi EQ-05 chuyển `GearSelection` sang `SaveGame` + kiểm tra sở hữu, cần mở rộng `UpgradeStoreIsolation` (`Assets/Tests/PlayMode/UpgradeStoreIsolation.cs`) để cô lập cả store trang bị (bao gồm **bộ đang mặc**, sở hữu, cấp, mảnh) và mở khoá sẵn cho `GearPlayTests`.
