# Kiểm toán trải nghiệm BIM và thiết kế nâng cấp UTTVR

**Scene** QuanLyVongDoiTaiSan · **Phiên bản** Unity 6000.3.0f1 · **Ngày khảo sát** 28/11/2026

## 1. Executive Summary

Viewer đã có nền tảng tái sử dụng tốt gồm cây BIM nhiều miền, mô hình Visual và Detailed theo phạm vi, chọn hai chiều, sáu tab giai đoạn, Excel và lưu cục bộ. Kiểm kê xác nhận **47.766 cấu kiện lá** trong sáu đoạn quản lý, gồm 33.066 cấu kiện ray Z021, 14.504 cấu kiện hạ tầng và 196 cấu kiện cầu SO 201. Trình nạp tàu dùng 17 Zone. Hai tập này phục vụ mục đích khác nhau.

Ưu tiên cao nhất là làm rõ **chất lượng và nguồn dữ liệu**, rồi đưa kiểm tra và bảo trì thành quy trình nhiều sự kiện cho cả ray lẫn công trình. Nhãn «Có hồ sơ» hiện gom bản ghi giả lập, hồ sơ đủ trường và mẫu hiển thị vào cùng một chỉ số. Ray có bảng sự kiện và biểu mẫu. Cầu, hầm, điện tiếp xúc và nền đường hiện chủ yếu có ghi chú và trường theo giai đoạn. Mở rộng bảng chữ phẳng sẽ giữ nguyên điểm nghẽn nghiệp vụ.

Phương án đề xuất dùng bố cục hiện tại cho đợt đầu, giữ cây theo công trình và bổ sung góc nhìn theo công việc. Triển khai thử trên một vài cụm thật, có dữ liệu mẫu ghi provenance, trước khi mở rộng danh sách và dashboard. Bản khảo sát dùng Preview Scene đọc trực tiếp, SQLite chế độ ReadOnly và WebGL đã có. Phần chức năng mới và schema dưới đây là thiết kế.

## 2. Hiện trạng Scene

| Bề mặt | Quan sát trực tiếp trong bản lưu |
| --- | --- |
| Hierarchy | 8 root, 192 Transform, 89 MeshRenderer và 47 Collider, tính cả thành phần inactive. Đây là số serialized trước khi Zone và Detailed được nạp. |
| Cảnh quan | Zone_021_Editable, Directional Light, BimSegmentOverview. Hình học chi tiết ray, Visual vùng và model cầu/hạ tầng có các nguồn độc lập. |
| Điều khiển | Main Camera, RailwayLifecycleSystem và SelectionOutlinePool. Camera và selection xử lý ở runtime. |
| Giao diện | RailwayLifecycleDashboard là Canvas Screen Space Overlay. 28 Button, 2 TMP_InputField, 2 ScrollRect, 0 Toggle serialized. Cây, tooltip và một số nút Web được dựng thêm lúc chạy. |
| Input | Một EventSystem có XRUIInputModule. Web dùng presentation riêng để gắn explorer, xử lý viewport và tương tác chuột. Đóng/mở panel và vị trí panel VR đi qua RailwayBimVrPresentation. |
| Font và hình ảnh | 36 TMP_Text tham chiếu BridgeBimVietnameseStatic trong bản lưu. Cây dùng dấu mở nhánh, biểu tượng thư mục và dấu lá sinh từ UI. Highlight dùng nguồn renderer hiện có. |
| Asset nguồn | InfrastructureCatalog.asset và SO201_SevenSpan_Catalog.asset được gắn trực tiếp. Có 86 asset chunk Detailed trong thư mục Resources của InfrastructureProduction. 14.504 occurrence trên loader là manifest không mesh nhúng. LoadChunks lấy mesh từ gói theo domain/chunk, nên 14.504 ô mesh null tại manifest là có chủ đích. |
| Tình trạng component | Kiểm tra root và con của Scene cho 0 Missing Script. 28 Button có 0 persistent callback trong Inspector. Listener được gắn trong Start, nên số này không dùng để kết luận nút hỏng. |

Kiểm tra thêm cho thấy CanvasScaler dùng Scale With Screen Size ở 1.920 × 1.080, Match 0,5. Camera phối cảnh có FOV 55°, near 0,03 m và far 1.600 m trong Scene, sau đó được điều chỉnh theo view. Có 25 material trên MeshRenderer, gồm 22 URP Lit, 2 Railway Vertex Colour Matte và 1 Environment Cluster Fade. Không thấy Sprite gán trên Image hay instance prefab trong Hierarchy bản lưu được kiểm. Các prefab vùng được trình nạp tham chiếu riêng. Cả 86 khóa domain/chunk đều resolve tới asset đúng kiểu InfrastructureDetailChunk.

Các cụm nút serialized gồm thu gọn hai panel, ẩn UI, ba tab, sáu giai đoạn, Hồ sơ/Kiểm tra/Nhật ký, Mới hơn/Cũ hơn, Lưu/Thêm kiểm tra/Thêm bảo trì, Chi tiết/Quay lại/Đặt lại/Cô lập, Nhập/Xuất/Xác nhận Excel và hàng mẫu. Trong Web, các nút được tái gán sang toolbar. Nút Định vị bổ sung lúc chạy nếu thiếu. AssetItemTemplate là hàng tái sử dụng. Tên Inspector cũ như BackLevel là nợ bảo trì và không phải dead UI. Chưa có phép đếm kích hoạt của từng nút ở VR.

## 3. Bản đồ kiến trúc hiện tại

```mermaid
flowchart LR
  U[Người dùng] --> UI[Dashboard và Explorer]
  UI <--> T[Tree View theo AssetID]
  UI <--> C[RailwayBimController]
  C --> V[RailwayBimZoneViewer]
  V --> L[Rail pool hoặc Detailed Loader]
  L --> M[Visual, Detailed, Identity và collider]
  M --> C
  C --> CAT[RailwayBimCatalog và BridgeBimCatalog]
  C --> DB[SQLite ray hoặc BridgeInfrastructureStore]
  UI --> X[Workbook preview và apply]
  X --> DB
  DB --> P[UserData Editor hoặc persistentDataPath và IndexedDB Web]
```

| Trách nhiệm | File và class | Hệ quả thiết kế |
| --- | --- | --- |
| Định danh, cây, chọn nhóm và hồ sơ mẫu | RailwayBimTree, RailwayBimLogicalLayout, RailwayBimSampleProfiles, RailwayBimStandardProfiles | AssetID lá là điểm nối. Node nhóm là phạm vi tổng hợp, một tài sản có thể thuộc một công trình và được liên kết từ danh sách việc. |
| UI và trạng thái | RailwayBimDashboard, RailwayBimExplorer, RailwayBimVrPresentation | Giữ bộ điều khiển và UI Unity hiện tại. Đối chiếu Web và XR riêng vì đường dựng UI khác nhau. |
| Scene, model và picking | RailwayBimController, RailwayBimZoneViewer, BimAssetProxy, InfrastructureDetailedLoader, BridgeBimAdapter, BridgeBimIdentity | Ray dùng pool và catalog SQLite, công trình dùng manifest và resource chunk. Tài sản hạ tầng ghép với GlobalId catalog, IFC GlobalId nguồn dùng cho truy xuất. |
| Hình học hiển thị | RailwayBimViewModes, RailwayBimOutline, RailwayBimMeshSection, RailwayAdaptiveClipping, RailwayBimInteriorVisibility, RailwayBimQuantities | Tách, X-ray, mặt cắt và culling tác động lên bản hiển thị trong phiên. Kích thước lấy nguồn canonical. |
| Hồ sơ ray | RailwayBimStore, RailwayBimStages, RailwayBimScenario | Seed tại Assets/StreamingAssets/RailwayLifecycle/Initial.db. Editor dùng UserData/QuanLyVongDoiTaiSan.db. Startup copy/deserialize và migration sinh sáu giai đoạn. |
| Hồ sơ cầu/hạ tầng | BridgeInfrastructureStore, BridgeBimCatalog, RailwayInfrastructureWorkbook | Catalog lưu facts và nguồn hình học. SQLite riêng lưu BridgeNotes, BridgeParameters, BridgeStages, BridgeStageFields theo GlobalId. |
| Excel và lưu Web | RailwayBimWorkbook, RailwayInfrastructureWorkbook, UttBrowserWorkbook, UttWebLinker | Ray có preview, validate rồi apply. Hạ tầng nhập theo AssetID đang chọn. Web dùng file picker JS, SQLite VFS và IndexedDB theo origin. |

Tên các class ở trên tra trong Assets/ProjectLopHoc/Scripts/Lifecycle, Assets/ExternalBIM/BridgeDemo và Assets/ExternalBIM/InfrastructureG2Pilot. [Báo cáo Viewer V2](InfrastructureDesign/Evidence/BIM_Viewer_V2_Report.md) · [Kiểm thử lưu Web của Production](InfrastructureDesign/Evidence/Production/Web_Test_Report.md).

## 4. Inventory chức năng và mức xác minh

