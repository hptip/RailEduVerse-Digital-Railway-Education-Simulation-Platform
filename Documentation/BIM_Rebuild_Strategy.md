# Chiến lược chuyển đổi BIM UTTVR

## 1. Baseline và phạm vi

Triển khai trên baseline đã chụp trong [BIM_Rebuild_Audit.md](BIM_Rebuild_Audit.md). Bản đồ thực tế hiện có 47.766 lá đã có binding và hai ga là ứng viên cấp công trình. Phạm vi tiên quyết cho cutover là toàn bộ catalog đang dùng, các thực thể nghiệp vụ đủ điều kiện ở cấp cha và những hiện vật ngoài catalog đã xác minh ownership. Ghi các hiện vật còn thiếu binding vào danh sách xác minh tại cổng đầu, giữ khoảng trống có lý do trong thống kê. Scene tuyến và các bản render giữ cùng spline, tàu, vị trí, transforms, prefab, mesh và registry 17 Zone. BIM lưu nghiệp vụ riêng với phần hiển thị tuyến.

## 2. ID, registry và các cấp

1. Cấp `AssetKey` bất biến từ manifest freeze, nhận diện theo namespace và occurrence legacy đã xác minh. Khi chỉ có geometry dùng khóa placement ổn định gồm owner, asset GUID, fileID/part và vị trí logic. Bảng alias kế thừa ghi namespace, khóa cũ, version và chuyển hướng tới đúng một AssetKey. Không sử dụng thứ tự Transform, tên hiển thị, World X hoặc hash mesh đơn lẻ.
2. Cấp mã nghiệp vụ theo `YTHL-Dnn-SYS-LOC-TYP-000001`. D00 dành cho gốc/phạm vi liên đoạn và các mục chưa có đoạn được duyệt, D01–D06 theo đoạn logic hiện có. SYS đăng ký `GEN,TRK,BRG,TUN,OCL,SBG,STA`. LOC `TR/TL` lấy đúng quy ước placement rail đã kiểm, `00` khi không chia bên, `BEG/END` là ứng viên cho hai vị trí ga. Bảng mã theo 41 loại lá thực tế nằm ở cột Type/TypeCode của Inventory. Dùng `SLP` cho tà vẹt, `SLO` cho mái, `RAI` cho thanh ray. Mã cấp cha gồm `RTE` tuyến, `SEC` đoạn, `CFW` công trình, `SYS` hệ, `SEG` phân đoạn ray, `ASM` cụm và `STA` ga. Khóa `YTHL`/ `YTHL-D01` ngắn của workbook demo chỉ minh họa.
3. Manifest gán lần đầu theo prefix, chainage rồi khóa legacy tie-break, sau freeze lưu mapping. Ví dụ bản dự kiến `Z021-TR-S001-B001-C001 → YTHL-D06-TRK-TR-RAI-000001`. Persist allocator từng prefix và bản ghi retired. Thêm occurrence cấp số tiếp theo, đổi vị trí/loại hoặc cách tổ chức giữ số cũ và quan hệ cập nhật. Thay thế vật lý cấp AssetKey/AssetID khác và liên kết `replaced_by`. Không tái sử dụng mã, không cấp lại do sort.
4. `ModelBinding` lưu một occurrence vật lý với nhiều biểu diễn, gồm Scene GUID/fileID hoặc prefab/placement, block/part, Bridge GlobalId occurrence, G2 domain/chunk/source/visual batch, relative pose và bounds fingerprint. Giữ `sourceGlobalId` riêng, dùng để tra nhưng có thể lặp. Binding for lookup được phát hành có checksum để kiểm offline lúc model chưa nạp. Visual batch liên kết nhiều AssetKey, Detailed proxy có AssetKey cụ thể. Với SO 201 và hai hầm, chọn một công trình theo owner và dùng Coverage nhiều Zone/đoạn.
5. Cấu trúc gốc → đoạn → công trình → hệ → cụm → lá. Nút phân loại và folder thuần UX dùng `FolderKey`, không có row trong Assets. Hệ có nhiều liên kết dùng bảng `AssetRelations` với `belongs_to`, `served_by`, `replaced_by`, `covers`. Một cha chính tránh vòng lặp. D06 giữ hệ ray, track, phân đoạn, block và leaf, có thể ẩn cấp phân đoạn nếu không có hồ sơ nghiệp vụ riêng. D05 dùng hồ sơ cầu chung, OCL cầu là hệ con. Ga đầu và ga cuối còn nằm ngoài tập quản lý D01–D06 cho tới khi phương án ownership được duyệt.

