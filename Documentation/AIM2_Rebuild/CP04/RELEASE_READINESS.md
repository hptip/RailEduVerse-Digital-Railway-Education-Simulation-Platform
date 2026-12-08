# Trạng thái CP04

Ứng viên v4 có sẵn và giữ v3 làm rollback. Phạm vi nghiệp vụ/runtime đã kiểm có thể nghiệm thu thử trên bản sao. Không cutover.

| Hạng mục | Trạng thái | Phạm vi |
| --- | --- | --- |
| CP04-A | PARTIAL | Giả định có nguồn và so bao ray. Chưa chốt thông số thiết kế cho mọi lớp hoặc tính chịu tải. |
| CP04-B | PASS trong phạm vi dữ liệu đã kiểm | Generator và logic, 83 bảng, registry v3, hai hướng hao mòn, kế hoạch và kiểm tra lại. |
| CP04-C | PARTIAL | Viewer có thêm thuộc tính, kế hoạch, phiếu và tài liệu theo revision. Một số form nghiệp vụ còn thiếu. |
| CP04-D | PARTIAL | XLSX C# theo loại/mẫu và toàn tuyến đã có. Luồng nhập chọn thay đổi và hoàn tác được kiểm trong Editor. Workbook nghiệp vụ riêng còn thiếu. |
| CP04-E | PARTIAL | Có vai trò đào tạo, quyền theo phạm vi và nội dung CDE theo revision. Chưa có CDE đa người dùng. |
| CP04-F | PARTIAL | Có build Windows, WebGL và APK, cả ba seed trùng hash v4. Windows Player khởi động Viewer ở chế độ dòng lệnh. APK có một lỗi xác thực OpenXR trong BuildReport. Chưa xác minh thao tác và lưu v4 trên Windows, trình duyệt hay Quest. |
| CP04-G | PARTIAL | RV01–RV04, S01–S16, các ca Excel/CDE và dữ liệu chạy thật. Chưa phủ toàn bộ NT01–NT12. |
| CP04-H | PARTIAL | Gói SQLite và bằng chứng. Chưa đủ điều kiện nghiệm thu toàn bộ ứng dụng. |
