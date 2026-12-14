# StickFigure — Thiết kế 8 màn (Level 1–8)

Ảnh bố cục: `Docs/levels/Level{1..8}_preview.png` (2–4 hàng tuỳ độ dài; 1 unit = 22 px).
Nguồn dữ liệu: `Docs/levels/build_levels.py` → `Assets/Resources/Levels/Level{1..8}.json` (+ ảnh preview).
Sửa màn: sửa hàm `level1()` … `level8()` trong script → `python -I -B -X utf8 Docs/levels/build_levels.py` (tự kiểm luật, exit 1 nếu sai).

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
- **Checkpoint** (LV-05): 2..max(3, dài màn ÷ 50) đền, đều trước đấu trường, điểm hồi sinh liền nhau (start → đền 1 → …) cách ≤ **55 u**, đền cuối cách đấu trường ≤ 12.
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

## 4. Level 2 — "Fortress Ascent" (x −96 → 68.5, ~165 u)

Mục tiêu: khó hơn Level 1 — **ghép** các yếu tố Level 1 đã dạy (không còn đoạn giới thiệu riêng lẻ), thêm quái nặng (Axeman, Knight thường làm mini-boss, Stalker), leo cao (thang, bật tường, bệ một chiều 2 tầng), 1 câu đố bia/cổng, tinh anh 15–30%, kết thúc Unmaker. Bầu trời bộ L2, nền tô ấm.

| Beat | x | Nội dung |
|---|---|---|
| Start | −94 | |
| A | −91…−85 | Hũ, thùng, Axeman (15%) trên đất trống |
| B | −81.5…−79.5 | 3 gai "sóng" (phase 0/0.5/1.0) |
| C | −76.6…−66 | **Tháp cao 6**: leo thang trong lúc Lính ném bom trên đỉnh ném xuống; hũ trên tháp |
| D | −64.5…−55 | **Bia nằm trên mái che** (cao 5–5.8; dưới đất bị mái chặn) → chỉ bắn được **từ đỉnh tháp**; dưới mái 3 gai lệch nhịp, Lính tự nổ chờ chỗ đáp (bắn từ tháp được), tháp tên gác **cổng** (tường trên cổng tới trần) |
| **CP1** | −53 | |
| E | −51…−46 | **Giếng bật tường**: trụ treo (đáy 2.2, đi dưới được) cách vách cao nguyên 3 u |
| F | −46…−30 (cao 7) | Trên cao nguyên: Khiên thủ + **thùng nổ sau lưng**, Lính ném bom, 2 gai lệch nhịp ở mép |
| G | −22.5 | Nhảy xuống (chỗ đáp ngoài tầm rìu), rìu con lắc |
| **CP2** | −18.5 | |
| H | −17.5…−7 | Thang lên **mái hầm (5.0)**: bình máu + hũ (thưởng); dưới mái **hầm nhện** (trần 3.3) + Lính tự nổ |
| I | −7…1 | Hố 8 + 3 bục sụp, **tháp tên** (x 3.5) bắn ngang qua bục |
| J | 10 | **Knight thường** (mini-boss 220 máu, không tinh anh — LV-06) trên đất trống |
| K | 13…21.5 | **Bệ một chiều 2 tầng** (1.8 có hũ → 3.6 có Lính ném bom 30%) |
| L | 23.5…28.5 | Thùng nổ cạnh Stalker (25%), Axeman (25%) |
| **CP3** | 32.5 | hũ / thùng ở 35.5–36.7 |
| Boss | 42.5…62.5 | Unmaker — đấu trường 20 u dựng bằng code, cột đá hai đầu |
| Exit | 65.5 | "VICTORY!" → quay lại Level1 |

Đã bỏ so với bản ~260 u: đoạn đầu dài, câu đố cổng thứ 2 (bia trên vách cổng — Level 1 đã dạy), cặp gai sóng thứ 2, gờ bắn + 5 gai, chuỗi thùng nổ sau cổng, bậc nổi lên mái hầm, rìu đôi, đoạn trống 27–39.

## 5. Level 3 — "Twilight Ramparts" (x −150 → 98, 248 u ≈ 1.5× Level 2)