## 3. SQLite nghiệp vụ và đơn vị

| Bảng hoặc cấu trúc | Khóa và nội dung |
|---|---|
| `Assets` | PK AssetKey, UNIQUE AssetID, PrimaryParentKey FK, EntityLevel, TypeKey, DisplayName, current revision, retired flag. Kèm index theo cha, type và phạm vi. |
| `AssetAlias`, `AssetRelations`, `AssetCoverage` | UNIQUE namespace/legacy, relation có hai FK, coverage chỉ đến đoạn, Zone và khoảng chainage. Binding kỹ thuật phát hành độc lập SQLite. |
| `AttributeDefinitions`, `AttributeApplicability` | PK DefinitionID, UNIQUE FieldKey ổn định kèm stage, loại, enum list, kiểu và đơn vị chuẩn. Applicability theo type/level. Đổi nhãn không đổi khóa. Đổi đại lượng hoặc thứ nguyên tạo definition mới và migration rõ ràng. |
| `AssetValues` | PK AssetKey + DefinitionID. `State` là Known hoặc Unknown. Known có cột typed kiểu số hữu hạn, string, ISO date, bool 0/1 hoặc ref FK. Unknown giữ null payload. Không áp dụng dùng trạng thái vắng. Đảm bảo đúng một giá trị hiện hành. `UpdatedRevision`, `ProvenanceRef` cho audit nội bộ. |
| `AssetHistory` | PK EventID bất biến, FK AssetKey, stage, event kind, date, nội dung, kết quả, tài liệu, chi phí/currency khi cần. UNIQUE SourceSystem + LegacyEventID, index AssetKey/date/event. Inspection/Maintenance là sự kiện lặp. Sửa sự kiện tạo lưu vết, không tái sinh sự kiện cũ. |
| `DatasetRevision`, `ImportRevisions`, `ImportChanges` | Revision đơn điệu, trạng thái đã xác nhận, before/after typed, action, batch checksum và snapshot ID. Rollback nhập tạo lần sửa bù và kiểm xung đột với sửa sau đó. |
| `ExportSnapshots`, `ExportSnapshotCells`, `AssetIdCounters` | ExportId, schema+registry fingerprint, base revision, inventory cells và typed baseline hoặc manifest hash. Chỉ lưu ngoài bộ nhớ UI, có retention và pin export đang lưu hành. Allocator lưu theo prefix. |

Kích hoạt FK và ràng buộc checked value. Truy vấn hồ sơ trang hiện tại theo AssetKey, tree chỉ nạp registry summaries và index. Ngày kiểm tra gần nhất được truy vấn từ EventID/date thay vì cập nhật nhiều bản sao. Unit m/mm đổi đúng hệ số và đại lượng, kN/mm giữ hệ cơ, chi phí dùng VND theo đề án, ngày ISO không timezone cho dữ liệu ngày. Tên đặc tính và phép đo không đồng nhất nếu ngữ nghĩa khác. Giữ 0/FALSE. Không register mặc định Gauge ở BOM chi tiết. Chiều dài tuyến lấy registry phạm vi và mô tả, thông số thiết kế tham khảo lưu theo type đã kiểm. Chỉ cho sửa hợp đồng nghiệp vụ, bảo vệ AssetKey/AssetID/ModelBinding và trường đo geometry read-only. Một profile theo AssetKey cho mỗi thực thể được quản lý. Khởi tạo Unknown khi field có áp dụng và thiếu nguồn.

Độ chi tiết sau phân rã có trong [Data Mapping](BIM_Data_Mapping.csv). Dùng workbook AIM để định nghĩa nhóm và UI nhập liệu. Với các loại chưa có sheet mẫu, sinh sheet và trường từ dictionary type thật. Chuẩn hóa mã trùng ý nghĩa trước khi freeze, ví dụ `VH.VerticalWear` là key phát hành cho hao mòn đứng và các tên legacy cùng nghĩa ánh xạ về definition này. Mọi alias mơ hồ như `Condition` phải kèm stage/type/đơn vị. Kích thước bao, kích thước thiết kế và kích thước xác minh theo trục có definition riêng.

