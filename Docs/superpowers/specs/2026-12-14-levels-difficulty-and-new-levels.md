# Rà soát độ khó Level1–4 + ý tưởng màn mới (LV-06)

Ngày: 2026-12-14. Yêu cầu: "lên ý tưởng dựng thêm nhiều level mới hơn nữa, rà soát và điều chỉnh lại độ khó ở toàn bộ level".
Nguồn số: `Docs/levels/build_levels.py` → `Assets/Resources/Levels/Level1..4.json`, `Data/Enemy/*Data.asset`,
`DataCombat/**`, `Data/EliteSettings.asset`, `Data/PlayerStats.asset`, `UpgradeTable` (`Scripts/Loot/PlayerUpgrades.cs`),
spec trang bị `2026-12-14-gear-progression-design.md`. Mọi số dưới đây đếm từ json / asset, không ước lượng tay,
trừ các dòng ghi "giả định".

## 1. Số đo dùng để chấm

| Đại lượng | Giá trị |
|---|---|
| Máu quái (gốc) | MeleeEnemy 50 · Axeman 90 · Bomber 40 · Exploder 25 · Knight 220 · Shieldbearer 90 · Spider 35 · Stalker 70 · Imp 12 |
| Đòn mạnh nhất của quái | Melee 10 · Axeman 18 · Bomber (bom) 14 · Exploder (nổ) 22 · Knight 24 · Shieldbearer 14 · Spider 10 · Stalker 16 |
| Boss | Demon 450 máu, đòn tối đa 24 · Unmaker 900 máu, đòn tối đa 20 (+ thiên thạch, triệu hồi Imp) |
| Tinh anh | máu × 2.5, damage × 1.5, chết rơi 1 bình máu |
| Bẫy | gai 12 · rìu 20 · thùng nổ 25 · bom 14 · vũng lửa 4/tick |
| Xu kỳ vọng / con (chance × trung bình) | Melee / Exploder / Spider 1.2 · Bomber 1.6 · Shieldbearer 2.1 · Axeman / Knight / Stalker 2.7 · Demon 12 · Unmaker 16 (vật phá chỉ rơi máu) |
| Player gốc | 100 máu, 3 ô bình (25 máu / bình), đền hồi 50% máu tối đa |
| UP-01 | máu +20/cấp (giá 15, 30, 45…), damage +10%/cấp (20, 40…), ô bình +1 (40, 80), hồi chiêu −8% (25, 50, 75) |
| Trang bị | Iron 30 xu (+30 máu, −15% damage nhận) · Ember 80 xu sau Level2 (+15% damage, Burn) · Void rơi từ boss màn cuối |

**Chỉ số tổng hợp** (cột của bảng audit):
- *Máu quái kỳ vọng* = Σ máu × (1 + 1.5 × p_tinh_anh) (ép tinh anh p = 1; `eliteChance` −1 = giữ prefab, tính 0).
- *TTK* = máu quái kỳ vọng ÷ hệ số damage của player — lượng damage phải gây ra cả màn (chưa tính boss).
- *Áp lực* = Σ đòn mạnh nhất × (1 + 0.5 × p) ÷ máu hiệu dụng của player (máu ÷ (1 − giảm damage)).

**Sức mạnh player kỳ vọng đầu mỗi màn** (giả định: chơi 1 lượt, không chết mất xu, tiêu xu ngay ở đền theo thứ tự hợp lý):

| Đầu màn | Xu tích luỹ | Tiêu | Máu | Giảm dmg | Damage | Máu hiệu dụng |
|---|---|---|---|---|---|---|
| Level1 | 0 | — | 100 | 0 | ×1.0 | 100 |
| Level2 | ~23 | Máu cấp 1 (15) | 120 | 0 | ×1.0 | 120 |
| Level3 | ~60 | + Iron (30) | 150 | 15% | ×1.0 | 176 |
| Level4 | ~99 | + Damage 1 (20) + Máu 2 (30) | 170 | 15% | ×1.1 | 200 |
| Sau Level4 | ~148 | Void (rơi) / Ember (80) | 170–200 | 0–15% | ×1.1–1.3 + crit | 200–235 |

