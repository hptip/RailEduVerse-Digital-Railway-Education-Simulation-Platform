# Thiết kế dữ liệu tăng dần từ v4
DDL hiện hành (PK/FK/CHECK/index thực) xem Evidence/schema_v4.sql. Bảng số hàng xem Evidence/baseline.json. Quan hệ trọng tâm:

```mermaid
erDiagram
 Projects ||--o{ Sections : has
 Assets o|--o{ Assets : ParentKey
 AssetClasses ||--o{ Assets : TypeKey
 Assets ||--o| ModelBinding : AssetKey
 Assets ||--o{ AssetAlias : identifies
 AssetTypes ||--o{ AssetTypeAssignments : sample
 AssetTypes ||--o{ TypeProperties : shared
 Assets ||--o{ GeometryMeasurements : measured
 PropertyDefinitions ||--o{ ClassPropertyRules : applies
 PropertyDefinitions ||--o{ PropertyValues : values
 WorkScopes ||--o{ ScopeAssets : includes
 InspectionPlans ||--o{ Inspections : visits
 Inspections ||--o{ Measurements : measured
 WorkOrders ||--o| MaintenanceResults : completed
 ExportSnapshots ||--o{ WorkbookBaseline : baseline
```

### Đích bổ sung
```mermaid
erDiagram
 ClassPropertyRules ||--o| MatrixPolicy : refines
 PropertyDefinitions ||--o{ AllowedValues : enumerates
 WorkScopes ||--o{ ScopePropertyValues : defaults
 Assets ||--o{ AssetRelations : membership
 Assets ||--o{ LifecycleCurrent : projects
 ExportSnapshots ||--o{ ExchangeStage : compares
 Users ||--o{ SavedViews : owns
```
Giữ toàn bộ bảng hiện có, riêng các phần mở rộng sau được nâng qua migration additive. Projects/Sections mô tả không gian; Assets.ParentKey là một cha quản lý. Quan hệ hệ thống con hoặc không gian phụ ghi AssetRelations với loại quan hệ tường minh; nhiều phạm vi công việc dùng bảng liên kết (Scope,Asset) nếu có trường hợp chồng lấn, ScopeAssets hiện có Asset PRIMARY KEY giữ vai trò phạm vi chính. Cấm tự suy diễn parent từ tên mesh hoặc nối D00 thành cha của mọi branch. Cấm vòng quản lý, kiểm tra recursive CTE khi đổi cha.
 
|Thay đổi dự kiến|Khóa, kiểu và ràng buộc|Index và vòng đời|
|---|---|---|
|Mở rộng CodeCatalogEdits|Giữ composite key group/namespace/code; thêm TechnicalName TEXT, Description TEXT, Version hiện hành qua Revision; nguồn gốc ở Source.|unique normalized trong namespace, không tái cấp mã retired; alias gốc immutable, alias quản lý có lịch sử.|
|MatrixPolicy|PK (TypeKey,PropertyKey), FK composite tới ClassPropertyRules, RequirementId FK InformationRequirements; Tier/Applicability/Owner/EditMode TEXT CHECK; ValidationSpec TEXT JSON, Revision INT ≥1.|index PropertyKey, TypeKey; RESTRICT retirement. ClassMinimums seed bắt buộc, PropertyEditPolicy tiếp tục chặn.|
|AllowedValues|PK (PropertyKey,ValueCode), Label TEXT, Retired INTEGER 0/1.|Giữ mã đã dùng, định nghĩa nghỉ vẫn đọc lịch sử.|
|ScopePropertyValues|PK (Scope,PropertyKey); FK WorkScopes và PropertyDefinitions; typed columns/state theo PropertyValues, revision và provenance.|Index PropertyKey; chỉ cho field owner Scope.|
|Tombstone theo owner|PK (OwnerKind,OwnerKey,PropertyKey), Actor FK Users, Revision INT, DateUtc TEXT. Kiểm owner có thật qua bảng owner tương ứng trong transaction.|Giữ tới khi khôi phục tường minh, seed không phát sinh lại.|
|LifecycleCurrent|PK (AssetKey,Stage,MetricKey), SourceEventId TEXT, JSON typed value, SourceRevision INTEGER, AsOf TEXT.|Có thể bỏ và tái tạo trên bản sao; write API chỉ nhận event.|
|SavedViews|ViewId TEXT PK, Owner FK Users, Version INT, Name TEXT, Spec TEXT CHECK json_valid, unique Owner/Name.|Bỏ view chỉ xóa cấu hình riêng của user.|
|ExchangeStage|JobId + Sheet + RowNo + ColumnId PK, B/C/I typed JSON, Decision, ErrorCode, CapturedRevision, ClientEventId; bộ đếm theo JobId,Status.|Index JobId,Status,RowNo; cascade **chỉ** trên dữ liệu staging hết hạn. Tách ImportJobs đã commit khỏi staging.|
|Nhật ký và tài liệu|Dùng Inspections, Measurements, Defects, MaintenancePlans, WorkOrders, MaintenanceResults, LifecycleEvents, Documents/DocumentLinks, AuditLogs/ImportChanges.|Thêm unique (nguồn,clientEventId) nếu bảng tương ứng chưa có. Ghi cùng nghiệp vụ. Không cascade đến asset, tài liệu hay lịch sử.|