Mục tiêu: dài + nhiều tầng hơn Level 2, **2 câu đố bia / cổng**, 4 đền (cách nhau ≤ 55), 15 quái, tinh anh 20–30%, Stalker ép tinh anh, kết thúc Demon. Theme `L3` (bầu trời tím chạng vạng, nền tô tím).

| Đoạn | x | Nội dung |
|---|---|---|
| 1 | −148…−105.5 | Hũ / thùng, MeleeEnemy, cặp gai lệch nhịp → **tháp thang cao 5** (Lính ném bom trên đỉnh) → bậc 2 có **Axeman** (LV-06) → hố 2.5 |
| **CP1** | −100 | |
| 2 | −97…−58 | 4 gai sóng dưới **bệ một chiều 2.0** (đi trên bệ né được) → Khiên thủ + thùng nổ → **câu đố 1**: bệ 1.8 → 3.6 (Lính ném bom) là chỗ duy nhất bắn thấy bia trên mái (5.4; dưới đất mái chặn), 2 gai dưới mái, tháp tên gác cổng → **Axeman** giữ chân giếng (LV-06) |
| 3 | −55…−24 | **Giếng bật tường** lên cao nguyên 7 → **CP2** (−45.5) → nhện dưới mái thấp trên cao nguyên → **rìu đôi lệch nửa chu kỳ** ở cuối cao nguyên (xà cao 10.8, không nhảy lên đi tắt) → nhảy xuống |
| 3b | −24…−2 | Thang lên mái hầm (bình máu) / dưới mái **hầm 2 nhện** → Lính tự nổ → tháp tên ở mép hố **bắn theo lưng** |
| 4 | −2…9 | **Hố 11** + 3 bục sụp (khe 1.4) |
| **CP3** | 9.5 | |
| 4b | 20…64 | **Stalker ép tinh anh** → bệ 1.8 → 3.6 (Lính ném bom) + Khiên thủ + thùng nổ bên dưới → **câu đố 2**: thang lên gờ 4.0 là chỗ bắn thấy bia trên mái 5.6, tháp tên gác cổng → Knight + MeleeEnemy (30%) |
| **CP4** | 64 | hũ / thùng |
| Boss | 72…92 | Demon (đấu trường 20 u) |
| Exit | 95 | → Level4 |

## 6. Level 4 — "Crimson Keep" (x −180 → 118, 298 u ≈ 1.8× Level 2)

Mục tiêu: khó nhất — quái dày hơn (18 so với 15 ở Level 3, 11 ở Level 2), tinh anh 30–40%, mọi yếu tố ghép đôi, 5 đền, 2 câu đố, Knight ép tinh anh, kết thúc Unmaker → VICTORY. Theme `L4` (bầu trời bụi L2, nền tô đỏ thẫm).

| Đoạn | x | Nội dung |
|---|---|---|
| 1 | −178…−130 | Hũ / thùng, Axeman → 4 gai sóng → **tường thành đặc 5.4** leo bằng 2 bệ một chiều (1.8 / 3.6); trên tường Khiên thủ + thùng nổ + Lính ném bom → hố 2.5 |
| **CP1** | −126 | |
| 2 | −118…−82.5 | Lính tự nổ (nhìn thấy trước 8 u) → **rìu + hầm nhện** → **câu đố 1**: bệ 1.8 / 3.6 để bắn bia trên mái, **tháp tên đứng trên mái** bắn vào bệ lúc ngắm; MeleeEnemy dưới bệ |
| **CP2** | −78 | |
| 3 | −67…−22 | Giếng bật tường lên cao nguyên 7 (Stalker + thùng nổ, bình máu ở mép) → nhảy xuống **3 bục sụp cao 4 trên thảm 7 gai** (sóng phase 0…3.6) → gờ 2: Khiên thủ + Lính ném bom |
| **CP3** | −24 (trên gờ) | |
| 4 | −22…24 | Thang lên mái (hũ) / **hầm 2 nhện** + Lính tự nổ → **hố 14** + 4 bục sụp, tháp tên + Lính ném bom trên gờ 2 phía sau |
| **CP4** | 26.5 | |
| 5 | 34…77 | **Knight ép tinh anh** → bệ 1.8 / 3.6 (Lính ném bom) + Axeman + thùng nổ → **câu đố 2** (thang lên gờ, tháp tên gác cổng) → Stalker + Lính tự nổ + 2 gai |
| **CP5** | 80 | hũ / thùng |
| Boss | 90…110 | Unmaker (đấu trường 20 u) |
| Exit | 114 | Cổng ra → Level5 (Act II); hạ Unmaker lần đầu trao bộ **Void** (`rewardGear`) |

