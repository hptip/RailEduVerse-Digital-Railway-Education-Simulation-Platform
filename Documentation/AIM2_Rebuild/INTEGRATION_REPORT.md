# Tích hợp ở checkpoint

## CP02 · Editor candidate

`Aim2BusinessPreview` là cửa sổ Editor dùng SQLite transport hiện hành và chỉ đọc bản sao schema v2. Nút đọc lựa chọn tận dụng SelectedID của RailwayBimController hoặc tên asset đã có trong registry. Các mã không có đúng một bản ghi bị từ chối. Công cụ ba tab trong Player và kho mặc định chưa được chuyển.

Unity đã mở scene quản lý ở Preview Scene và đọc chín hồ sơ v2 qua phương thức mà cửa sổ gọi. Mẫu gồm sáu đoạn quản lý, hai ga và cấp tuyến. Trong Play Mode, controller Viewer dùng hai bản sao legacy và unified độc lập để định vị rồi highlight một cấu kiện ở mỗi đoạn D01–D06. Sáu mã đọc lại qua phương thức preview đều khớp. Luồng Python trên snapshot v2 ghi kiểm tra ray, thêm phiếu, thực hiện và duyệt bằng hai vai trò. Trong Play Mode, Unity mở lại snapshot, highlight ray và đọc được phép đo 1,25 mm cùng phiếu Completed. Scene mở trước thử đã được phục hồi.

Kiểm thử gọi trực tiếp controller và API của cửa sổ. Chưa kiểm thao tác chuột trên cửa sổ Editor, Player, WebGL hoặc Quest. Các thao tác ghi v2 thực hiện qua service ngoại tuyến trên bản thử. Cửa sổ Editor chỉ đọc.

## CP01 · Baseline

Đã thêm công cụ kiểm định và seed shadow cạnh các script BIM hiện có. Công cụ dùng catalog, backup SQLite và định danh hiện hành. Không có thay đổi trong Viewer, scene, runtime route, backend hoặc build profile thuộc nhiệm vụ AIM 2.0.

Đường tích hợp tiếp theo đi qua controller/repository BIM hiện hữu. Luồng candidate dùng DB riêng trước khi ghi vào VFS/IndexedDB. Chọn model theo AssetKey từ tree và các binding hiện tại. Những chữ ký, trạng thái và audit CDE sẽ có kiểm tra tại repository. Snapshot Excel dùng lại kiến trúc B/C/I, phạm vi và khóa ổn định. Đọc tệp SQLite từ Editor và kiểm persistence bằng player thực là cổng bắt buộc.
