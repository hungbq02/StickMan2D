# Trang bị làm nhân vật mạnh lên — thiết kế (EQ-04..EQ-08)

## Ý định
User muốn trang bị là **thứ làm nhân vật mạnh lên** (không chỉ đồ ngắm). Chọn hướng A + C:
mỗi bộ (Iron / Ember / Void) là một lối chơi riêng có chỉ số + hiệu ứng, có cách *giành được*,
rồi nâng cấp từng bộ bằng xu + mảnh trang bị cày ở màn, cấp cao mở kỹ năng bộ. Triển khai dần,
mỗi bước một task có test + commit + APK để chơi thử.

## Hiện trạng (đã đọc code)
- `GearSet` (id, displayName, tier 1..3, `fx`, skin) trong `Resources/Gear/GearLibrary`; chọn bằng
  `GearSelection` (PlayerPrefs, `Changed` event) — nút GEAR trong PauseMenu bản test / F4. Thuần ngoại hình.
- Damage player đi qua `PlayerController.ModifyDamage` (nâng cấp UP-01 × bùa `Power`); máu tối đa qua
  `ApplyHealthUpgrade` (`baseMaxHealth + Upgrades.BonusMaxHealth`). Crit: `AttackData.criticalChance /
  criticalMultiplier`, roll 1 lần lúc tạo đòn. Status effect `Burn` có sẵn (`AttackData.effectType`).
- Kinh tế: xu (`player.Coins`, lưu qua `SaveGameUpgradeStore`), cửa hàng đền `UpgradeShop` (UP-01),
  `LootDrop` / `PrefabRegistrySO` cho vật phẩm rơi, `SaveNumber` (thêm ở cuối).

## Mục tiêu / không làm / phản mục tiêu
- Mục tiêu: chọn bộ = đổi cách chơi thấy rõ; có đường giành bộ qua 4 màn; có lý do chơi lại màn (mảnh).
- Không làm: phối món lẻ mũ/giáp/vũ khí (skin vẽ trọn bộ từng frame — ghép lẻ bị user chê); gacha; tiền thật.
- Phản mục tiêu: bộ nào cũng "mạnh hơn hẳn" khiến màn dễ vỡ; chỉ số không hiện ra cho người chơi;
  hiệu ứng bộ làm rối nhịp combat hiện có (combo, đỡ đòn, cung).

## Cách làm đã chọn
- A. Mỗi bộ một lối chơi (chỉ số + hiệu ứng), mặc 1 bộ mỗi lúc. **Chọn.**
- B. Món lẻ phối tự do — bỏ (vỡ art).
- C. A + nâng cấp bộ cấp 1→5 bằng xu + mảnh, cấp cao mở kỹ năng bộ. **Chọn, làm sau A.**

## Thiết kế (số liệu = đề xuất của Claude, chỉnh được sau play-test)

### Chỉ số bộ — dữ liệu ở `Resources/Gear/GearStats.asset` (tách khỏi `GearLibrary.asset` do gear.py ghi đè)
| Bộ | Cấp 1 | Mỗi cấp thêm (2..5) | Lối chơi |
|---|---|---|---|
| Không đồ | — | — | mặc định |
| Iron (bậc 1) | +30 máu tối đa, giảm 15% damage nhận, không khựng khi trúng đòn nhỏ (≤ 5% máu tối đa) | +10 máu, +3% giảm damage | trâu, đứng đánh |
| Ember (bậc 2) | +15% damage, 20% đòn trúng gây Burn 3s | +4% damage, +5% tỉ lệ Burn | đốt, dồn damage |
| Void (bậc 3) | +10% tỉ lệ chí mạng, +0.2 hệ số chí mạng, hút 5% damage thật gây ra thành máu | +2% chí mạng, +0.1 hệ số chí mạng, +1% hút máu | rủi ro cao, hồi máu bằng đánh |

- Áp dụng: damage nhân trong `ModifyDamage` (cùng chỗ UP-01, nhân chồng); giảm damage nhận ở phía player
  trước khi trừ `Health` (không đụng `Damageable` chung của quái); máu cộng vào `ApplyHealthUpgrade`;
  chí mạng cộng vào `criticalChance` khi player tạo `AttackData`; Burn gắn `effectType` khi đòn chưa có effect;
  hút máu nghe `Damageable.AnyDamaged` lọc nguồn = player. Mũi tên cũng tính (đi qua cùng đường damage).
- Đổi bộ giữa màn: chỉ ở đền (giống cửa hàng) để không đổi bộ giữa trận boss.

### Kỹ năng bộ (cấp 5, EQ-08)
- Iron — **Khiên sắt**: chặn hoàn toàn 1 đòn mỗi 12s (vòng sáng quanh người khi sẵn sàng).
- Ember — **Lan lửa**: quái đang cháy chết => Burn lan sang quái trong bán kính 2u.
- Void — **Hư không**: đòn chí mạng hạ gục quái => hồi 5 máu + vệt chém tím ngắn.

