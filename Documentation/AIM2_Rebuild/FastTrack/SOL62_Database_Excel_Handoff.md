# Bàn giao Sol 6.2 — Tách Khám phá BIM và Quản lý thông tin

**Trạng thái ngày 04/12/2026.** Đây là thiết kế để triển khai tiếp tại `F:\GITHUB\UTTVR`, Unity 6000.3.0f1. Các tên bảng trong mục “Đã có” đã được đọc trực tiếp từ schema của `Temp/AIM2_CP04_Candidate.sqlite`. Các cấu trúc ghi “đề xuất” chưa phải migration đã áp dụng. Bản candidate là mốc đối chiếu. Trước khi ghi cần xác định đúng database mà từng nền tảng thực sự mở.

## 1. Quyết định sản phẩm

Prompt tách hai chức năng thay đổi nơi đặt nghiệp vụ của kế hoạch Fast Track trước đó. Giữ hình thức Web đã duyệt cho **Khám phá BIM** trong Scene hiện có. Viewer cung cấp cây, tìm kiếm theo tên/mã, chọn hai chiều, highlight, định vị, tách, mặt cắt, cô lập, X-ray, Visual/Detailed và streaming. Panel chỉ đọc nhận diện, công dụng, cấu tạo, thông số và tình trạng. Nhấn AssetID mở giải nghĩa. Nút **Mở hồ sơ** mang theo AssetKey.

**Quản lý thông tin** có lối vào riêng từ menu ngay cả khi chưa chọn tài sản. Ưu tiên màn hình dữ liệu khởi động được khi chưa tải model hoặc Zone. Thanh trên chọn dự án, cây trái xác định phạm vi, bảng giữa phân trang, form chi tiết mở theo nhu cầu. Có Tổng quan, Danh mục tài sản, Mẫu cấu kiện, Thông số, sáu giai đoạn, Nhật ký, Excel và Danh mục mã. Chọn cha liệt kê các tài sản thuộc phạm vi, chọn lá mở hồ sơ. Nút **Xem trên mô hình** dùng ModelBinding, chờ Viewer và Zone sẵn sàng rồi chọn/focus. Nếu thiếu binding, báo lý do và giữ hồ sơ. Khi quay lại phục hồi cây, bộ lọc, vị trí cuộn và lựa chọn.

## 2. Điểm tiếp tục trong mã

- Đọc `Assets/ProjectLopHoc/Scripts/Lifecycle/Unified/`, đặc biệt các partial của `Aim2CandidateRepository`, `RailwayBimDashboard.Aim2Excel.cs`, `UttUnifiedBimWorkbook.cs` và `RailwayBimController.Aim2Bootstrap.cs`. Kiểm tra nhánh khởi động Editor/Windows/Web để hai màn hình dùng cùng DB người dùng, cùng revision và cùng cơ chế lưu nền tảng.
- Có mã dở trong `Aim2CandidateRepository.Codes.cs` và `RailwayBimDashboard.Information.cs`. Đã thấy lời gọi `InformationViewerKey` và `GroupForAsset` trong UI. Kiểm tra khai báo và compile trước khi nối thêm chức năng. Kiểm tra luôn listener trong `RailwayBimDashboard.cs` và cách đóng form phục hồi camera. Overlay trong Viewer mới là điểm khởi đầu, chưa chứng minh được mở quản lý độc lập.
- Giữ lại luồng Excel v4 đã có snapshot, preview, import chọn lọc và rollback. Đối chiếu workbook, ảnh và báo cáo trong `Documentation/AIM2_Rebuild/CP04` và `FastTrack`. Tách kết quả đã đo trên bản cũ khỏi nghiệm thu bản mới.

## 3. Thiết kế database