| Hạng mục | Trạng thái | Bằng chứng hoặc giới hạn |
| --- | --- | --- |
| Nhánh công trình, chọn lá, highlight | Hoạt động trong các phạm vi đã thử | Bản Web hiện có và log BIM V2 ghi node SO 201, nền đường, Z021, chọn bằng model và từ cây. Tập thử không bao phủ toàn bộ danh mục. |
| Tìm và lọc | Hoạt động, còn khó cho người mới | Tên, ID, loại và chuỗi nguồn có thể tìm. 3 trạng thái Tất cả/Có hồ sơ/Chưa có hồ sơ. Truy vấn tìm kiếm đang so chuỗi không phân biệt hoa thường, chưa có xếp hạng gần đúng hay lọc điều kiện kỹ thuật. |
| Định vị | Đã xác minh ở thao tác gần đây | Nút một lần gọi FocusSelected, lần thứ hai giữ góc đã định vị. Có hotkey F trong điều kiện không nhập văn bản hoặc mở menu. |
| Tách | Đã xác minh lá và chặn nhóm | Web tách rồi trả về C024. Phiên mới vô hiệu hóa khi chọn nhóm. Lá chỉ có một renderer được dịch trình bày, vì vậy nhãn Tách dễ gây kỳ vọng về bóc cụm. |
| Mặt cắt, cô lập, X-ray | Đã thử Web ở một số cấp và kết hợp | Có khôi phục trạng thái. Phạm vi rộng có thể dùng batch chứa đối tượng lân cận. Chưa có thanh điều khiển độ cắt, hướng hoặc độ xuyên. |
| Sáu giai đoạn và thao tác hồ sơ ray | Có chức năng và có dữ liệu cục bộ | Đã thấy DB đủ sáu giai đoạn ở Editor. Rail có bản ghi kiểm tra, bảo trì, lịch sử phân trang 50. Giá trị mô phỏng và dữ liệu bổ sung dễ bị đọc cùng một mức. |
| Sáu giai đoạn cầu/hạ tầng | Có giao diện hồ sơ, thiếu quy trình sự kiện | RenderBridge ẩn hai nút Thêm và hàng Hồ sơ/Kiểm tra/Nhật ký của ray. Duy trì mẫu và trường chỉnh sửa chung. Hạ tầng có thể hiển thị nội dung fallback dù chưa có bản ghi đã lưu. |
| Excel | Đã kiểm trước đây, cần test lại khi thay schema | Bản thử V2 xuất, nhập, reload và mở giá trị trong profile thử. Chưa thực hiện ghi mới trong đợt đọc này. Tên cột đổi có thể được coi là trường mới nếu ngữ nghĩa khóa khác. |
| Đo lường | Có một phần | Viewer tính diện tích và thể tích có điều kiện từ một mesh thật. Chưa thấy dụng cụ đo hai điểm, không suy khối lượng từ vật liệu mặc định. |
| Dashboard vận hành, công việc, tài liệu, ảnh hiện trạng | Chưa có nghiệp vụ đầy đủ | Đếm cây có sẵn. Chưa có queue công việc, nhật ký khiếm khuyết có ID và vòng đời, quản lý tài liệu đã xác minh hay báo cáo xuyên công trình. |
| Nút mang tính bảo trì | Rà soát theo từng platform | Giữ template, pool và điều khiển VR. Tên cũ, nhánh render desktop/VR và Web nên có bản đồ kiểm thử trước khi gộp. |

## 5. UX/UI và điểm ma sát

- Người mới thấy tên tuyến, cây và 3 tab ngay. Một node thư mục vừa mở nhánh vừa chọn phạm vi. Mở vài nhóm để đối chiếu có thể đổi công trình đang xem và dỡ tải mô hình. Tách nút chevron khỏi click tên, giữ một lựa chọn chính và hiện breadcrumb.
- Dòng «Có hồ sơ» trộn dữ liệu từng lưu với hồ sơ mẫu. Người dùng dễ đọc chỉ số như số hồ sơ nghiệp vụ đã xác minh. Dùng hai nhãn độc lập «Có mẫu» và «Đủ hồ sơ», thêm tooltip tiêu chí và provenance.
- Toolbar gọn nhưng các nút nhóm/chi tiết có điều kiện ngữ cảnh. Hiện lý do Tách bị khóa ngay cạnh hoặc qua tooltip. Tô rõ phạm vi «Cấu kiện», «Cụm» hay «Visual đại diện đang tải», thêm lệnh xóa hiệu ứng có ngữ cảnh.
- Định vị là thao tác một lần. Giữ nó trung tính, ghi phản hồi ngắn cho trường hợp dữ liệu hình học đang tải. Cô lập và X-ray là trạng thái kéo dài, cần phản hồi active và số đối tượng chịu tác động.
- Panel Web cố định 38% chiều rộng, camera chiếm phần còn lại. Chiều rộng khả dụng giảm từ khoảng 486 px ở 1.280 px xuống khoảng 304 px ở 800 px. Hàng đậm thụt nhiều cấp, nút công cụ và bảng tên/giá trị tranh nhau chỗ. Đặt vùng đọc tối thiểu, cho phép đóng ngăn và đưa công cụ phụ vào menu trên cửa sổ hẹp.
- Kiểm tra thường đi từ tìm ID → chọn → Vòng đời → giai đoạn 4 → Kiểm tra, thêm bước mở nhánh nếu không dùng tìm. Bảo trì tương tự ở giai đoạn 5. Một chỉ báo «Kiểm tra sắp đến» có thể nhảy thẳng đến danh sách việc và giữ context.
- Hiện không lưu lịch sử góc nhìn hoặc lệnh quay lại ở cấp nhiệm vụ. Tìm tạm có thể bị dọn khi đổi lựa chọn. Ghim lại node gần nhất, lưu zoom và query theo công trình trong phiên trước khi cân nhắc lưu lâu dài.
- Chuẩn hóa trạng thái trống thành «Chưa có bản ghi», «Chỉ có dữ liệu mẫu», «Đang tải chi tiết», «Không đọc được dữ liệu» và «Không áp dụng». Tách lỗi Excel theo dòng/sheet với nút sao chép lỗi thay cho thông báo chung.

Các ảnh kiểm trực tiếp cho thấy tên gốc C024 xuống dòng và lặp với tham chiếu model, lý trình lộ nhiều chữ số float, nút «Xác nhận nhập» chiếm chỗ khi chưa có preview, và footer vẫn nhắc chọn tài sản dù C024 đã chọn. Ở 800 × 600 chữ và vùng bấm co đáng kể. Hồ sơ Quy hoạch có cả «Trạng thái hồ sơ» lẫn «Trạng thái phê duyệt» cùng hiện «Đã phê duyệt», cần làm rõ hai trạng thái. [Danh sách 1.280 × 720](BIM_Experience_Audit_Images/01_Web_1280_DanhSach.png), [Thông số C024](BIM_Experience_Audit_Images/03_Web_ThongSo.png), [Vòng đời 1.280 × 720](BIM_Experience_Audit_Images/04_Web_VongDoi.png), [1.024 × 768](BIM_Experience_Audit_Images/05_Web_1024_VongDoi.png), [800 × 600](BIM_Experience_Audit_Images/06_Web_800_VongDoi.png).

## 6. BIM Tree và phân cấp đề xuất

Cây hiện có tuyến → sáu đoạn logic. Nhánh ray nối đường TR/TL → Segment → Block → Component theo ParentAssetID. Nhánh G2 nối công trình → domain → loại → cụm → lá. Cầu đi qua nhóm Khu vực cầu và nhánh Cầu SO 201 rồi loại/cụm/lá. Đây là nơi có thể rút gọn hai tầng mang nghĩa gần nhau. Forest_02 và Forest_01 trải trên nhiều Zone nhưng đã có một thực thể mỗi hầm. Zone_017 chứa cả OCL thường và OCL cầu. ForInfrastructure gán khóa G2-OCL-Bridge về đúng đoạn cầu.

| Phương án | Cây chính | Ưu điểm | Đánh đổi |
| --- | --- | --- | --- |
| 1 · Theo công trình | Tuyến → Nền, Hầm 02, Hầm 01, OCL ngoài trời, Cầu SO 201, Ray Z021 → hệ/cụm → lá | Sát model, vị trí và quyền sở hữu. Dễ giải thích một cầu và hai hầm. Tái dùng LogicalLayout. | Tìm loại chung qua nhiều công trình cần bộ lọc. |
| 2 · Theo hệ thống và công việc | Tuyến → Ray, Cầu, Hầm, Điện, Nền → loại → công trình/cụm → lá. Chế độ công việc dùng nhóm sắp đến hạn. | Thuận kiểm tra đồng loại xuyên công trình, phù hợp tổ bảo trì chuyên trách. | Dễ nhập nhằng phạm vi vòng kiểm tra và nguồn Zone. Cần index và điều hướng chéo. |

Chọn phương án 1 làm mặc định và thêm phương án 2 dưới dạng bộ lọc hoặc danh sách nhiệm vụ. Cả hai dùng một AssetID, một nguồn hồ sơ, một binding hình học. Giữ ownership BIM tách khỏi runtime Zone. Phần OCL chạy tàu mới và đồi nền mới là lớp Visual. Kiểm kê hiện tại chưa có lá tương ứng trong catalog quản lý, nên không cộng vào chỉ số BIM.