AssetKey TEXT và AssetId unique giữ nguyên. Đánh giá surrogate INTEGER trên clone bằng cùng queries và index, gồm kích thước tệp, RSS, thời gian map lại binding/alias. Chỉ đề xuất đổi nếu lợi ích đo được đủ bù chi phí migration. Thử index (ParentKey,AssetId), (Section,TypeKey,AssetId), (OwnerKey,PropertyKey), (Plan,Performed,Id) khi EXPLAIN cho thấy thiếu; bỏ index trùng PK.

Ví dụ trang con: SELECT AssetKey,AssetId,DisplayName FROM Assets WHERE ParentKey=? AND AssetId>? ORDER BY AssetId LIMIT ?. Tra binding: SELECT OwnerZone,Representation,Binding FROM ModelBinding WHERE AssetKey=?. Event theo tài sản: JOIN Inspections i ON i.Plan=p.Id WHERE p.Asset=? ORDER BY i.Performed DESC,i.Id DESC. Không chèn chuỗi filter vào SQL, chỉ nhận sort/field đã whitelist.

Migration: backup nhất quán bằng SQLite backup API, kiểm đủ dung lượng; trên clone bật foreign_keys, BEGIN IMMEDIATE, kiểm version + bảng thực có, tạo bổ sung, populate từ rule đã kiểm, đối chiếu count/unique orphan/chu kỳ, digest logic protected tables và giá trị hiệu lực từng loại; tăng user_version cuối, commit, reopen. Không dùng copy tệp đang ghi WAL. Lỗi rollback toàn bộ; sau release nếu cần phục hồi, đóng writer, giữ bản DB mới và nhật ký phát sinh, restore bản trước vào đường dẫn riêng, đối chiếu và replay có review trước switch. Web backup/download, flush và reopen IndexedDB qua cùng origin là gate riêng.
### Phạm vi prototype SQL
Evidence/proposed_delta.sql minh họa năm bảng mới MatrixPolicy, AllowedValues, SavedViews, ExchangePreviewJobs và ExchangeStage. FK trỏ về khóa thật trong v4. Evidence/validate_design.py đã tạo clone trong RAM, thêm rule đúng, thử rule trỏ field không tồn tại, chạy foreign_key_check rồi rollback. Các bảng scope defaults, tombstone và projection là thiết kế tiếp theo; chưa có migration rollout. Định danh instance bao gồm key + registry/project khi trao đổi. Trên v4 AssetParent đã index ParentKey; chỉ thêm composite sau khi đo sort trang, không tạo index trùng.
