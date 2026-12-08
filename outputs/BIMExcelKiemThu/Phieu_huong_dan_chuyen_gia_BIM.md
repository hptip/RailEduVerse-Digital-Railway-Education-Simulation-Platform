# Phiếu nhập thử dữ liệu BIM — Tuyến Yên Tử – Hạ Long Xanh

**Mục đích** là rà xem các trường hiện có đã đủ rõ, đúng đơn vị và thuận tiện để nhập liệu chuyên ngành chưa. Sau đó nhóm UTTVR sẽ nhập lại các tệp để kiểm tra hệ thống nhận dữ liệu đúng tài sản và đúng giai đoạn.

Anh/chị chỉ cần dùng **Excel desktop**. Hãy dùng số liệu mô phỏng hợp lý theo chuyên môn và ghi rõ **Dữ liệu mô phỏng** trong phần ghi chú gửi kèm. Với kết quả kiểm tra, bảo trì hoặc nghiệm thu giả lập, ghi rõ tính mô phỏng trong nội dung sự kiện.

## 1. Tìm tài sản và điền dữ liệu

1. Mở `00_Goc.xlsx` và dùng **Lưu thành** để tạo một bản sao `.xlsx` cho mỗi tình huống bên dưới. Giữ lại tệp gốc để các tình huống có cùng mốc đối chiếu.
2. Mở sheet `01_DanhMuc`. Lọc theo đoạn hoặc loại rồi chọn **2–3 tài sản thuộc ít nhất hai loại** anh/chị quen thuộc, chẳng hạn đệm ray và tấm vỏ hầm, hoặc cột điện tiếp xúc và cấu kiện cầu. Ghi lại **Mã tài sản** và tên **Sheet nhập liệu**.
3. Mở sheet nhập liệu tương ứng và tìm đúng hàng theo mã. Sheet `01_DanhMuc` dùng để tra cứu. Điền hoặc sửa tên và dữ liệu nghiệp vụ tại sheet theo loại.
4. Điền số theo đơn vị trên tiêu đề cột hoặc tra `TuDienThuocTinh`. Ví dụ, nếu cột dùng mm và số liệu là 1,25 m, nhập **1250**. Dùng danh sách lựa chọn nếu có. Với ngày, dùng dạng `YYYY-MM-DD`.
5. Giữ nguyên **AssetID**, mã cha, mã đoạn, tên sheet, dòng mã cột ẩn và sheet `99_Metadata`.

| Cách điền | Ý nghĩa |
| --- | --- |
| Giữ nguyên ô | Giữ nguyên dữ liệu của trường đó. |
| Điền `?` | Trường có áp dụng, hiện chưa có số liệu. |
| Chủ động làm trống một ô đã có giá trị hoặc có `?` | Đánh dấu trường đó không áp dụng trên tài sản này. Chỉ làm trống ô được chọn để thử. |

## 2. Bốn tình huống nhờ chuyên gia mô phỏng

