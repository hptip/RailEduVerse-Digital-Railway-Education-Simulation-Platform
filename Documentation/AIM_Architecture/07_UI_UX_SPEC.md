# Giao diện quản lý dành cho sinh viên

Mở Wireframes/index.html, chọn màn hình trong thanh điều hướng. Hai chế độ hoạt động độc lập. Prototype dùng dữ liệu minh họa trong trình duyệt, các thao tác lưu ở đây chỉ mô phỏng điều hướng. Hai mẫu chi tiết cũ cũng nằm trong Wireframes để đối chiếu cây, drawer và Excel.

## Quy cách bố cục

1920×1080 dùng header 64 px, rail 224, cây 260, bảng linh hoạt, inspector 340. 1366×768 dùng rail 184, cây 216, bảng tối thiểu 480, inspector 288 hoặc drawer nếu thiếu chỗ. Dưới 1100 đưa bộ lọc và inspector vào drawer, cuộn ngang bảng trong viewport; giữ thanh xác nhận. Font tiếng Việt hệ thống 15 px, nhãn 13, tiêu đề 26. Khoảng cách 4/8/12/16/24, dòng 40 px, focus có viền 2 px. Mã kỹ thuật và bảng nguồn đặt trong chi tiết mở rộng.

## Hợp đồng tương tác dùng chung

Mỗi UIxx có component UIxx.title, .scope, .grid, .inspector và .action01… theo thứ tự bảng dưới. Cây dùng AssetKey, lazy trực tiếp theo ParentKey; expand giữ cursor từng cha, Ctrl chọn nhiều, tìm trả đường tổ tiên; chọn node chuyển phạm vi self/descendants bằng điều khiển riêng. Breadcrumb lấy từ registry. Khóa selection gồm AssetKey và ViewSpec; khi đổi phân hệ lưu đường cây, tab, trang, cuộn và trạng thái camera. Định vị chờ binding và zone, hủy khi người dùng chọn tài sản khác.

Grid dùng khóa AssetKey / AssetTypeKey / EventID theo loại dòng. Virtualize hàng theo viewport và 6 hàng đệm; trang 50, sort ổn định bằng khóa duy nhất, resize theo pixel, chọn/ẩn cột bằng FieldKey. Lưu thứ tự, chiều rộng, filter, sort và version cho từng người. Shift chọn dải trong trang; chọn toàn bộ lọc bằng spec + excludedKeys + revision. Cell sửa qua form có validation và so revision. Từ grid có mở hồ sơ và xuất cùng tập kết quả.

Mặc định đọc, hiển thị nguồn bằng nhãn ngắn tại giá trị khi cần: mô hình, số đo, tham khảo, thiết kế mô phỏng, cá thể, kế thừa. Unknown hiện “Chưa có dữ liệu”; không áp dụng ẩn theo ma trận. Loading giữ khung và vô hiệu nút ghi; empty có bỏ lọc; lỗi giữ input và thử lại; thiếu quyền nêu vai trò/phạm vi; dirty có Lưu/Bỏ/Ở lại; thành công hiện số dòng và mã giao dịch. Quay lại bằng Esc phục hồi focus. Inspector và form dùng chung ở mọi độ rộng. UI02 dùng lại các handler 3D hiện hành cho chọn/ẩn/tách/mặt cắt/X-ray và focus. Viewer chỉ đọc.

