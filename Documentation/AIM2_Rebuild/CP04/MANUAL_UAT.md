# Kịch bản nghiệm thu từng thao tác

| Mã | Thao tác | Dữ liệu và kết quả mong đợi |
| --- | --- | --- |
| UAT-01 | Bật bản thử. Mở Thông số. Chọn ray D06 từ danh mục hoặc model. | Dùng YTHL-D06-TRK-TL-RAI-000020. Panel hiện v4, AssetID đúng, highlight có một renderer. Thông số 49E1 danh nghĩa tách kích thước bao. |
| UAT-02 | Ở vai trò Vận hành, chọn **Xuất Excel → Theo loại đang chọn**. | Giữ phần 1. Excel có 668 thanh ray và hai cột chỉnh sửa mặc định. Metadata ẩn. |
| UAT-03 | Sửa hai ô ghi chú khác nhau. Nhấn **Nhập Excel**. | Preview liệt kê hai mục. Dùng **Sau**, **Chọn / bỏ**, **Ghi phần đã chọn**. Trạng thái báo đã nhập một ô. |
| UAT-04 | Mở Xuất Excel rồi nhấn **Hoàn tác lần nhập → Hoàn tác**. | Giá trị trước nhập được phục hồi. Lịch sử nhập vẫn còn. |
| UAT-05 | Chọn **Danh mục toàn tuyến**. | File chỉ đọc có 49.208 ID duy nhất. Không thể nhập file danh mục vào luồng B/C/I. |
| UAT-06 | **Vòng đời → Vận hành → Hao mòn ngang → Tạo kế hoạch**. | Đặt 2027-02-07. Danh sách ray có thêm một kế hoạch ngang, kế hoạch đứng còn nguyên. |
| UAT-07 | Chọn **Thêm kết quả**, nhập 1,25 mm cho kiểm tra đứng tại ngày không trùng trong kịch bản. Sau đó chuyển vai trò Kiểm tra và xác nhận. | Trạng thái chờ kiểm tra đến khi duyệt. Kết quả phù hợp quy tắc mô phỏng hư hỏng của phương pháp. Không thay kết quả đo ngang. |
| UAT-08 | Chuyển Vận hành, mở Bảo trì, chọn **Tạo phiếu → Giao cho tổ vận hành → Ghi kết quả sửa chữa**. | Nhập nội dung và gửi. Chuyển Kiểm tra để xác nhận đúng phiếu theo ngày. Có kết quả và nhật ký. |
| UAT-09 | Chuyển Thiết kế. Mở **Tài liệu / CDE → Tạo bản nháp**. Lưu một thân văn bản. | Revision v1 ở WIP. Chuyển Kiểm tra và chia sẻ. Chuyển Phát hành và phát hành. |
| UAT-10 | Trở về Thiết kế, mở tài liệu đã phát hành rồi chọn **Tạo revision**. | v2 giữ nội dung mới; v1 đọc lại đúng thân văn bản cũ. |
| UAT-11 | Vào Thông số, chuyển Phát hành và chọn **Thêm cho loại**. Thử đổi tên, ngừng và khôi phục. | Form hiện tác động theo loại. Không nhập khóa nội bộ. Sau đổi tên, workbook đã xuất trước đó bị yêu cầu xuất lại. |
| UAT-12 | Chọn hai ga, sáu đoạn, rồi chạy các chức năng 3D và tuyến tàu. | Liên kết và hành vi cũ giữ nguyên. Các case chưa chạy được đánh dấu riêng trong FUNCTION_INVENTORY.csv. |

Các ca đã chạy tự động và các ca cần nghiệm thu bằng tay được phân biệt trong TEST_RESULTS.csv.