| Miền | Đã có trong SQLite v4 | Cách dùng |
|---|---|---|
| Định danh, cây | Projects, Sections, Assets, AssetClasses, AssetTypes, AssetTypeAssignments, AssetAlias, AssetCounters | AssetKey là khóa nối nội bộ. AssetId là mã công bố. Lấy cây từ ParentKey, phạm vi công việc qua ScopeAssets khi thích hợp. AssetAlias tra cứu mã cũ theo namespace. AssetCounters phục vụ cấp số. |
| Hình học | ModelBinding, GeometryMeasurements, AssetCoverage, AssetRelations | Đọc binding để định vị, bảo vệ số đo và quan hệ. Cùng AssetKey có thể có nhiều representation. |
| Thuộc tính | PropertyDefinitions, ClassPropertyRules, PropertyEditPolicy, PropertySources, TypeProperties, PropertyValues | PropertyKey ổn định khi đổi nhãn. Definition giữ nhóm, kiểu, đơn vị, revision, retired. Dùng applicability để chọn cột. Giá trị override hợp lệ của tài sản ưu tiên hơn giá trị mẫu. Ghi rõ nguồn và trạng thái chưa biết. |
| Hồ sơ theo giai đoạn | PlanningRecords, DesignPackages, Documents, InstallationRecords, OperationalRecords, UpgradeProjects và bảng liên kết tương ứng | Truy vấn ở cấp sở hữu của hồ sơ. Sáu giai đoạn gồm Quy hoạch, Thiết kế, Thi công, Vận hành, Bảo trì, Nâng cấp. Thông số kỹ thuật là nhóm riêng. |
| Sự kiện | LifecycleEvents, InspectionPlans, Inspections, Measurements, Defects, MaintenancePlans, WorkOrders, MaintenanceResults | Một tài sản có nhiều lần kiểm tra/bảo trì. Lần ghi nhận có khóa sự kiện riêng. Số đo và kết quả qua nghiệp vụ sự kiện. Trạng thái hiện hành được suy ra theo quy tắc đã có. |
| Lịch sử, trao đổi | AuditLogs, ExportSnapshots, WorkbookBaseline, WorkbookBaselineColumns, ImportJobs, ImportChanges, WorkbookImportReceipts, WorkbookRollbacks | Tái sử dụng revision, digest, receipt và audit. Kiểm tra khả năng lưu ảnh trước/sau cho từng loại thay đổi, nhất là đổi nhãn mã, alias và sự kiện. |

**Mở rộng danh mục mã, đề xuất trong cùng DB.** Viết truy vấn kiểm kê trước migration. Phân biệt nguồn cấp mã, nơi mã xuất hiện và nguồn có thẩm quyền diễn giải. Không suy tên một loại từ tên của occurrence đầu tiên. Baseline candidate có 49.208 tài sản, 57 loại, 8 hệ thống, 7 đoạn, 5 mã vị trí. Dùng số đo lúc chạy làm kết quả nghiệm thu.

| Thành phần đề xuất | Khóa và nội dung | Quy tắc |
|---|---|---|
| Danh mục mã | Khóa ổn định CodeKey. Unique (nhóm mã, namespace/phạm vi, mã chuẩn hóa). Nhãn Việt, tên kỹ thuật, mô tả, phạm vi, nguồn dẫn chứng, mức xác minh, trạng thái, revision. | Tận dụng bảng nguồn khi đã sở hữu tên. Phần mở rộng chỉ chứa thông tin còn thiếu hoặc ghi đè được phép. Hợp nhất với bản nháp CodeCatalogEdits trước khi tạo bảng. Mã mới chưa dùng vẫn xuất hiện với số đếm 0. |
| Alias mã | Namespace, nhóm, alias chuẩn hóa, CodeKey đích, nguồn, trạng thái, revision. | Tách alias của một token khỏi AssetAlias vốn trỏ tới tài sản nguyên vẹn. Chặn trùng trong cùng phạm vi, vòng lặp và ánh xạ nhập nhằng. |
| Quan hệ sử dụng | View/truy vấn theo từng nguồn với CodeKey và AssetKey. | COUNT DISTINCT AssetKey, kể cả khi một asset có nhiều binding hoặc xuất hiện ở nhiều sự kiện. Mã nguồn chưa ánh xạ tới tài sản ghi “chưa đối chiếu”. Chỉ thêm index sau EXPLAIN QUERY PLAN. |
| Quy tắc cấp mã | Đọc grammar, namespace và AssetCounters thực tế. | Đổi nhãn giữ token và ID. Ngừng dùng chặn cấp mới nhưng vẫn giải mã lịch sử. Bảo lưu mã từng cấp kể cả khi số tài sản active bằng 0. Khôi phục chính mã cũ. |