Nhận xét kinh tế: cả lượt Act I chỉ ~148 xu. Nâng bộ trang bị (EQ-07: 100 × n xu + 3 × n mảnh mỗi cấp) cần 1000 xu
để lên cấp 5 → gần như **không có nâng cấp bộ nào trước khi hết Level4**. Void cũng chỉ có sau Level4. Vậy mọi
sức mạnh "cuối game" (Void, cấp bộ 2–5, kỹ năng bộ) chỉ có chỗ dùng ở nội dung **sau** Level4 → lý do chính cho Act II (mục 4).

## 2. Audit Level1–4

### 2.1 Trước khi chỉnh

| | Level1 | Level2 | Level3 | Level4 |
|---|---|---|---|---|
| Dài | 125 u | 164 u | 248 u | 298 u |
| Quái | 8: Melee 2, Bomber 2, Exploder 2, Spider 1, Shield 1 | 11: Bomber 3, Axeman 2, Exploder 2, Shield 1, Spider 1, Knight 1, Stalker 1 | 13: Bomber 3, Spider 3, Melee 2, Shield 2, Exploder 1, Stalker 1, Knight 1 | 18: Bomber 4, Exploder 3, Spider 3, Axeman 2, Shield 2, Stalker 2, Melee 1, Knight 1 |
| Quái / 100 u | 6.4 | 6.7 | **5.2** | 6.0 |
| Tinh anh (ép / tỉ lệ) | 0 / 0–10% | **Knight ép** / 15–30% | Stalker ép / 15–30% | Knight ép / 30–40% |
| Số tinh anh kỳ vọng | 0.3 | 3.05 | 3.70 | 6.85 |
| Máu quái gốc / kỳ vọng | 355 / 372 | 765 / **1265** | 820 / **1203** | 1110 / 1894 |
| Σ đòn mạnh nhất (kỳ vọng tinh anh) | 118 | 214 | 209 | 338 |
| Gai / rìu / tháp tên / thùng nổ / bục sụp | 3 / 1 / 1 / 1 / 2 | 8 / 1 / 2 / 2 / 3 | 10 / 2 / 3 / 2 / 3 | 17 / 1 / 3 / 3 / 7 |
| Hố lớn nhất (bục sụp) | 6 u (2 bục) | 8 u (3) | 11 u (3) | 14 u (4) + thảm 7 gai dưới 3 bục |
| Đền / khoảng hồi sinh lớn nhất | 3 / 50.3 u | 3 / 51 u | 4 / 55 u | 5 / 54 u |
| Đền cuối → đấu trường | 2.5 u | 10 u | 8 u | 10 u |
| Boss | Demon 450 | Unmaker 900 | **Demon 450** | Unmaker 900 |
| Bình máu đặt sẵn / hũ / thùng | 0 / 3 / 1 | 1 / 6 / 2 | 1 / 8 / 4 | 1 / 7 / 2 |
| Xu kỳ vọng | ~23 | ~37 | ~34 | ~49 |
| Câu đố bia / cổng | 1 | 1 | 2 | 2 |

Quái mỗi đoạn (giữa 2 điểm hồi sinh), dạng quái / bẫy / dài:
L1 `1/2/24 · 4/3/50 · 3/2/20` — L2 `3/7/41 · 2/3/34 · 6/4/51` — L3 `2/2/48 · 2/7/54 · 4/6/55 · 5/3/54` — L4 `3/4/52 · 3/4/48 · 3/10/54 · 4/5/50 · 5/5/54`.

### 2.2 Vấn đề tìm thấy