| Bản sao | Việc anh/chị thực hiện | Ghi chú gửi lại |
| --- | --- | --- |
| **01_Ho_so_mo_phong.xlsx** | Điền khoảng **3–6 ô** cho các tài sản đã chọn. Chọn thông số hoặc giai đoạn anh/chị thấy có ý nghĩa. Nếu cần, sửa tên hiển thị của một tài sản tại sheet theo loại. | Mã tài sản, các trường đã điền, giá trị, đơn vị và lý do chọn. Ghi riêng trường nào chưa rõ nghĩa hoặc còn thiếu. |
| **02_Thieu_du_lieu_va_khong_ap_dung.xlsx** | Chọn hai trường khác nhau. Với trường có áp dụng nhưng chưa có số liệu, điền `?` vào một ô đang có giá trị nếu tìm được. Với một trường không áp dụng, làm trống một ô đang có giá trị hoặc dấu `?`. Nếu không có ô phù hợp để chuyển từ giá trị sang `?`, giữ một dấu `?` và ghi rõ qua phiếu. | Chỉ rõ ô nào thiếu số liệu, ô nào không áp dụng và lý do cho từng trường hợp. |
| **03_Them_thuoc_tinh.xlsx** | Chọn một thuộc tính thực sự cần mà workbook chưa có. Thêm cột cuối sheet theo loại, đặt tiêu đề ở cùng hàng với các tiêu đề hiện có. Có thể dùng dạng `Thiết kế \| Tên thuộc tính \| Số \| mm`, thay tên và đơn vị theo nghiệp vụ. Các kiểu hỗ trợ gồm **Văn bản**, **Số**, **Ngày**, **Có/Không**. Để trống dòng mã ẩn của cột mới và điền thử cho một tài sản. | Tên trường, giai đoạn, kiểu, đơn vị, giá trị mẫu và lý do nên bổ sung. |
| **04_Nhat_ky_mo_phong.xlsx** | Mở sheet `NhatKy`. Thêm một dòng kiểm tra hoặc bảo trì giả lập cho AssetID đã có. Để trống **EventID**. Điền `Operation` cho Vận hành hoặc `Maintenance` cho Bảo trì, cùng ngày, loại sự kiện, mô tả và kết quả nếu có. | Ghi nội dung bắt đầu bằng **[MÔ PHỎNG]** và nêu dữ liệu nào cần thêm để nhật ký dùng được trong thực tế. |

**Nếu có thời gian**, tạo thêm hai bản sao `05A_Xung_dot.xlsx` và `05B_Xung_dot.xlsx` từ cùng workbook gốc. Điền hai giá trị mô phỏng hợp lệ nhưng khác nhau cho **cùng một ô có thể sửa**, trên cùng AssetID. Giữ nguyên các ô khác. Nhóm UTTVR sẽ áp dụng bản A trước rồi xem trước bản B để kiểm tra xung đột.

## 3. Gửi lại kết quả

Gửi các tệp `.xlsx` đã lưu và một ghi chú ngắn theo mẫu dưới đây. Anh/chị có thể bỏ qua tình huống không phù hợp và ghi lý do.

| Tên tệp | AssetID | Sheet và ô hoặc tiêu đề cột | Giá trị trước → sau, đơn vị | Nhận xét |
| --- | --- | --- | --- | --- |
| | | | | |

Vui lòng ghi phiên bản Excel và nhận xét về việc lọc, tìm tài sản, đọc tiêu đề khi cuộn, nhập số đúng đơn vị và điền nhiều ô. Nếu Excel chặn sửa một ô nghiệp vụ cần thử, ghi vị trí ô để nhóm UTTVR đối chiếu.

## Phần dành cho người kiểm thử UTTVR

1. Dùng đúng cửa sổ Chrome kiểm thử đã xuất `00_Goc.xlsx`. Nếu cần mở lại, chạy `Mo_Web_Kiem_Thu.cmd` trong thư mục bộ thử. Mở **Quản lý vòng đời tài sản → Nhập Excel**.
2. Xem trước từng tệp và đối chiếu với ghi chú trước khi bấm **Áp dụng đã chọn**. Kiểm đúng AssetID, trường, giai đoạn, đơn vị, giá trị cũ và mới. Nếu hai tệp vô tình cùng sửa một ô, đối chiếu xung đột trước khi áp dụng.
3. Mở lại hồ sơ và xuất Excel lần nữa. Đối chiếu giá trị mới, dấu `?`, ô không áp dụng, cột mới và nhật ký. Với tệp 04, nhập lại cùng tệp để kiểm nhật ký không bị tạo trùng.
4. Với cặp 05A/05B, áp dụng A rồi **chỉ xem trước** B. Kết quả cần hiện giá trị lúc xuất, giá trị hiện tại từ A và giá trị đề nghị từ B. Có thể hủy để giữ A.

**Tiêu chí đạt** gồm đúng dữ liệu đã được chuyên gia ghi chú, các trường giữ nguyên vẫn giữ nguyên, và tình huống xung đột được hiển thị để người thử quyết định.
