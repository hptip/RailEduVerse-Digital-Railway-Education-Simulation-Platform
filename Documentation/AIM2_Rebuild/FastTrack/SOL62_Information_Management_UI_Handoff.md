# Bàn giao Sol 6.2 — UI Quản lý thông tin

Dùng [mẫu tương tác](Information_Management_Design.html) để duyệt bố cục. Mẫu dùng dữ liệu minh họa và hộp thoại mẫu. Dùng [thiết kế SQLite và Excel](SOL62_Database_Excel_Handoff.md) cho quy tắc dữ liệu và [báo cáo kiểm thử](Information_Management_Validation.md) cho các ca đã chạy.

## 1. Bố cục và trạng thái

Phong cách công cụ nghiệp vụ BIM. Thanh ứng dụng xanh đậm #122B43. Bảng nền trắng, viền xanh xám, hàng chọn xanh nhạt #E8F3FF. Màu hành động chính #1261A6 và nền #F3F7FA. Dùng font có đủ dấu tiếng Việt của project.

| Khu vực | Bố cục và thao tác |
|---|---|
| Thanh trên | Chọn dự án, đường dẫn, lối sang Khám phá BIM. Nếu candidate còn cần đổi vai trò giả lập, đưa vào trình đơn ghi rõ chế độ thử nghiệm. |
| Cây BIM trái | Rộng khoảng 230–250 px trên desktop. Tìm nhánh, mở/đóng, chọn theo cấp và cuộn riêng. Trạng thái chọn và focus phải dễ nhận biết. |
| DataGrid ở giữa | Tiêu đề phạm vi, tìm tên hoặc mã, lọc theo loại/mẫu, tùy chọn cột, chọn nhiều và Excel. Header cố định. Tên tài sản dễ đọc, AssetID ở dòng phụ hoặc cột riêng. |
| Hồ sơ bên phải | Khoảng 300–340 px. Tên, mã, đường dẫn cây, nút Giải mã. Các tab Tổng quan, Thông số, Vòng đời. Nút định vị và sửa nằm ở cuối panel. |
| Màn hình hẹp | Thu cây thành panel mở theo nút. Hồ sơ mở dạng drawer. Ưu tiên phần bảng và thao tác bàn phím. Kiểm 1280×720, 1440×900 và 1024×768. |

Khi chọn nhóm cha, bảng hiển thị phạm vi hậu duệ và panel phải hiện hồ sơ nhóm nếu có. Chọn lá ở cây hoặc chọn dòng trong bảng cập nhật cùng một AssetKey. Checkbox chỉ đổi tập thao tác hàng loạt. Giữ nhánh mở, vị trí cuộn, asset và tab khi vào Excel hoặc Viewer rồi quay lại.

## 2. Cây BIM và bảng

1. Tái sử dụng projection cây BIM hoặc đọc Assets.ParentKey và registry. Vẽ các cấp tuyến, đoạn, hệ thống, công trình, cụm và cấu kiện khi dữ liệu có quan hệ tương ứng. Mẫu HTML chỉ minh họa một số nhánh. Sol nối toàn bộ nhánh thật và đọc tên từ dữ liệu.
2. Tách vùng mở nhánh khỏi vùng chọn. Tìm kiếm giữ tổ tiên dẫn đến kết quả và mở đường dẫn. Xóa từ khóa phục hồi trạng thái mở trước đó. Tải con khi mở nhánh và tái sử dụng hàng hiển thị.
3. Chuyển cây, từ khóa, loại, mẫu, nhóm, trạng thái, cột và thứ tự vào DataViewSpec. Dùng AssetKey cho lựa chọn và PropertyKey cho cột. Hỗ trợ chọn nhiều qua các trang. Dùng cùng query cho kết quả lọc và Excel.
4. Tạo các trạng thái đang tải, trống, thiếu quyền, lỗi truy vấn và lựa chọn hết hiệu lực. Hiện số tài sản lọc và số dòng được chọn. Trả focus về nút mở khi đóng hộp thoại.

## 3. Tác vụ chức năng

