# UTTVR BIM Workbench V3.0 · Kế hoạch và hợp đồng

## Phạm vi đã duyệt

Giữ giao diện A, màu tối, 150 hồ sơ chuyên sâu mỗi đoạn, nghiệp vụ vòng đời, quản lý tự do và hướng dẫn, Offline/Online và công cụ 3D. P0–P1 cung cấp baseline. P2–P7 dùng hợp đồng dưới đây, với mức xác minh từng hạng mục trong Status và Acceptance.

## Kiến trúc

| Lớp | Quyền sở hữu và quy tắc |
| --- | --- |
| UI | RailwayBimDashboard, Explorer và Tree tiếp tục dùng Controller/ZoneViewer. Đổi nhãn không đổi khóa logic. P1 tách số hồ sơ đào tạo đã lưu khỏi hồ sơ đủ trường lưu. |
| Định danh | AssetKey = (namespace, AssetID) với rail, bridge, infrastructure. GlobalId nguồn chỉ dùng truy xuất. Quan hệ cha, binding, transform và hình học vẫn lấy từ catalog. |
| Kiểu và trường | TypeKey ổn định theo loại thật, độc lập với nhãn hiển thị. Đọc loại từ catalog hoặc slot nguồn. FieldKey dùng tên kỹ thuật ổn định. Kiểu Number, Text, Date hoặc enum khi có đặc tả. Số hình học dùng m và các đại lượng dẫn xuất m², m³. Lý trình hiển thị dạng Km cộng mét làm tròn ba chữ số, giữ số gốc. |
| Hồ sơ | IBimV3ProfileRepository đọc bộ đào tạo. RailwayBimStore và BridgeInfrastructureStore tiếp tục đọc hồ sơ hiện có. BimV3Operations lưu hồ sơ V3 và lịch sử trong SQLite ray, theo AssetKey. Kỹ thuật sử dụng tập khóa bắt buộc theo TypeKey. Xác nhận tài liệu trong UI chỉ xác nhận liên kết. |
| Nguồn | SourceKind Training dành cho dữ liệu mẫu. ID, điểm đặt và kích thước bao truy về nguồn model/canonical. Vật liệu ô mẫu nêu tài liệu cần đối chiếu. Chứng cứ đã xác minh luôn cần nguồn rõ. Chỉ dùng phép đo diện tích và thể tích đã kiểm tra vỏ kín của Viewer. |
| Hình học | InfrastructureDetailedLoader, Visual batch, collider, tree–model binding và camera giữ hợp đồng hiện hành. Dữ liệu seed không gắn GameObject hay tạo mesh. |
| Persistence | Hồ sơ đào tạo dùng bảng BimV3TrainingProfile và BimV3TrainingStage trong SQLite ray đang có, tách namespace theo AssetKey. Bảng này là kho mẫu đọc riêng cho cả ba miền, không gộp DB chính thức. Bridge và hạ tầng giữ SQLite riêng. Web giữ SQLite VFS/IndexedDB cùng origin. |
| Excel | Giữ cấu trúc workbook ray cũ và workbook hạ tầng theo AssetID. Alias opt-in dùng tiền tố v3: trên kích thước mô hình, khóa ModelLength/Width/Height, kiểu Number, đơn vị m. Nhãn cũ không có tiền tố giữ nguyên. Từ chối hai cột trỏ cùng FieldKey trong cùng dòng. |

## Migration và hồi quy

Revision 1 có 900 bản ghi header và 5.400 bản ghi giai đoạn, chọn theo nhóm loại, AssetID ổn định và ưu tiên mẫu đã có. Kiểm tra 18 tài sản trước khi chạy bộ đầy đủ. Mỗi đợt cài dùng một transaction SQLite. Ràng buộc khóa chính giảm bản ghi lặp, kiểm số lượng trước khi đánh dấu revision. Chỉ có quyền ghi vào bảng mẫu. Mọi lỗi trước commit rollback. Gỡ tính năng bằng cách quay code về phiên bản trước. Các bảng bổ sung có thể để nguyên cho tới khi có một migration rollback riêng được phê duyệt.

