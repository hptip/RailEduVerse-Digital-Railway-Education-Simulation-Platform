# Giả định dữ liệu nghiệp vụ

- Dữ liệu mới phục vụ đào tạo. Mốc hiện trạng mặc định là 01/12/2026. Mọi tổ chức trong kịch bản là vai trò giả lập.
- Mẫu được phân nhóm theo lớp, catalog và đoạn để quản lý dữ liệu. Mẫu chưa phải chứng nhận cùng quy cách chế tạo. Kích thước lấy theo bao hình học v1 và giữ đơn vị mm.
- Giá trị kiểm tra được cấu hình theo phương pháp và trạng thái của bài tập. Không dùng để xác nhận điều kiện khai thác, ngưỡng an toàn, sức chịu tải hoặc điện áp danh định thật.
- Lô, lắp đặt và nghiệm thu vật lý được liên kết qua từng nhóm mẫu. Hồ sơ ga mô tả phạm vi cấp công trình và bàn giao. Chưa cấp tài sản chi tiết bên trong ga.
- Phiếu bảo trì chỉ sinh khi có hư hỏng. Chi phí giả lập ghi một lần theo phiếu và đi lên phạm vi qua liên kết. Hồ sơ thay thế mặc định đang lên kế hoạch. Khi thực thi trong test, stock kế nhiệm có định danh nghiệp vụ, chưa tự cấp binding hình học.
- Theo dõi ngoài catalog trong backlog. Các tính chất kỹ thuật chưa có căn cứ vẫn Unknown. Không lấy dữ liệu nghiệp vụ từ SQLite cũ.
