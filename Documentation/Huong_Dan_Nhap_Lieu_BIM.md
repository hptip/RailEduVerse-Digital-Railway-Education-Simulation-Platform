# Hướng dẫn nhập liệu BIM cho tuyến Yên Tử – Hạ Long

Mở `YTHL-BIM-AIM-REVIEW-PROFILES.xlsx` bằng Excel desktop. Lưu một bản riêng dưới định dạng `.xlsx` để điền thử. Workbook lấy trực tiếp từ registry và dữ liệu ứng viên của tuyến. Các trường đã được chuẩn bị theo loại, gồm thông số và sáu giai đoạn vòng đời.

1. Mở `01_DanhMuc`. Lọc theo **Đoạn**, **Loại** hoặc tìm theo **Mã tài sản**. Cột **Sheet nhập liệu** chỉ nơi điền thông số và sáu giai đoạn vòng đời của từng loại tài sản.
2. Trong sheet đó, lọc đúng hàng rồi điền vào các cột nghiệp vụ. Dùng đơn vị ghi trên tiêu đề hoặc tra `TuDienThuocTinh`. Ví dụ, với trường dùng mm, nhập `1250` cho 1,25 m. Điền ngày theo `YYYY-MM-DD`. Với cột lựa chọn, chọn giá trị từ danh sách.
3. Dùng **`?`** khi thuộc tính có áp dụng nhưng chưa biết giá trị. Giữ những ô trống sẵn nếu thuộc tính không áp dụng. Khi chủ động làm trống một ô có dữ liệu trong bản xuất, trình xem trước sẽ kiểm tra đây là thao tác xóa thuộc tính trên hàng đó. Giữ nguyên ô bạn muốn để nguyên. Bỏ một hàng, cột hoặc sheet khỏi workbook không xóa dữ liệu trên hệ thống.
4. Để điền hàng loạt, lọc phạm vi trước, chọn các ô đang hiển thị và dùng chức năng điền hoặc dán giá trị của Excel. Đặt tên cột mới ở dòng tiêu đề trong sheet loại. Một tên đơn tạo trường **Văn bản** trong **Thông số**. Dùng dạng `Thiết kế | Chiều sâu lớp phủ | Số | mm` để chọn nhóm, kiểu và đơn vị. Các kiểu nhập cột mới gồm **Văn bản**, **Số**, **Ngày** và **Có/Không**. Dùng đơn vị cho cột **Số**. Để trống dòng mã ẩn của cột mới.
5. Thêm sự kiện bằng một hàng mới trong `NhatKy`. Dùng AssetID hiện có, ghi giai đoạn, loại sự kiện, ngày, nội dung và kết quả nếu có. Để trống **EventID** của sự kiện mới. Giữ nguyên EventID của các hàng đã có.
6. Giữ nguyên mã tài sản, mã cha, đoạn, loại, khóa và tham chiếu mô hình, tên sheet hệ thống và các dòng mã cột ẩn. Không chèn hoặc ghi đè các dòng tiêu đề hệ thống.
7. Lưu dưới dạng `.xlsx` và gửi lại tệp này. Người nhập sẽ xem đối chiếu giữa bản đã xuất, dữ liệu hiện tại và nội dung bạn điền trước khi áp dụng.

Kích thước bao lấy từ mô hình 3D được bảo vệ. Điền chiều dài, bề dày, độ cứng hoặc cao độ thiết kế vào trường nghiệp vụ tương ứng. Các tài liệu tham khảo giúp chọn thuộc tính. Giá trị về kiểm tra, nghiệm thu, bảo trì và chứng nhận cần nguồn kiểm chứng.

## Phiếu thử dành cho chuyên gia BIM

Trong Excel desktop, thử tìm một mã có sẵn, lọc một đoạn và một loại, đi đến sheet nhập, giữ cố định tiêu đề khi cuộn, nhập số đúng đơn vị, dùng danh sách lựa chọn, điền hàng loạt, đặt tên một thuộc tính mới, thêm một sự kiện và lưu mở lại file. Ghi lại phiên bản Excel, thao tác trục trặc, sheet và ô tương ứng. Có thể ghi các giá trị thử vào bản riêng. Gửi lại workbook và ghi chú để hoàn tất T30.