|ID và màn hình|Đường vào và mục đích|Cột / điều khiển|Nút và đích (file = tải, confirm = xác nhận)|Nguồn/service|Nghiệm thu|
|---|---|---|---|---|---|
|UI01 Cổng vào|Ứng dụng → Chọn công việc|Vai trò / Phạm vi|Khám phá BIM>02 · Quản lý thông tin>03|Quyền đọc dự án|Chọn quản lý khi chưa có AssetKey vẫn vào được|
|UI02 Khám phá BIM|Khám phá → Nhận diện trên mô hình|Mã / Tên / Loại / Vị trí|Mở hồ sơ>06 · Danh mục>04|ModelBinding / AssetQuery|Chọn từ mesh hoặc cây cùng AssetKey, đợi zone sẵn sàng rồi focus|
|UI03 Tổng quan thông tin|Quản lý → Đi tiếp theo phạm vi|Đoạn / Tài sản / Hồ sơ|Tra danh mục>04 · Chọn workbook>21|AssetQuery / Tree|Đếm theo phạm vi kể cả khi chưa chọn cấu kiện|
|UI04 Danh mục tài sản|Tài sản → Tra cứu theo cây|AssetID / Tên / Đoạn / Loại|Mở hồ sơ>06 · Sửa tập chọn>20 · Xuất bảng>21|Assets / Tree|Tìm rồi mở cha và quay lại đúng trang|
|UI05 Thông số kỹ thuật|Tài sản → So sánh thuộc tính|Thuộc tính / Giá trị / Đơn vị / Nguồn|Sửa giá trị>20 · Xem mẫu>07|PropertyValue / GeometryMeasurements|49,39 kg/m hiện theo mẫu, số đo hình học khóa sửa|
|UI06 Hồ sơ tài sản|Tài sản → Xem hồ sơ theo AssetKey|Tên / AssetID / Cấu tạo / Vị trí|Thông số>05 · Vòng đời>08 · Định vị>02 · Giải mã>17|AssetProfile / ModelBinding|Thiếu binding vẫn đọc được hồ sơ, nêu lý do khóa định vị|
|UI07 Mẫu cấu kiện|Tài sản → Quản lý thuộc tính chung|Mẫu / Loại / Thuộc tính / Số cá thể|Xem tác động>20 · Thuộc tính>18|AssetTypes / TypeProperties|Đổi mẫu chỉ ảnh hưởng ô kế thừa|
|UI08 Quy hoạch|Vòng đời → Đọc yêu cầu khai thác|Phạm vi / Mục tiêu / Yêu cầu|Thiết kế>09 · Hồ sơ>06|Lifecycle / PlanningRecords|Hiện chủ sở hữu phạm vi, tránh ghi trùng ở lá|
|UI09 Thiết kế|Vòng đời → Tra phương án và thông số thiết kế|Gói / Thông số thiết kế / Tài liệu|Thi công>10 · Thông số>05|Lifecycle / DesignPackages|Tách trị thiết kế khỏi số đo mô hình|
|UI10 Thi công|Vòng đời → Theo dõi lắp đặt và bàn giao|Gói / Lô / Nghiệm thu / Bàn giao|Vận hành>11 · Hồ sơ>06|Lifecycle / InstallationRecords|Hiện nguồn và trạng thái thiếu minh chứng|
|UI11 Vận hành|Vòng đời → Theo dõi tình trạng khai thác|Tình trạng / Lần kiểm tra / Khuyết tật|Nhật ký kiểm tra>14 · Bảo trì>12|Lifecycle / OperationalRecords|Sự kiện mới được phản ánh sau commit|
|UI12 Bảo trì|Vòng đời → Tra kế hoạch và kết quả|Công việc / Kỳ hạn / Kết quả|Ghi bảo trì>16 · Nâng cấp>13|Maintenance / MaintenancePlans|Hai lần bảo trì của cùng tài sản hiện hai dòng|
|UI13 Nâng cấp|Vòng đời → Xem thay thế và cải tạo|Dự án / Điều kiện / Ngày thay thế|Hồ sơ>06 · Quy hoạch>08|Lifecycle / ReplacementRecords|Rỗng hiển thị chưa có hồ sơ|
|UI14 Nhật ký kiểm tra|Kiểm tra và bảo trì → Tra lịch sử theo thời gian|Ngày / Cấu kiện / Phương pháp / Kết luận|Ghi kết quả>15 · Bảo trì>16 · Xuất nhật ký>21|Inspection / Inspections|Lọc thời gian vẫn giữ nhiều sự kiện trên một AssetID|
|UI15 Kết quả kiểm tra|Kiểm tra và bảo trì → Ghi lần kiểm tra hoặc hiệu chỉnh|Ngày / Phương pháp / Giá trị đo / Kết luận|Lưu kiểm tra>14 · Hủy>14|Inspection / InspectionAmendments|Yêu cầu kế hoạch thuộc tài sản, đơn vị khớp phương pháp|
|UI16 Công việc bảo trì|Kiểm tra và bảo trì → Ghi kết quả công việc|Mã việc / Ngày / Kết quả / Trạng thái|Lưu kết quả>12 · Hủy>12|Maintenance / MaintenanceResults|Chặn hoàn thành lần hai và báo sửa đổi đồng thời|
|UI17 Từ điển và giải mã|Cấu hình dữ liệu → Giải nghĩa mã theo namespace|Thành phần / Token / Diễn giải / Nguồn|Mở hồ sơ>06 · Xuất danh mục>21|DataDictionary / AssetAlias|Mã cũ ra duy nhất một AssetKey, TSW chưa xác minh|
|UI18 Định nghĩa thuộc tính|Cấu hình dữ liệu → Quản lý định nghĩa và đơn vị|Tên Việt / Kiểu / Đơn vị / Trạng thái|Xem phạm vi áp dụng>19 · Xem trước thay đổi>20|PropertyDefinition / PropertyEditPolicy|Đổi nhãn giữ FieldKey, ngừng dùng giữ lịch sử|
|UI19 Ma trận thuộc tính|Cấu hình dữ liệu → Xác định thuộc tính cho từng lớp|Loại / Thuộc tính / Giai đoạn / Yêu cầu|Sửa quy tắc>20 · Xuất ma trận>21|InformationMatrix / ClassPropertyRules|Chọn loại chỉ thấy trường áp dụng, xung đột rule bị chặn|
|UI20 Sửa hàng loạt|Tài sản → Đổi thuộc tính sau preview|Tài sản / Hiện tại / Đề xuất / Revision|So thay đổi>23 · Hủy>04|PropertyValue / DataView|Chọn toàn bộ kết quả có fingerprint và đếm trước khi ghi|
|UI21 Cấu hình xuất Excel|Trao đổi Excel → Chọn dữ liệu và mục đích|Chế độ / Phạm vi / Nhóm / Cột|Tải bản ví dụ>file · Nhập workbook>22|ExcelExport / DataView|Xuất được từ gốc khi không có selection, báo số hàng và số phần|
|UI22 Nhập và ánh xạ|Trao đổi Excel → Ánh xạ cột trước khi ghi|Cột Excel / Thuộc tính / Kiểu / Đơn vị|Xem trước>23 · Hủy>21|ExcelImport / WorkbookBaselineColumns|Cột mới và cột đổi tên cần quyết định riêng|
|UI23 Xem trước thay đổi|Trao đổi Excel → So sánh và chọn dòng|Lúc xuất / Hiện tại / Đề xuất / Kết quả|Giải quyết xung đột>24 · Xác nhận áp dụng>25|ExcelImport / Staging|Ô trống bỏ qua, tổng chọn khớp số ô hợp lệ|
|UI24 Xử lý xung đột|Trao đổi Excel → Chọn giá trị hoặc loại dòng|Thuộc tính / Giá trị hiện hành / Excel / Lỗi|Giữ hiện tại>23 · Chọn đề xuất>23|ExcelImport / Revision|Không cho ép ghi ô sai kiểu, quyền hoặc khóa|
|UI25 Kết quả và hoàn tác|Trao đổi Excel → Kiểm tra biên nhận và phục hồi|Lần nhập / Đã ghi / Bỏ qua / Lỗi|Hoàn tác>confirm · Danh mục>04|ExcelImport / ImportJobs|Hoàn tác kiểm revision mọi dòng trong cùng transaction|

