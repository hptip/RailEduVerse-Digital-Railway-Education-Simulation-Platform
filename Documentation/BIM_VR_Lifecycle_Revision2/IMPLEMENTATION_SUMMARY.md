# Revision 2 · Bản ứng viên dữ liệu BIM và kho ảnh

Giữ registry 49.208 tài sản. 106 hồ sơ đại diện sau khi đối chiếu nguồn catalog, vai trò chi tiết, vật liệu, điều kiện lắp và kích thước bao. 6.561 gán mẫu thay đổi trong bản SQLite ứng viên. Danh sách trước/sau và mapping theo đoạn nằm trong Type_Consolidation.csv và Representative_Comparison.csv. Có 738 bản ghi vòng đời gồm hồ sơ lịch sử được giữ và hồ sơ bổ sung. 106 đại diện đều có bản ghi ở sáu giai đoạn. Nguồn và binding của model được bảo toàn.

Để thử trong Unity, giải nén ZIP và giữ BIM_Media cạnh BIM_Lifecycle_Revision2.sqlite. Dùng **Tools → UTT → BIM → AIM 2.0 · Bật bản thử**, chọn SQLite và mở QuanLyVongDoiTaiSan. Menu tạo bản sao thử, kiểm tra ảnh theo SHA-256 rồi đưa file vào kho thử. Dữ liệu dùng chung theo mẫu xuất hiện trong tab Thông số. Tab Vòng đời dùng tên giai đoạn và có album của từng hồ sơ.

BIM_Data.xlsx là file gốc. BIM_Data_Edited.xlsx có một chú thích ảnh đã chỉnh, có thể nhập vào bản sao mới từ cùng ứng viên. Giữ metadata và khóa ổn định. Sau khi nhập thành công, xuất workbook mới trước khi tiếp tục chỉnh. Ô trống giữ nguyên. File ảnh ở ngoài workbook. Những cột khóa kỹ thuật được ẩn mặc định và có thể hiện để tra mã.

Attribution ảnh. Viewer thanh ray.png là ảnh Game View của ứng viên trước và có nguồn MODEL_RENDER. Các ảnh trong QA_Fixtures dùng kiểm thử luồng ảnh trước và sau. Thư mục Screenshots là ảnh chụp thực tế khi chạy Revision 2 trong Unity. Xem TEST_RESULTS.csv để biết mức nghiệm thu theo nền tảng.
