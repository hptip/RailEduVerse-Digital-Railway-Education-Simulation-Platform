# UTTVR BIM Workbench V3.0 · Kiểm định P7

P0 và P1 đã kiểm chứng nền tảng dữ liệu. P2–P6 đã có chức năng chạy trong Viewer và được kiểm tra theo phạm vi từng phase. Bản Web V3 qua smoke test Chrome ngày 29/11/2026. Quest và hosting production chưa kiểm thử.

## Kết quả

| Hạng mục | Kết quả |
| --- | --- |
| Baseline | 47.766 cấu kiện lá gồm 33.066 ray, 14.504 hạ tầng và 196 cầu. Có sáu đoạn logic, 17 Zone và 86 gói Detailed. SHA-256 khớp trước và sau trên 984 dependency trong phạm vi, gồm Scene và hình học canonical. |
| Pilot | 18 cấu kiện đại diện, ba cấu kiện mỗi đoạn. SQLite lưu và truy vấn được 108 bản ghi giai đoạn. |
| Hồ sơ đào tạo | 900 hồ sơ gồm 150 mỗi đoạn, bao phủ 37 TypeKey. Đã đóng, mở lại và truy vấn 5.400 bản ghi giai đoạn có trường theo ngữ cảnh. Dây tiếp xúc, dây chịu lực, dây treo và kẹp dây được phân loại riêng. |
| Migration | Revision 1 chạy lại hai lần trên SQLite thử nghiệm với cùng ID và số hàng. Batch có khóa trùng rollback cả bảng mới lẫn dữ liệu. Bản ghi vận hành đối chứng được giữ nguyên. |
| Excel | Đã nhập thực tế trên SQLite thử nghiệm và kiểm tra round-trip XLSX của ray và hạ tầng. Nhãn cũ được giữ. Alias `v3:` chuẩn hóa kích thước về `ModelLength`, `ModelWidth`, `ModelHeight` với đơn vị m. Alias xung đột và đơn vị sai bị từ chối. |
| Phạm vi kiểm thử | Unity đã biên dịch và chạy kiểm thử bằng catalog thật cùng SQLite/XLSX cô lập. Chưa chạy thao tác Viewer thủ công, chưa xác nhận IndexedDB của V3 trên Web và chưa thử Quest. |

SHA-256 tổng hợp của danh sách baseline theo định dạng Base64 `lrsm+zhZKdcO9R3UOGpXbfNhk5jF7y5Z6ODSpTODwos=`.

## Tệp triển khai

| Tệp | Thay đổi |
| --- | --- |
| `BimV3Profiles.cs`, `link.xml` | Repository dùng `namespace + AssetID`, template theo loại và giai đoạn, cờ độ phủ độc lập, migration và bảo toàn các lớp ánh xạ SQLite. |
| `RailwayBimLogicalLayout.cs` | Chuẩn hóa nhóm dây và cấu kiện liên kết OCL từ mã cấu kiện. |
| `RailwayBimController.cs`, `RailwayBimTree.cs`, `RailwayBimExplorer.cs`, `RailwayBimDashboard.cs` | Kết nối repository với Viewer, đếm hồ sơ đã lưu và hiển thị rõ nguồn đào tạo. |
| `BridgeInfrastructureStore.cs` | Đọc độ phủ hồ sơ đã lưu từ store cầu và hạ tầng. |
| `RailwayBimWorkbook.cs`, `RailwayInfrastructureWorkbook.cs` | Hỗ trợ alias `v3:` có kiểm tra kiểu, đơn vị và xung đột. |

Bộ hồ sơ được cài vào các bảng `BimV3TrainingProfile` và `BimV3TrainingStage` trong SQLite ray khi Viewer V3 khởi tạo. Các bảng này dùng riêng cho dữ liệu đào tạo của ba miền. Lượt kiểm thử dùng bản SQLite riêng. Kích thước mẫu có nguồn từ dữ liệu hình học. Vật liệu, chứng chỉ và kết quả kiểm định cần đối chiếu tài liệu nguồn khi có.

