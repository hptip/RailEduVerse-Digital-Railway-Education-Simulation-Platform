# Bàn giao Sol 6.2 — Đồng bộ các màn hình con của Quản lý thông tin

[Bố cục cây BIM và bảng tài sản](Information_Management_Design.html) là cửa vào. [Mẫu tương tác các màn hình con](Information_Management_Subflows.html) minh họa hồ sơ, mẫu cấu kiện, nhật ký, danh mục mã, giải mã AssetID, sửa nhiều tài sản và Excel. Dùng [thiết kế database và Excel](SOL62_Database_Excel_Handoff.md) cho quy tắc nghiệp vụ.

## Khung dùng chung

- Thanh trên #122B43, nền #F3F7FA, bề mặt trắng, màu nhấn #1261A6, hàng chọn #E8F3FF. Dùng font tiếng Việt của project. Tiêu đề trang 28–30, tiêu đề vùng 18–20, thân chữ 14–16 ở bố cục desktop tham chiếu.
- Giữ thanh trên, đường dẫn, vùng thao tác và cột ngữ cảnh ở cùng vị trí. Ngữ cảnh gồm dự án, phạm vi, AssetID hoặc lần nhập đang xem. Dùng chung AssetKey và DataViewSpec với cây, bảng, Viewer và Excel.
- Dùng trang cho bảng hoặc luồng nhiều bước, drawer bên phải cho form ngắn và hộp thoại cho xác nhận ghi/ngừng dùng/hoàn tác. Màu, kiểu nút chính, nút phụ và trạng thái focus/disabled dùng chung.
- Màn hình hẹp đưa ngữ cảnh vào drawer và cho bảng cuộn ngang. Khi quay lại, phục hồi cây, lựa chọn, bộ lọc, tab, trang/cuộn và focus. Kiểm ở 1280×720, 1440×900, 1024×768.
- Thiết kế trạng thái tải, trống, lỗi, thiếu quyền, chưa có dữ liệu và kết quả lưu cho từng màn. Đặt lỗi sát ô nhập; ghi lý do khi không thể thực hiện thao tác.

## Bản đồ màn hình

| Màn hình | Bố cục | Tác vụ cần triển khai |
|---|---|---|
| Hồ sơ tài sản | Tên/mã, Tổng quan / Thông số / Vòng đời | Chọn node lá hoặc hàng dùng chung AssetKey. Cấp cha hiện hồ sơ khi có dữ liệu. Bấm mã mở giải mã, bấm Định vị để gửi selection context và chờ Zone. Hiện lý do khi thiếu binding. |
| Thông số | Bảng thuộc tính, giá trị, đơn vị, nguồn | Hiện trường áp dụng theo định nghĩa, phân biệt Unknown, số đo chỉ đọc, kế thừa và override. Form sửa chỉ hiện khi có quyền. |
| Quản lý thuộc tính | Drawer bên phải | Thêm, đổi tên, đổi kiểu/đơn vị theo policy, ngừng dùng và khôi phục. Chọn phạm vi, xem số tài sản chịu tác động, xác nhận. Bảo vệ định danh, binding, quan hệ và phép đo. |
| Vòng đời | Sáu nút theo giai đoạn | Quy hoạch, Thiết kế, Thi công, Vận hành, Bảo trì, Nâng cấp. Luôn hiện tên giai đoạn. Đặt trạng thái hiện hành và liên kết nhật ký đúng giai đoạn. |
| Mẫu cấu kiện | Danh sách → Hồ sơ mẫu | Tìm tên, mã, loại. Hiện tập tài sản được gán, kế thừa và override. Preview tác động trước khi sửa mẫu. |
| Nhật ký | Kiểm tra và hư hỏng / Bảo trì | Sự kiện theo thời gian, mã, kết quả và trạng thái. Form kiểm tra gồm phương pháp, ngày, đơn vị, số đo, phát hiện; form bảo trì gồm công việc, kết quả và chuyển trạng thái. |
| Sửa nhiều tài sản | Phạm vi và giá trị → Xem trước → Kết quả | Hiện đúng tập chọn và chỉ cho trường thích hợp. Preview tài sản, giá trị cũ/mới, lựa chọn và lỗi. Kiểm quyền/revision khi ghi, chạy transaction. Khi lỗi, giữ preview để sửa. |
| Danh mục mã | Danh mục / Bí danh / Quy tắc cấp mã | Tìm và lọc nhóm, namespace, trạng thái. Hiện tên Việt, nguồn và số tài sản. Thêm, sửa diễn giải, ngừng/khôi phục, quản lý alias, xem tài sản dùng mã. Giữ nguyên token đã cấp. |
| Giải mã AssetID | Ô tra, thẻ kết quả, bảng token | Tìm mã hiện hành hoặc alias. Phân biệt trạng thái của bản ghi với trạng thái từng token, cho sao chép và mở hồ sơ phù hợp. |
| Excel | Xuất / Nhập / Lịch sử | Xuất xác nhận phạm vi, số hàng/cột/phần. Nhập có tải tệp, ánh xạ, preview, áp dụng, kết quả. Lịch sử có hoàn tác và lý do khi thao tác bị chặn. |

