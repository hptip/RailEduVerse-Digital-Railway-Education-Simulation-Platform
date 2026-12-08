# Nối QR với hồ sơ BIM

QR nên chứa định danh hồ sơ ổn định trong phạm vi dự án. Mã đoạn Dxx tra trong Sections. Zone_### chỉ là vùng nạp model Unity. Vị trí thực địa tương lai cần định danh và dữ liệu nguồn riêng trước khi gắn ảnh hay tọa độ.

Ứng dụng có thể dùng Resolve(AssetID) và TrainingTargetExists(loại, mã) để kiểm tra đích. TrainingMedia nhận loại và mã đích, ví dụ Section và D06, rồi trả ảnh đã gắn. MediaID bất biến theo SHA-256. Đường dẫn Originals/... là nội bộ và tương đối với BIM_Media.

Trình triển khai QR sau này cần một lớp định tuyến resolve định danh với xác thực phù hợp. Kho hiện tại lưu và xác minh ảnh cục bộ.
