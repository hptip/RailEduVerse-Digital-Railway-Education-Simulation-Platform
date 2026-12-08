# Nghiệm thu Quản lý thông tin

Dùng Scene QuanLyVongDoiTaiSan với SQLite v4 candidate. Các workbook mẫu trong gói minh họa cấu trúc và kết quả. Để nhập thử, xuất workbook mới từ đúng kho đang mở để có snapshot của phiên đó.

## Danh sách tài sản

1. Bấm **Quản lý** trong Viewer. Màn hình mở với bảng có bốn cột Mã tài sản, Tên tài sản, Đoạn và Hệ thống.
2. Bấm **Chọn đoạn**, chọn **D06 · Đường ray Z021**, rồi mở **Loại tài sản** và chọn **RAI · Thanh ray**. Toàn bộ tập lọc có 668 tài sản. Bấm **Sau** để chuyển trang.
3. Bấm **Xuất kết quả lọc**. Workbook danh mục có 668 dòng tài sản dù đang ở trang sau. Đây là bản xuất để xem và đối chiếu.
4. Chọn một dòng để mở hồ sơ. Mở **Thông số**, sau đó chọn từng giai đoạn. Trường hợp chưa có dữ liệu được hiển thị bằng thông báo trong panel.

## Nhập và hoàn tác workbook danh mục mã

1. Chuyển vai trò thử nghiệm sang **Phát hành**. Mở **Danh mục mã** rồi bấm **Xuất để cập nhật**.
2. Trong sheet `06_DanhMucMa`, tìm dòng mã RAI thuộc TRK. Sửa cột **Diễn giải** hoặc dùng đúng trạng thái **Đang dùng** hay **Ngừng sử dụng**. Giữ các cột khóa. Bỏ trống ô nếu muốn giữ giá trị hiện tại.
3. Lưu XLSX, chọn **Nhập cập nhật mã** và kiểm tra ba giá trị lúc xuất, hiện tại và đề xuất. Một dòng xung đột mặc định bị bỏ chọn. Nhấn lên dòng để chọn đề xuất và bấm **Xác nhận áp dụng**.
4. Dùng **Giải mã AssetID** với `YTHL-D06-TRK-TL-RAI-000020` để đối chiếu diễn giải mới. Nhập lại cùng file cho 0 dòng khi các giá trị hiện tại đã trùng đề xuất.
5. Mở **Hoàn tác nhập mã**, kiểm tra xác nhận rồi thực hiện. Giá trị quay về ngay trước lúc nhập. Thao tác bị từ chối nếu có mã trong lô đã được sửa sau lần nhập.

## Nhập và hoàn tác workbook hồ sơ

1. Chuyển sang vai trò **Vận hành**. Vào **Xuất Excel**, chọn D06, thanh ray và Thông số kỹ thuật.
2. Sửa hai ô có thể nhập ở hai tài sản khác nhau. Mở **Nhập Excel** và kiểm tra preview báo hai đề xuất.
3. Chỉ chọn một dòng và áp dụng. Kiểm tra tài sản đã chọn hiển thị giá trị mới, tài sản bỏ chọn giữ nguyên. Mở lại màn hình xuất và dùng **Hoàn tác lần nhập** để khôi phục giá trị.
