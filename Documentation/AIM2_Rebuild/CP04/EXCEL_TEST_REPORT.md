# Excel v4

File bằng chứng gồm `AIM2_v4_DanhMuc_ToanTuyen.xlsx`, `AIM2_v4_XuatMau_ThanhRay.xlsx` và `AIM2_v4_NhapMau_HaiThayDoi.xlsx`. Hai file mẫu giữ snapshot của phiên kiểm thử. Khi nghiệm thu nhập, xuất một file mới từ phiên đang dùng để có snapshot và revision hợp lệ.

Đã xuất trực tiếp từ bản v4 chưa thêm trường ngoài fixture. Viewer xuất 668 ray của D06-TRK và hai cột chỉnh sửa có sẵn. Workbook có sheet metadata veryHidden và snapshot nội bộ theo người lập, phạm vi, registry và revision. Các trường projection chỉ thay đổi qua phép đo.

Dùng Unity Play Mode bấm xuất và nhập qua event của các nút uGUI. Workbook thử có hai thay đổi. Preview chọn ghi một ô, bỏ một ô. SQLite lưu đúng một thay đổi. Hoàn tác đưa giá trị về trạng thái trước nhập. Số receipt và rollback đều bằng một. Thử ngoài Unity bằng Python XLSX kiểm xung đột, kiểu và scope. Lệnh xuất danh mục đọc đủ 49.208 AssetID duy nhất.

Runtime nối Excel theo loại/mẫu và xuất danh mục toàn tuyến. Ngân sách nhập mỗi part là 250.000 ô với kiểm kích thước gói và dữ liệu giải nén. Bản nhập đã xem trước nằm trong RAM trong thời gian người dùng xác nhận. Chưa stress toàn bộ các part nhập lớn trên WebGL/Quest hoặc thử trực tiếp Microsoft Excel. Các workbook nghiệp vụ riêng cho kết quả kiểm tra, lắp đặt, phiếu bảo trì và nhật ký chưa triển khai.