### Giành bộ (EQ-05)
- Iron: bán ở đền, 30 xu (mở ngay từ Level1 — mua được khoảng cuối Level1 / đầu Level2; 1 lượt 4 màn ≈ 143 xu).
- Ember: bán ở đền 80 xu, mở bán sau khi qua Level2.
- Void: **chỉ rơi từ boss cuối (Level4)** lần hạ đầu tiên.
- Lưu: bộ đã có (bitmask) + bộ đang mặc. Bản test giữ cheat mở hết (F4 / DebugCheatPanel).

### Màn hình trang bị (EQ-06)
- Mở từ đền (tab cạnh cửa hàng nâng cấp) và từ menu chính: 3 thẻ bộ (ảnh chân dung riêng của bộ — KHÔNG nạp `GearSkin`, cấp, chỉ số,
  khoá / giá / "rơi từ boss cuối"), nút Mặc / Mua / Nâng cấp; so sánh chỉ số với bộ đang mặc (xanh tăng, đỏ giảm).
  Dựng bằng `UiKit` như `UpgradeShop`, dừng game khi mở. Bỏ nút GEAR của bản test khỏi PauseMenu (hết đè thanh máu).

### Nâng cấp bộ bằng mảnh (EQ-07)
- Vật phẩm mới `GearShardPickup` (kế thừa `Pickup`, hút về player), thêm vào `LootDrop`: quái thường 8%,
  tinh anh 50%, boss 5–8 mảnh. Mảnh dùng chung cho mọi bộ.
- Giá cấp n→n+1: xu = 100 × n, mảnh = 3 × n (cấp 5 tối đa). Nâng ở màn hình trang bị (tại đền).
- Lưu: số mảnh + cấp từng bộ (`SaveNumber` thêm ở cuối). Test PlayMode dùng store bộ nhớ như `MemoryUpgradeStore`.

## Các bước (mỗi bước 1 task, 1 commit, BACKLOG + Cần play-test, APK)
0. **EQ-03** hoàn tất (đang làm): cài skin, test, commit, APK.
1. **EQ-04** chỉ số + hiệu ứng bộ cấp 1 (Iron / Ember / Void) + hiện chỉ số trong nút GEAR bản test để chơi thử ngay.
2. **EQ-05** giành bộ: sở hữu + giá ở đền + Void rơi từ boss cuối + lưu.
3. **EQ-06** màn hình trang bị (thay nút GEAR).
4. **EQ-07** mảnh trang bị + nâng cấp cấp 1→5.
5. **EQ-08** kỹ năng bộ cấp 5 (+ FX).

## Chi tiết đã chốt sau builder-check (Claude quyết — user xem lại)
- **Số liệu bộ ở đâu:** ScriptableObject riêng `Resources/Gear/GearStats.asset` (chỉnh tay được, không do gear.py
  sinh) — chỉnh cân bằng không phải chạy lại gear.py. "Không đồ" = không có dòng chỉ số (mọi hệ số trung tính).
- **Giảm damage nhận (Iron):** hook mới phía player trong `Damageable.TakeDamage` — interface `IDamageModifier`
  (chỉ player gắn), chạy SAU Shield / đỡ đòn, áp mọi nguồn (quái, đạn, bẫy, bom). Làm tròn `RoundToInt` (làm tròn lên khiến
  đòn nhỏ 4 / 6 dmg giảm 0%), tối thiểu 1. Popup hiện số sau giảm. Trần giảm 40%. Iron: đòn ≤ 5% máu tối đa không vào `HurtState`.
- **Burn (Ember):** roll 1 lần mỗi đòn (mỗi `AttackData`), chỉ khi đòn chưa có effect; thời lượng 3s, tick sẵn có của
  `BurnEffect` (5 dmg / 1s) — cân lại tick khi play-test (quái màn sau 220–900 máu). Không áp lên bia / vật phá được. Trần tỉ lệ 40%.
- **Chí mạng (Void):** cộng vào `criticalChance` tại chỗ player tạo `AttackData` (cận chiến + mũi tên, một
  helper chung); hệ số chí mạng = max(hệ số vũ khí, 1.5) + bonus Void (vá đòn có hệ số 0 như `SwordAirAttackData` / `SwordSlamData`).
  Trần tỉ lệ 85% (Fighter / Sword đã 50% sẵn — trần 60% làm nâng cấp Void vô nghĩa); hệ số tăng theo cấp.
- **Hút máu (Void):** theo máu thật bị trừ (`before - health.Current`, `AnyDamaged` truyền số này — không tính phần
  thừa khi quái chết), cộng dồn phần lẻ, không hồi khi đã chết. Nguồn = đòn `sourceTeam` Player, MỤC TIÊU phải là quái
  (`Team.Enemy`) — đập thùng / hũ (`Breakable`) không hút. Burn tick không tính.
- **Cộng dồn với UP-01:** damage = gốc × nâng cấp × bộ × bùa (giữ sàn `Mathf.Max`). Máu: `base + nâng cấp + bộ`;
  đổi bộ => giữ máu hiện tại, kẹp ≤ tối đa mới, KHÔNG tự hồi (chỉ UP-01 hồi phần thêm) — chặn lách hồi máu, không cần
  bộ đếm giờ. Đầu màn / hồi sinh: máu đầy = base + UP-01 + bộ (áp bộ trước `SetMaxHealth(refill)` trong `Awake`).