Kiểm kê riêng 11 nhóm mã: dự án, đoạn, hệ thống, vị trí, loại cấu kiện, cấp tài sản, mẫu, nghiệp vụ, trạng thái, legacy, kỹ thuật nguồn. Đối chiếu Projects/Sections, Assets, AssetClasses, AssetTypes, AssetAlias, AssetCounters, bảng sự kiện, catalog và generator. Xuất mã, namespace, số nơi dùng, số tài sản, nguồn và trạng thái xác minh. **TSW hiện chưa có căn cứ diễn giải**. Nếu chỉ tìm thấy trong tài liệu hoặc model nguồn, giữ đúng phạm vi đó. Nếu không tìm thấy trong registry, ghi rõ phạm vi tìm kiếm.

**Giải mã.** Tra chính xác AssetId hoặc alias đầy đủ → AssetKey → dòng registry → giải từng token theo grammar và namespace. Số thứ tự giữ số 0 đầu. Cho phép giải thích một phần mã nhập tay, phân biệt “đúng cấu trúc”, “đã cấp” và “chưa xác minh”. Dùng `YTHL-D06-TRK-TL-RAI-000020` làm ca kiểm tra, xác minh từng nhãn và cả sự tồn tại của occurrence. Đổi tên diễn giải phải cập nhật cả hai giao diện mà không đổi ID.

**Ghi và migration.** Một application service cho cả form, DataGrid và Excel. Kiểm tra quyền theo hành động/phạm vi, applicability, policy, kiểu, đơn vị và revision tại lúc commit. Mọi thao tác hàng loạt preview số tài sản và danh sách thay đổi. Phân biệt retire định nghĩa toàn danh mục, ngừng áp dụng trong một phạm vi, bỏ giá trị override để quay về mẫu và chủ ý ẩn thuộc tính kế thừa. Nếu v4 thiếu trạng thái ngừng áp dụng theo phạm vi, bổ sung bản ghi suppression theo owner/phạm vi và PropertyKey sau khi thử migration, để seed không tự phục hồi thuộc tính đã bỏ. Đổi kiểu/đơn vị có preview chuyển đổi, chỉ ghi khi xử lý hết giá trị bất hợp lệ. Dùng transaction có revision và audit cho cả metadata lẫn giá trị.

Trước migration sao lưu DB nhất quán bằng SQLite backup API, đo phiên bản/schema, số dòng và hash có thứ tự của Assets, ModelBinding, AssetAlias, AssetCounters, dữ liệu người dùng. Thử trên bản sao có bản chỉnh sửa cũ, chạy migration hai lần, thử lỗi giữa transaction và thử phục hồi. Đối chiếu integrity_check, foreign_key_check và fingerprint. Web nâng cấp đúng DB trong IndexedDB cùng origin, chờ flush thành công rồi mới thông báo đã lưu. Không thay DB người dùng bằng seed.

## 4. Hợp đồng chung cho DataGrid và Excel

Đề xuất `DataViewSpec` chứa Project, ScopeKind/ScopeKeys, lựa chọn hậu duệ, Section/System/Class/Type/Level, nhóm thông tin, từ khóa, khoảng thời gian, trạng thái, cột theo khóa ổn định, thứ tự sắp xếp có AssetKey làm khóa phụ, tập lựa chọn và chính sách chỉnh sửa. Định nghĩa phiên bản spec. Page/cursor là tham số đọc, độc lập với bộ lọc. Repository cung cấp Count, ReadPage, StreamRows và ResolveColumns. Grid và exporter dùng cùng query và thứ tự. Nếu cho xuất trang hiện tại, ghi rõ phạm vi “trang này”. “Toàn bộ kết quả lọc” phải duyệt hết cursor. Lựa chọn nhiều dòng tồn tại qua các trang.

**Giao diện xuất** có bốn cách chọn dữ liệu: bảng đang quản lý, toàn bộ kết quả lọc, các tài sản đã chọn, phạm vi/cột tùy chọn. Tách cách chọn khỏi chín mục đích nghiệp vụ: danh mục toàn tuyến, hồ sơ theo đoạn, theo loại, theo mẫu, hồ sơ nhiều giai đoạn, nhập kết quả kiểm tra, nhập bảo trì, nhật ký kiểm tra/bảo trì, báo cáo tổng hợp. Danh mục mã có thêm lệnh nhập/xuất riêng. Trước khi xuất hiện số tài sản, số dòng sự kiện nếu có, số cột và số phần. Khi chia file dùng manifest liệt kê tên, phạm vi, số dòng, snapshot và thứ tự từng phần.

### Bố cục workbook đề xuất