## Tiến độ và nghiệm thu P2–P7

| Phase | Đã triển khai và kiểm chứng | Việc còn cần xác minh |
| --- | --- | --- |
| P2 · Nghiệp vụ | Biểu mẫu Inspection, Defect, WorkOrder, Maintenance, Replacement, Document, TechnicalProfile và StageRecord dùng chung AssetKey. Quy trình dữ liệu trên cả sáu đoạn đã kiểm tra history, nháp, chuyển trạng thái, đóng với phiếu kiểm tra lại, mở lại, tải SQLite và nhập nháp từ XLSX. Kiểm tra thật qua nút UI tạo, xác nhận hai revision và lưu khiếm khuyết liên kết. | Tệp đính kèm hiện là liên kết HTTPS và metadata dung lượng khai báo. Kiểm tra trực quan khi đổi tài sản lúc còn sửa biểu mẫu chưa có bằng chứng riêng. |
| P3 · Giao diện | Giữ bố cục A với ba tab, thêm Tổng quan, Công việc, đường dẫn có thể chọn, công cụ tài sản và điều chỉnh độ rộng. Bộ đo Editor xác nhận chín nút điều hướng chính ở 1920×1080, 1600×900, 1280×720, 1024×768 và 800×600. KB10 sử dụng KPI quá hạn có một tài sản thật. Tìm kiếm có chuẩn hóa dấu tiếng Việt và ưu tiên AssetID. | Đo trên từng panel phụ và Web tiếp tục ở P7. Ghim và danh sách vừa chọn của cây dùng trong phiên đang mở. |
| P4 · 3D | Kiểm tra phục hồi mesh, collider, material và transform sau Tách, X-ray và Mặt cắt kết hợp. X-ray khôi phục material trên sáu đoạn. Góc nhìn lưu và mở lại bằng nút; mở xuyên Zone dùng chờ hoàn tất tải. Số đo loại trừ độ dịch Tách. Bề mặt dùng collider proxy có nhãn rõ trong kết quả đo. | Chưa định lượng aliasing, nhiễu và memory leak qua nhiều vòng lặp. Cần mở góc nhìn xuyên Zone trong bài kiểm tra riêng. Với phạm vi chưa có đủ Detailed, UI thông báo cô lập theo hình học đang tải. |
| P5 · Hướng dẫn | KB01–KB10 hoàn tất bằng nút và biểu mẫu trong Editor Play Mode, 43 bước tổng cộng. KB09 đọc, sửa, xem trước, nhập và mở lịch sử bằng XLSX thật. KB10 lọc KPI, định vị và xuất báo cáo. Reset tạo workspace mới, bản ghi chính thức và lượt trước được giữ. | Kịch bản demo dưới đây chưa đo thời lượng trình diễn thực tế. |
| P6 · Offline/Online | SQLite nghiệp vụ, outbox chung giao dịch, và bộ giải quyết theo trường đã chạy qua Unity. Flask chạy HTTP loopback với bearer token thiếu/hết hạn, quyền project và cấu kiện, retry idempotent, delta, xung đột hai tài khoản và route Classroom hiện có. | Chưa kiểm thử nhiều tab cùng ghi IndexedDB, quota hoặc triển khai hosting thật. Giao diện cũ lưu theo cơ chế hiện có. Đồng bộ áp dụng cho hồ sơ tạo qua biểu mẫu V3. |
| P7 · Hồi quy | SHA-256 khớp đủ 984 tệp baseline. Editor chọn cấu kiện qua sáu đoạn và tải thực tế. Thời gian từ yêu cầu tới khi cấu kiện có thể chọn trong phiên thử khoảng 40–2.202 ms. Chrome chạy luồng Login offline → Campus → BIM, lọc đúng AssetID, mở Tổng quan, lưu bản nháp, tải lại, xuất Excel và bật/tắt X-ray. | Hồi quy đủ chức năng ngoài Viewer, hiệu năng trước/sau tương đương và Quest vẫn chưa xác minh. |

