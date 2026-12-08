# Nghiệm thu thủ công

| Bước | Thao tác | Kết quả mong đợi | Trạng thái |
| --- | --- | --- | --- |
| NT01 | Đối chiếu một AssetID lá ở D01–D06 và cấp ga với CSV | Khóa cha và source khớp catalog. Một asset giữ cùng ID ở các representation. | Bằng chứng Editor ở checkpoint |
| NT02 | Chạy ba lệnh trong BACKUP_RESTORE_GUIDE | Shadow kiểm integrity và FK. Không có thuộc tính nghiệp vụ cũ. Số 0 và FALSE vẫn đọc được ở test fixture. | PASS tự động |
| NT03–06 | Chọn kịch bản, sinh nhóm đại diện rồi thực hiện hồ sơ từ lắp đặt đến bảo trì | Có lần kiểm tra, hư hỏng, công việc, kết quả và lịch sử liên kết đúng asset | Chờ chức năng |
| NT07 | Gửi bản nháp, thử tự duyệt, trả về, rồi phát hành với tài khoản đúng quyền | Chặn tự duyệt. Có lý do trả về và lịch sử revision. Chỉ bản đã phát hành xuất hiện trong hồ sơ vận hành. | Chờ chức năng |
| NT08 | Xuất một nhóm, sửa ô và reorder, preview rồi giả lập một sửa đồng thời | Có đúng số thay đổi. Không ghi ô trống. Xung đột được báo trước khi ghi. | Chờ chức năng |
| NT09–10 | Chọn đúng asset từ cây và model trên PC, Web và Quest. Lưu rồi reload Web cùng origin. | ID ổn định, highlight đúng, dữ liệu đã lưu còn sau reload. | Chờ tích hợp |
| NT11–12 | Khôi phục bản thử rồi chạy Viewer, tuyến, sa bàn và lớp học | Dữ liệu phục hồi khớp bản đã kiểm. Các luồng ngoài AIM vẫn hoạt động. | Restore SQLite PASS, runtime chưa chạy |
