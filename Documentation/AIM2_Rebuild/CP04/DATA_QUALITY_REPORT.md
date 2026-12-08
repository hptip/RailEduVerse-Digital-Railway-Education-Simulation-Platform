# Chất lượng dữ liệu v4

Đối chiếu 83 bảng nghiệp vụ và toàn bộ schema bằng fingerprint logic. Bảng identity dùng baseline v3 đã duyệt, gồm khóa, alias, quan hệ, coverage, binding và kích thước bao. Không có khóa ngoại lỗi. Hồ sơ mẫu lấy trực tiếp từ SQLite cho 57 lớp và sáu đoạn.

V4 có 51 giả định thiết kế theo mẫu, bao gồm bộ profile ray danh nghĩa và nguồn điện tiếp xúc nhất quán. 668 thanh ray có dữ liệu hao mòn ngang giả lập riêng bên cạnh đo đứng. Đo ngang không ghi đè projection đo đứng. Các ca hiện hành đọc phương pháp riêng.

Có 20 kế hoạch chuẩn theo gói và các bản ghi tiến độ thực thi. Năm gói có ngày kết thúc thực tế sau mốc chuẩn. Các tình huống chất lượng phân biệt lần Rework trước lần AcceptedForTraining. Giữ căn cứ bố trí áp dụng theo phạm vi nhóm, không sinh ồ ạt hồ sơ bảo trì cho từng chi tiết.

S13 so schema và hash logic trên toàn bộ bảng. Có thể đổi layout trang mà giữ cùng nội dung. Timestamp của bản ghi SQLite vào fingerprint chính xác; metadata thời điểm tạo ZIP chỉ nằm trong manifest phát hành.
