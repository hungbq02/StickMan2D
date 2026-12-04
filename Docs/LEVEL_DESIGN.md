# StickFigure — Thiết kế 2 màn (Level 1, Level 2)

Ảnh bố cục: `Docs/levels/Level1_preview.png`, `Docs/levels/Level2_preview.png` (mỗi ảnh 2 hàng; 1 unit = 22 px).
Nguồn dữ liệu: `Docs/levels/build_levels.py` → `Assets/Resources/Levels/Level1.json`, `Level2.json` (+ ảnh preview).
Sửa màn: sửa hàm `level1()` / `level2()` trong script → `python -I -B -X utf8 Docs/levels/build_levels.py` (tự kiểm luật, exit 1 nếu sai).

## 1. Số đo nền tảng (đọc từ code / asset)

| Đại lượng | Giá trị | Nguồn |
|---|---|---|
| Chạy | 5 u/s | `PlayerStats.moveSpeed` |
| Trọng lực player | 9.81 × 4 = 39.2 | Physics2D + Rigidbody2D gravityScale 4 |
| Nhảy | v 13 → cao tối đa **2.15 u**, bay 0.66 s, xa **≈3.3 u** khi chạy | `jumpForce` |
| Dash | 20 u/s × 0.15 s = **3 u** (hồi 0.6 s) | `dashSpeed/dashDuration` |
| Slide | 15 u/s × 0.2 s, cao còn 50% (0.87 u) | `slide*` |
| Bật tường | (14, 14) trong 0.2 s ≈ 2.8 u ngang | `wallJumpForce*` |
| Leo thang | 5 u/s, tới đỉnh thì nhảy ra | `ClimbState` |
| Player | cao 1.75, pivot cao hơn chân 1.31 | CapsuleCollider2D |
| Camera | ortho size 5 (cao 10 u, rộng ~17.8 u ở 16:9) | Main Camera |

Luật dựng suy ra: bậc lên ≤ **2.0** (cao hơn cần thang / bật tường / bậc trung gian), hố ≤ **3.0** (rộng hơn cần bục sụp), trần hầm ≥ 3.3 trên sàn, vật phải chui dưới ≥ 1.9.

Luật kiểm tự động (`build_levels.py` + `LevelLayout.Validate`, cùng số):
- **Tầm với**: tầm xa khi nhảy lên cao `rise` = 5 × (13 + √(13² − 2·39.24·rise)) / 39.24 (`LevelLayout.JumpReach`; 3.31 ở cùng độ cao, 2.10 khi lên 2.0), chỉ tin 90%. Đồ thị mặt đứng (ground / block / platform / bục sụp, + thang, + bậc có assist) đi từ điểm xuất phát: mọi **bệ một chiều** và mọi mặt đỡ đồ / quái phải tới được (trừ bia, cổng, rìu, tháp tên, gai).
- **Bệ một chiều** (`platform`, PlatformEffector2D): nhảy thẳng xuyên lên từ ngay bên dưới nếu cao ≤ 2.0; khối đặc (`block`) chỉ lên từ cạnh bên.
- **Quái chỗ trống**: cách mép rơi (hố / mép bục, hụt > 0.6) ≥ 2; cách vùng bẫy ≥ 2 (gai bán kính 0.5, rìu 2.5·sin60° + 0.55 = 2.72, cùng tầng ±1.5).
- **Bia mở cổng**: trước cổng, cách ≤ 10; có chỗ đứng tới được trước cổng bắn thẳng (vai cao 1.2, tầm 1–10, góc ≥ −45°) tới một điểm của bia (bán kính 0.3) không vướng địa hình.
- **Đấu trường**: rộng ≥ 18 (thiết kế 20), không placement trong đấu trường / chỗ cột (±1.5), cổng ra sau cột phải.
- Màn dạy (Level1): lần đầu gặp mỗi mối nguy (quái, gai, rìu, tháp tên, thùng nổ) không có mối nguy loại khác trong 4.5 u (chỉ kiểm ở Python).

## 2. Phân tích từng yếu tố