Chuỗi màn: Level1 → Level2 → Level3 → Level4 → Level5 → Level6 (finalLevel) → menu. Thẻ chọn màn 3 / 4 dùng lại ảnh `card_level2` / `card_level1` tô màu theo theme (`UiSkinSO.levelCardTints`); 4 thẻ thu nhỏ cho vừa màn 16:9.

## 6b. Đường cong độ khó (LV-06, 2026-12-14)

Rà soát số + lý do: `Docs/superpowers/specs/2026-12-14-levels-difficulty-and-new-levels.md`. Sau chỉnh:

| | Level1 | Level2 | Level3 | Level4 |
|---|---|---|---|---|
| Quái (ép tinh anh) | 8 (0) | 11 (0) | 15 (1 Stalker) | 18 (1 Knight) |
| Máu quái kỳ vọng (tính tinh anh ×2.5) | 372 | 935 | 1444 | 1894 |
| Boss | Demon 450 | Unmaker 900 | Demon 450 | Unmaker 900 |
| Xu kỳ vọng / lượt (quái + boss) | ~23 | ~37 | ~39 | ~49 |

Đã sửa: Level2 Knight bỏ ép tinh anh (550 máu nặng hơn boss Level1, player chưa có đồ); Level3 thêm 2 Axeman (đoạn 1, 2) + tinh anh đoạn 1 0.15 → 0.2 (Level3 từng ít quái / máu quái hơn Level2).

## 6c. Level 5 — "Ashen Mines" (x −190 → 120, 310 u) — Act II

Mục tiêu: màn đầu sau Void (player ~235 máu hiệu dụng, crit / hút máu) — 20 quái (Bomber 5, Exploder 4, Axeman 3, Spider 3, Shield 2, Stalker 2, Knight 1), tinh anh 35–45%, **Axeman ép tinh anh** đứng cặp với Axeman thường, 6 đền, 2 câu đố, 33 bẫy (16 gai, 3 rìu, 4 tháp tên, 4 thùng nổ, 6 bục sụp), giếng mỏ cao 13. Boss **Demon bậc 3** (máu ×2, damage ×1.5). Theme `L2` (nâu bụi mỏ). Chỉ dùng key / prefab có sẵn.

| Đoạn | x | Nội dung |
|---|---|---|
| 1 | −188…−140 | Hũ / thùng, Axeman → 3 gai sóng → **miệng mỏ bậc thang** (2 → 4 → 6, xuống 4 → 2): Lính ném bom + tháp tên trên đỉnh bắn xuống bậc lên |
| **CP1** | −136 | |
| 2 | −131…−92 | Khiên thủ + thùng nổ → **hầm sập** (trần 3.3): 2 nhện + gai giữa, **cặp Lính tự nổ** + thùng nổ ở cửa hầm, thang lên mái (bình máu) → 3 gai sóng → **câu đố 1: bia bên kia vực** — vực 8 u + 2 bục sụp, bia trên gờ 2 bên kia (bắn từ mép vực trước khi nhảy), tháp tên trên gờ bắn vào bục sụp |
| **CP2** | −84 (gờ 2) | |
| 3 | −80…−36 | Stalker → **giếng mỏ 2 tầng**: thang lên 7 (Lính ném bom) → bật tường (trụ treo 9.2–13) lên 13 (Lính ném bom + tháp tên trên đỉnh) → bậc xuống 10 (2 gai lệch nhịp) → 7 (Lính tự nổ) |
| **CP3** | −33 (gờ 3) | |
| 4 | −29…8 | Rìu trên gờ 3 → Khiên thủ + thùng nổ → **vực 14 + 4 bục sụp leo dần** (0.4 → 1.2 → 2.0 → 2.8) lên gờ 4 có Lính ném bom + tháp tên |
| **CP4** | 18 | (trước đó Lính tự nổ + 2 gai) |
| 5 | 24…50 | **Cặp Axeman** (24 ép tinh anh, 27.6) → **câu đố 2: đống quặng** — bậc 2 (2 gai) → 4 (Lính ném bom) là chỗ duy nhất bắn thấy bia trên **silo treo** (khối 2.2–6, đi dưới được, 2 gai dưới silo) → cổng |
| **CP5** | 53 | |
| 6 | 58…80 | Knight + thùng nổ → **đường ray 2 rìu lệch nửa chu kỳ** + gai giữa → nhện dưới mái + Stalker |
| **CP6** | 82 | hũ / thùng |
| Boss | 92…112 | Demon bậc 3 (đấu trường 20 u) |
| Exit | 116 | → Level6 |

