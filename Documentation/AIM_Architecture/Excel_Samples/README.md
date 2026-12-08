# Dùng bộ mẫu để nghiệm thu hợp đồng Excel
Các workbook thuộc phiên bản thiết kế AIM-design-1. Mở sheet đầu để đọc. Fixture 01–08 trích SQLite candidate; ca 09–11 dùng dữ liệu thay đổi giả lập có chủ ý. Giá trị ngày và kết quả lấy từ kịch bản đào tạo. Không sử dụng các bản ghi này làm chứng nhận thực tế.

|File|Thao tác của người thử|Kết quả mà importer tương lai phải trả|
|---|---|---|
|01_Catalog|Mở hoặc thử nhập bản báo cáo|Xem được 8 asset, từ chối cập nhật qua chế độ View.|
|02_ThanhRay|Đọc trị kỹ thuật và nguồn mẫu theo AssetID|Giữ owner là mẫu. Không tạo override cho các số đo hiện có.|
|03_Cau|Đối chiếu key, đơn vị và thông số cầu|Đủ khóa liên kết, trường chỉ đọc được bảo vệ.|
|04_NhieuGiaiDoan|Lọc D06-TRK theo giai đoạn|Hiện gói và ngày theo phạm vi, từng kết quả bảo trì riêng hàng.|
|05_KiemTra|Nhập hai lần đúng cùng EventID|Không tạo lần kiểm tra thứ hai. Thay payload cùng ID buộc hiệu chỉnh có lý do.|
|06_BaoTri|Nhập lại kết quả đã có cho WorkOrder|Không nhân đôi kết quả hoặc tự mở lại công việc đã đóng.|
|07_Ma|Preview các mã có revision hiện tại|Tệp nguyên trạng = 0 thay đổi. Đổi diễn giải cần publisher và preview số asset.|
|08_MaTran|Đọc và nhập lại các cặp class–field|Không tạo rule thứ hai cho cùng khóa.|
|09_ThemThuocTinh|Chọn tạo định nghĩa mới, xác nhận kiểu số và mm|Một field mới + một rule cho TRK/Rail; replay cùng job không tăng số dòng.|
|10_Conflict|Tạo field sandbox, B=10, sửa C=12, nhập 13|Bỏ qua giữ 12. Chọn Excel ghi 13. Hoàn tác có điều kiện về 12.|
|11_Loi|Nhập “mười ba” vào field số|Lỗi gắn ô và asset, xác nhận không thể ghi lỗi, dữ liệu vẫn 12.|

EXPECTED.json ghi preconditions, giá trị mong đợi và số dòng chính xác theo fixture. Khi triển khai adapter, test runner tạo snapshot trong **DB clone** từ baseline ghi ở JSON; meta fixture không cấp quyền ghi. Kiểm riêng tương thích ngược bằng D06_HoSo_Mau.xlsx và workbook code snapshot v4 trong Documentation/AIM2_Rebuild/FastTrack/Excel_Samples. Phép kiểm đã chạy ở giai đoạn thiết kế là mở lại file, so giá trị đã ghi, kiểm cấu trúc/metadata; các outcome nhập là tiêu chí cho Sol.
