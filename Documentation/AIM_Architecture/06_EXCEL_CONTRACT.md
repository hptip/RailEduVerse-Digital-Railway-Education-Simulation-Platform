# Excel cho chuyên gia và sinh viên
Export View xuất đúng cột và thứ tự nhìn thấy, read-only. Bulk Edit dùng snapshot cho tập chỉnh được, một sheet chính, mặc định dạng ngang. Master Data dành cho định nghĩa, mã, matrix có quyền publish. Standard Exchange dùng dạng dọc và adapter theo phiên bản giao nhận; chỉ ghi nhận tương thích COBie sau validate mapping và file đích. Sheet ẩn _AIM của fixture minh họa hợp đồng đích; production AIM4 dùng _AIM4, snapshot trong DB và ba dòng header hiện có. Phải dispatch theo contract version. File chỉ đọc/thiếu snapshot có thể xem hoặc chuẩn bị ánh xạ riêng; chặn apply trực tiếp.

|Nhóm sheet và một dòng|Khóa, cột bắt buộc|Cột chọn thêm, kiểu/quyền|
|---|---|---|
|01_TaiSan · 1 asset|AssetID text RO, tên Việt, lớp, đoạn|ParentID, system, cấp, model ref chỉ đọc. Lọc theo subtree.|
|02_Mau · 1 mẫu|TypeID RO, lớp RO, tên|FieldKey mẫu chọn theo matrix; cho sửa giá trị mẫu sau preview tất cả assignee/override.|
|03_HoSo · 1 asset ngang hoặc asset+field dọc|AssetID, cột mapping FieldKey hoặc FieldKey/Value/Unit|Stage, source, rev ẩn; chỉ ghi cột có policy INSTANCE/SCOPE đúng cấp. Dữ liệu kế thừa, số đo hiển thị phân biệt.|
|04_KiemTra · 1 sự kiện|EventID hoặc ClientEventID, AssetID, Method, ngày, kết quả đúng kiểu|Plan, số đo, unit, phát hiện, tài liệu. Đối chiếu method cùng loại và scope.|
|05_BaoTri · 1 sự kiện công việc|WorkID, EventID hoặc ClientEventID, ngày, trạng thái, kết quả|Vật tư/chi phí nếu đã có quyền và dữ liệu. Kế hoạch khác kết quả đã thực hiện.|
|06_DanhMucMa · 1 token|namespace, nhóm, mã RO sau cấp, label|Nguồn, trạng thái, alias, usage RO; đổi namespace/token bị chặn; tạo mã hoặc alias mới preview riêng.|
|07_ThuocTinh · 1 định nghĩa|FieldKey RO nếu đã có, tên, type, stage|Unit, enum, retired, revision. Mới cấp key sau xác nhận; đồng nhất tên không đủ chứng minh cùng nghĩa.|
|08_MaTran · 1 cặp lớp/field|TypeKey, FieldKey, applicability, owner|Required, edit mode, source requirement, version. FK tồn tại; loại xung đột rule khi publish.|

Dữ liệu dropdown lấy từ tập code/enum theo namespace trong sheet tra cứu ẩn, bao gồm current code retired để đọc lịch sử; chỉ active cho giá trị mới. Excel date hoặc ISO date; serial date phải xét epoch workbook, số và bool là typed, mã có số 0 đầu là text. Ngăn formula injection khi xuất chuỗi. Import không chạy macro, công thức, external links; reject công thức ở cột ghi, giới hạn tổng bytes giải nén, sheet/cell/độ dài chuỗi và số lỗi lưu mẫu.

### Ví dụ quyết định
|Baseline B|DB hiện tại C|Excel I|Hành vi sau preview|
|---|---|---|---|
|10|10|13|Ghi 13 theo đơn vị field|
|10|12|10 hoặc ô trắng|Giữ 12|
|10|12|12|No-op|
|10|12|13|Mặc định giữ 12, chọn Excel mới ghi 13; undo trở về 12|
|10|10|#DELETE|Preview xóa **giá trị** trong scope cho phép; tạo tombstone khi cần chặn fallback|
|Unknown|Unknown|0 / FALSE|Ghi 0 hoặc FALSE đúng kiểu, không chuyển thành rỗng|
|cột A|cùng key|đổi tựa B|Preview rename; yêu cầu quyền master. Nếu chỉ đổi nhãn workbook, giữ định nghĩa gốc|
|không có cột|—|cột B mới|Xác nhận tên, type, unit, owner, stage, scope rồi tạo key và ghi atomic|
|có cột|đã có giá trị|bỏ cột/sheet/hàng|Giữ nguyên DB|
|EventID đã có|same payload|phát lại|0 inserts; payload khác buộc amendment hoặc resolve|
|hai dòng cùng cell key|—|khác giá trị|DUPLICATE_TARGET, không last-write-wins|

? biểu diễn Unknown; nếu người dùng nhập ? cho field bắt buộc đã Known, preview chuyển trạng thái và yêu cầu quyền/validation. Retire field là lệnh Master riêng có affected count, không thể suy từ ô trống. Xử lý đổi đơn vị bằng phép chuyển có căn cứ và audit. Lỗi mất snapshot, sai actor, sai project hay registry chặn ghi.

### Engine
Xuất dùng DataViewSpec từ bảng hoặc trang Excel độc lập, có type/model nhiều lựa chọn, giai đoạn/cột/ngày. Tính hàng, cột, số phần và chi phí snapshot trước. Đọc DB nhất quán theo keyset, join batch assets–matrix–type/instance/scope, ghi XLSX forward-only. Giới hạn file theo budget đã đo và giới hạn Excel 1.048.576 hàng, 16.384 cột kể cả header. ZIP nhiều phần chứa manifest (id, thứ tự, scope, cột, range, SHA256); chia theo hàng trước, theo cột khi thật cần, giữ khóa mọi phần. Snapshot chỉ lưu giá trị được phép sửa, gắn nguồn + revision tại export. Ngừng/hủy xóa staging tạm của job, giữ nguồn. Budget khởi điểm 1k asset/batch, 250k ô/part; giảm batch trên Web nếu vượt peak.

Nhập stream từng sheet → staging theo jobId; map FieldKey trước label, cột không rõ giữ pending. Preview B/C/I phân trang, tổng theo trạng thái; chọn các dòng hợp lệ bằng predicate. Khi apply kiểm lại B/C/I và quyền trong BEGIN IMMEDIATE, event/field/value + audit + receipt commit một lần; stale rollback. Batches parse có thể commit tạm trước apply, không lộ giá trị trên hồ sơ. Retry cùng job nonce trả receipt. Undo dùng preimage + postrevision; có thay đổi mới chặn, báo ô cụ thể. Snapshot còn workbook đang lưu hành giữ đến hạn công bố; hết hạn cho xuất lại. Web báo thành công sau IndexedDB flush. Gui có progress parse/validate/apply, cancel trước commit; khi commit xong cung cấp Undo.