## 6d. Level 6 — "Drowned Aqueduct" (x −210 → 120, 330 u) — Act II

Mục tiêu: khó nhất — 22 quái (Melee 3, Shield 3, Spider 4, Stalker 4, Bomber 3, Axeman 2, Exploder 2, Knight 1), tinh anh 40–50%, **Knight ép tinh anh**, 6 đền, 2 câu đố, 35 bẫy (17 gai, 4 rìu, 4 tháp tên, 3 thùng nổ, 7 bục sụp). Boss **Unmaker bậc 2** (máu ×1.5, damage ×1.25). Theme `L3` (tím lạnh). (Từng là màn cuối; từ LV-09 → Level7.)

| Đoạn | x | Nội dung |
|---|---|---|
| 1 | −208…−160 | Hũ / thùng, MeleeEnemy → 4 gai sóng → Khiên thủ → **vòm cầu dẫn**: bệ một chiều dài 3.6 (lên từ bệ 1.8) — lối dưới có **2 nhện treo dưới bệ**, lối trên có Stalker |
| **CP1** | −160 | |
| 2 | −155…−108 | **Cầu bục sụp giữa 2 tháp tên bắn chéo** (vực 13, 4 bục; tháp bờ trái bắn theo lưng, bờ phải bắn trước mặt) → **kênh nước cao 4 lên bằng bệ trung gian 2.0** (assist `stairs`, lần đầu dùng), Lính ném bom trên kênh → **câu đố 1**: bia trên mái 5.6 chỉ bắn thấy từ cuối kênh; 2 gai dưới mái, Khiên thủ + thùng nổ gác cổng |
| **CP2** | −105.5 | |
| 3 | −98…−66 | **Hành lang 3 rìu lệch 1/3 chu kỳ** (phase 0 / 1.06 / 2.11, chung một dầm) → Stalker → **bãi ngập 8 gai sóng**, đi trên 3 bệ một chiều 1.8 → thang lên cầu dẫn cao 7 |
| **CP3** | −60 (cầu dẫn) | |
| 4 | −54…−8 | Stalker, nhện dưới mái trên cầu dẫn → **nhịp gãy** (vực 10 ở độ cao 7, 3 bục sụp 7.4) → Lính ném bom → bậc xuống 5 / 3 (Stalker) |
| **CP4** | −6 | |
| 5 | 0…44 | **Knight ép tinh anh giữa 2 tháp tên bắn chéo** (0 bắn phải, 16 bắn trái) + thùng nổ cạnh Knight → hầm nhện (MeleeEnemy, thang lên mái có bình máu) → **cặp Lính tự nổ** → **câu đố 2**: bia treo trên vách cổng, bắn **qua dưới xà rìu** (rìu quét ngang đường đạn), 2 gai |
| **CP5** | 46 | |
| 6 | 51.5…76 | Cặp Axeman + gai → MeleeEnemy → 2 tầng (bệ 1.8 hũ → 3.6 Lính ném bom, thùng nổ dưới) → Khiên thủ |
| **CP6** | 82 | hũ / thùng |
| Boss | 92…112 | Unmaker bậc 2 (đấu trường 20 u) |
| Exit | 116 | → Level7 |

## 6e. Level 7 — "Void Spire" (x −180 → 120, 300 u) — Act II, leo dọc

