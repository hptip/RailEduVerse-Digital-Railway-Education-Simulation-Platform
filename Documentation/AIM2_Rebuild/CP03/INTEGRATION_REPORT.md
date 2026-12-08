# Tích hợp ứng dụng AIM 2.0

Ứng viên v3 chạy trong panel Thông số/Vòng đời của Viewer. Repository dùng SQLite, resolve AssetKey, mã asset, mã legacy, alias và khóa cây. Truy vấn không cần kích hoạt Detailed. Nguồn mẫu và giá trị hình học được hiển thị cùng trạng thái Unknown. Vận hành ghi riêng kết quả cá thể và tổng hợp phạm vi.

Các thao tác runtime hiện có gồm đọc hồ sơ, mở tài liệu, chuyển trạng thái CDE với quyền offline, ghi phiếu kiểm tra, xác nhận độc lập, mở phiếu bảo trì, giao cho tổ vận hành, ghi kết quả theo phương pháp mẫu và xác nhận. Quyết định lưu vào dữ liệu riêng của ứng viên. Không gắn kho v3 vào tuyến chạy tàu.

Python và C# có kiểm thử đối chiếu các kết quả kiểm tra/bảo trì và CDE trên fixture giống nhau. Hủy và chỉnh phép đo có service Python; chưa nối thao tác này vào UI C#. Nhật ký XLSX và dữ liệu trường tùy biến có công cụ XLSX offline, chưa nối workflow v3 này vào nút Excel trong Player.