| Yếu tố | Kiểm kỹ năng | Báo hiệu | Khắc chế (vũ khí) | Ghép tốt | Ghép tệ | Khoảng cách / nhịp |
|---|---|---|---|---|---|---|
| **Thùng / hũ** (Crate, Pot) | Khám phá, đập phá | Đồ vật nổi trên nền | Mọi vũ khí; hũ rơi máu 45%, thùng 30% | Đặt sau đoạn khó = phần thưởng; trên gờ cao = thưởng phụ | Che enemy / che bẫy gai (nhìn nhầm) | Cụm 2–3 cái, cách 1.2–1.5 |
| **Thùng nổ** | Đọc vùng nổ, dụ địch | Màu đỏ; nổ trễ 0.12 s, nổ lan | **Cung** (bắn từ xa an toàn); cận chiến phải lùi/dash ngay (bán kính 1.8 trúng cả player) | Đặt sau lưng Khiên thủ, giữa đường lính đi tới | Sát checkpoint / sát lối bắt buộc (tự nổ oan) | Cách địch ≤ 1.8; cách chỗ người đứng ≥ 3 |
| **Bẫy gai** | Canh nhịp, nhảy | Rung + nhô nửa 0.45 s trước khi trồi | Không cần vũ khí; nhảy qua (rộng 1) | Cặp lệch nhịp (phase 1.4 ≈ nửa chu kỳ), dãy "sóng" phase 0/0.5/1.0; gai dưới gờ bắn | Gai ngay chỗ đáp sau cú nhảy mù | Chu kỳ 2.95 s (thụt 1.6, báo 0.45, trồi 0.9); 2 gai liền nhau nhảy qua 1 lần |
| **Rìu con lắc** | Canh nhịp đi qua | Thấy cả cung vung; lưỡi chỉ thấp nhất ở giữa | Không phá được; đi ngay sau khi lưỡi qua giữa, hoặc dash | Rìu + nhện (dồn nhịp), rìu đôi lệch nửa chu kỳ | Đặt ngay chỗ rơi xuống từ trên cao | Chu kỳ 3.17 s (xích 2.5), quét ±2.17 u; treo cao 3.4 → lưỡi thấp nhất 0.9 trên sàn, trúng cả lúc slide |
| **Nhện trần** | Quan sát trên đầu, phản xạ | Sợi tơ + thân treo ngược | Cung bắn lúc treo (bị đánh là rơi), hoặc dụ rơi rồi chém | Dưới mái hầm thấp (không nhảy né được), sau con lắc | Nhiều nhện liền nhau không có lối lùi | Rơi khi player vào ±1.6 u bên dưới; đặt cao 3.0, trần ≥ 3.3 |
| **Khiên thủ** | Đánh vòng / đổi vũ khí | Khiên tháp to phía trước | Nhảy qua đánh sau lưng / đập từ trên (cao > 1.4); **mũi kéo đầy xuyên** (24 ≥ 20) | Thùng nổ phía sau (cung bắn vòng cầu lên thùng), Lính ném bom phía sau che chắn | Hành lang có trần thấp (không nhảy qua được) | Máu 90, chậm 1.8; cần ≥ 6 u trống mỗi bên |
| **Lính ném bom** | Tiến dưới mưa bom, leo cao | Vung tay ném; bom bay 0.9 s, để lại vũng lửa | Cung từ xa; áp sát nhanh (dash) vì đứng gần ít bị ném | Trên gờ / tháp cao khi player đang leo; sau Khiên thủ | Ở chỗ player không lên tới được và không có cung | Máu 40, phát hiện 9; đặt trên gờ cao 2–6 |
| **Lính tự nổ** | Giữ khoảng cách, chạy | Chạy thẳng tới, châm ngòi | Cung từ > 7 u (phát hiện 7); dash ra khỏi 1.8 u khi châm; dụ xuống hố / bẫy | Trong hầm nhện, cạnh gai (dụ vào gai), cạnh hố | Ngay sau cổng / sau khúc cua không thấy trước | Chạy 4.5 (gần bằng player 5) → cần ≥ 8 u nhìn thấy trước |
| Bục sụp | Không đứng lâu | Rung 0.5 s | — | Hố dài + tháp tên bắn ngang | Bục sụp duy nhất trên hố sâu không đường lui | Hồi 3 s; khe giữa bục ≤ 1.6 |
| Tháp tên | Né / phá | Đổi sprite 0.35 s trước khi bắn | Cung (phá từ xa); cận chiến phải áp sát | Bắn ngang qua dãy bục sụp, gác cổng | Bắn vào chỗ không né được (thang) | Tầm 9, 2.2 s / phát, lệch dọc ≤ 2.5 |
| Bia + cổng | Đổi sang cung, ngắm | Bia tròn trên cao, cổng song sắt | **Chỉ mũi tên** mở được | Bia treo trên vách cổng (dạy); bia trên mái che, phải lên gờ mới bắn thấy | Bia nằm sau cổng / bị địa hình che | Cổng cao 3, tường chắn phía trên; bia ≤ 10 u trước cổng |
| Đền checkpoint | — | Lửa thắp | — | Ngay trước đoạn khó / trước boss (≤ 12 u) | Ngay giữa trận | Hồi 50% máu, 1 lần |
| Tinh anh | Bất ngờ, phần thưởng | Viền cam đỏ nhấp nháy | — (rơi bình máu) | 0.1–0.3 ở đoạn ghép đôi, 1 con ép tinh anh làm "mini-boss" | Lúc dạy yếu tố mới (để 0) | `eliteChance` / `forceElite` |
| Enemy có sẵn | MeleeEnemy (cơ bản), Axeman, Knight, Stalker (nặng hơn) | | Mọi vũ khí | | | |
| Boss | Demon (cận chiến nặng), Unmaker (teleport, thiên thạch, triệu hồi Imp) | Cột đá trồi lên hai đầu khi vào trận | | | | Đấu trường 20 u dựng bằng code, hạ cột khi boss chết |