Mục tiêu: màn **dọc** — 3 tầng (0 / 7–9 / 13), sàn chính đổi cao độ liên tục, 3 lần leo tháp (thang 0 → 7, bật tường 7 → 13). 23 quái (Stalker 4, Shield 4, Bomber 4, Axeman 3, Spider 3, Exploder 3, Knight 2), tinh anh 40–50%, **Knight ép tinh anh**, 6 đền, 2 câu đố, 18 bẫy (7 gai, 1 rìu, 2 tháp tên, 3 thùng nổ, 5 bục sụp) — ít bẫy hơn L6, độ khó dồn vào quái + địa hình cao. Boss **Unmaker bậc 3** (máu ×2, damage ×1.5). Theme `L3`, xu ×6.5. Chỉ dùng key / prefab có sẵn (không bệ di chuyển, không tường nứt).

| Đoạn | x | Nội dung |
|---|---|---|
| 1 | −178…−140 | Hũ / thùng, Stalker → 3 gai sóng → Khiên thủ → **tháp 1**: thang lên 7 (Lính ném bom) → bật tường (trụ treo 9.2–13) lên đỉnh 13 |
| **CP1** | −137 (đỉnh 13) | |
| 2 | −130…−88 | Stalker trên đỉnh → bậc xuống 11 / 9 → **hành lang tầng 2** (cao 9): nhện dưới xà, Khiên thủ + thùng nổ, Lính tự nổ → **cầu gãy ở độ cao 9** (vực 10, 3 bục sụp 9.4), tháp tên bờ bên kia bắn vào bục |
| **CP2** | −85 (cao 9) | |
| 3 | −80…−58 | Bậc xuống 6 (Lính ném bom) / 3 / 0 → **câu đố 1**: bia trên đỉnh **khối treo** (2.2–6, đi dưới được, 2 gai dưới) — chỉ bắn thấy từ bậc 6 trước khi xuống (dưới đất / bậc 3 bị chính khối che) → Axeman gác cổng |
| **CP3** | −54 | |
| 4 | −51…−8 | Khiên thủ + thùng nổ + Lính tự nổ → **tháp 2**: thang lên 7 (Stalker) → bật tường lên 13 (Lính ném bom, bình máu) → **cầu gãy ở độ cao 13** (vực 8, 2 bục sụp) xuống gờ 11 có tháp tên |
| **CP4** | −5 (cao 8) | |
| 5 | 1…45 | Bậc xuống 5 (Lính tự nổ) / 3 / 0 → **Knight ép tinh anh** + thùng nổ → Axeman → nhện dưới mái → **câu đố 2**: bia treo cao 7 trên vách cổng, mái thấp (3.3–4.2) che đường bắn từ dưới đất — leo 3 bệ một chiều 1.8 / 3.6 (Stalker) / 5.4 hoặc đứng trên mái để bắn; 2 gai, nhện dưới mái |
| **CP5** | 48 | |
| 6 | 51…79 | Khiên thủ → **tháp 3**: thang lên 7 (Lính ném bom) → gờ 5 có rìu → bậc 3 (Axeman) → Knight |
| **CP6** | 82 | hũ / thùng |
| Boss | 92…112 | Unmaker bậc 3 (đấu trường 20 u) |
| Exit | 116 | → Level8 |

## 6f. Level 8 — "Throne of Ash" (x −220 → 120, 340 u) — màn cuối Act II

Mục tiêu: màn kết — 3 đoạn **ôn tập** chủ đề Act II (mỏ tro → cầu dẫn → tháp) → **mini-boss giữa màn** (Knight ép tinh anh trên sàn bọc gai, đặt như quái thường, không phải đấu trường code) → câu đố 2 → boss. 25 quái (Bomber 4, Exploder 4, Spider 4, Stalker 3, Shield 3, Axeman 3, Melee 2, Knight 2), tinh anh 45–55%, 6 đền, 2 câu đố, 22 bẫy (9 gai, 3 rìu, 4 tháp tên, 2 thùng nổ, 4 bục sụp). Boss **Demon bậc 4** (máu ×2.5, damage ×1.75). Theme `L4`, xu ×7. finalLevel → menu. Boss mới / boss đôi trong spec cần art + code → chưa làm, dùng Demon bậc 4.

