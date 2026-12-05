# Tinh chỉnh hồ sơ vòng đời BIM UTTVR

## Phạm vi

- Khôi phục BIM Viewer ba tab từ baseline Git `8abb0ea7`. Tách mã V3 về tổng quan nghiệp vụ, lệnh công việc, khiếm khuyết, hướng dẫn, góc nhìn đã lưu và đồng bộ ra khỏi luồng sản phẩm. Bản mã trước khi khôi phục nằm tại `Backups/BIM_V3_Source_Before_Refinement`.
- Danh mục hiện có gồm 47.766 cấu kiện lá. Giữ phân biệt bốn loại cấu kiện điện tiếp xúc. Nút mở hoặc thu nhánh cây hoạt động riêng với nút chọn nhóm.
- Nút lọc chuyển giữa **Tất cả** và **Đủ hồ sơ**. Chế độ Đủ hồ sơ chỉ lấy 900 cấu kiện từ danh sách hồ sơ chuẩn hóa và giữ các nhánh cha chứa chúng. Tìm kiếm cũng áp dụng bộ lọc này.
- Đối chiếu SHA-256 khớp 984/984 tệp thuộc danh sách kiểm tra canonical, gồm hình học, prefab, catalog và Scene. Công việc này tập trung vào mã Viewer và dữ liệu thuộc tính.

## Thuộc tính và lưu trữ

- Lưu 900 hồ sơ chuẩn hóa, 150 hồ sơ tại mỗi đoạn quản lý. SQLite xác nhận mỗi hồ sơ có thuộc tính ở đủ sáu giai đoạn, tổng 5.400 cặp tài sản–giai đoạn. Dùng từ điển 225 định nghĩa cho 41 loại cấu kiện. Cơ sở dữ liệu kiểm thử có 125 mã trường chuẩn hóa đã được dùng. Bảo toàn khóa AssetID và các giá trị đã lưu trong nguồn gốc.
- Thông số và sáu giai đoạn có Thêm, Sửa và Xóa. Tên hiển thị có thể sửa và FieldKey giữ ổn định. Phạm vi thêm và xóa gồm cấu kiện, cụm, cùng loại, đoạn tuyến và toàn danh mục. Xem trước hiện số cấu kiện sẽ cập nhật và yêu cầu xác nhận. Tên trường, giá trị, kiểu và đơn vị lưu theo AssetID và giai đoạn trong SQLite hiện có. Giá trị thiếu nguồn để trống, hạng mục bảo trì tham chiếu được ghi rõ.
- Dữ liệu chỉnh sửa lưu vào bảng bổ sung. Đánh dấu xóa được giữ trong SQLite khi mở lại để ẩn cả thuộc tính kế thừa. Chỉ thao tác dữ liệu hồ sơ. Các trường định danh, liên kết và kích thước đo từ model ở chế độ chỉ đọc.
- Excel giữ sheet Technical và sáu sheet QuyHoach, ThietKe, ThiCong, VanHanh, BaoTri, NangCap. Xem trước chỉ ra giá trị cũ/mới. Ô trống và cột bị bỏ giữ nguyên dữ liệu. `#DELETE` xóa rõ ràng. Có thể đặc tả cột mới bằng `FieldKey|Type|Unit|Tên hiển thị`. Với cầu và hạ tầng, chọn cấu kiện có AssetID khớp workbook trước khi nhập.

## Kiểm thử

- Unity 6000.3.0f1 Play Mode với SQLite thử nghiệm riêng. Đạt kiểm tra 900 hồ sơ, kiểu số, bảo vệ ModelReference, hoàn tác toàn bộ khi lỗi giữa transaction, từ chối preview cũ và giữ dấu xóa sau khi mở lại.
- Đạt thao tác nút Thêm và Sửa, xem trước trước khi ghi, thêm và xóa theo phạm vi cụm, xuất đủ sáu sheet, nhập workbook cũ, ô trắng giữ giá trị, giá trị mới lưu đúng và `#DELETE` không xuất lại.
- Kiểm thử nút lọc bằng thao tác bấm trong Play Mode. Tập kết quả khớp đúng 900 AssetID lưu trong SQLite. Tìm kiếm trả về cấu kiện có hồ sơ, bỏ qua cấu kiện ngoài tập 900 khi bật lọc và hiện lại cấu kiện đó khi tắt.
- Kiểm tra trực tiếp cấu kiện ray, cầu SO 201, vỏ hầm Forest_02, điện tiếp xúc và nền đường. Chọn đúng cấu kiện, đọc đủ các tab và khôi phục vật liệu sau khi tắt X-ray. Bản SQLite kiểm thử mở lại qua tiến trình độc lập, `PRAGMA integrity_check` trả về `ok`.
- Trên bản Web kiểm thử, Chrome mở được hồ sơ, xem trước Excel, xác nhận nhập, tải lại trang và xuất đúng giá trị đã lưu trong IndexedDB. Tệp xuất sau khi nhập `#DELETE` không còn cột đã xóa.
- Trên bản Web cuối, Chrome hiển thị đúng 900 cấu kiện khi bấm **Đủ hồ sơ** và trở về **Tất cả** khi bấm lần nữa. Đã bấm **Thêm** trong Vòng đời và **Xác nhận nhập** trong hộp thoại Excel. Hai giá trị kiểm thử đều xuất hiện trong đúng sheet. Chưa kiểm thử trên kính VR.

## Bản Web và dọn dẹp

- `Builds/UTTVR_BIM_Refinement_Release_Web` — profile UTTVR Web, 24 Scene bật gồm 17 Zone, build thành công với 0 lỗi và 17 cảnh báo. Đã mở qua HTTP cục bộ và kiểm thử Chrome.
- Dọn 144 tệp từ hai build trung gian và cache HTTP của các phiên Chrome thử nghiệm. Tổng dung lượng tệp đã xóa là 4.789.572.074 byte, khoảng 4,46 GiB. Giữ bản Web cuối, hai bản Web đã dùng trước đây cùng hồ sơ trình duyệt, IndexedDB, SQLite, nguồn Unity và Library.
- Đã thêm hướng dẫn dọn dẹp vào `AGENTS.md`. Kết quả từng nhóm và ảnh kiểm thử nằm trong `Temp/BimRefinementCleanup_*.json` và `Temp/BimRefinementReleaseWebEvidence`.