Mẫu Editor cô lập với 100 cập nhật ở 800×600 ghi median 2,81 ms, P95 3,30 ms và P99 3,52 ms. Mẫu này dùng để ghi nhận cùng lần chạy, chưa so sánh với baseline và chưa đại diện Web hay Quest.

### Build Web V3

Unity 6000.3.0f1 báo build thành công với profile `UTTVR Web`, 24 Scene được bật gồm 17 Zone. Báo cáo có 0 lỗi, 1.063 cảnh báo và 1.046.042.416 byte. Một số cảnh báo liên quan TMP fallback, XRDeviceSimulator đã lỗi thời, script bị thiếu trên Decal Projector của UTTCampus và kích thước tam giác collider. Bản V3 xuất riêng tại `Builds/UTTVR_BIM_V3_Production_Web`.

Chrome 1280×720 với hồ sơ thử nghiệm riêng hiển thị 47.766 cấu kiện và 900 hồ sơ đào tạo. Chọn đúng `Z021-TL-S001-B001-C001` trong cây, mở Vòng đời và lưu bản nháp phiên bản 1. Cùng bản nháp xuất hiện trong Công việc sau reload và trong tệp XLSX đã kiểm tra. Log xác nhận X-ray bật rồi tắt. Thời gian xử lý chọn AssetID được log là 30,2 ms. Log của lượt smoke đầu chưa ghi runtime exception. Mẫu 89 khoảng `requestAnimationFrame` ghi median 8,3 ms, P95 8,4 ms và P99 8,5 ms. Đây là nhịp gọi lại của Chrome headless tại góc thử. Số đo CPU/GPU của Unity và so sánh với bản cũ vẫn chưa có.

Từ menu F1, Chrome mở được Classroom, Showroom và YenTuHaLongXanh. Kiểm tra trực quan thấy lớp học, sa bàn và khoang tàu. Console của tuyến ghi `[RailwayStreaming] Loaded` sau khi vào Scene. Bài smoke này chưa kiểm tra hết bài giảng, chatbot, tương tác Showroom hoặc chạy tàu toàn tuyến.

Chạy từ thư mục project:

```powershell
node .\Documentation\PlatformCompatibility\WebTests\serve.mjs .\Builds\UTTVR_BIM_V3_Production_Web 8827
```

Mở [bản offline trên máy cục bộ](http://127.0.0.1:8827/?offline=1). Thử chế độ online qua cùng địa chỉ khi backend Flask đang chạy và tài khoản đã được cấp quyền BIM theo MasterPlan.

### Tệp triển khai P2–P6

- Nghiệp vụ và persistence trong `BimV3Operations.cs`, `BimV3WorkbenchPanel.cs`, `RailwayBimWorkbook.cs`. Quy tắc trường kỹ thuật trong `BimV3Profiles.cs` và các store hiện có.
- Viewer trong `RailwayBimDashboard.cs`, `RailwayBimExplorer.cs`, `RailwayBimTree.cs`. Góc nhìn và 3D trong `BimV3Viewpoints.cs`, `RailwayBimViewModes.cs`, `RailwayBimCamera.cs` và controller hiện có.
- Hướng dẫn dùng `BimV3Guided.cs`. Đồng bộ dùng `BimV3Sync.cs`, `DataBridge.cs`, `Backend/bim_sync.py` và `Backend/server.py`.

### Demo đề xuất

1. Mở Tổng quan để thấy tổng cấu kiện và hồ sơ đào tạo. Chọn đoạn cầu hoặc hầm để lọc cây.
2. Mở Hướng dẫn và chọn KB03. Định vị bộ liên kết ray, xem Thông số, bật X-ray và kiểm tra sáu giai đoạn.
3. Tạo và xác nhận phiếu kiểm tra. Từ phiếu tạo khiếm khuyết, lập công việc và lưu hồ sơ thay thế trong workspace thực hành.
4. Mở Công việc để thấy lịch sử và xuất XLSX. Thoát hướng dẫn để trở về hồ sơ chính thức.