| Sheet của workbook tổng thể | Mỗi dòng đại diện | Quyền nhập |
|---|---|---|
| 01_DanhMucTaiSan | Một tài sản, mã và tên Việt, cấp, loại, cha, phạm vi | Cột định danh, quan hệ và binding chỉ đọc. |
| 02_MauCauKien | Một mẫu × thuộc tính áp dụng | Sửa mẫu có preview số occurrence kế thừa. |
| 03_HoSo | Một tài sản × thuộc tính cho tổng thể nhiều schema | Kiểu, đơn vị, nhóm, nguồn hiện hành và quyền ghi rõ. Với workbook một loại dùng dạng rộng, một dòng/tài sản. |
| 04_KiemTra | Một kết quả theo sự kiện, phương pháp và phép đo | Kiểm tra kiểu, đơn vị, kế hoạch, thời điểm và asset. |
| 05_BaoTri | Một công việc/kết quả gắn tài sản và sự kiện | Kiểm tra hư hỏng, công việc và chuyển trạng thái hợp lệ. |
| 06_DanhMucMa | Một mã theo namespace, có tên Việt, nghĩa, trạng thái, nguồn và số tài sản dùng | Nhập qua cùng validator của trang mã. Số đếm và khóa là trường bảo vệ. Alias biểu diễn bằng dòng quan hệ riêng có hai khóa rõ ràng. |

Workbook công việc ưu tiên một sheet nhập chính, chỉ kèm các mã cần chọn. Dùng named range cho dropdown mã còn hoạt động, bảo toàn khả năng đọc mã lịch sử. Danh mục mã xuất riêng cũng có snapshot. Giữ hợp đồng metadata ẩn hiện có (`_AIM4`), mở rộng có version cho SheetKind, RowKey, FieldKey, CodeKey, đơn vị, revision, ExportId, PartId. Kiểm tra workbook cũ bằng bộ đọc tương thích. Không dựa vào số dòng hoặc nhãn hiển thị để nhận diện cột. Với hàng sự kiện mới chưa có ID, cấp khóa dòng ổn định và lưu receipt để nhập lại không sinh đôi. Xuất nội dung người dùng như text literal, bảo toàn mã có số 0 đầu. Công thức tại ô nhập liệu cần báo trong preview.

### Hợp đồng nhập và hoàn tác

1. Xác thực định dạng, version, nguồn dự án, snapshot, sheet, giới hạn kích thước và định danh. Đọc theo lô vào staging có giới hạn RAM. Chặn hàng trùng khóa, ngày/kiểu/đơn vị sai, sửa ID và mã không thuộc namespace. Gửi lỗi kèm sheet, hàng, cột và cách sửa.
2. Bỏ dòng/cột/sheet hoặc để ô trống giữ nguyên. Dấu `?` biểu thị Unknown của trường áp dụng. `#DELETE` là đề nghị xóa rõ ràng, hiển thị chính xác phạm vi và hệ quả theo loại sheet. Một ô không được retire định nghĩa toàn cục ngầm. Cột đổi nhãn giữ FieldKey và yêu cầu xác nhận. Cột mới phải chọn tạo mới hoặc ánh xạ, nhóm, kiểu, đơn vị và phạm vi.
3. So ba phía B = lúc xuất, C = hiện tại, I = đề xuất. I=B hoặc I=C thì bỏ qua. C=B và I khác B thì đề nghị áp dụng. C khác B, I khác B và I khác C thì đánh dấu xung đột. Kiểm tra cả revision định nghĩa khi đổi kiểu, đơn vị hoặc tên. Mẫu và override có đích ghi khác nhau. Projection kiểm tra/bảo trì chỉ cập nhật qua sự kiện.
4. Preview phân trang, lọc lỗi/xung đột, chọn dòng hoặc nhóm, hiển thị số tài sản và số sự kiện bị ảnh hưởng. Trước commit đọc lại quyền/revision để bắt thay đổi phát sinh sau preview. Ghi một transaction cho tập đã xác nhận, gồm audit và receipt. Một lỗi phải đảo ngược cả tập. Tạo workbook nhiều phần phải công bố rõ đơn vị commit và tình trạng từng phần.
5. Undo bằng transaction bù có tham chiếu ImportId và ảnh trước/sau. Nếu có sửa tiếp sau import, preview xung đột trước khi hoàn tác. Đảm bảo mở lại Windows hoặc đóng/mở trình duyệt vẫn có dữ liệu và lịch sử.

## 5. Thứ tự công việc và điều kiện hoàn thành