## 4. Rename, runtime và UI

- Giai đoạn compat thêm alias resolver và consumer tra khóa. Thay `node.name == assetId` bằng token AssetKey hoặc binding ID. `BimAssetProxy` gán khóa và `gameObject.name = AssetID` đồng thời lúc bind, giữ reset pool. Hạ tầng Detailed gán khi tạo, SO 201 đặt tên instance đủ điều kiện bằng công cụ Editor có Undo sau khi qua validator. Bảo toàn tên nhóm kỹ thuật, prefab nguồn, batch và Resources path. Quét Transform.Find/GameObject.Find, string lookup, prefab override, AnimationUtility binding paths, địa chỉ Web và scene generator trước/ sau. Với animation/path có consumer, đổi cả binding explicit hoặc ghi tên kỹ thuật được miễn. Giữ metadata component ổn định cho BVH/raycast, SerializedObject GUID/fileID còn nguyên.
- Explorer tái sử dụng virtualization, paging tìm kiếm theo tên, alias và AssetID, highlight và focus các đoạn 01–06. Cùng một lựa chọn dùng cho model, cây, zoom và bookmark hiện có. Quan hệ phụ mở canonical node trong cây. Khởi tạo UI chỉ query fields áp dụng cho type và hiện Known/Unknown. Form panel Chỉnh sửa giữ draft local, Chọn field → Thêm/Sửa/Xóa → Lưu một transaction hoặc Hủy. Đổi nhãn đã dùng chung có preview phạm vi, stable FieldKey giữ nguyên. Sửa định nghĩa cần mức áp dụng explicit và impact count. Lịch sử truy vấn tách trang theo AssetKey.
- Giá trị người dùng cũ được chuyển theo thứ tự. Lấy registry và binding, đối chiếu giá trị user override/tombstone và event đáng tin, chuyển các phép đo xác minh, sau đó nhập nguồn tham khảo mô phỏng đã phê duyệt. Giữ bản gốc của thông số IFC và seed trong kho provenance/legacy nhưng không chọn làm giá trị nghiệp vụ. Các record có nhiều nguồn đang cạnh tranh được ghi vào migration review, không tự chọn vì cùng nhãn. Phân loại checksum và field nguồn cùng revision để diễn giải nguồn khi cần kiểm định.

## 5. Hợp đồng Excel toàn tuyến

**Export.** Chụp cùng một read transaction tại revision R, lấy registry+values+events, kể cả Zone chưa mở. Sheet `00_HuongDan`, `01_DanhMuc`, `02_MaPhanLoai`, từng type, `NhatKy`, `TuDienThuocTinh`, `99_Metadata`. Mỗi hàng có AssetID ổn định, tên hiển thị, parent và mã đoạn; cột được bảo vệ theo khả năng Excel, importer vẫn kiểm mọi khóa. Dùng table filter, freeze header và khóa ID, outline nhóm cột, dropdown enum, conditional formatting cho Unknown/lỗi, link navigation tới sheet. Đảm bảo copy/paste/fill down không mang theo định danh. Cho thêm cột bằng tiêu đề tiếng Việt và xác nhận ánh xạ type/unit/stage ở preview. Export lần sau dùng FieldKey đã cấp trong hàng machine header ẩn hoặc named metadata. Giữ sheet ID nội bộ độc lập nhãn và thứ tự. Sheet type dài tối đa 31 ký tự, ổn định qua release. Không dựa vào vị trí hàng để nhận diện. Một sheet có thể được chia theo part khi tiệm cận giới hạn Excel với metadata cùng TypeKey.