1. **Gai nhọn ở Level2 — Knight ép tinh anh.** Knight tinh anh = 550 máu, đòn 36 (24 × 1.5): trâu hơn cả boss
   Level1 (Demon 450), gặp khi player mới có ~23 xu (tối đa 1 cấp nâng). Một mình nó chiếm 43% máu quái kỳ vọng
   của Level2 và làm máu quái kỳ vọng nhảy ×3.4 so với Level1, trong khi sức mạnh player chỉ ×1.2. Đoạn chứa nó
   (CP2 → CP3, 51 u) là đoạn dày nhất của Level1–3 (6 quái: nhện, tự nổ, Knight, ném bom, Stalker + thùng nổ, Axeman)
   và kết thúc bằng Unmaker 900 máu.
2. **Level3 nhẹ hơn Level2 (dip).** Quái / 100 u 5.2 < 6.7; máu quái kỳ vọng 1203 < 1265; xu 34 < 37; boss Demon
   (450) yếu hơn boss Level2 (Unmaker 900). Đoạn 1 và 2 của Level3 chỉ có 2 quái mỗi đoạn trên ~50 u.
   Mini-boss Level3 (Stalker tinh anh 175 máu) nhẹ hơn mini-boss Level2 (550).
3. **Thứ tự boss Demon → Unmaker → Demon → Unmaker** làm boss Level3 là bước lùi. Bị khoá bởi test
   `Levels_ChainInOrder_LastIsFinal_AndLoops` (mảng `bosses`) và boss lấy từ scene → **không đổi ở lượt này**; đề xuất
   ở mục 5 (`bossTier`).
4. Level1: đoạn CP1 → CP2 dài 50 u với 4 quái mới + bục sụp + tháp tên + câu đố cổng; chết ở cổng phải đi lại 50 u.
   Level1 đã dùng tối đa 3 đền (`max(3, 125 // 50)`), dời đền thì đền rơi vào tầm tháp tên (x 1..10) hoặc sát Lính
   tự nổ → **giữ nguyên**, ghi nhận để play-test.
5. Level4 hợp lý là màn khó nhất (máu quái kỳ vọng 1894, 6.85 tinh anh, hố 14 u, thảm gai). Không thấy gai bất thường:
   mỗi đoạn 3–5 quái, đền cuối cách đấu trường 10 u. **Giữ nguyên.**

### 2.3 Thay đổi đã áp dụng (`build_levels.py`, chạy lại script → json + preview)

| # | Màn | Thay đổi | Lý do |
|---|---|---|---|
| 1 | Level2 | Knight x 10: bỏ `force_elite`, `elite=0` (Knight thường 220 máu vẫn là mini-boss, gấp 4 lính thường) | Vấn đề 1: mini-boss tinh anh nặng hơn boss màn trước khi player chưa có đồ |
| 2 | Level3 | Thêm Axeman x −114 trên bậc 2 (sau tháp thang), tinh anh 20% | Vấn đề 2: đoạn 1 chỉ 2 quái; Level3 chưa có Axeman (Level2 có 2) |
| 3 | Level3 | Thêm Axeman x −58 ở chân giếng bật tường (sau cổng 1, trước khi leo), tinh anh 20% | Vấn đề 2: đoạn 2 chỉ Khiên thủ + Lính ném bom |
| 4 | Level3 | MeleeEnemy x −139, Bomber x −124: tinh anh 15% → 20% | Mở màn 3 nhỉnh hơn mở màn 2 (15%) |

Không đổi Level1, Level4, terrain, đền, câu đố — chỉ đổi quái.

### 2.4 Sau khi chỉnh

| | Level1 | Level2 | Level3 | Level4 |
|---|---|---|---|---|
| Quái (ép tinh anh) | 8 (0) | 11 (0) | 15 (1) | 18 (1) |
| Quái / 100 u | 6.4 | 6.7 | 6.0 | 6.0 |
| Tinh anh kỳ vọng | 0.30 | 2.05 | 4.20 | 6.85 |
| Máu quái kỳ vọng | 372 | 935 | 1444 | 1894 |
| TTK (÷ damage player) | 372 | 935 | 1444 | 1722 |
| Σ đòn mạnh nhất (kỳ vọng tinh anh) | 118 | 202 | 249 | 338 |
| Áp lực (÷ máu hiệu dụng) | 1.18 | 1.69 | 1.42 | 1.69 |
| Boss ÷ damage player | 450 | 900 | 450 | 818 |
| Xu kỳ vọng | ~23 | ~37 | ~39 | ~49 |