| Bước | Sol cần thực hiện | Bằng chứng để chuyển bước |
|---|---|---|
| 0. Khôi phục điểm làm dở | Đọc diff liên quan, log compile, kiểm tra hai lời gọi còn dở, xác định đường dẫn DB trên từng nền tảng và lưu baseline. | Editor compile, bản sao DB phục hồi được, fingerprint và danh sách phần đã kiểm chứng. |
| 1. Registry, mã và decoder | Kiểm kê 11 nhóm, bổ sung catalog/alias tối thiểu, migration idempotent, quyền/preview. Tìm kiếm theo tên và mã, xem tài sản dùng mã, xem quy tắc cấp. | Giải mã mọi AssetId, thử alias cũ, mã mơ hồ, TSW, sửa tên, retire/restore, trùng namespace và mã đã cấp. Báo số đạt, thiếu nghĩa và chưa xác minh theo nhóm. |
| 2. Service và điều hướng | Dùng chung AssetKey, cây, DataViewSpec, repository và selection context. Tạo hai entry point, bỏ phụ thuộc camera khi chỉ làm dữ liệu. | Vào quản lý từ menu khi chưa tải model. Chọn cha/lá rồi đi quản lý → Viewer → quay lại đúng trạng thái. |
| 3. DataGrid và vòng đời | Tạo bảng ảo hóa, cột động, lọc/sắp xếp/chọn nhiều, CRUD có quyền, form theo policy. Gắn nhật ký vào đúng giai đoạn. | Chỉnh tài sản, mẫu và phạm vi, thử hủy/khôi phục. Viewer đọc thay đổi sau commit. Tài sản ngoài phạm vi và fingerprint định danh giữ nguyên. |
| 4. Excel | Dùng đúng spec của bảng, triển khai chín chế độ, sheet 06 và xuất riêng mã. Hoàn tất staging, preview, mapping, conflict, transaction, undo và persistence. | Workbook xuất từ ứng dụng, sửa bằng Excel rồi nhập. Đối chiếu chính xác khóa/dòng, thử sắp xếp lại, thêm/đổi/xóa cột, mã retirement, nhập lặp sự kiện và lỗi giữa transaction. |
| 5. Tải lớn và nền tảng | Đo trên 49.208 tài sản thật. Thử riêng 100.000 và 1 triệu tài sản tổng hợp trong bản DB benchmark, không tạo model. | Ghi máy, phiên bản, bộ lọc, số dòng/cột, thời gian truy vấn đầu/cuối trang, xuất/preview/commit, RAM đỉnh, kích thước file và lỗi. So số truy vấn theo lô. Ghi ngưỡng phân mảnh theo kết quả. |
| 6. Nghiệm thu | Play Mode → Windows Player → WebGL qua HTTP. Trên mỗi nền tảng kiểm tra điều hướng, dữ liệu, Excel, persistence, hồi quy thao tác 3D. Hoãn APK. | Gói chứng cứ gồm báo cáo kiến trúc, danh mục chức năng, ảnh UI thật, workbook gốc/đã sửa, kết quả sau import và undo, hướng dẫn từng nút, lỗi tồn tại, PASS/FAIL/BLOCKED/NOT TESTED riêng từng nền tảng. |

**Ca kiểm thử xuyên suốt.** Mở Quản lý trực tiếp, chọn D06 và loại thanh ray, so tổng số với SQL. Xuất toàn bộ kết quả khi bảng đang ở trang 2. Sửa một thuộc tính trên Excel, đổi diễn giải một mã trong workbook danh mục, tạo xung đột bằng cách sửa đúng ô trong ứng dụng sau lúc xuất. Preview phải chỉ rõ ba giá trị. Áp dụng các dòng đã chọn, mở lại ứng dụng, tìm bằng tên mới, giải mã AssetID cũ và định vị đúng model. Hoàn tác rồi đối chiếu giá trị, lịch sử và fingerprint. Chạy thêm workbook sự kiện hai lần và chứng minh số lần kiểm tra/bảo trì chỉ tăng một lần.

**Phạm vi bàn giao.** Giữ geometry, Scene tuyến, DB nguồn, AssetID, ModelBinding và IndexedDB người dùng. Không tạo backend mới, tutorial, nghiệp vụ hợp đồng hoặc APK. Không lấy kết quả Editor thay cho Windows/Web. Chỉ sửa code sau khi người dùng giao thực hiện bản thiết kế.