| Đoạn | x | Nội dung |
|---|---|---|
| 1 — ôn mỏ tro | −216…−168 | Hũ / thùng, MeleeEnemy → 3 gai sóng → Axeman → **miệng mỏ bậc thang** (2 → 4 → 6 → 4 → 2): Lính ném bom + tháp tên trên đỉnh |
| **CP1** | −164 | |
| 1 (tiếp) | −160…−112 | **Hầm sập** (trần 3.3): 2 nhện, **cặp Lính tự nổ**, thùng nổ ở cửa, thang lên mái (bình máu) → **giếng mỏ**: thang lên 7 → bật tường lên 13 (Lính ném bom) → bậc 10 (Lính tự nổ) |
| **CP2** | −110 (cao 7) | |
| 2 — ôn cầu dẫn | −106…−66 | Bậc 3, Stalker → **vực 7 + 2 bục sụp giữa 2 tháp tên bắn chéo** → **câu đố 1**: bia bên kia vực (cao 1.5 trên gờ 3), bắn từ mép vực trước khi nhảy, cổng ngay sau → Khiên thủ + thùng nổ → **vòm**: bệ 4.8 → bệ một chiều dài 6.6 (Stalker), 2 nhện treo dưới |
| **CP3** | −64 | |
| 2 (tiếp) | −61…−42 | **Hành lang 3 rìu lệch 1/3 chu kỳ** (phase 0 / 1.06 / 2.11, chung dầm) → Khiên thủ + Axeman |
| 3 — ôn tháp | −35…23 | MeleeEnemy → thang lên 9 (Stalker) → bật tường (trụ treo 11.2–15) lên **đỉnh 15** (Lính ném bom) → bậc 12 / 9 → **vực 7 ở độ cao 9, 2 bục sụp hạ dần** (8.4 → 7.6) xuống gờ 6 (Lính tự nổ + tháp tên) → bậc 3 / 0 |
| **CP4** | −11 (đỉnh 15) | nằm giữa đoạn 3 |
| **CP5** | 28 | ngay trước mini-boss |
| 4 — mini-boss | 31…47 | **Knight ép tinh anh** (x 39) trên sàn phẳng, 2 cặp gai lệch nhịp ở hai đầu (31–32, 46–47) |
| 5 | 51…78 | **Câu đố 2**: bia trên đỉnh **"ngai" treo** (khối 2.2–7, đi dưới được, 2 gai dưới) — dưới đất bị chính khối che, phải leo 3 bệ một chiều 1.8 / 3.6 (Lính ném bom) / 5.4 → cổng → Axeman, Khiên thủ, Knight |
| **CP6** | 82 | hũ / thùng |
| Boss | 92…112 | Demon bậc 4 (đấu trường 20 u) |
| Exit | 116 | "VICTORY!" → menu chính |

### Đường cong Act II (đếm từ json; tinh anh TB = trung bình eliteChance, ép tinh anh tính 1)

| | Level4 | Level5 | Level6 | Level7 | Level8 |
|---|---|---|---|---|---|
| Dài | 298 | 310 | 330 | 300 (dọc) | 340 |
| Quái (ép tinh anh) | 18 (1) | 20 (1) | 22 (1) | 23 (1) | 25 (1) |
| Tinh anh TB | 0.38 | 0.43 | 0.48 | 0.48 | 0.51 |
| Bẫy (gai / rìu / tháp tên / TNT / bục sụp) | 31 (17/1/3/3/7) | 33 (16/3/4/4/6) | 35 (17/4/4/3/7) | 18 (7/1/2/3/5) | 22 (9/3/4/2/4) |
| Đền / khoảng hồi sinh lớn nhất | 5 / 54 | 6 / 52 | 6 / 54.5 | 6 / 53 | 6 / 54 |
| Boss | Unmaker bậc 1 | Demon bậc 3 | Unmaker bậc 2 | Unmaker bậc 3 | Demon bậc 4 |
| Hệ số xu | 4 | 5 | 6 | 6.5 | 7 |

## 7. Cách dựng lúc chạy (không cần mở Editor)

- `Assets/Scenes/Level1..4.unity` = bản sao byte của SampleScene (guid mới). Build Settings: MainMenu, Level1, Level2, Level3, Level4, SampleScene.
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