**Vùng chỉnh sửa.** ExportSnapshot lưu từng ô thuộc definition áp dụng, kiểu, base state và xác nhận AssetID/FieldKey có mặt. Định dạng XLSX dùng tag/version loại file có hỗ trợ, workbook mẫu `DESIGN_SAMPLE_NOT_IMPORTABLE` bị chặn. Ô trong hàng/cột tồn tại của vùng đã export mới được diễn giải xóa. Dòng/cột/sheet thiếu, key không giải được hoặc ngoài vùng, bỏ qua hoặc báo lỗi. Ô trắng mới với base vắng nghĩa là giữ nguyên vắng. Header mới phải xác định table và key, không tự tạo thuộc tính từ header lỗi chính tả. Bắt duplicate sau alias normalization, bắt nhầm type của sheet và các định nghĩa mâu thuẫn.

| Base lúc export | Excel sau chỉnh | Đề xuất |
|---|---|---|
| Known | Known khác | Sửa |
| Unknown `?` | Known | Bổ sung |
| Known | `?` | Chuyển Unknown |
| Known/Unknown | Trống, thuộc vùng đủ định danh | Xóa giá trị đang áp dụng |
| Vắng | `?` | Thêm Unknown |
| Vắng | Known | Thêm |
| Bất kỳ | Thiếu sheet/hàng/cột | Không có đề xuất xóa |

**Diff ba phía.** Đọc snapshot B, DB hiện thời C, workbook I. Nếu I=B, giữ C. Nếu I=C, không tạo thay đổi. Nếu C=B và I khác, tạo diff hợp lệ. Nếu cả C/I khác B và khác nhau, hiển thị xung đột, chặn commit nhóm được chọn đến khi xử lý. Khi snapshot missing, sai registry fingerprint hoặc không truy được cached baseline ở máy nhận, chuyển sang chế độ legacy/import có đối chiếu explicit, mặc định chặn xóa và yêu cầu workbook xuất mới. Gửi workbook đi nơi khác vẫn giữ ExportId + base revision + manifest typed có hash. Bên nhận trao đổi bằng workbook. Bên áp dụng dùng registry/snapshot của project hoặc manifest rời đã đăng ký tương ứng. Có phân trang diff theo loại, công trình, field và hành động. Mỗi dòng diff phải có AssetID/tên, sheet và ô gốc, FieldKey/stage, before/after, lỗi và conflict. Preview luôn chỉ đọc. Apply nhận selection diff đã đông cứng, xác minh revision/fingerprint và kiểm tra FK lần cuối trong một transaction, cập nhật in-memory cache sau commit. Ô Excel lỗi/cached formula thiếu thì chặn. Công thức chỉ đọc cached value nếu có và đúng kiểu, gắn cờ cần đối chiếu hoặc yêu cầu paste values. Không thực thi macro, external links hay formula. Các thao tác sự kiện dùng EventID và idempotency key để import đi lại không nhân bản.

**Web.** Reuse SQLite VFS và lưu browser same-origin. `UttWebLinker` giữ thứ tự write/sync. Đổi cầu browser sang File.slice/ArrayBuffer chia block hoặc archive streaming, Blob download theo bytes, có tiến độ/cancel. Serialize theo trang/Sheet bằng forward-only ZIP/XML, ưu tiên inline strings hoặc bảng shared string có giới hạn. Minimize managed object và staging table SQLite cho diff, đọc các chunk và nhường frame. Web Worker tùy khả năng platform, luồng chính vẫn chạy theo budget. Kiểm quota và fail trước commit. Đo cold/warm time tokenize + parse, tạo diff, apply, FPS/p95, WASM heap, JS heap, quota IndexedDB và dung lượng ZIP. Số ô dự kiến 1,18–1,97 triệu cho 24–40 cột trung bình, cộng nhật ký. Tải tổng hợp ZIP ~8,28–13,93 MB, con số file thật có thể lớn hơn cap 16 MB cũ. Mục tiêu gate tại máy chuẩn: phân trang có phản hồi, không OOM/reload, có thể hủy, đỉnh tăng Web heap theo budget đã đo, ví dụ ≤256 MiB bổ sung, và diff all-route hoàn tất trong 60 s trên máy kiểm thử được ghi rõ. Chỉ chốt ngưỡng sau benchmark đại diện. Không thêm backend, không nạp scene để verify hoặc export, giữ stripping `link.xml` cho DTO SQLite/Excel cần reflection.

## 6. Các đợt triển khai và rollback