- **Lưu:** chuyển bộ đang mặc từ PlayerPrefs sang `SaveGame` (`SaveNumber` mới ở cuối: bộ đã có bitmask, bộ đang
  mặc, số mảnh, cấp mỗi bộ). Save cũ: bộ đang mặc mà chưa sở hữu => về "không đồ". Ember mở bán theo
  `LevelProgress.Unlocked >= 3` (đã qua Level2). Void: cờ lưu riêng — `LevelProgress` kẹp ở 4 nên không biết đã qua
  Level4; save cũ phải hạ boss Level4 thêm 1 lần. Cờ Void + bộ đang mặc thêm vào `SaveNumber`.
- **Void rơi từ boss cuối:** trao ngay ở `Health.OnDeath` của boss trong màn cuối (`layout.finalLevel`), KHÔNG dùng
  `BossEncounter.Ended` (bắn cả khi player chết, trễ 2–3s chờ xác tan — thoát màn lúc đó mất thưởng; Level2 cũng là Unmaker).
  Hiện thông báo, không phải nhặt, ghi cờ ngay.
- **Nơi đổi bộ:** đền đã thắp (`CheckpointShrine.Nearby`) + menu chính (mua / nâng cấp chỉ ở đền). Nút GEAR trong PauseMenu
  bỏ khi xong EQ-06; chỉ giữ F4 (bản test) — cheat mở hết KHÔNG ghi vào save thật.
- **Mảnh:** `LootDrop` mới cho quái (8%); tinh anh: hệ số rơi ×6 ở `EnemyController.DropLoot`; boss: 5–8 mảnh chắc
  chắn; minion `NoLoot` + vật phá được không rơi. Slot mới `gearShardPickup` trong `PrefabRegistrySO`; art mảnh gen
  bằng sprite-gen theo phong cách UI AS-11.
- **Kinh tế:** giá trong spec là tạm; trước EQ-07 đo xu / mảnh nhận được mỗi màn (bot chơi thử hoặc đếm drop
  table × số quái) rồi chỉnh để max 1 bộ ≈ chơi lại 4 màn ~2 lần.
- **Kỹ năng bộ (EQ-08):** Khiên sắt = `IDamageBlocker` xét SAU `PlayerParry` (parry đúng lúc không tốn khiên,
  quái vẫn choáng; chặn mọi nguồn, hồi 12s, reset khi hồi sinh, vòng sáng báo sẵn sàng); Lan lửa = OverlapCircle layer Enemy 2u, Burn thời lượng gốc, không lan dây chuyền; tính cả đòn kết liễu
  mang Burn (lúc `OnDeath` Burn chưa bật vì `health.TakeDamage` chạy trước `OnDamaged` — xét `AttackData.effectType` của đòn cuối); Hư không =
  hồi 5 máu (kẹp tối đa) độc lập hút máu, FX dùng lại `SkinFx` Void.
- **Màn hình trang bị (EQ-06):** ảnh thẻ = sprite chân dung nhỏ riêng mỗi bộ (skin_install xuất từ idle frame 0, ngoài
  `GearSkin` / atlas skin) — mở màn hình KHÔNG nạp skin bộ chưa mặc (giữ tối ưu RAM EQ-03), không dựng nhân vật sống; so sánh màu chỉ trên chỉ số; mở = `Time.timeScale = 0`, là tab cạnh `UpgradeShop` trong cùng bảng đền.
- **Test:** EditMode cho toán chỉ số (cộng dồn, trần, làm tròn, hút máu lẻ); PlayMode cho mặc / cởi / đổi máu,
  Burn proc, Iron giảm damage, Void rơi khi boss chết, mảnh rơi. Store bộ nhớ cho sở hữu + cấp + mảnh + bộ đang mặc (mở rộng `UpgradeStoreIsolation`; `GearPlayTests` cũ mở khoá sẵn). Cheat
  đặt cấp bộ để thử cấp 2..5 từ EQ-04.

## Đã sửa theo review (2026-12-14-gear-progression-review.md)
- Áp dụng cả 8 mục: cờ Void riêng + trao ở `OnDeath` màn cuối; crit Void (trần 85%, hệ số theo cấp, vá hệ số 0); Burn 3s + Lan lửa tính đòn kết liễu; giá tạm Iron 30 / Ember 80; Khiên sắt sau Parry, `RoundToInt`, Iron không khựng đòn nhỏ (Claude thêm); hút máu theo máu thật + chỉ quái, máu đầu màn đầy, đổi bộ không hồi máu; chân dung riêng cho UI; dọn mâu thuẫn GearStats / nút GEAR, cô lập store trong test.

## Để lại cho người làm
- Tên field / class cụ thể, vị trí hook giảm damage nhận.
- FX kỹ năng bộ dùng lại `SkinFx` / `Scripts/SpecialFx` nếu được.
