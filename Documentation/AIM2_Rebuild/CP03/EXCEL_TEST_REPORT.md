# Excel AIM 2.0 v3

Python ngoại tuyến có xuất worksheet XLSX theo đoạn/hệ, loại, mẫu và stage hoặc một AssetID. Workbook có snapshot tin cậy trong cùng SQLite. Preview so sánh ba phía, giữ cột/dòng thiếu như no-op, xác thực quyền, revision và dữ liệu nhập. Apply kiểm fingerprint tệp đã xem, giao dịch và ghi audit. Rollback chặn khi có chỉnh sửa mới hơn.

Test thực dùng XLSX native và kiểm native number, Boolean FALSE, ngày Excel, hoán vị cột, dữ liệu nguyên trạng, lặp apply, rollback, xung đột, chặn công thức, vai trò sai và định nghĩa đã đổi. Thêm/đổi nhãn/ngừng/khôi phục/ước lượng ảnh hưởng trường tùy biến chạy trên database thử. Đổi loại bị chặn khi đã có dữ liệu, vì cần quy tắc chuyển có kiểm soát.

Chưa nối tính năng Excel v3 vào Unity Player, Web hoặc Quest. Chưa có export XLSX toàn tuyến, hồ sơ theo công việc và nhật ký trong triển khai v3 này.
