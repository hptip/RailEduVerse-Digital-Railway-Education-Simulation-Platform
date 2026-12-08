# Trạng thái nghiệm thu CP03

**CP03 chưa đạt toàn bộ điều kiện nghiệm thu.** Database ứng viên và bằng chứng kiểm định có thể sử dụng để rà soát dữ liệu đào tạo. Chưa cutover.

| Phạm vi | Trạng thái | Bằng chứng hoặc phần còn thiếu |
| --- | --- | --- |
| CP03-A · Lỗi nghiệp vụ | PASS các ca đã chạy | RV01–RV04 tái hiện và đạt sau sửa; kiểm số hữu hạn, miền đo, phiên bản, sửa/hủy và ngày. |
| CP03-B · Thư viện kỹ thuật | PARTIAL | 57 lớp và 103 nhóm mẫu có trường chuyên biệt. Một số đại lượng danh nghĩa còn Unknown, hao mòn ngang chưa có chuỗi số liệu riêng. |
| CP03-C · Database và sinh dữ liệu | PARTIAL | Tạo v3 toàn registry, 185 tài liệu có nội dung, lịch sử nhiều lượt. Chưa có kế hoạch chuẩn và ca hoàn thành thi công chậm chi tiết. |
| CP03-D · Kiểm định | PASS phạm vi đã chạy | S01–S16 trên toàn v3, validator, hồ sơ hiệu lực đủ 57 lớp và chỉ số tách riêng. |
| CP03-E · Repository | PASS ở Play Mode | Đọc được qua registry và giữa các Zone, lưu thử qua repository. Bản standalone và VFS chưa được nghiệm thu. |
| CP03-F · UI quản lý | PARTIAL | Đã kiểm panel hồ sơ, luồng kiểm tra và phiếu. Còn UI chỉnh/hủy đo, chi phí, thuộc tính động và các thao tác toàn app. |
| CP03-G · Excel và CDE | PARTIAL | XLSX B/C/I và rollback chạy ngoại tuyến. CDE chạy trong ứng viên Unity. Excel chưa nối UI v3 và thiếu các chế độ xuất tổng hợp. |
| CP03-H · Build và nền tảng | PARTIAL | Đã kiểm Play Mode và persistence SQLite. Chưa đạt cổng build đầy đủ, chưa chạy PC Player, WebGL/IndexedDB hoặc Quest. |