## Giải mã AssetID

Mở trực tiếp hoặc bấm mã trong hồ sơ. Điền trước mã đang chọn nếu có. Form có ô nhập, nút Tra cứu và Enter. Kết quả có thẻ tài sản và bảng **Thành phần / Token / Diễn giải / Nguồn**. Chỉ hiện nút mở hồ sơ khi tìm được đúng một tài sản.

| Tình huống | Giao diện |
|---|---|
| Mã chuẩn tìm thấy | Hiện “Đã cấp”, tên và mã tài sản. Giữ số 0 đầu của phần thứ tự. |
| Bí danh tìm thấy | Hiện mã đã nhập, mã chuẩn và nguồn alias. Z021-TL-S001-B010-C002 → YTHL-D06-TRK-TL-RAI-000020 đã được đối chiếu trong SQLite v4. |
| Đúng cấu trúc nhưng chưa thấy tài sản | Giữ các token giải được và hiển thị “Chưa xác nhận đã cấp”. Bộ đếm là ngữ cảnh của tiền tố. |
| Token chưa có căn cứ | Hiện “Chưa xác minh” ngay tại hàng đó. TSW là ca mẫu. |
| Bí danh nhập nhằng | Yêu cầu thêm namespace hoặc mã chuẩn. Có thể cho chọn trong các kết quả phù hợp nếu đủ thông tin phân biệt. |
| Trống hoặc sai cấu trúc | Báo tại ô, giữ chuỗi nhập và cho sửa. |

Dùng danh mục và quy tắc miền từ SQLite trong bản chạy. Chuỗi và nhãn HTML phục vụ duyệt hình thức.

## Excel và thao tác hàng loạt

- Trang Xuất cho chọn mục đích, phạm vi, loại/mẫu, nhóm, cột và ước lượng. Danh mục mã có bản tham khảo và bản cập nhật kèm snapshot.
- Trang Nhập có **Chọn tệp → Ánh xạ → Xem trước → Kết quả**. Bảng preview giữ thứ tự **Lúc xuất / Hiện tại / Đề xuất**. Hiện nguồn sheet/hàng/cột, lọc lỗi và xung đột, chọn dòng. Xung đột bỏ chọn mặc định. Ô trắng giữ nguyên.
- Kết quả hiển thị ID lần nhập, số dòng áp dụng, bỏ qua và lỗi. Hoàn tác kiểm sửa đổi phát sinh sau nhập rồi xác nhận. Vị trí và phản hồi dùng chung cho nhập danh mục mã, nhập hồ sơ và sửa hàng loạt.

## Trình tự Sol triển khai

1. Áp dụng khung chung vào RailwayBimDashboard.Information.cs và các form Excel AIM v4. Dùng handler hiện có và context quay lại thống nhất.
2. Làm trước **Giải mã AssetID** và **Danh mục mã**, để nghiệm thu luồng trang, form, preview và quay lại. Sau đó áp dụng cho hồ sơ, mẫu cấu kiện, nhật ký, hàng loạt và Excel.
3. Kiểm mã chuẩn, alias, TSW, thiếu binding và xung đột. Đối chiếu tên, trạng thái và giá trị sau sửa trên danh sách, hồ sơ, Viewer và Excel.
4. So ảnh Unity với mẫu ở ba kích thước. Chạy Play Mode, Windows và Web. Ghi rõ môi trường trong ảnh, workbook, kết quả nhập/hoàn tác và bảng trạng thái.

Unity đã dừng ở mốc trước đợt thiết kế. Các mẫu HTML mô phỏng tương tác và phản hồi, chưa kết nối luồng ghi dữ liệu.
