# Quái mới Act II + đánh bóng (2026-12-22)

Yêu cầu user: "Đánh bóng các thứ đang dở" + "Thêm loại quái cho Act II" — chọn: Hồn tro bay, Pháp sư hộ vệ, Sâu dung nham độn thổ.

## Vì sao
Act II (Level5–8) chỉ dùng lại quái Act I; game chưa có quái bay / quái hỗ trợ / quái dưới đất. Mỗi loại mới buộc người chơi dùng một kỹ năng khác: cung + đánh trên không (Wraith), chọn mục tiêu ưu tiên (Acolyte), né / nhảy đúng lúc (Burrower).

## Quái

### EN-20 Ash Wraith (Hồn tro bay)
- Hồn ma tro xám, áo choàng rách, mắt than hồng, nửa dưới tan thành khói. Cao ~1.8u. Bay, không trọng lực.
- Art: `idle` (lơ lửng, loop) · `fly` · `tellDive` (co người, mắt sáng) · `dive` (lao chéo xuống, vuốt chìa) · `hit` · `death` (tan thành tro, rơi).
- Hành vi: lơ lửng cao hơn mục tiêu ~2.5u, giữ khoảng ngang 2–4u (ngoài tầm chém đất). Đòn `Dive`: báo hiệu 0.5s, lao thẳng tới vị trí mục tiêu chốt lúc hết báo hiệu (~12 u/s), chạm = 10 damage, rồi bay lên lại (recovery 0.6s). Máu 30. Trúng đòn bị đẩy lùi như thường; chết thì rơi xuống (bật trọng lực).
- Không bị vực / mép chặn; không chui xuyên tường (Wall / Ground chặn).

### EN-21 Cinder Acolyte (Pháp sư hộ vệ)
- Pháp sư áo choàng đỏ sẫm, mặt nạ xương, cầm trượng có lồng than. Cao ~2.0u.
- Art: `idle` · `walk` · `cast` (giơ trượng — dựng khiên) · `castFire` (cắm trượng xuống đất — gọi lửa) · `hit` · `death`. FX khiên: vòng lửa bao quanh quái được che (vẽ code hoặc frame FX).
- Hành vi: giữ xa (`keepAwayDistance` ~5, đòn Retreat khi bị áp sát). Đòn `Ward`: dựng khiên cho 1 quái đồng minh gần nhất (≤ 6u, chưa có khiên, không phải Acolyte khác): quái đó chặn mọi damage (IDamageBlocker, `OnBlocked`) tới khi Acolyte trúng đòn / chết, hoặc sau 10s. Cooldown 6s; không có đồng minh hợp lệ thì không dùng. Đòn `Flame`: 1 cột lửa (FlamePillar có sẵn) dưới chân mục tiêu, 10 damage. Máu 35.

### EN-22 Magma Burrower (Sâu dung nham độn thổ)
- Sâu đá bazan, khe nứt dung nham, hàm tròn răng obsidian. Cao ~1.6u (thân dài ~2.4u).
- Art: `idle` · `walk` (bò) · `burrow` (chui xuống đất) · `emerge` (phóng lên khỏi đất, há hàm — đòn trồi) · `bite` · `hit` · `death`.
- Hành vi: đòn `Bite` cận chiến 8 damage. Đòn `Burrow` (tầm 3–10u): chui xuống (bất tử, không va chạm với player), bò ngầm về dưới chân mục tiêu ~5 u/s tối đa 2.5s (gò đất / bụi chạy theo, dừng ở mép vực / tường), báo hiệu 0.6s tại chỗ (vệt nứt `hazard_warning`), trồi lên: 14 damage + hất tung, rồi hồi 0.8s. Máu 45.

### Rải màn
Level5–8 qua `Docs/levels/build_levels.py` (thêm key vào `ENEMY_KEYS`, `LevelRegistry`): Wraith ở đoạn có vực / bệ cao, Acolyte đứng sau quái cận chiến, Burrower trên nền phẳng dài. Mỗi màn 2–4 con mới, không đổi số quái tổng quá ±3. Test kinh tế xu (`CoinEconomyTests`) phải còn pass.

## Đánh bóng (PL-01)
- Gắn FX có art nhưng chưa dùng: vòng lặp cháy / choáng / đóng băng (`burn_loop`, `stun_loop`, `freeze_crust`) khi status effect đang bật; `phase_burst` khi quái đổi phase; `enemy_spawn` khi quái triệu hồi xuất hiện; `exit_portal` ở cổng ra khi mở; `hazard_warning` thay / thêm vào báo trước của GroundHazard; `fx_parry` khi đỡ đòn thành công; `fx_upgrade` khi nâng cấp ở đền / nâng bộ.
- Xác boss còn tint enrage khi chết.
- Ash King: góc búa lệch giữa `tellSlam` → `slam`; vương miện lửa làm chiều cao lệch ±0.2u.
- Test `LevelContentTests.Spider_HangsThenDropsWhenHit` thỉnh thoảng fail (nghi bẫy trong LevelContent chạy theo `Time.time` trúng nhện, như FeelPlayTests).

## Ngoài phạm vi
Không đổi boss, không đổi chỉ số quái cũ, không thêm màn.