| Nâng cấp cây | Có thể tái sử dụng | Phần cần bổ sung |
| --- | --- | --- |
| Icon từng công trình, đếm node, breadcrumb | Type, Label, LeafCount, ProfileCount và Location | Bộ icon kỹ thuật, tooltip thống nhất, breadcrumb có thể bấm. |
| Tìm tên và AssetID | SearchText, ID lookup, ô TMP | Xếp hạng ID chính xác trước, tìm không dấu, phản hồi số kết quả và trạng thái chưa tìm thấy. |
| Lọc hồ sơ và tình trạng | ProfileType, cache tình trạng ray | Predicate theo nguồn dữ liệu và định nghĩa đếm riêng. Kết hợp cảnh báo đến hạn thay cho dồn mọi trạng thái vào một nút. |
| Mở/thu nhanh, định vị node | expanded set, Reveal và pool | Mở đến cấp có ích, giữ nhánh đang xem, nút quay về lựa chọn. |
| Menu nhanh và ghim | AssetID, callback chọn và định vị | Context menu có lệnh phù hợp cấp, ghim cục bộ có thể xóa, kiểm bàn phím và XR. |
| Virtualization/lazy loading | Bind lại hàng trong ScrollRect, Detailed theo chunk | Duy trì pool. Chỉ tạo proxy khi cần, làm cache kết quả lọc, hủy yêu cầu tải cũ khi đổi node liên tục. |

Cần sửa bộ phân loại theo slot. Registry có 140 đoạn Contact và 140 Messenger, nhưng parser hiện lấy hậu tố cuối và kiểm «Wire/Cable», nên «Contact» và «Messenger» có thể rơi vào «Xà và phụ kiện». Phân loại nên dựa vào mã part từ generator hoặc mapping tường minh. Kiểm trước các nhóm cửa, gối, đèn, vách và vòng hầm có nguồn tương ứng.

## 7. Chất lượng và phân bổ dữ liệu

| Đoạn | Zone BIM | Lá | Mẫu đích danh/chọn theo loại | Nền dữ liệu được xác minh |
| --- | --- | ---: | ---: | --- |
| Nền đường | 011 | 856 | 150 | Catalog và manifest, gói Detailed, mẫu hiển thị. |
| Forest_02 | 012–013 | 5.756 | 150 | Catalog nhiều domain, một thực thể hầm. |
| Forest_01 | 014–015 | 5.698 | 150 | Catalog nhiều domain, một thực thể hầm. |
| OCL ngoài trời | 016–017 | 1.048 | 150 | Catalog G2 phạm vi đã đăng ký. |
| Khu cầu SO 201 | 017–018 | 1.342 | 150 | 1.146 G2 OCL và 196 cấu kiện cầu đang dùng. |
| Ray Z021 | 021 | 33.066 | 150 | SQLite có dữ liệu giả lập và bản ghi bổ sung, 368 node phân đoạn và block ngoài số lá. |
| **Tổng** | | **47.766** | **900** | 150/đoạn là số lá nhận template hiển thị, có thể giao với hồ sơ đã lưu. |

- Seed ray có 33.434 thực thể SQLite, 167.170 thuộc tính, 33.434 kiểm tra, 11.144 bảo trì và 33.434 sự kiện DemoSeed. Chưa có hai bảng giai đoạn trong file Initial.db. DB Editor sau migration có 200.604 stage rows và 1.504.530 field rows. 33.066 lá đều đạt ngưỡng thuật toán ≥2 thông số và có trường ở cả sáu giai đoạn.
- DB Editor có 33.437 kiểm tra, 11.147 bảo trì và 78.030 sự kiện. Có 3 sự kiện Inspection, 3 Maintenance, 7 Lifecycle, 1 Name và 1 Technical ngoài các nhóm DemoSeed hoặc Import. Đây là dấu vết thao tác, chưa xác định người nhập thực tế. Lịch sử Import cũng gồm các lượt ghi lại dữ liệu đã có. Số sự kiện không quy ra số hồ sơ có chứng cứ.
- Kiểm đếm trên ray cho 0 ID trùng, 0 cha bị thiếu và 0 ModelReference rỗng. Catalog G2 và SO 201 không giao AssetID. Phép kiểm ModelReference chỉ kiểm khóa tồn tại, chưa raycast 47.766 lá.
- DB cầu cục bộ đọc được có 0 bản ghi bổ sung. Không thấy DB hạ tầng trong persistentDataPath của Editor đang kiểm. IndexedDB hồ sơ người dùng Web nằm theo origin và không được tính là rỗng từ kết quả Editor này.
- Phân tầng đề nghị gồm định danh, thông tin cơ bản có nguồn, thông số đủ trường, vòng đời đủ giai đoạn, sự kiện có chứng cứ và bổ sung của người dùng. Các tầng nên đếm bằng cờ riêng. Nguồn mô phỏng đủ trường vẫn phải hiện là mô phỏng. Bản mẫu render tự động không được tính như hồ sơ đã duyệt.
- Mục tiêu 100–200/đoạn đã đạt ở mức **150 mẫu giao diện**. Chưa đủ chứng cứ đạt 100–200 hồ sơ đã lưu và có sự kiện nghiệp vụ trên mỗi đoạn. Nên chọn 12–24 tài sản thí điểm, rồi mở lên 100–150 mỗi đoạn theo lớp cấu kiện, vị trí tiếp giáp và công việc thực sự.

## 8. Thông số và template nghiệp vụ

Tách mẫu kiểu cấu kiện khỏi bản ghi từng occurrence. Mã trường ổn định dùng cho SQLite và Excel. Nhãn tiếng Việt có thể sửa độc lập. Cột kỹ thuật hiện lưu Value dạng text cùng DataType và Unit. Các chiều dài hình học đang dùng m, còn trường VerificationParameter trong DB Editor xuất hiện với mm. Lý trình hiện hiển thị cả đuôi float. Đề nghị lưu số gốc, hiển thị «Km 5+300,001», và chỉ đổi đơn vị khi xuất/nhập có quy ước tường minh.

| Nhóm | Trường ưu tiên | Nguồn và quy tắc |
| --- | --- | --- |
| Nhận dạng và phân loại | AssetID, nhãn, TypeKey, GlobalId nguồn nếu có, ModelReference | Khóa chỉ đọc. Nhãn có thể sửa. Alias cũ dùng tìm kiếm và đối chiếu Excel. |
| Vị trí và lắp ráp | Công trình, đường ray, lý trình đầu/cuối m, bên, nhịp/vòng/nhóm cha, tọa độ và hệ tham chiếu | Chainage tách số và tên hiển thị. Unity world không tự suy thành tọa độ khảo sát. Hiện mô hình và dữ liệu nhập riêng nếu khác nhau. |
| Hình học và khối lượng | Chiều dài, rộng, cao, diện tích m², thể tích m³, khối lượng kg | Từ canonical mesh khi xác minh được mesh và hệ đơn vị. Bounds ghi «kích thước bao». Mesh hở hiện «không xác định» cho thể tích. Khối lượng chỉ khi có nguồn vật liệu và mật độ phù hợp. |
| Vật liệu, đặc tính | MaterialCode, quy cách, lô, đơn vị, giá trị thiết kế và giá trị quan sát | Nhóm trường theo loại, chỉ bắt buộc trường phù hợp. Vật liệu shader không tự coi là đặc tính vật lý. |
| Quản lý và tài liệu | Đơn vị, độ quan trọng, trạng thái hồ sơ, liên kết tài liệu, nơi cấp, ngày, revision | Có provenance, phiên bản, quyền sửa. Trạng thái kỹ thuật lấy lần kiểm tra đủ điều kiện gần nhất. |

