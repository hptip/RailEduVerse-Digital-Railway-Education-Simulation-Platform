# Kết quả kiểm thử tại checkpoint

Bốn ca Python chạy thành công với registry snapshot hiện hành và bằng chứng Unity. Ca đọc kiểu kiểm số 0 và FALSE, sau đó chèn giá trị Boolean bất hợp lệ và xác nhận cả giao dịch bị rollback. Ca restore mở một database mới rồi đối chiếu integrity, số dòng và fingerprint. Ca identity dùng EXCEPT hai chiều qua sáu bảng gốc. Ca bằng chứng Unity đối chiếu các occurrence SO 201 và kiểm số lượng mesh ray, Renderer cầu.

Các script chỉ đọc trong Unity xác nhận scene, catalog, hai ga và prefab C056/SO 201. Phép thử mở SQLite shadow trong Editor bị chặn quyền đọc. Khi thử sao chép sang Temp, Unity trả UnauthorizedAccessException với tệp shadow. Version SQLite Editor lấy được từ kết nối in-memory. Chưa có phép đo trên SQLite WASM hoặc kính.

Lỗi parser đếm nhầm segment vào block ray và lỗi URI lần tạo shadow đầu đã được sửa và chạy lại. Tệp SQLite rỗng của lần thử lỗi là output sở hữu riêng của tác vụ, đã xác minh 0 dòng registry rồi dọn 122.880 byte. Các bài chưa thực hiện ghi trong TEST_RESULTS.csv.