Vũ khí: **Fighter** combo nhanh, đòn trên không; **Sword** tầm xa hơn; **Bow** — duy nhất mở bia/cổng, xuyên khiên khi kéo đầy, an toàn với thùng nổ / tự nổ / tháp tên / nhện treo.

## 3. Level 1 — "Ruined Outpost" (x −60 → 65, 125 u)

Mục tiêu: mỗi yếu tố gặp **một lần riêng lẻ** ở chỗ an toàn (không tinh anh), rồi một đoạn ghép, kết thúc bằng Demon trong đấu trường 20 u.

| Beat | x | Nội dung | Dạy |
|---|---|---|---|
| Start | −58 | Xuất phát, tên màn hiện 3 s | |
| A | −55.5, −54.3 | Hũ, thùng | Đập đồ, nhặt máu |
| B | −52…−49 | **Bệ một chiều** cao 1.8 + hũ trên bệ | Nhảy xuyên từ dưới lên |
| C | −46 | Gai đơn | Canh nhịp gai |
| D | −41.5 | 1 MeleeEnemy (đất trống, sát chân bậc) | Combo cơ bản |
| E | −41…−33 (cao 1) | Bậc 1.0, rìu con lắc (xà treo) | Canh nhịp rìu |
| **CP1** | −33.8 | Đền trên bậc | |
| F | −33…−25.5 | Hố 2.5 → thùng nổ đơn | Hố = chết; thùng nổ bắn / đập từ xa |
| G | −25.5…−19.5 | Hố 6 + 2 bục sụp | Không đứng lâu |
| H | −17…−12 | Mái thấp (đáy 3.4) + nhện treo | Nhìn lên |
| I | −10 | Khiên thủ | Đánh sau lưng / mũi kéo đầy |
| J | −8…−3 (cao 2) | Gờ: Lính ném bom | Tiến dưới bom, leo |
| K | 0.5 | Lính tự nổ | Giữ khoảng cách |
| L | 10 | Tháp tên bắn sang trái (tầm 9 không tới chỗ lính tự nổ) | Né / phá tháp |
| M | 13.6, 14.5 | **Bia treo trên vách cổng** (cao 3.6) → cổng sắt (tường trên cổng) | Đổi cung, bắn mở cổng |
| **CP2** | 16.5 | Đền sau cổng | |
| P1 | 19.5…22.5 | Gai – lính (tinh anh 10%) | Ghép: đánh nhau cạnh bẫy |
| P2 | 24.5…30.5 | Bệ một chiều (1.8) có Lính ném bom + hũ, gai lệch nhịp | Ghép: 2 tầng |
| P3 | 33.5 | Lính tự nổ (10%) | |
| **CP3** | 36.5 | Đền | |
| Boss | 39…59 | Demon — **cột đá** trồi ở 38–39 và 59–60 khi vào trận | |
| Exit | 62 | Cổng ra mở khi Demon chết → "LEVEL COMPLETE" → Level2 | |

Đã bỏ so với bản ~200 u: bậc + hố đầu lặp, cặp gai thứ 2, 2 lính đi qua thùng nổ, khiên thủ + thùng nổ, rìu + nhện, đoạn thưởng thang lên gờ cao; mái nhện / bục ném bom cũ không nhảy lên được.

## 4. Level 2 — "Fortress Ascent" (x −192 → 57.5, ~250 u)

Mục tiêu: ghép nhiều thứ, leo cao (thang, bật tường, gờ), 2 câu đố bia/cổng, tinh anh 10–30%, kết thúc Unmaker. Bầu trời bộ L2, nền tô ấm.