| Đợt và phức tạp | Input, thay đổi và dependency | Gate kiểm thử và rollback |
|---|---|---|
| M0 · Inventory freeze · vừa | CSV, profile, scene, pack, fingerprint. Hoàn tất hai Visual batch và ga. Thêm probe read-only cho lookup, animation, key, rendering. | T02/T05/T25/T27/T28 ở baseline. Hash nguồn và snapshot SQLite nhất quán. Nếu thiếu binding, giữ bản đồ và hoãn cấp chính thức cho mục thiếu. |
| M1 · Registry và alias · cao | AssetKey, bộ mã, new ID, durable allocator, parent, phạm vi. Editor validator chạy trên catalog sau M0. | T01/T02/T05. Toàn bộ leaf đủ điều kiện có đúng một identity. Rollback tắt provider mới và dùng registry cũ, giữ allocator snapshot. |
| M2 · Từ điển · vừa/cao | Workbook duyệt, CSV mapping, data chuyên gia. Chốt type/unit/stage, alias, applicability và các trường Unknown. | T08–T11/T20. Test schema/typed values trên ray, cầu, hầm, OCL, nền và ga cấp công trình. Rollback revert phiên bản dictionary giữ key. |
| M3 · SQLite shadow migration · cao | Repo nguồn legacy chỉ đọc, registry M1, dictionary M2, các hash và export storage. Tạo DB song song, báo cáo staged merge, đối chiếu event, archive. | T06/T20/T22–T25. Hai lần migrate cùng input cho cùng fingerprints, data preserve receipts. Rollback vận hành bằng DB cũ, lưu revision bản shadow để điều tra. |
| M4 · Rename và binding · cao | Loader, proxy, adapter, tool Editor, prefab/animation paths. Sau khi nghiệp vụ đọc alias được, đổi tên instance thực với Undo, runtime regenerate theo registry. | T02–T05/T26/T27. So hash mesh/matrix, chọn lại cùng AssetKey, pooling/reload giữ ID. Rollback apply reverse name manifest theo stable fileID và tắt runtime name mapping. |
| M5 · UI source · vừa | Repository M3, bindings M4, Tree/Explorer/Dashboard. Đổi source và unified draft/transaction, giữ ba tab, search/virtualization. | T06–T11/T24/T26. Rollback feature switch về legacy, read-only với version DB không tương thích, chưa bật dual write. |
| M6 · Excel toàn tuyến · cao | Reader cũ để đối chiếu, XLSX schema mới, snapshot C/B/I, file picker & VFS. | T12–T25/T29/T30. Kiểm diff trên mẫu nhỏ trước, rồi khoảng 49.205 hàng danh mục và dữ liệu lớn. Rollback giữ import/export cũ và DB hiện tại, bỏ khả năng xóa của schema mới nếu snapshot không đọc được. |
| M7 · Cutover và bàn giao · cao | Sau khi M0–M6 đạt. Chạy trên bản sao nhất quán nguồn thật, verify totals + provenance, đóng băng ghi trong cửa sổ chuyển đổi, activate DB mới và build nghiệm thu riêng. | Giữ bản cũ đến khi đối chiếu người dùng, T01–T30 thực tế. Xuất workbook hiện hành đầu tiên cho chuyên gia. Rollback phi phá hủy bằng bản build/DB trước, export revision phát sinh sau cutover để đối chiếu khi quay lại. |

Rollback DB không chép file đang mở hoặc chỉ giữ main file khi WAL có dữ liệu. Tạo snapshot bằng backup API SQLite consistent read, lưu checksum, schema version và revision. Trên Web flush idbvfs có xác nhận, giữ DB mới khác key/path, không ghi đè IndexedDB cũ. Cutover chuyển profile/selector được kiểm version. Snapshot và backup chỉ phạm vi BIM, không sao chép project. Cleanup chỉ sau khi xác minh rollback và người dùng nghiệm thu.

## 7. Kiểm thử nghiệm thu cần chạy

Toàn bộ các dòng dưới đây là kế hoạch. Các phép kiểm audit riêng ở báo cáo hiện trạng chưa thay thế các gate migration.