Đường cong: máu quái / TTK tăng đều 1 → 2.5 → 3.9 → 4.6 lần Level1. Áp lực Level3 vẫn thấp hơn Level2 vì
(a) player có Iron từ Level3 (giả định), (b) boss Level3 là Demon — phần này cần `bossTier` (mục 5), không vá bằng layout.
Bước Level1 → Level2 vẫn là bước dốc nhất (màn dạy → màn ghép + Unmaker), đã giảm từ ×3.4 xuống ×2.5 máu quái.

### 2.5 Kiểm chứng

- `python -I -B -X utf8 Docs/levels/build_levels.py` → exit 0, `errors=0` cả 4 màn (luật tầm nhảy, hố, quái cách mép /
  bẫy ≥ 2, bia bắn được, đền ≤ 55 u, đấu trường).
- Đối chiếu `LevelLayoutTests` (đọc code test với số json mới — **chưa chạy Unity**):
  - `LaterLevels_LongerAndMoreComplex_ThanLevel2`: độ dài không đổi (L3 / L2 = 1.512 ∈ [1.4, 1.6]; L4 / L2 = 1.817 ∈ [1.75, 2.0]);
    đền 4 / 5; vẫn có ép tinh anh ở L3 (Stalker) và L4 (Knight); quái L3 15 > L2 11, L4 18 > L2 11; mọi key bắt buộc còn đủ.
  - `Level4_HarderThanLevel3`: dài 298 > 248; quái 18 > 15; trung bình `eliteChance` thô (tính cả −1 của quái ép tinh anh)
    L4 0.269 > L3 0.147.
  - `Level2_HasGatePuzzlesAndVerticality`: L2 vẫn có Axeman, Knight, Stalker; độ dài 164 ∈ [150, 175].
  - `Levels_ChainInOrder_LastIsFinal_AndLoops`, `Checkpoints_BeforeBossArena`, `Level1_*`, `Validate_Catches*`
    (dùng Level1 / Level3 đền đầu): Level1 không đổi, đền không đổi.
  - `Layout_PassesAllDesignRules` dùng `LevelLayout.Validate` (bản C#) — cùng luật với script Python đã pass; không chạy C#.

## 3. Việc chưa làm cho Act I (cần code / data ngoài layout)

| Đề xuất | Loại | Ghi chú |
|---|---|---|
| `bossTier` trong json (máu ×, damage ×, phase sớm hơn) — Level3 dùng Demon tier 2 (~700 máu) | code nhỏ (`LevelBuilder` + `LevelLayout`) + data | Gỡ dip boss Level3 mà không đổi thứ tự boss bị test khoá |
| Đo xu / mảnh thật mỗi màn (bot chơi thử) trước EQ-07 | test | Số xu ở trên là kỳ vọng drop, chưa tính chết mất xu / quái rơi hố |
| Play-test Level1 đoạn CP1 → CP2 (50 u, 4 quái mới) | play-test | Nếu chết nhiều ở cổng: nới luật `max_checkpoints` cho màn dạy |

## 4. Act II — ý tưởng Level5–Level8 (chưa dựng)

Khung chung: Act I (Level1–4) kết thúc ở Crimson Keep, boss Unmaker rơi **Void**. Act II là nơi Void, cấp bộ 2–5,
kỹ năng bộ có đất dụng. Mỗi màn dùng lại builder (`build_levels.py`, terrain ground / block / platform / ladder,
prefab trong `LevelRegistry`). Ký hiệu: **[D]** chỉ data / layout · **[C]** cần code · **[A]** cần art.

### Level5 — "Ashen Mines" (mỏ tro)
- Dài ~310 u (L5 / L2 ≈ 1.9), 5–6 đền, theme mới `L5` (tô xám than + đỏ hồng ngoại; tạm dùng sky L4 tô màu **[D]**, sky riêng **[A]**).
- Cơ chế: giếng mỏ dọc (thang + bật tường nối nhau 2 tầng, cao 14 u) **[D]**; **dải vũng lửa tĩnh** dùng prefab `FirePool`
  sẵn có (thêm key vào `LevelRegistry`, bán kính bẫy trong `hazard_radius` + bản C#) **[C nhỏ]**; cầu bục sụp trên vũng lửa
  (rơi = bỏng, không chết) **[D]**; hầm thấp có Lính tự nổ đi theo cặp **[D]**.
- Quái 20: Bomber 5, Exploder 4, Spider 3, Shield 2, Axeman 3, Stalker 2, Knight 1. Tinh anh 30–40%, ép tinh anh: 2 Axeman đứng cặp.
- Boss: **Knight làm boss** ("Cinder Knight": phase theo máu, CinderWave + GroundRupture đã có) — cần `BossEncounter` + `KnightBoss`
  data trong scene, `layout.boss = "Knight"` **[C nhỏ + scene]**, không cần art.
- Độ khó mục tiêu: máu quái kỳ vọng ~2300, player đầu màn ~200–235 máu hiệu dụng + Void (crit / hút máu).
- Mảnh: quái 8%, tinh anh ~50%, boss 5–8 → ~12 mảnh / lượt (đủ cấp 2 một bộ sau ~1 lượt).

### Level6 — "Drowned Aqueduct" (cầu dẫn nước ngập)
- Dài ~320 u, theme `L6` (lam lạnh).
- Cơ chế: **trận tháp tên chéo** (tháp hai phía, bắn vào nhau ở khoảng nhảy) **[D]**; **câu đố bia đôi** — 2 bia cùng mở 1 cổng
  (`BowTarget.links` đã là danh sách; cần kiểm Gate có đợi đủ 2 bia không) **[D / C nhỏ nếu Gate mở ngay ở bia đầu]**;
  hành lang rìu 3 cái lệch 1/3 chu kỳ **[D]**; nhện treo trên bệ một chiều cao **[D]**.
- Quái 21: Stalker 4 (bắn từ bệ cao), Shield 3, Spider 4, Bomber 3, Melee 3, Axeman 2, Knight 1 (ép tinh anh), Exploder 1.
- Boss: **Demon tier 2** (cần `bossTier`, mục 3) + Imp triệu hồi ở phase cuối **[C nhỏ]**.
- Mục tiêu: máu quái kỳ vọng ~2600; nhiều đòn xa → khuyến khích Iron / cung.

### Level7 — "Void Spire" (tháp hư không)
- Dài ~300 u nhưng **leo dọc**: 3 tầng nối nhau bằng giếng bật tường + thang, sàn chính đổi cao độ liên tục; theme `L7` (tím đen).
- Cơ chế: **bệ di chuyển / thang máy** **[C + A nhỏ]**; tường "nứt" phá bằng mũi kéo đầy (dùng `Breakable` + layer Enemy, hp cao) **[D / C nhỏ]**;
  vùng tối chỉ thấy quái khi lại gần **[C]** (tuỳ chọn).
- Quái 23: Stalker 4, Shield 4, Knight 2 (1 ép tinh anh), Axeman 3, Bomber 4, Spider 3, Exploder 3. Tinh anh 40–50%.
- Boss: **Unmaker tier 2** (thêm `UnmakerMeteorRain` sớm hơn, nhiều Imp) **[C nhỏ qua `bossTier`]**.
- Void sinh ra cho màn này: quái dày + tinh anh cao → hút máu + "Hư không" hồi 5 máu có giá trị.

### Level8 — "Throne of Ash" (ngai tro — kết Act II)
- Dài ~340 u, 6 đền, theme `L8` (đỏ đen + vàng).
- Cấu trúc: 3 đoạn ôn tập (mỗi đoạn một "chủ đề" Act II) → **trận mini-boss giữa màn** (Knight tinh anh trong vòng gai, không phải
  đấu trường code) → boss mới.
- Boss **mới** từ concept của user (`Art/EnemyConcepts/boss_concept_*`): art qua pipeline EN-13, data + đòn mới **[A + C]**. Nếu chưa có
  art: dùng **boss đôi Demon + Knight** cùng đấu trường **[C vừa]**.
- Quái 25, tinh anh 45–55%. Phần thưởng: mảnh boss ×2 + có thể bộ thứ 4 (ngoài phạm vi spec trang bị hiện tại).

### Ý tưởng phụ (tuỳ chọn)
- **"Trial of Shards"**: màn ngắn ~80 u, đấu trường sóng quái 5 lượt, chơi lại để cày mảnh **[C: bộ sinh sóng]**.
- **Hũ xu / rương bí mật** trên gờ phụ: prefab `CoinPickup` đã có trong `Prefabs/Level` — thêm key `LevelRegistry` + `KEYS`
  **[D + sửa asset registry]**; tăng xu Act II lên ~60–90 / màn để cấp bộ 1000 xu không quá cày.

### Đường cong mục tiêu Act II

| | L4 (đã có) | L5 | L6 | L7 | L8 |
|---|---|---|---|---|---|
| Dài | 298 | ~310 | ~320 | ~300 (dọc) | ~340 |
| Quái | 18 | 20 | 21 | 23 | 25 |
| Tinh anh TB | 0.27 | 0.35 | 0.38 | 0.45 | 0.5 |
| Máu quái kỳ vọng | 1894 | ~2300 | ~2600 | ~2950 | ~3300 |
| Boss | Unmaker 900 | Knight boss ~700 | Demon T2 ~700 | Unmaker T2 ~1300 | mới ~1500 |
| Máu hiệu dụng player (giả định) | 200 | 235 | 260 | 290 | 320 |
| Xu kỳ vọng | ~49 | ~60 | ~70 | ~80 | ~90 |

## 5. Thay đổi luồng màn khi thêm Act II

| Chỗ | Hiện tại | Cần đổi |
|---|---|---|
| `LevelProgress.Levels` | 4 màn | thêm `Level5..8`; `Unlocked` kẹp theo độ dài nên tự mở rộng |
| `layout.finalLevel` | Level4 = true → menu | Level4 = false, `nextScene = Level5`; Level8 = true |
| Trao Void (EQ-05: `Health.OnDeath` boss màn `finalLevel`) | gắn với màn cuối | tách thành field json riêng, vd `rewardGear: "void"` trên Level4 — nếu không Void sẽ dời sang Level8 **[C nhỏ, báo làn EQ-05]** |
| Ember mở bán | `Unlocked >= 3` | không đổi |
| Scene | `Level1..4.unity` (bản sao SampleScene) + Build Settings | `Level5..8.unity` + Build Settings; boss mới cần có trong SampleScene trước khi copy |
| `LevelRegistry.themes` | L2, L3, L4 | thêm L5..L8 (tô màu = data; sky mới = art) |
| Menu chọn màn | 4 thẻ thu nhỏ (`MainMenuUI` spacing `min(500, 1800 / n)`) | 8 thẻ quá nhỏ → 2 hàng hoặc tab Act I / Act II **[C]**; `UiSkinSO.levelCardTints` thêm 4 màu |
| `build_levels.py` | `level1..4()` | `level5..8()` + vòng `main()`; luật hiện có dùng lại nguyên |
| Test | `LevelLayoutTests.LevelIds`, `Levels_ChainInOrder` (đếm 4, mảng boss), `LaterLevels_*`, `LevelArenaPlayTests [Values]`, `LevelProgressTests`, `MenuFlowTests` | thêm màn / boss mới; thêm test "Act II khó hơn Level4" kiểu `Level4_HarderThanLevel3` |
