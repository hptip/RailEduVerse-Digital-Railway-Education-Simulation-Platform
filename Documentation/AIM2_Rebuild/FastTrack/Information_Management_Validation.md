# Kiểm thử Quản lý thông tin và danh mục mã

Ngày 04/12/2026. Unity 6000.3.0f1. Bản đang kiểm thử sử dụng AIM SQLite v4 qua chế độ candidate.

## Kết quả thực tế

| Hạng mục | Kết quả | Bằng chứng |
|---|---|---|
| Registry | PASS | Đọc 49.208 AssetID. Tất cả khớp dự án, đoạn, hệ thống, vị trí, lớp và giới hạn đã cấp. Có 57 lớp, 8 hệ thống, 7 đoạn, 5 vị trí và 48.134 dòng alias. Số mã có diễn giải đã xác minh là một chỉ số riêng. TSW chưa tìm thấy trong tập nguồn truy vấn. |
| Toàn vẹn | PASS | So bản nguồn với bản thử đã tạo, đổi tên, ngừng dùng và khôi phục mã. SHA-256 cho Assets, AssetAlias, AssetCounters, ModelBinding và PropertyValues trùng nhau. SQLite quick_check trả ok và foreign_key_check trả 0 dòng. |
| Danh mục mã | PASS từng ca | Thêm mã chưa dùng, tra mã cũ ra cùng AssetKey, đổi diễn giải RAI, ngừng dùng, khôi phục, chặn sửa từ revision cũ, chặn mã trùng khác hoa thường, giải mã TSW với nhãn chưa xác minh. Chạy code thật với SQLite native trên bản sao. |
| Excel D06 | PASS xuất | Lọc D06 và TRK/Rail trả 668 tài sản. XML workbook có 668 dòng dữ liệu và 3 dòng đầu đề. |
| Excel danh mục mã | PASS xuất từ Play Mode | Nút xuất tạo được file XLSX có sheet 06_DanhMucMa, 48.380 dòng dữ liệu gồm các bí danh. Đây là bản xuất để đối chiếu. |
| Excel danh mục mã chỉnh sửa | PASS trong Play Mode và trên bản sao SQLite | Xuất workbook có snapshot, sửa diễn giải RAI, nhập, xem ba giá trị, áp dụng và hoàn tác qua nút. Thử tự động thêm các ca nhập lại không ghi, xung đột bỏ chọn mặc định, từ chối mã gốc bị sửa, chặn vai trò Operator, lưu qua mở lại và chặn hoàn tác lặp. |
| Excel hồ sơ D06 | PASS trên bản sao SQLite | Xuất 668 thanh ray. Workbook nguyên trạng cho 0 thay đổi. Workbook đã sửa cho đúng 2 thay đổi. Chọn ghi 1 dòng rồi hoàn tác và đối chiếu đúng giá trị cũ. Đường xuất và preview nạp dữ liệu theo hàng thay cho truy vấn từng ô. |
| Giao diện Editor | PASS từng ca | Sau khi reload, Play Mode có frame đang tăng. Gọi nút Quản lý từ Viewer mở được màn hình và thấy bộ lọc loại, nút xuất và danh mục. Nhập AssetID qua trường tra cứu hiển thị đúng sáu thành phần. Phép thử gọi Unity Button.onClick. Tọa độ bấm và hover bằng chuột chưa được kiểm tra. |
| Tải lớn | PASS truy vấn tổng hợp | SQLite in-memory, median 5 lần. 100.000 tài sản trả trang đầu 0,01 ms và trang gần cuối 4,49 ms, RSS tiến trình 57 MiB. 1 triệu tài sản lần lượt 0,02 ms, 46,43 ms và 158 MiB. Chỉ đo câu SQL phân trang, chưa đo DataGrid hoặc XLSX trên workload này. |

## Hạng mục còn mở

- Màn hình hiện mở từ Viewer. Lối vào từ menu có thể chạy riêng trước khi tải model, cây chung và điều hướng hai chiều theo AssetKey còn cần hoàn thiện.
- Bộ lọc đoạn, loại và từ khóa dùng chung giữa danh sách và bản xuất chỉ đọc. DataGrid ảo hóa, bộ lọc phạm vi/mẫu/trạng thái, chọn nhiều và cập nhật hàng loạt còn thiếu.
- Danh mục hỗ trợ tìm kiếm, xem số tài sản và nguồn, thêm mã, sửa diễn giải, ngừng dùng, khôi phục và nhập diễn giải/trạng thái từ workbook snapshot. Quản lý alias và quy trình cấp mã theo trạng thái ngừng dùng còn thiếu.
- Workbook tổng thể đủ các sheet nghiệp vụ và các chế độ xuất sự kiện còn thiếu. Workbook mẫu có snapshot ràng buộc với bản sao SQLite đã xuất, cần xuất lại từ phiên đang dùng trước khi kiểm thử nhập trên dữ liệu của người dùng.
- Windows Player và WebGL chưa kiểm thử trên thay đổi này. APK ngoài phạm vi. Chưa có kết luận release.

## Tệp bằng chứng

- [Màn hình Quản lý thông tin](Screenshots/Information_Management_PlayMode.png)
- [Giải mã AssetID](Screenshots/AssetID_Decoder_PlayMode.png)
- [Danh mục mã xuất từ Play Mode](Excel_Samples/DanhMucMa.xlsx)
- [Danh sách thanh ray D06](Excel_Samples/D06_Rail_Filter.xlsx)
- [Preview nhập diễn giải mã trong Play Mode](Screenshots/Code_Workbook_Preview_PlayMode.png)
- [Workbook hồ sơ D06 đã chỉnh sửa](Excel_Samples/D06_HoSo_DaSua.xlsx)
- [Workbook danh mục mã đã chỉnh sửa](Excel_Samples/PlayMode_Code_Modified.xlsx)