Baseline SHA-256 được tính cho tập dependency Scene ray/BIM, 17 Zone và 86 Detailed pack. Manifest chi tiết dùng file tạm ngoài Assets, lưu khóa tổng hợp trong Status. Kiểm cùng tập sau thay đổi. Dữ liệu thật, nguồn và hồ sơ đã lưu cần giữ cùng AssetID khi mở Viewer hiện có.

## Login và hợp đồng đồng bộ tương lai

LoginController gọi DataBridge.LoginAsync. Offline dùng OfflineAuthenticationService và UttSession. Backend hiện là Flask và SQLite trong Backend/server.py, nhận bearer token, có session hết hạn và require_auth theo vai trò. Các route auth/me, quiz, điểm và slide không tạo persistence BIM theo dự án hoặc AssetKey. Chưa xác minh host triển khai, quyền truy cập hay số liệu khả dụng. Điểm vào Online sau này phải tận dụng Login và cần adapter máy chủ riêng cho dữ liệu BIM.

Luồng V3 gồm UI → BimV3Operations → ghi cục bộ cùng outbox trong transaction → BimV3SyncService → Flask → SQLite máy chủ. Đường dẫn chứa ProjectKey, request mang MutationId, OperationId, BaseRevision và snapshot có AssetKey. Actor lấy từ token của phiên Login hiện có. Ack trả Revision và cursor. Pull lấy delta đã phân quyền. Cùng MutationId và cùng nội dung trả lại ack cũ. Xung đột lưu bản gốc, cục bộ và máy chủ. Khi hợp nhất, trường thay đổi ở một bên được giữ và trường sửa ở cả hai bên có lựa chọn riêng. Trạng thái nghiệp vụ lấy theo bản máy chủ trước khi gửi revision hợp nhất. Nháp, thực hành và fixture kiểm thử ở cục bộ. Sửa dữ liệu qua giao diện cũ tiếp tục theo cơ chế lưu cũ. Hồ sơ mới cần đồng bộ dùng biểu mẫu V3.

Quyền backend cần cấp bằng tài khoản quản trị môi trường triển khai. `bim_asset_catalog` nhập AssetKey đã đối chiếu, `bim_project_access` cấp quyền phạm vi project và `bim_asset_access` cấp quyền từng tài sản. Kiểm cả hai cấp khi ghi. Các bảng quyền mặc định rỗng. Dữ liệu ngoại tuyến chưa gắn tài khoản cần xác nhận rõ trước khi gửi qua phiên đăng nhập. Máy thử có thể đặt `UTT_BACKEND_DB` trỏ tới SQLite riêng.

## Phạm vi các phase

- P2 bổ sung origin/identity cho Inspection, Measurement, Defect, WorkOrder, Maintenance, EventLog, DocumentLink, Replacement và Bookmark. Tái dùng lịch sử ray. UI form hỗ trợ nháp và giao dịch. Khóa và quyền ghi tách khỏi mode 3D.
- P3 dùng Canvas và TMP hiện có, chủ đề tối đã duyệt, Model/Tổng quan/Công việc cùng Scene, panel A responsive. KPI bắt đầu từ tập AssetKey và cờ nguồn, lọc lại đúng danh sách.
- P4 mở rộng state controller của 3D, phục hồi transform/material/collider, phép đo trong canonical coordinates, giới hạn phạm vi Detailed và tách theo cụm đã xác minh.
- P5 một engine sự kiện cho KB01–KB10, dữ liệu đào tạo cách ly và demo 5–10 phút.
- P6 offline-first, outbox, revision, API test local và kế hoạch triển khai thật sau khi xác định host/quyền.
- P7 đối chiếu dữ liệu/hình học, chạy hồi quy đầy đủ, đo Editor/Web/Quest trên điều kiện có thể so sánh. Build cũ vẫn có vai trò rollback tại checkpoint Web.

[Baseline khảo sát](BIM_Experience_Audit.md) · [Tiến độ](BIM_V3_Status.md) · [Nghiệm thu](BIM_V3_Acceptance.csv).