Tham khảo mô hình IfcRailwayPart và quan hệ whole–part của IfcRelAggregates cho cây. Dùng tư duy Property Set cho các nhóm thuộc tính và Quantity Set riêng cho đại lượng đo. Đây là ánh xạ khái niệm cho UI và schema nội bộ. Tên trường UTTVR không tự nhận là Property Set chuẩn IFC. [IfcRailwayPart](https://ifc43-docs.standards.buildingsmart.org/IFC/RELEASE/IFC4x3/HTML/lexical/IfcRailwayPart.htm) · [IfcRelAggregates](https://ifc43-docs.standards.buildingsmart.org/IFC/RELEASE/IFC4x3/HTML/lexical/IfcRelAggregates.htm) · [IfcPropertySet](https://ifc43-docs.standards.buildingsmart.org/IFC/RELEASE/IFC4x3/HTML/lexical/IfcPropertySet.htm) · [IfcElementQuantity](https://ifc43-docs.standards.buildingsmart.org/IFC/RELEASE/IFC4x3/HTML/lexical/IfcElementQuantity.htm).

## 9. Thiết kế nâng cấp sáu giai đoạn

Ray đang có 47 trường template chung chia 8/8/8/7/7/9 theo thứ tự giai đoạn. Một số giá trị demo mang ngôn ngữ như «Đã phê duyệt» hoặc «Đạt». Đề nghị hiển thị nguồn một lần ở đầu hồ sơ, dùng nhãn «Mẫu đào tạo» và cho nguồn chứng cứ ở từng nhóm có thay đổi. Giá trị đã có trong dữ liệu giữ được truy xuất khi đổi cách trình bày. Kết quả đánh giá kỹ thuật chỉ được nhập kèm người chịu trách nhiệm và chứng cứ phù hợp.

| Giai đoạn | Mục đích và trường chủ chốt | Trạng thái, sự kiện, tài liệu và thao tác |
| --- | --- | --- |
| 1. Quy hoạch | Phạm vi, AssetID, chainage m, đơn vị phụ trách, mức quan trọng enum, ngân sách dự kiến theo mã tiền, ngày mục tiêu | Nháp → Đề xuất → Xác nhận phạm vi. Sự kiện tạo và đổi phạm vi. Liên kết kế hoạch và quyết định, xem phạm vi trên model. |
| 2. Thiết kế | DesignRef, revision, giá trị thiết kế có đơn vị theo template, ngày bản vẽ, đơn vị thiết kế | Nháp → Đang soát → Phát hành. Sự kiện đổi revision. Gắn bản vẽ hoặc IFC tham chiếu, đối chiếu thông số đo từ model. |
| 3. Thi công | Gói thầu, lô, mã biên bản, ngày lắp, phép đo hoàn công số và đơn vị, tài liệu | Chưa lắp → Đã lắp → Có hồ sơ bàn giao. Sự kiện lắp, đối chiếu, bàn giao. «Có biên bản» được xác nhận bằng nguồn. |
| 4. Vận hành | Ngày đưa vào dùng, trạng thái enum, tình trạng gần nhất, độ quan trọng, đơn vị, các phép quan sát và lịch kiểm tra | Nhiều lần kiểm tra và khiếm khuyết. Tạo kiểm tra, ghi ảnh, cập nhật đánh giá, chuyển thành công việc. Lịch kiểm tra có ngày hạn và căn cứ. |
| 5. Bảo trì | Công việc, mức ưu tiên, dự trù/thực tế tách riêng, vật tư, người phụ trách, hạn và ngày xong | Dự kiến → Được giao → Đang làm → Chờ xác nhận → Đóng. Sự kiện mở, thực hiện, sửa, xác nhận, mở lại. Nhật ký ảnh, biên bản và số đo sau xử lý. |
| 6. Nâng cấp | Lý do, phạm vi, mã hồ sơ, ngày dự kiến/thực tế, chi phí, tham chiếu AssetID thay thế | Đề nghị → Lập kế hoạch → Đã thực hiện → Đóng. Sự kiện thay thế và nghiệm thu có nguồn. Giữ bản ghi cũ và quan hệ thay thế, đối chiếu trước/sau. |

### Đặc thù theo loại có trong catalog

Các cột là dữ liệu cần thiết kế hoặc quan sát tại từng giai đoạn. Mọi giá trị thực tế phải đến từ hồ sơ, mô hình đủ điều kiện hoặc quan sát có lưu nguồn. Nhóm dùng chung ở trên cung cấp hành động, trạng thái, đơn vị phụ trách và tài liệu, còn bảng này quy định trường chuyên biệt.

| Loại | Quy hoạch | Thiết kế | Thi công | Vận hành | Bảo trì | Nâng cấp |
| --- | --- | --- | --- | --- | --- | --- |
| Thanh ray | Đường, phạm vi m | Tiết diện, mác, dài m | Lô rail và nhật ký mối nối | Mòn đứng/ngang mm, lý trình điểm đo | Kiểm tra/mài theo điểm đo, ảnh | Liên kết AssetID thanh thay |
| Tà vẹt | Số lượng và nhóm lắp | Loại, kích thước mm, khoảng cách mm | Lô bê tông, ngày lắp, mẫu kiểm | Nứt mm, xô lệch mm | Theo dõi nứt hoặc thay mẫu | Mã loại mới và tương thích bố trí |
| Liên kết ray | Cụm, đường, mức quan trọng | Kiểu kẹp/đệm/bu lông, vị trí, mô men thiết kế nếu có | Lô, lực siết N·m ghi nguồn | Lỏng, lệch, mất chi tiết, hư đệm | Siết/thay có số đo trước/sau | Bộ liên kết tương thích, AssetID thay |
| Dầm cầu | Nhịp và vị trí dầm | Loại, dài m, mặt cắt, vật liệu có nguồn | Lô đúc, nhật ký lắp | Điểm nứt/thấm, độ võng mm nếu có quan trắc | Vá, chống thấm, kiểm tra lại | Revision phương án dầm/biện pháp tăng cường |
| Trụ và mố | Vị trí, nhịp liên quan | Dạng trụ, cao m, tọa độ | Biên bản và lô bê tông | Nứt mm, độ lệch hoặc dấu xói có ảnh | Theo dõi/trao việc theo vị trí | Hồ sơ can thiệp và liên kết nhịp |
| Gối và bệ gối | Vị trí, hướng và nhịp hỗ trợ | Loại gối, hướng dịch chuyển, kích thước mm | Mã lô gối, vị trí và căn chỉnh | Độ dịch mm, kẹt, hư lớp bảo vệ | Vệ sinh, kiểm tra chuyển vị, thay | Tương thích gối mới và liên kết dầm/trụ |
| Đài móng và cọc | Móng liên quan, vùng không tiếp cận | Kiểu móng, mã nhóm và kích thước | Nhật ký cọc, tọa độ hoàn công | Dấu xói/lún, mức tiếp cận và nguồn quan sát | Theo dõi theo mốc đo, nhật ký khảo sát | Liên kết hồ sơ gia cố móng, phạm vi có nguồn |
| Vỏ hầm | Vị trí vòng và đoạn | Mã segment, bề dày mm, loại nối | Vòng/lô, ảnh mối nối | Vết thấm, nứt mm, mặt bằng vị trí | Trám/chống thấm, đối chiếu ảnh | Đổi cấu kiện theo vòng và revision |
| Cửa hầm | Cửa vào hoặc ra, khu tiếp cận | Cửa, tường cánh, hướng và thoát nước | Hồ sơ lắp, cao độ và lý trình | Nứt, xói bề mặt, tình trạng rãnh | Dọn rãnh, ghi nhận sửa cục bộ | Hồ sơ cải tạo và liên kết hệ thoát |
| Thiết bị trong hầm | Hệ thống, vị trí và chức năng | Loại đèn/biển/tủ nếu đúng catalog, kết nối | Mã lô, mạch và ngày lắp | Tình trạng quan sát, lần thử chức năng | Vệ sinh, thử, thay thiết bị, ảnh | Mã thiết bị và phiên bản thay thế |
| Cột OCL | Bên, vị trí, nhịp dây | Loại cột, chiều cao m, móng | Căn chỉnh và mã lô | Độ nghiêng theo đơn vị quy định, ăn mòn | Sơn phục hồi, kiểm tra neo | Mã cột và phạm vi nhịp bị tác động |
| Cần đỡ và cách điện | Cột/cổng cha, chức năng | Mã gối đỡ, chuẩn/cấp cách điện có nguồn | Lô lắp, hướng và khoảng cách | Hư cách điện, biến dạng cần, ảnh | Kiểm tra hoặc thay đúng loại | Quan hệ thay và tương thích bộ treo |
| Dây tiếp xúc | Nhịp, đường, hai điểm đỡ | Phân biệt Contact/Messenger, vật liệu và cao độ | Độ cao dây m, số đo hoàn công có nguồn | Mòn mm, võng và tọa độ điểm đo | Lịch đo lại, nhật ký kéo/thay | Mã đoạn dây mới và lịch sử nhịp |
| Các lớp nền đường | Đoạn, lớp, chiều dài m | Loại vật liệu, bề dày mm, mặt cắt | Lô, cao độ, phiếu thí nghiệm nếu có | Lún mm, nứt và dấu ẩm | Đo lại, xử lý lớp theo khu vực | Revision mặt cắt và phạm vi gia cố |
| Mái dốc gia cố | Bên, diện tích, đoạn | Tỷ lệ dốc, kiểu gia cố, lưới ô nếu có | Hồ sơ từng đoạn và giao diện chân dốc | Xói, bong, nứt, vật liệu rơi | Theo dõi hoặc sửa theo ô đo | Hồ sơ thay phạm vi gia cố |
| Tường chắn | Đoạn, phía, chiều cao | Hệ kết cấu và mối nối | Lô và mẫu đo hoàn công | Độ nghiêng, khe nứt, tình trạng thoát | Vệ sinh lỗ thoát, kiểm tra mối nối | Revision nâng cấp theo đoạn |
| Thoát nước | Nhánh rãnh/ống và đầu ra | Loại tiết diện, dốc, kích thước mm | Vị trí đầu/cuối, ảnh bàn giao | Bùn, tắc, hư mối nối, vị trí | Nạo vét, thông rãnh, ảnh sau xử lý | Đổi tuyến thoát và giữ quan hệ cũ |

### Sự kiện, schema và giao diện vận hành

Tái dùng bảng kiểm tra, bảo trì và lịch sử ray. Đợt đầu làm bộ đọc chung qua hai store. Chỉ sau khi duyệt mới bổ sung phần lưu còn thiếu sang từng namespace có khóa hiện hành. Mô hình đề xuất:

- **AssetKey** gồm namespace và AssetID hiện có. Map GlobalId nguồn/occurrence khi cần. Dùng một khóa tham chiếu nhất quán trong UI, giữ khóa SQLite nguồn và khóa bảo toàn Excel.
- **StageRecord** dùng bảng hiện có cho trạng thái và revision, thêm SourceKind, SourceRef, UpdatedAt và người ghi nếu chính sách dự án yêu cầu. TemplateDef versioned theo TypeKey, FieldKey, giai đoạn, kiểu số/ngày/enum/text, đơn vị và bắt buộc theo ngữ cảnh.
- **Inspection** một tài sản có nhiều lần kiểm tra. Lưu InspectionID, AssetKey, ngày ISO, người/tổ, kết quả enum, trạng thái bản nháp hoặc đã xác nhận, vài phép đo cùng đơn vị và ảnh. Một lần có thể phát hiện nhiều **Defect**.
- **Defect** có DefectID, AssetKey, InspectionID tùy chọn, loại, mức cần xử lý, vị trí, ghi nhận, trạng thái mở/theo dõi/đóng, liên kết đánh giá lại. Tình trạng tài sản tổng hợp từ lần kiểm gần nhất đủ điều kiện. Trường thiếu là «Chưa đánh giá».
- **WorkOrder** có WorkID, DefectID hoặc AssetKey, loại việc, hạn, đội, ước tính/thực tế theo mã tiền và trạng thái. Có thể thêm bảng nối khi một lệnh liên quan nhiều tài sản. Công việc đóng cần kết quả và chứng cứ theo template.
- **EventLog** ghi EventID, AssetKey, StageKey, EventType, Timestamps, Actor/Source, RelatedKind/ID, thay đổi và Revision. Kiểm tra, sửa, thay thế, nhập và đính kèm đều có dấu vết. Chỉnh sửa lỗi tạo revision hoặc sự kiện đính chính để giữ truy vết. Bổ sung index AssetKey + thời gian và trạng thái + ngày đến hạn. Phân trang bằng thời điểm và ID.
- **DocumentLink** lưu DocumentID, quan hệ tài sản/sự kiện, tên, revision, MIME, nguồn và quyền. Trên Web ưu tiên link nội bộ hoặc tệp nhỏ có giới hạn, kiểm dung lượng và khả năng xuất. ID của cấu kiện đã thay được giữ, nối qua **Replacement** với lý do và ngày có hiệu lực.

UI ở tab Vòng đời nên hiển thị snapshot đầu trang gồm lần kiểm gần nhất, đến hạn tiếp theo, việc mở, tình trạng, độ quan trọng và nguồn. Dưới sáu nút là timeline có lọc theo giai đoạn và loại sự kiện. Bấm một sự kiện mở chi tiết với ảnh và ghi nhận. Form mới chỉ hiện trường phù hợp, có chế độ nháp, nút Lưu/Hủy, báo thay đổi chưa lưu và lỗi sát trường. Test chuyển tab hoặc chọn tài sản khác phải giữ bối cảnh đã xác nhận và hỏi khi còn nháp.

## 10. Trải nghiệm 3D, tải và chất lượng hiển thị

| Thao tác | Hiện trạng và điểm kiểm tra tiếp |
| --- | --- |
| Chọn lá/nhóm, highlight | Đã thấy highlight C024 cùng AssetID và breadcrumb ở hai tab trong bản hiện có. Nhóm chọn tập ID, raycast khớp theo view level. Kiểm thứ tự chọn vật che, chọn phần tử phía sau và giữ đồng bộ khi đổi phạm vi. |
| Orbit, pan, zoom và định vị | Có điều khiển chuột, F và nút định vị một lần. V2 đã thử ở mẫu cầu. Đợt này chụp C024 bằng camera chẩn đoán để ổn định khung hình, nên không dùng ảnh này kết luận orbit/pan trên mọi cấu kiện. |
| Tách | Cấp lá đã thử C024, nhóm bị khóa như yêu cầu. Chỉ nên điều chỉnh mức tách cho lá có nhiều renderer hoặc khi UX chọn chức năng dịch tạm rõ ràng. Kiểm về đúng transform sau đổi node. |
| Mặt cắt / X-ray / cô lập | V2 đã thử phối hợp và khôi phục. Ở phạm vi lớn, phiên Visual có thể gộp hơn một lá. Đề xuất công cụ mặt cắt theo mặt phẳng có tay nắm, độ mờ X-ray và chỉ báo số tác động ở phase sau. |
| Visual / Detailed | Scope rộng dùng Visual đại diện. Scope nhỏ hiện giới hạn tối đa ba chunk và 450 part ở bộ chọn nhóm. Lượt V2 Tunnel_056 xác nhận nạp/dỡ và khôi phục batch ở Zone lân cận. Nên hiển thị rõ «đang dùng mô hình xem nhanh», tiến độ, khóa tác vụ chờ và hủy khi đổi node. |
| Depth và răng cưa | Audit Z021 quan sát cặp bản đế và tấm đệm gần đồng phẳng, chưa xác định renderer trùng cần bỏ. Near/far thích ứng có sẵn. MSAA 4× làm mép mượt trong mẫu nhưng chưa có số GPU ngoài máy thử. Tiếp tục thử quality opt-in, giới hạn clipping theo bounds, giữ nguyên canonical mesh và lượng đo. |
| Tọa độ, lượng đo, lưu góc | Có thể thêm phép đo 2 điểm sau khi xác định hệ tham chiếu, độ chính xác và phân biệt mặt cắt với model gốc. Bookmark gồm AssetID, phạm vi, camera pose và kiểu view. So sánh tình trạng dựa trên nhiều sự kiện cùng điểm đo. |

[Đối chứng Geometry, Depth và MSAA](InfrastructureDesign/Evidence/BimViewerV2/Fasteners/Verification.md) · [Đối chứng tải và thao tác BIM V2](InfrastructureDesign/Evidence/BIM_Viewer_V2_Report.md).

## 11. Dashboard và đề xuất chức năng

Bắt đầu bằng thẻ tổng quan khi chọn tuyến/công trình, với ô «Tài sản», «Có mẫu», «Đủ hồ sơ», «Kỳ kiểm tra đã lập». Tổng hợp theo một AssetKey duy nhất. Thẻ thiếu dữ liệu hiện «Chưa có lịch» và có hành động phù hợp. Tới hạn chỉ đếm bản ghi có ngày, trạng thái hợp lệ, nguồn và múi giờ đã chọn. Tình trạng tổng hợp từ lần kiểm đủ điều kiện, tách dữ liệu mẫu. Danh sách công việc lấy WorkOrder mở có DueDate, không suy từ màu hoặc tên tài sản. Hoạt động gần đây đọc EventLog theo giới hạn trang.

Luồng tương tác đề nghị gồm bấm chỉ số → lọc cây/danh sách → chọn AssetID → định vị → mở hồ sơ và sự kiện. Ưu tiên panel tổng quan trong giao diện hiện tại. Dashboard riêng chỉ có ích nếu người dùng theo dõi lịch nhiều công trình liên tục.

| Ưu tiên và chức năng | Người dùng, giá trị và kịch bản | UI, dữ liệu và module | Độ khó, chi phí, rủi ro và hiệu năng |
| --- | --- | --- | --- |
| P0 · Nhãn nguồn và độ đầy đủ | Người xem và quản lý biết ranh giới hồ sơ mẫu, hỗ trợ mọi kịch bản | Badge và bộ lọc, source flags, RailwayBimTree/Store/Dashboard | Thấp–vừa. Rủi ro nhầm số cũ, dùng query tổng hợp một lần. |
| P0 · Chuẩn hóa loại, khóa và đơn vị | Tổ OCL và nhập Excel tìm đúng dây, tránh đổi tên làm sai khóa | Từ điển loại và FieldKey, LogicalLayout/Workbook/Stages | Vừa. Rủi ro với workbook cũ, cần alias và preview diff. |
| P1 · Timeline kiểm tra, khiếm khuyết và việc | Kỹ thuật viên và quản lý thực hiện kịch bản 1–9 | Timeline, Form, thẻ hạn, tái dùng bảng ray và bridge adapter | Vừa–cao. Chú trọng thao tác lưu, query theo index và phân trang. |
| P1 · Cây dễ duyệt và giữ ngữ cảnh | Người lần đầu và người kiểm kê giảm số bước | Chevron riêng, breadcrumb, bộ lọc, tooltip và tree pool | Vừa. Rủi ro đổi nhầm selection, thêm kiểm theme và kích cỡ. |
| P1 · Tổng quan công trình và báo cáo | Quản lý dùng kịch bản 10 | Thẻ KPI có định nghĩa, lọc ID, xuất workbook từ query | Vừa. Số đếm trùng và tác vụ tổng hợp được benchmark. |
| P2 · Ghim, lưu góc nhìn, xem tài liệu | Kiểm tra lặp lại cùng điểm và đối chiếu ảnh | Bookmark nhẹ, DocumentLink, controller camera và selection | Vừa. Rủi ro dung lượng Web nếu nhúng ảnh lớn. |
| P2 · Hiển thị theo tình trạng và mặt cắt có tham số | Kỹ sư xem toàn đoạn và một cấu kiện | Legend, màu theo bản ghi thực, thanh mặt cắt, mode renderer | Cao hơn UI thường. Chi phí mesh tạm, cần giới hạn tần suất làm mới. |
| P3 · Đo hai điểm và so sánh theo thời gian | Thao tác trình bày và kiểm tra có dữ liệu | Công cụ chọn điểm, lưu unit/CRS và liên kết lịch sử | Cao. Rủi ro diễn giải sai tọa độ và gắn nhầm lần đo. |

## 12. Kịch bản nghiệp vụ và tiêu chí nghiệm thu

Các kịch bản mô tả đích thiết kế. Phần «tái dùng» là khả năng hiện có, phần còn lại là yêu cầu tương lai.

### 1. Kiểm tra định kỳ cầu SO 201

- **Vai trò, bối cảnh, mục tiêu.** Tổ kiểm tra cầu mở đợt định kỳ, chọn đúng nhịp và thống nhất bằng chứng.
- **Đầu vào, điều kiện, model.** Lịch kiểm tra, danh mục 7 nhịp, quyền ghi và model Detailed của cầu. Có thể thử trên một dầm đã chọn từ catalog.
- **Tương tác và UI.** Từ Tổng quan chọn «Đến hạn», mở khu cầu, xem từng nhịp, định vị, mở Vận hành, thêm ngày, loại kiểm, trạng thái và ảnh.
- **Đầu ra và lưu.** Một Inspection cho từng phạm vi đã xem, gắn EventLog và tài liệu. Trạng thái lần gần nhất cập nhật theo dữ liệu.
- **Tái dùng, bổ sung, nghiệm thu.** Có cây, focus, catalog và form ray. Cần adapter sự kiện cầu, checklist và đợt kiểm. Hai đợt tại cùng dầm phải hiện riêng theo ngày. Khả thi cao sau khi có lớp lưu sự kiện.

### 2. Đối chiếu trụ, gối và kết cấu nhịp

- **Vai trò, bối cảnh, mục tiêu.** Kỹ thuật viên kết cấu rà soát chi tiết vị trí hỗ trợ nhịp trước lập biên bản.
- **Đầu vào, điều kiện, model.** Nhánh Trụ và mố, Gối và bệ gối, Kết cấu nhịp, hồ sơ thiết kế và quyền xem model.
- **Tương tác và UI.** Chọn gối theo nhịp, xem quan hệ đỡ, định vị, cô lập hoặc mặt cắt. Đối chiếu bản vẽ, ghi phép đo mm có nguồn.
- **Đầu ra và lưu.** Phiếu quan sát gắn đúng AssetKey, với liên kết trụ/dầm và ảnh.
- **Tái dùng, bổ sung, nghiệm thu.** Có chọn và cô lập. Cần quan hệ nghiệp vụ có kiểm chứng và phép đo có đơn vị. Đổi sang gối kế bên không chuyển nhầm bản ghi. Khả thi vừa.

### 3. Thay bộ liên kết ray

- **Vai trò, bối cảnh, mục tiêu.** Tổ đường ghi kẹp hoặc đệm hỏng và theo dõi việc thay.
- **Đầu vào, điều kiện, model.** Một lá liên kết ray Z021, quan sát hỏng, quy cách vật tư và người phụ trách.
- **Tương tác và UI.** Tìm AssetID, chọn lá, xem Thông số và Vận hành, mở Defect, giao việc bảo trì, ghi lô thay và ảnh.
- **Đầu ra và lưu.** Inspection, Defect, WorkOrder và liên kết Replacement khi cần, chi phí dự kiến/thực tế tách riêng.
- **Tái dùng, bổ sung, nghiệm thu.** Có hồ sơ và kiểm tra/bảo trì ray. Cần liên kết Defect ↔ WorkOrder và truy vết thay thế. Sau đóng việc vẫn xem được lịch sử cấu kiện trước. Khả thi cao.

### 4. Kiểm tra thấm nước vỏ hầm

- **Vai trò, bối cảnh, mục tiêu.** Tổ hầm xác định vị trí thấm để giao theo dõi.
- **Đầu vào, điều kiện, model.** Forest_01 hoặc Forest_02, mã vòng và đánh dấu bên/độ cao, ảnh hoặc ghi chú quan sát.
- **Tương tác và UI.** Chọn hầm, lọc Vỏ hầm, định vị vòng/segment, mặt cắt khi cần, thêm Defect «Thấm», mức theo dõi và lịch kiểm tiếp.
- **Đầu ra và lưu.** Defect, ảnh minh chứng, mốc kiểm lại và nhật ký tình trạng.
- **Tái dùng, bổ sung, nghiệm thu.** Có Tree, loader và mặt cắt. Cần taxonomy thấm và form. Một vòng qua ranh giới Zone vẫn là cùng tài sản. Khả thi cao với thử một vòng.

### 5. Kiểm tra điện tiếp xúc ngoài trời

- **Vai trò, bối cảnh, mục tiêu.** Tổ điện kiểm chức năng danh mục và ghi tình trạng dây/cột trong phạm vi quản lý.
- **Đầu vào, điều kiện, model.** Mã cột, nhịp dây, bên ray, hồ sơ thiết kế được cung cấp. Chọn occurrence G2 đã có catalog.
- **Tương tác và UI.** Lọc Contact hoặc cột, xem quan hệ theo nhịp, định vị, thêm độ cao/mòn với đơn vị và nguồn.
- **Đầu ra và lưu.** Bản kiểm có ngày, kết quả quan sát và việc theo dõi nếu cần.
- **Tái dùng, bổ sung, nghiệm thu.** Có G2 ID, focus và thuộc tính. Cần taxonomy đúng, phép đo và sự kiện. Contact và Messenger ra hai loại rõ. Khả thi cao trong phạm vi BIM đã đăng ký.

### 6. Kiểm tra cách điện và cần đỡ

- **Vai trò, bối cảnh, mục tiêu.** Tổ điện truy đúng part trên cột khi có ảnh lỗi.
- **Đầu vào, điều kiện, model.** Mã cột BR/OCL, một cách điện hoặc cần đỡ, ảnh có thời điểm và vị trí quan sát.
- **Tương tác và UI.** Mở cột, chọn lá, dùng cô lập hoặc X-ray, đối chiếu ảnh, ghi trạng thái của part và cột cha.
- **Đầu ra và lưu.** Defect của lá, tham chiếu cột/nhịp, lịch kiểm lại.
- **Tái dùng, bổ sung, nghiệm thu.** Có model và liên kết theo cụm. Cần tách quan hệ thật khỏi nhóm lọc. Lần tải lại vẫn định vị đúng lá. Khả thi vừa.

### 7. Theo dõi nền đường và mái gia cố

- **Vai trò, bối cảnh, mục tiêu.** Tổ tuyến ghi lún hoặc xói theo vị trí thay vì một ghi chú chung.
- **Đầu vào, điều kiện, model.** Đoạn nền Zone_011, mốc lý trình, lớp nền hoặc ô mái, phép đo và ảnh.
- **Tương tác và UI.** Lọc lớp hoặc mái, chọn lá, dùng mặt cắt, nhập số đo cùng mốc và đơn vị, gán lịch kiểm lại.
- **Đầu ra và lưu.** Hai snapshot theo thời gian, Defect nếu cần và bộ lọc việc đến hạn.
- **Tái dùng, bổ sung, nghiệm thu.** Có lớp nền và mái catalog, cắt và định vị. Cần phép đo có nguồn và timeline. So sánh đúng hai lần cùng mốc. Khả thi cao.

### 8. Kiểm tra cửa hầm và thoát nước

- **Vai trò, bối cảnh, mục tiêu.** Tổ hầm kiểm vị trí nước hoặc bùn và theo dõi thông rãnh.
- **Đầu vào, điều kiện, model.** Cửa vào/ra Forest_01, cấu kiện thoát nước đã định danh, danh mục ảnh.
- **Tương tác và UI.** Tìm cửa, định vị, mở nhánh hệ liên quan nếu đã map, tạo công việc thông rãnh và kiểm tra sau xử lý.
- **Đầu ra và lưu.** Công việc gắn đúng asset, ảnh trước/sau và kết quả quan sát.
- **Tái dùng, bổ sung, nghiệm thu.** Có cửa và các nhóm Drain, nhận diện thực thể phải kiểm chứng trước gắn quan hệ. Hoàn thành công việc vẫn thấy lần đầu và ảnh. Khả thi vừa.

### 9. Quản lý hồ sơ và đối chiếu Excel

- **Vai trò, bối cảnh, mục tiêu.** Người quản lý hồ sơ cập nhật thông tin kỹ thuật theo khóa ổn định.
- **Đầu vào, điều kiện, model.** Workbook đúng phiên bản, AssetID tồn tại, quyền ghi và trường bắt buộc của loại.
- **Tương tác và UI.** Mở từ tree, xuất, đổi giá trị hoặc thêm cột hợp lệ, xem preview từng sheet, từ chối lỗi, xác nhận khi đúng.
- **Đầu ra và lưu.** Revision thuộc tính cùng sự kiện nhập, báo cáo dòng lỗi. Model giữ binding AssetID.
- **Tái dùng, bổ sung, nghiệm thu.** Có preview và apply. Cần alias tên cột, conflict policy, trường nguồn và dry-run. Import lặp lại cùng file không nhân sự kiện. Khả thi cao.

### 10. Lập kế hoạch bảo trì và xuất tổng hợp

- **Vai trò, bối cảnh, mục tiêu.** Quản lý tuyến ưu tiên công việc tuần/tháng và báo cáo đến hạn.
- **Đầu vào, điều kiện, model.** Có WorkOrder và lịch kiểm có ngày, đã chọn phạm vi công trình và nguồn dữ liệu.
- **Tương tác và UI.** Mở Tổng quan, bấm Sắp đến hạn, lọc công trình và nhóm loại, chọn một việc, định vị tài sản, xuất danh sách.
- **Đầu ra và lưu.** Báo cáo có kỳ, bộ lọc, tổng ID, độ hoàn chỉnh và trạng thái. Lưu kế hoạch nếu người có quyền xác nhận.
- **Tái dùng, bổ sung, nghiệm thu.** Có chọn tree, Excel và thông số. Cần query tổng hợp và danh mục việc. Số trên thẻ bằng tập ID xuất sau khi loại trùng. Khả thi cao sau kịch bản 3–7.

## 13. Kịch bản trình diễn 5–10 phút

1. Phút 0–1 chọn tuyến và giải thích sáu đoạn quản lý, các thẻ nguồn dữ liệu.
2. Phút 1–3 mở SO 201, chọn một gối hoặc dầm, định vị, xem Thông số và dùng cô lập hoặc mặt cắt.
3. Phút 3–5 chuyển Forest_02, chọn một segment, cho thấy timeline thấm và lịch kiểm lại bằng dữ liệu mẫu có đánh dấu nguồn.
4. Phút 5–7 tìm một liên kết ray Z021, ghi nhận thao tác kiểm tra/thay trong bộ dữ liệu trình diễn, xem lịch sử.
5. Phút 7–9 mở việc đến hạn và xuất bảng tổng hợp, giải thích phạm vi dữ liệu.

Nếu trình diễn ngay với bản hiện tại, thay thao tác tạo khiếm khuyết hầm và dashboard bằng xem hồ sơ mẫu và các lần kiểm tra ray đã có. Báo rõ các bước timeline/việc là nguyên mẫu thiết kế. Dùng profile riêng khi demo thao tác ghi.

## 14. Ba phương án giao diện Unity

Wireframe dùng tên vùng UI thực tế để có thể triển khai bằng Canvas, RectTransform, ScrollRect và TMP hiện có. Model luôn có viewport riêng nhận chuột. Thanh công cụ nhóm các thao tác một lần và các trạng thái kéo dài. Trong cả ba phương án, có thể xem công trình khi chỉ có Visual, và chuyển Detailed khi chọn lá cần tương tác. Trình soạn hồ sơ chỉ mở khi người dùng yêu cầu sửa.

### A. Nâng cấp panel trái hiện tại

```text
┌─ Tuyến · Tìm nhanh · Nhập/Xuất ───┬─ Công cụ 3D · Hiện/ẩn panel ────────┐
│ Danh sách | Thông số | Vòng đời   │                                    │
│ Breadcrumb · Bộ lọc nguồn/tình trạng│        Mô hình 3D                  │
│ Danh sách: cây scroll, hàng tái dùng│       Orbit / Pan / Zoom           │
│ Thông số: nhóm trường thu gọn     │     Nhãn AssetID khi đặt con trỏ    │
│ Vòng đời: tóm tắt + 1–6 + timeline│                                    │
│ Trạng thái chọn / Lưu · Hủy khi sửa│           Định vị · Cô lập          │
└──────────────────────────────────┴────────────────────────────────────┘
```

- **Chọn công trình.** Panel mở thẻ tổng quan, số lượng có nguồn, việc đến hạn và nút vào danh sách. Toolbar chỉ hiện chức năng phù hợp với phạm vi. **Chọn lá.** Breadcrumb và thẻ định danh thay summary. **Sửa.** Footer chỉ hiện Lưu/Hủy và tình trạng nháp khi có thay đổi.
- Ở màn nhỏ đổi từ 38% cứng sang khoảng co được với chiều rộng tối thiểu cho chữ và nút. Dưới ngưỡng, dùng ngăn trượt toàn chiều rộng và nút trở về 3D.

### B. Cây trái, model giữa, hồ sơ phải

```text
┌─ Tuyến · Breadcrumb · Tìm AssetID · Undo view · Nhập/Xuất ─────────────┐
│ Cây và filter      │ 3D + toolbar mode         │ Thông số | Vòng đời  │
│ Công trình / hệ    │ Chú giải · camera          │ Tổng quan hoặc hồ sơ │
│ Số lá / nguồn      │ Mô hình + trạng thái tải   │ Giai đoạn 1–6        │
│ Ghim / đang chọn   │ Định vị và đo              │ Timeline            │
│                    │                            │ Form + Lưu/Hủy      │
└────────────────────┴────────────────────────────┴─────────────────────┘
```

- **Chọn công trình.** Hồ sơ phải hiện thẻ công trình, cây vẫn mở. **Chọn lá.** Hiện thuộc tính và timeline, model làm nổi. **Sửa.** Drawer phải mở rộng, giữ cây và AssetID đang chọn, kiểm dữ liệu nháp trước chuyển node.
- Phù hợp màn desktop rộng. Hẹp hơn thì ngăn phải thành drawer, đóng cây hoặc ưu tiên panel theo thao tác. XR dùng bản một panel nối với controller chung.

### C. Bàn làm việc tài sản có dashboard và timeline

```text
┌─ Tổng quan | Duyệt mô hình | Công việc · Bộ lọc kỳ / nguồn ─────────────┐
│ Có hồ sơ | Đến hạn | Việc mở | Chưa đánh giá    [Xuất theo phạm vi]    │
│ Cây / việc lọc    │ Model 3D + toolbar         │ Thông số | Vòng đời │
│ Phạm vi + trạng thái│ Breadcrumb · định vị     │ Phiếu tóm tắt       │
│ Tài sản liên quan │                            │ Phiếu sửa / nguồn    │
├───────────────────── Timeline · Kiểm tra · Khiếm khuyết · Việc ──────┤
└───────────────────────────────────────────────────────────────────────┘
```

- **Chọn công trình.** KPI tính từ tập ID, bấm để lọc danh sách hoặc tree. **Chọn lá.** Timeline chuyển sang lịch sử cá thể. **Sửa.** Form bên phải theo loại sự kiện, tài liệu và trạng thái nháp. Bấm model trở về hồ sơ với cùng kỳ lọc.
- Chỉ nên mở đầy đủ khi có WorkOrder, Inspection và dữ liệu hạn đáng tin. Với bản dữ liệu mẫu, chỉ bật nhóm KPI có nguồn và trình diễn theo kịch bản.

## 15. Hiệu năng, so sánh và chấm điểm

### Hiện trạng đo được và yêu cầu kiểm

- Unity Editor mở bản lưu cho thấy 192 Transform. Đây là điểm mốc tinh gọn trước runtime. Khi mở Detailed, loader tạo một GameObject, MeshRenderer và MeshCollider trên mỗi occurrence. Một lệnh chọn nhóm lớn phải giữ định danh và đại diện Visual. Việc dựng hàng chục nghìn occurrence là chi phí không phù hợp.
- Tree tái sử dụng hàng theo viewport nhưng vẫn dựng index và thực hiện lọc trong bộ nhớ. Debounce hiện có. Tách chi phí tìm, filter, cập nhật Canvas và nạp hình học trong benchmark. Chỉ đo cải tiến sau khi dùng cùng tập truy vấn, kích thước cửa sổ và thiết bị.
- Lượt Chrome của đợt này ghi Ready khoảng **0,49 giây sau khi load Scene**, và một lượt chọn C024 log **1,460 ms** theo đồng hồ xử lý của explorer. Đây không phải thời gian tải trang, thời gian đến frame ổn định hay FPS. Báo cáo V2 ghi trung vị frame time 9 ms trong 44 mẫu trước đây. Chưa đo GPU, p95/p99 hoặc memory peak của riêng BIM cho bản mới ở cùng điều kiện.
- Dùng lazy load với tiến độ và cơ chế hủy. Ngân sách ưu tiên một lần nạp phạm vi nhỏ, tiếp theo dùng lại cùng chunk và tránh nấu collider toàn tuyến. Đo thời gian nạp/dỡ/reload, active renderer, draw calls, tam giác, memory resident, lượng GC và frame percentile. Lặp qua các vùng ray/ga/hầm/cầu với máy tính mục tiêu, và đo Quest riêng nếu có.
- Nhập Excel cần giới hạn dung lượng, số hàng, truy vấn theo lô và transaction, validate trước commit. Report cho phép tải bất đồng bộ và giữ UI phản hồi. Với IndexedDB cần test quota, reload, round-trip workbook, mất kết nối, mở hai tab và chuyển origin. Cache asset Web và hồ sơ lưu trữ có vòng đời riêng.
- Giữ Canvas thân thiện XR với target bấm đủ lớn, ray hover rõ và panel một ngăn. Kiểm thao tác chọn và bàn phím XR sau cấu hình của từng build. Tự động đếm chỉ số trên dữ liệu nguồn và cache invalidate sau Save/Import. Các ảnh 800 px chỉ đánh giá desktop Web.

### So sánh bố cục

| Phương án | Đọc/cùng xem | Thao tác nghiệp vụ | Phù hợp màn hẹp/XR | Chi phí | Khuyến nghị |
| --- | --- | --- | --- | --- | --- |
| A | 3 | 4 | 5 | 2 | Đợt đầu, ít rủi ro, giữ giao diện quen thuộc. |
| B | 5 | 4 | 3 | 3 | Chế độ tùy chọn cho desktop rộng, giữ controller chung. |
| C | 4 | 5 | 2 | 5 | Sau khi timeline, duyệt work order và dữ liệu KPI sẵn sàng. |

Thang 1–5. Với đọc, thao tác và tương thích thì 5 tốt nhất. Với chi phí thì 5 tốn nhất. C là năng lực cần triển khai trên dữ liệu có thật, điểm cao về nghiệp vụ không dự báo mức cải thiện đã đo.

### Điểm ưu tiên tính năng

| Tính năng | Nghiệp vụ | Trình diễn | UX | Khả thi | Chi phí | Rủi ro | Cấp |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | --- |
| Provenance và tiêu chí «Đủ hồ sơ» | 5 | 4 | 5 | 5 | 2 | 2 | P0 |
| Taxonomy, FieldKey, đơn vị, preview Excel | 5 | 3 | 4 | 4 | 3 | 3 | P0 |
| Timeline Inspection, Defect và WorkOrder | 5 | 5 | 5 | 4 | 4 | 4 | P1 |
| Cây và ngữ cảnh responsive | 4 | 5 | 5 | 5 | 3 | 2 | P1 |
| Dashboard theo ID, báo cáo và bộ lọc | 5 | 5 | 4 | 4 | 3 | 3 | P1 |
| Ghim, lưu góc và tài liệu | 4 | 4 | 4 | 4 | 3 | 3 | P2 |
| Màu tình trạng, độ mờ và mặt cắt có tay nắm | 3 | 5 | 4 | 3 | 4 | 4 | P2 |
| Đo hai điểm và so sánh theo thời gian | 4 | 4 | 3 | 3 | 4 | 4 | P3 |

Đây là đánh giá tương đối. Trục giá trị và khả thi có điểm 5 là cao nhất. Trục chi phí/rủi ro có điểm 5 là nặng nhất.

## 16. Roadmap nâng cấp

| Đợt | Kết quả | Phụ thuộc và nghiệm thu |
| --- | --- | --- |
| 0 · Nền dữ liệu và lỗi rõ | Thống nhất AssetKey, TypeKey, provenance, định nghĩa KPI, định dạng số, nhóm FieldKey. Sửa trạng thái footer và ngữ cảnh nút ở đợt triển khai. | Chụp baseline, xác nhận source chỉ đọc, kiểm không đổi ID, tên Excel cũ và scene ngoài phạm vi. |
| 1 · Giao diện và phiên thí điểm | Phương án A, cây theo công trình, nguồn và mức hoàn chỉnh tách riêng, thẻ tổng quan, màn hình 800/1024/1280 trở lên, form đọc mẫu. | Dựa trên đợt 0. Test không lỗi chọn nhóm/lá, qua tab giữ context và dữ liệu chưa lưu được báo đúng. |
| 2 · Nghiệp vụ kiểm tra và bảo trì | Bộ đọc chung lịch sử ray và hạ tầng, sau phê duyệt bổ sung lưu Inspection/Defect/WorkOrder, timeline và 12–24 hồ sơ thí điểm đa loại. | Quyết định namespace lưu và import. Kiểm nhiều lần một tài sản, transaction, reload, round-trip Excel và chính sách nguồn. |
| 3 · Tổng hợp và tăng độ phủ | Theo dõi việc và hạn, báo cáo theo khoảng, thử 100–150 hồ sơ đa loại mỗi đoạn, dashboard tích hợp, mới cân nhắc B/C. | Chỉ số tính trực tiếp, đối chiếu số lượng và tập ID, test phạm vi và quyền trên một profile riêng. |
| 4 · 3D nâng cao và tối ưu | Mặt cắt tham số, lưu góc, màu tình trạng, đánh giá phép đo, tối ưu tree/loader trên Web và XR. | Benchmark lặp lại cùng scene, đối chứng mesh và lượng đo, test từng mode sau nạp/dỡ và không suy diễn Quest từ máy PC. |

**Bản tối thiểu có giá trị trình diễn** gồm A, cải thiện tên và chọn tree, provenance, chất lượng hồ sơ, timeline đọc + ghi thí điểm trên 3 công trình và báo cáo gọn. Cột danh sách việc có thể dùng 12–24 ID được duyệt để kịch bản rõ và kiểm được.

**Bản toàn diện** mở rộng adapter và schema thêm có version, nhập/xuất tương thích, dashboard theo điều kiện đủ dữ liệu, tập mẫu phủ nhiều loại và cải tiến 3D có số đo. Thứ tự ưu tiên là dữ liệu và khóa → lưu sự kiện → UI chỉnh sửa → dashboard → tối ưu. Các yêu cầu độ chính xác và phạm vi sử dụng phải chốt trước khi công bố trường số đo.

## 17. Quyết định cần người dùng chọn trước triển khai

1. Chọn A cho đợt đầu và quyết định có cần B trên desktop rộng ngay sau đó hay ưu tiên C sau khi có WorkOrder.
2. Chốt cây chính theo công trình, thanh lọc ngang theo hệ và tên thống nhất cho một node SO 201. Chọn cách hiển thị lịch sử các nhóm cũ.
3. Chốt thế nào là «Đủ hồ sơ». Đề nghị có bắt buộc theo loại, trạng thái nguồn và dữ liệu lưu thực sự. Chọn số hồ sơ thí điểm trước khi áp dụng mục tiêu 100–200/đoạn.
4. Chọn lưu offline cục bộ trước hay cần phối hợp nhiều người/thiết bị. Chọn chính sách quyền, nháp/duyệt, tệp đính kèm, sao lưu và độ dài lưu lịch sử.
5. Chốt ưu tiên mẫu nghiệp vụ giữa cầu, hầm, ray và OCL. Chọn có đăng ký OCL Visual mới vào danh mục BIM ở đợt riêng khi đủ mapping hay giữ phạm vi G2 hiện tại.
6. Đồng ý nhóm thuật ngữ tình trạng, mức cần xử lý, định dạng lý trình/đơn vị, schema Excel preview, và giá trị demo nào được xuất. Các định nghĩa này cần chủ sở hữu nghiệp vụ xác nhận.
7. Chốt cấp nền tảng ưu tiên Web, Desktop, XR và thiết bị chuẩn để đo cảnh nặng và giao diện.

## 18. Hạn chế và xác minh còn thiếu

- Quan sát mới trực tiếp gồm kiểm kê Scene, bản SQLite cục bộ bằng chế độ ReadOnly, hai catalog của Scene, bộ manifest và ảnh Web ba độ phân giải. Thao tác Web hiện tại dùng profile kiểm thử riêng để chọn C024 và chuyển tab. Nút Tách và Định vị đã có telemetry thử ngay trước đợt này. Chưa kiểm lại thao tác ghi, nhập Excel, dữ liệu người dùng Web, XR, Android hoặc round-trip cả sáu giai đoạn trong đợt audit.
- Cầu SO 201, các mode phối hợp, Excel và Visual–Detailed có bằng chứng từ lượt V2 đã ghi. Một lần kiểm mẫu không hợp thức hóa mọi tổ hợp cấp cây và trạng thái. Chưa đo dashboard mới, chế độ 800 px trên thiết bị cảm ứng hoặc throughput khi nhiều người cùng sửa.
- Các số 14.504, 196 và 33.066 là catalog đang được Scene tham chiếu. Chưa đối chiếu từng occurrence đến runtime renderer một cách tự động ở đợt này. Cần kiểm đầy đủ binding trước khi triển khai loại hoặc cấp phân loại mới.
- Không đọc nội dung hồ sơ người dùng từ browser profile. Đếm bản ghi DB Editor chỉ phản ánh bản cục bộ. Dữ liệu nguồn mô phỏng, qty đo từ mesh và quan sát thực địa phải có trạng thái độc lập.
- Tài liệu IFC dùng để tổ chức thông tin. Viewer và dữ liệu mẫu phục vụ khảo sát, học tập và ghi chép. Kết luận an toàn kết cấu phải đến từ nghiệp vụ và chứng cứ kiểm định phù hợp.

### Đề xuất có giá trị nhất, theo thứ tự

1. Tách hồ sơ mẫu, hồ sơ đủ trường và bản ghi có sự kiện, sửa cách đếm và nhãn provenance.
2. Chuẩn hóa loại theo cấu kiện thật, khóa trường ổn định, đơn vị và tên gọi, xử lý taxonomy dây OCL.
3. Làm timeline Vận hành/Bảo trì và thử workflow kiểm tra → khiếm khuyết → công việc → xác nhận trên tài sản thật của catalog.
4. Nâng cấp panel hiện nay với breadcrumb, trạng thái tải, lý do khóa nút, tối ưu cửa sổ hẹp và giữ ngữ cảnh.
5. Thêm tổng quan theo công trình và KPI drill-down sau khi đủ dữ liệu, rồi mới mở rộng dashboard và thao tác 3D nâng cao.
