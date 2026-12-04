# Thiết kế: chiến đấu linh hoạt + rơi đồ + dựng lại màn 1 (2026-12-04)

Yêu cầu gốc (user): "tối ưu đòn đánh, tối ưu điều chỉnh hướng bắn cung (hiện tại khá cứng không tự do góc bắn). Phát triển thêm hệ thống đánh quái ra vật phẩm, căn chỉnh điều chỉnh lại map level đầu, hiện tại đang không hợp lý. polish lại visual và mở rộng phạm vi màn boss rộng hơn. Phát triển combo nhiều hơn tạo cảm giác chơi và linh hoạt"
Bổ sung: màn 1 "sắp xếp các quái nhỏ, obstacle, cửa sắt ... không hợp lý. đấu trường boss quá hẹp, vách ngăn quá xấu, bố cục có những phần bị thừa không cần thiết, các mảng đất lơ lửng player đang không nhảy lên được từ dưới lên"; "cột đá trồi lên đi. kiểm tra luôn lỗi slice skill người cúi xuống đủ tầm nhưng vẫn bị nhận dame". User duyệt toàn bộ đề xuất: "triển khai theo đề xuất".

Mục tiêu: game chơi linh hoạt, sướng tay hơn; màn 1 hợp lý. Không mở Unity Editor (batchmode test / build). Mỗi phần 1 commit + test, push origin main.
Phi mục tiêu: art animation mới (dùng lại frame), shop / save xu, đổi màn 2 ngoài đấu trường.

## Thứ tự + thiết kế từng phần
1. **FIX slide né đòn** (nguyên nhân: hitbox tròn của quái quét sát đất; đòn trượt reset collider đứng). Chọn B: `EnemyAttackSO.lowAttack` (đòn quét thấp: smash / cleave / overhead / shock / wing / spin / Stalker / hazard) vẫn trúng; đòn khác bỏ qua player đang "thấp" (`PlayerController.IsLowProfile` trong Slide + đòn trượt, giữ collider thấp suốt đòn trượt). Hazard / nổ / gai / đạn rơi luôn trúng. Phương án A (i-frame trượt) bị loại: né cả đập đất / gai.
2. **Cung**: góc trên đất −45..90 (`minGroundAngle`), tay + cung xoay mượt theo góc thật (frame bậc 15° gần nhất xoay thêm phần lẻ quanh vai), `assistCone` 15 → 6.
3. **Đòn đánh**: ra đòn cận chiến tự quay mặt + lướt nhẹ về quái gần nhất trong tầm (giới hạn quãng); huỷ đòn sang dash / nhảy sớm hơn (cửa sổ huỷ).
4. **Combo** (dùng lại frame + FX): giữ nút đánh = đòn nặng (charge); sau hất tung nối 3 đòn trên không; dash giữa combo không mất bước combo.
5. **Rơi đồ**: bảng rơi theo `EnemyDataSO` (chance): bình máu (vào túi), xu (đếm HUD, chưa lưu), bùa sức mạnh (×1.5 sát thương 10s); đồ bay hút vào player.
6. **Màn 1 + đấu trường**: rút ~190 → ~125u, mỗi yếu tố giới thiệu 1 lần rồi ghép; bệ một chiều (PlatformEffector2D) trong tầm nhảy (build_levels.py kiểm); quái đứng chỗ trống, không sát hố / bẫy; bia trước cửa sắt, bắn được. Đấu trường Demon ~20u (L2 Unmaker nới tương tự), dựng bằng code (không còn cố định scene); cột đá (tile tường) trồi lên khi vào trận, hạ khi boss chết; bỏ vách đỏ.
7. **Polish hình**: bệ có hình riêng, mép đất / vách hố, bụi khi cột trồi, đồ trang trí nền.

Phần để builder tự quyết: số liệu tuning cụ thể, bảng rơi từng quái, vị trí chi tiết trong màn (theo luật trên).