| Chức năng | Hành vi và trạng thái cần có |
|---|---|
| Tổng quan | Tên Việt, mã, cấp, loại, công dụng, vị trí, cha và tình trạng. Có đường dẫn cây và định vị, nếu có binding. |
| Thông số | Vẽ từ PropertyDefinitions và applicability. Hiện giá trị, kiểu, đơn vị, nguồn, kế thừa/override. Unknown hiển thị “Chưa có dữ liệu”. |
| Vòng đời | Sáu nút số có tên truy cập. Luôn hiện tên giai đoạn đang chọn. Quy hoạch, Thiết kế và Thi công xem hồ sơ. Vận hành và Bảo trì mở nhật ký tương ứng. Nâng cấp xem hồ sơ nâng cấp/thay thế. |
| Sửa giá trị | Mở form theo kiểu và policy. Hiện phạm vi đích. Hủy trả về đúng hồ sơ. Xung đột revision cho tải lại và so sánh. |
| Quản lý thuộc tính | Thêm, đổi tên, ngừng dùng và khôi phục. Chọn phạm vi, xem số tài sản bị ảnh hưởng, xác nhận và báo kết quả. Bảo vệ định danh, binding và phép đo hình học. |
| Hàng loạt | Chọn dòng, chọn thuộc tính, nhập giá trị, preview cũ/mới từng hàng, lọc lỗi, xác nhận transaction. Xóa lựa chọn hoặc đổi phạm vi là thao tác riêng. |
| Mẫu cấu kiện | Tìm theo loại/phạm vi. Xem giá trị mẫu, số tài sản kế thừa, số override. Preview ảnh hưởng trước khi sửa mẫu. |
| Kiểm tra và hư hỏng | Chọn tài sản, kế hoạch/phương pháp, ngày, giá trị đo và phát hiện. Dùng EventID riêng, hiển thị bằng chứng và lỗi kiểu/đơn vị sát trường. |
| Bảo trì | Lọc công việc theo trạng thái, mở hồ sơ, ghi kết quả và xem lịch sử chuyển trạng thái hợp lệ. |
| Danh mục mã | Mã, nhóm, namespace, nghĩa, nguồn, trạng thái, số tài sản. Thêm, sửa, ngừng dùng, khôi phục, alias và xem tài sản sử dụng mã. Mã đã cấp giữ nguyên token. |
| Giải mã AssetID | Mở từ hồ sơ và trang mã. Hiện sáu phần và nguồn, tra alias để tìm mã chính. TSW và token thiếu căn cứ hiển thị “Chưa xác minh”. |
| Định vị BIM | Chuyển AssetKey qua context, chờ Zone, dùng ModelBinding để focus/chọn. Nếu không có binding, giữ hồ sơ đang mở và báo lý do. |

## 4. Không gian Excel

- **Xuất.** Mang DataViewSpec từ bảng hoặc bắt đầu từ trang Excel khi chưa chọn tài sản. Dùng bốn phạm vi và chín mục đích từ bản thiết kế database. Hiện tổng tài sản, cột, số phần và quyền ghi. Danh mục mã có bản tham khảo và bản cập nhật có snapshot.
- **Nhập.** Chọn tệp, kiểm dữ liệu, xác nhận ánh xạ, xem trước, áp dụng. Grid preview có sheet/hàng/cột, lỗi, trạng thái, lựa chọn và ba cột **Lúc xuất / Hiện tại / Đề xuất**. Xung đột bỏ chọn mặc định.
- **Kết quả và lịch sử.** Hiện số áp dụng, bỏ qua, lỗi và ID lần nhập. Hoàn tác kiểm revision, cho thấy nguyên nhân nếu dữ liệu đã được sửa tiếp. Khi đóng, khôi phục nhánh cây, bộ lọc, dòng đang chọn và tab.

## 5. Trình tự Sol triển khai

1. Tạo entry quản lý riêng trên uGUI/TMP hiện có. Kết nối trực tiếp cùng repository v4. Cây và bảng phải dùng được trước khi nạp model/Zone.
2. Nối cây, DataViewSpec, grid, panel và vòng Viewer. Dùng lại API lựa chọn/định vị. Nghiệm thu chọn cha/lá, quay về đúng vị trí, nhánh trống, bàn phím, dấu tiếng Việt và bảng trên ba kích thước.
3. Nối các form nhỏ với repository. Dùng lại luồng thuộc tính và nhập/xuất mã v4 đã có. Nghiệm thu bảo vệ ID, quyền, xung đột, preview phạm vi và giao dịch.
4. Hoàn thiện trang Excel theo thiết kế database. Thử D06 từ trang 2, ca xung đột, nhập lặp sự kiện, phục hồi sau khi mở lại và undo. Tạo workbook từ ứng dụng đang chạy.
5. Xác minh Play Mode, Windows Player và WebGL. Ghi riêng UI, lưu dữ liệu, Excel và chọn mô hình. Bàn giao ảnh, workbook, log và trạng thái từng mục.

**Mốc tiếp tục.** Mã hiện có ở RailwayBimDashboard.Information.cs và các partial AIM v4 trong Assets/ProjectLopHoc/Scripts/Lifecycle/Unified. Cửa sổ trong Viewer đã có lọc đoạn/loại và nhập/hoàn tác diễn giải mã. Bản HTML là mẫu duyệt UI. Kiểm thử trên SQLite và một số ca Play Mode đã có bằng chứng, nghiệm thu Windows và Web của đợt này còn mở. Giữ hình thức Khám phá BIM đã được duyệt.