| ID | Ca kiểm và điều kiện đạt |
|---|---|
| T01 | Validator cấp 49k+ ID hợp lệ, duy nhất, sáu số, retired không tái cấp và thêm phần tử giữ ID trước. |
| T02 | Map 100% occurrence có bằng chứng, đối chiếu GUID/fileID/placement, kiểm mẫu 2 ray, cầu, hầm, OCL, nền và ga. |
| T03 | Kiểm path, prefab overrides, animation, picking và loads trước/sau rename, fail khi thấy binding trống. |
| T04 | Unload/reload Zone và tạo lại từ generator/pool, cùng AssetKey/ID. |
| T05 | Visual batch map nhiều khóa đúng và Detailed cùng khóa, một hồ sơ mỗi occurrence kể cả qua ranh Zone. |
| T06 | Số hồ sơ theo registry, gồm cấp cha đủ điều kiện và lá đủ 47.766, ứng viên ga chỉ vào khi đã xác nhận. |
| T07 | Save + reopen field ở đủ bảy nhóm, cả cha và lá, bảo vệ binding, revision tăng đúng. |
| T08 | Thêm/đổi nhãn/xóa custom field bằng UI, xóa không tự sinh lại, cùng key qua relabel. |
| T09 | Vắng không xuất hiện ở chế độ xem, không có placeholder thay thế nghiệp vụ. |
| T10 | Unknown hiện Chưa có dữ liệu và export `?`. |
| T11 | Số 0 và bool FALSE tồn tại qua UI, SQLite, export và import. |
| T12 | Export toàn tuyến từ scope, đối chiếu số row mỗi type, events và asset chưa nạp. |
| T13 | Import lại cùng workbook và revision, diff 0, không tăng revision hoặc sự kiện. |
| T14 | Hoán đổi thứ tự dòng/cột rồi import, match AssetID/FieldKey/Stage. |
| T15 | Cột mới có preview ánh xạ, xác thực kiểu/đơn vị và lưu definition ổn định. |
| T16 | Xóa nội dung của ô trong phạm vi snapshot tạo đúng xóa theo quy ước. |
| T17 | Bỏ hàng, cột hoặc sheet giữ dữ liệu và hồ sơ tương ứng. |
| T18 | Sai regex, thiếu zero, nhầm type hoặc ID không tồn tại bị chặn và gợi ý chỉ đọc. |
| T19 | Trùng cùng asset/cột/event bị chặn kể cả alias tái diễn. |
| T20 | Validate số, ISO date, bool, enum, min≤max, unit/thứ nguyên, sheet type và FK sai. |
| T21 | Workbook revision cũ gặp thay đổi cạnh tranh trả conflict ba chiều, block commit tới khi xử lý. |
| T22 | Mô phỏng lỗi giữa transaction, revision, DB và bộ nhớ giữ snapshot trước. |
| T23 | Import lại event không nhân đôi, kiểm events cũ còn truy vấn được. |
| T24 | Reload Chrome cùng origin, thử thêm/xóa, mở lại đúng dữ liệu, dừng nếu quota hoặc sync lỗi. |
| T25 | Export và validate khi chỉ nạp một Zone, assets ngoài registry bị báo thật, không nạp thêm model. |
| T26 | Highlight, Tách, Mặt cắt, Cô lập, X-ray, định vị, tìm/chọn 01–06 qua camera và cây. |
| T27 | So GUID, SHA-256 mesh, transform matrix và baseline, giữ SO 201 và Visual/Detailed. |
| T28 | Mở các Scene ngoài phạm vi, kiểm route TrainSplineMover, streaming và menu Web/VR. |
| T29 | Full workload đo nội dung thực tế trong Chrome, theo dõi bộ nhớ/thời gian/treo, test nhập hủy và quota. |
| T30 | Chuyên gia thử workbook thật desktop Excel, validation, freeze, navigation, filter, copy/fill, rename và lưu gửi lại. |

Các điểm cần duyệt trước cutover gồm quyền sở hữu và mức chi tiết của tài sản ngoài catalog, cách phân xử giá trị legacy mơ hồ và các định nghĩa/đơn vị chưa đủ căn cứ. Phê duyệt này tiếp nối cấu trúc workbook đã chốt.