Quyền Select áp dụng mọi trang đọc. Edit theo Responsibilities và WorkScope cho UI15/16/20/23/24, Publisher cho UI17–19 khi thay đổi danh mục. UI21 report yêu cầu quyền đọc, workbook cập nhật yêu cầu quyền sửa tại phạm vi. UI25 chỉ cho hoàn tác lần nhập đủ quyền, đúng actor theo policy hiện hành. Kiểu dữ liệu, ràng buộc và transaction xem 06 và 08. Các nút lưu chỉ điều hướng khi backend trả commit thành công. Trong prototype các hành động chỉ dùng dữ liệu phiên.

## Đặc tả presenter và xử lý tại từng màn

Các trạng thái tải/rỗng/lỗi/dirty/success của khung chung áp dụng cho từng dòng dưới. Khi loader thất bại, nút Thử lại chạy cùng spec và cursor. Nút Hủy trên form dirty hỏi bỏ thay đổi. Ngừng ghi khi scope hoặc người dùng thay đổi.

|Screen|Component chính|Quyền|Hành vi và validation|
|---|---|---|---|
|UI01|Router|Khách đọc|Không route → chọn một trong hai entry; quyền học viên từ session; thiếu DB đưa tới mở lại.|
|UI02|Viewport và cây|Read|Single click mesh → Select(key); Định vị → Focus(binding); Tách chỉ leaf; Section điều chỉnh mặt phẳng; Isolation giữ selection; X-ray khôi phục nguyên trạng; khi zone chưa sẵn sàng hiện trạng thái tải.|
|UI03|Thống kê phạm vi|Read|Con số đếm qua registry, nút tên đoạn đặt scope; nếu chưa có hồ sơ, vẫn mở được bảng rỗng và Excel.|
|UI04|TreeGrid|Read|Mở cha tải một trang con; sort theo tên/ID, chọn tất cả kết quả lập token, thu gọn không mất lựa chọn bảng; 0 hit hiện Bỏ lọc.|
|UI05|PropertyGrid|Read/Operator theo policy|Cột đơn vị lấy từ định nghĩa. Double-click ô editable mở form typed. Ô số đo khóa và tooltip nguồn; lưu Number phải parse văn hóa hiển thị.|
|UI06|AssetCard|Read|Tổng quan/Thông số/Vòng đời đọc cùng AssetKey; tên + code copy được; vị trí không rõ hiện chưa liên kết và khóa định vị.|
|UI07|TypeGrid|Publisher/role được ủy quyền|Chọn mẫu → count assignments và overrides; đổi thuộc tính hiện preview assignee kế thừa; mẫu chưa gán hiện 0.|
|UI08|ScopeProfile|Operator scope|Mục tiêu text, phạm vi FK, thời hạn date; form hiện chủ sở hữu; Lưu thay đổi kế hoạch ghi revision đúng WorkScope.|
|UI09|DesignProfile|Operator scope|Bản vẽ FK Document, thông số Number/unit; Sửa phương án bắt buộc provenance, Khôi phục giá trị theo mẫu cần preview.|
|UI10|InstallationProfile|Operator scope|Lô và gói FK; ngày lắp ≤ ngày bàn giao khi đã có cả hai; chưa có kết quả nghiệm thu hiển thị thiếu hồ sơ.|
|UI11|OperatingState|Read + Operator event|Metric và timestamp từ diễn biến; Ghi kiểm tra mở UI15; chỉnh sửa kết quả mới sinh amendment.|
|UI12|MaintenanceTimeline|Read + Operator event|Ngày kế hoạch và thực hiện độc lập; mở từng WorkID, chưa hoàn tất hiện trạng thái đang thực hiện.|
|UI13|UpgradeRecord|Operator scope|OldAsset FK, ngày dự kiến/hoàn thành, tương thích; bắt buộc record thay thế đúng asset trước chuyển trạng thái.|
|UI14|EventGrid|Read|Bộ lọc ngày bao gồm đầu/cuối theo ngày dự án; sort (date,EventID); chọn dòng mở chi tiết, chỉ hiển thị asset thuộc phạm vi.|
|UI15|InspectionForm|Operator|Method chọn theo class, unit hiển thị theo method; số đo chấp nhận 0/false; Save ghi EventID + audit; thiếu kết quả giữ draft.|
|UI16|MaintenanceForm|Operator|WorkID thuộc asset, ngày hợp lệ, kết quả text; đã hoàn tất khóa gửi lại; lưu xong trở về đúng lịch sử của tài sản.|
|UI17|CodeGrid và Decoder|Read/Publisher|Tab Danh mục tìm theo namespace; tab Bí danh thêm liên kết sau resolve duy nhất; tab Quy tắc hiện prefix/counter; Tra cứu chỉ đọc. Sửa nhãn/ngừng/khôi phục → count distinct → confirm.|
|UI18|DefinitionDrawer|Publisher|Tên bắt buộc, type enum, unit hợp type, options duy nhất. Thêm cấp key sau commit, đổi nhãn giữ key, retire/restore phải xem phạm vi và xác nhận.|
|UI19|MatrixGrid|Publisher|Chọn class và field bằng FK; tri-state bắt buộc/tùy chọn/NA. Preview báo xung đột cùng mức. Publish validate toàn bộ revision.|
|UI20|BulkPreview|Operator scope|Chọn field giao tập applicable; có tùy chọn bỏ qua và đếm assets ngoài applicability; lưu lại snapshot selection; stale đưa về preview, không bỏ input.|
|UI21|ExportWizard|Read/Operator/Publisher theo mode|Đổi scope/type/stage cập nhật estimate. Chọn loại file, chia phần, xác nhận download. Snapshot chỉ cho phần sửa được; hết dung lượng đưa về lựa chọn phạm vi nhỏ.|
|UI22|ImportMapping|Operator/Publisher theo mode|Chọn file → scan an toàn, hiển thị nguồn và version. Với cột lạ chọn Tạo/Ánh xạ/Bỏ qua; đơn vị sai khóa tiếp tục; hủy bỏ staging tạm.|
|UI23|DiffGrid|Operator scope|Tìm AssetID, chọn dòng/vùng hợp lệ; giá trị B,C,I cạnh nhau; Apply ghi nếu token chưa hết hạn; không có thay đổi hiển thị 0 và cho quay lại.|
|UI24|ConflictDrawer|Operator scope|Hiện source sheet/hàng/cột, loại lỗi và hướng sửa. Giữ DB mặc định, dùng Excel chỉ khi type/unit/permission hợp lệ; lỗi cứng phải sửa workbook.|
|UI25|ImportReceipt|Actor được phép hoàn tác|Số đã ghi/bỏ qua/lỗi lấy từ receipt. Undo kiểm revision mới nhất, xác nhận số dòng. Nếu đã sửa sau import hiện danh sách chặn; quay lại đúng scope.|