| Beat | x | Nội dung |
|---|---|---|
| Start | −188 | |
| A | −184…−175 | Hũ, thùng, Axeman |
| B | −170.4…−168.4 | 3 gai "sóng" (phase 0/0.5/1.0) |
| C | −162.6…−150 | **Tháp cao 6**: leo thang trong lúc Lính ném bom trên đỉnh ném xuống; hũ trên tháp; nhảy xuống |
| D | −145…−137.5 | Lính + **bia cao 4.6 bên trái cổng 1** (tường trên cổng tới trần) — dạy đổi cung |
| **CP1** | −134 | sau đó 3 gai sóng |
| E | −125…−120 | **Giếng bật tường**: trụ treo (đáy 2.2, đi dưới được) cách vách cao nguyên 3 u |
| F | −120…−96 (cao 7) | Trên cao nguyên: Khiên thủ trước, Lính ném bom sau, 2 gai lệch nhịp |
| G | −90 | Nhảy xuống, rìu con lắc |
| H | −88…−72.5 | Hố 14 + 4 bục sụp, **tháp tên** bắn ngang qua bục |
| **CP2** | −66 | |
| I | −60.5…−44 | Thang lên gờ bắn (cao 4); dưới gờ 5 gai lệch nhịp + Lính tự nổ; **bia nằm trên mái che** (dưới đất bị mái chặn, phải bắn từ gờ); tháp tên gác **cổng 2** |
| J | −38.5…−35 | Sau cổng: 2 thùng nổ sát Khiên thủ + lính → nổ dây chuyền |
| Bí mật | −32.6…−14 | Thang → bậc nổi (3.0) → **mái hầm (5.0)**: 2 bình máu, thùng, hũ |
| K | −28…−14 | **Hầm nhện**: 2 nhện treo + Lính tự nổ trong hầm thấp |
| L | −10…28 | Hố 2.5, **rìu đôi** lệch nửa chu kỳ, **Knight ép tinh anh**, ném bom trên bệ một chiều (cao 2.0), Stalker, Axeman, hũ/thùng |
| **CP3** | 39 | hũ ở 35–36 |
| Boss | 42.5…62.5 | Unmaker — đấu trường 20 u dựng bằng code, cột đá hai đầu |
| Exit | 65.5 | "VICTORY!" → quay lại Level1 |

## 5. Cách dựng lúc chạy (không cần mở Editor)

- `Assets/Scenes/Level1.unity`, `Level2.unity` = bản sao byte của SampleScene (guid mới). Build Settings: Level1, Level2, SampleScene.
- `LevelBootstrap` (`[RuntimeInitializeOnLoadMethod]` + `SceneManager.sceneLoaded`): scene nào có `Resources/Levels/<tên>.json` thì tạo `LevelBuilder`. SampleScene không có json → không đổi gì (PlayMode test an toàn).
- `LevelBuilder` (chạy sau Awake/OnEnable, trước Start):
  1. Tắt `Map`, `LevelContent`, mọi enemy đặt sẵn, cặp BossEncounter + boss không dùng.
  2. Dựng terrain: BoxCollider2D (Ground 8 / Wall 10 / Ladder 9 trigger) + hình tile `ground_tile` / `wall_tile` / `ladder_tile` + thân khối màu tối; hố phủ đen; tường biên 2 đầu. `platform` thêm `PlatformEffector2D` (one-way, arc 160) — `GroundCheck` chỉ coi bệ là đất khi không đang bay lên và chân ở trên mặt bệ, không bao giờ coi là tường.
  3. Sinh placement từ `Resources/Levels/LevelRegistry.asset` (khoá → prefab + yOffset) dưới object tắt, gán field (phaseOffset, length, eliteChance, forceElite, dropChance, BowTarget.gates, điểm hồi sinh đền) rồi mới bật.
  3b. Đấu trường: `BossEncounter.Relocate` dời trigger tới `arenaMinX + 2.5`, boss tới `arenaMaxX − min(6, 30% rộng)` (giữ y = sàn −2.27); `UseArena(min, max)` = biên Teleport, bỏ tường đỏ của scene; 2 cột (`BossArena/Pillar L|R`, Rigidbody2D kinematic, layer Wall, tile `wall_tile` order −7 sau lớp đất) do `ArenaPillars` điều khiển: `Started` → trồi 0.55 s (ease-out, lắc ngang, rung camera nhẹ), `Ended` (boss chết hẳn / player chết → trận reset) → hạ 0.8 s rồi tắt collider + hình.
  4. Dời player + SetSpawnPoint, đặt biên CameraFollow, dời / nới lớp parallax, Underground.
  5. Cổng ra `LevelExit` (khoá tới khi boss chết thật), chữ thông báo `LevelMessageUI`.
  6. Vùng chết: rơi dưới `deathY` → chết, hồi sinh ở checkpoint; enemy rơi hố cũng chết.
- Chuyển màn: `LevelBootstrap.LoadScene` (trả timeScale = 1, gỡ `Service` Bootstrap / PrefabRegistrySO của scene cũ để Bootstrap scene mới đăng ký lại).
