# UTTVR · Tiến độ hợp nhất BIM

Baseline `fb82184e`, Unity `6000.3.0f1`. Giữ hai thay đổi sidecar Classroom và các tài liệu audit có sẵn. Chuyển nguồn production sau khi đạt các gate được yêu cầu.

| Phase | Trạng thái |
| --- | --- |
| M0 | Xác minh hai ga bằng Scene GUID/fileID. Hai mesh batch C056 có cùng GUID/fileID và ma trận local giữa Scene tuyến và prefab Viewer. Batch nằm ở Zone_016, giữ Zone_015 trong dữ liệu occurrence và lưu VisualZone riêng. Không thay Scene. |
| M1 | Registry độc lập có 49.208 thực thể, gồm 47.766 lá và 1.442 thực thể cấp cha/hệ/công trình. Hai ga dùng BE/EN. Có AssetKey, Legacy alias, parent, coverage, binding và bộ đếm cấp mã. Seed qua kiểm SQLite FK và quick check. |
| M2 | 562 định nghĩa, 1.259 ánh xạ kiểu/thuộc tính. Cả 57 loại, gồm 41 loại lá, có thông số và sáu giai đoạn. Thuộc tính được chọn theo loại, với 9–43 trường nghiệp vụ tùy phạm vi. Mỗi dòng trong `BIM_Profile_Quality_By_Type.csv` nêu hồ sơ đại diện, số trường từng nhóm và FieldKey cần chuyên gia bổ sung. |
| M3 | Seed và SQLite song song tại `UserData/QuanLyVongDoiTaiSan.Unified.db`. Có 143.299 giá trị có căn cứ và 1.088.150 trường áp dụng còn Unknown. Trong số giá trị có 99.198 kích thước bao ray, 44.100 kích thước bao catalog hạ tầng và SO 201, cùng chiều dài tuyến. Nâng schema giữ AssetID, binding, checkpoint Excel, nhật ký và dữ liệu cũ. |
| M4 | Play Mode xác nhận tên và AssetKey của proxy ray, giữ tham chiếu mesh và ma trận khi bind lại. Kiểm tra chọn Detailed của hầm, OCL, nền đường và SO 201 qua các Zone 011, 012, 016 và 018. Giữ tên scene nguồn; Viewer preview đổi tên instance theo binding lúc nạp. Chưa kiểm đối chiếu từng binding và toàn bộ chế độ tương tác. |
| M5 | Đã nối ba tab Viewer preview với registry, thông số, vòng đời và nhật ký từ kho mới. Play Mode lưu thuộc tính qua UI ở đủ bảy nhóm của một cấu kiện, kiểm số 0, hủy bản nháp, đổi nhãn giữ FieldKey và xóa bằng tombstone. Chưa kiểm đủ các hồ sơ cấp nhóm. |
| M6 | Unity xuất fixture 6.243.219 byte trong 10,58 s. Import nguyên trạng mất 30,81 s và có 0 diff. Đã test thêm cột Số trong Thiết kế với đơn vị mm, xóa, xung đột, sai ID, sai đơn vị, order cột, rollback và EventID. Workbook rà soát 6.218.221 byte được xuất trực tiếp từ SQLite ứng viên trong 11,14 s. |
| M7 | Build rà soát hồ sơ rộng thành công với 0 lỗi và 17 cảnh báo. Chrome nâng kho cũ cùng origin, xuất, nhập, lưu qua reload và giữ cột số có đơn vị trong Thiết kế. Chưa cutover. T29 còn điểm giật khi chạy workbook lớn. T30 cần chuyên gia thử workbook thật. |

## Coverage theo Zone

Toàn tuyến có hồ sơ cấp hệ đường ray, OCL và đường phụ trợ. Cột **Lá đã đăng ký** phân theo Zone của occurrence, không dùng để suy số công trình vật lý còn lại.

| Zone | Lá đã đăng ký | Cấp công trình đã định danh | Phần cần xác minh tiếp |
| --- | ---: | --- | --- |
| 010 | 0 | Ga đầu | Lá ray, OCL, đường và chi tiết ga |
| 011 | 856 | Nền đường | Lá ray, OCL và đường |
| 012 | 1.931 | Hầm Forest_02 | Lá ray, đường và các cụm OCL ngoài catalog |
| 013 | 3.825 | Hầm Forest_02 | Lá ray, đường và các cụm OCL ngoài catalog |
| 014 | 1.030 | Hầm Forest_01 | Lá ray, đường và các cụm OCL ngoài catalog |
| 015 | 4.668 | Hầm Forest_01 | Lá ray, đường và các cụm OCL ngoài catalog |
| 016 | 662 | Phạm vi hầm/OCL | Lá ray, đường và OCL ngoài catalog |
| 017 | 612 | Phạm vi cầu/OCL | Lá ray, đường và OCL ngoài catalog |
| 018 | 1.116 | Cầu SO 201 | Lá ray, đường và OCL ngoài catalog |
| 019 | 0 | Hồ sơ cấp hệ toàn tuyến | Lá ray, OCL và đường |
| 020 | 0 | Hồ sơ cấp hệ toàn tuyến | Lá ray, OCL và đường |
| 021 | 33.066 | Hệ ray và mô-đun | Lá OCL và đường |
| 022 | 0 | Hồ sơ cấp hệ toàn tuyến | Lá ray, OCL và đường |
| 023 | 0 | Hồ sơ cấp hệ toàn tuyến | Lá ray, OCL và đường |
| 024 | 0 | Hồ sơ cấp hệ toàn tuyến | Lá ray, OCL và đường |
| 025 | 0 | Hồ sơ cấp hệ toàn tuyến | Lá ray, OCL và đường |
| 026 | 0 | Ga cuối | Lá ray, OCL, đường và chi tiết ga |

Tổng 47.766 lá. Hai ga mang ID `YTHL-D00-STA-BE-STA-000001` và `YTHL-D00-STA-EN-STA-000001`. Không suy tài sản lá từ 162 microchunk, 324 mesh, 293 batch OCL hay 81 RoadChunk.

## Chất lượng dữ liệu theo loại

- Các trường được đối chiếu từ workbook AIM đã duyệt, `BIM_Data_Mapping.csv`, `cau_kien_duong_sat.xlsx`, từ điển UTTVR và kết quả nghiên cứu Rail Baltica, Crossrail ABS/AD4 và IFC 4.3. `Tools/BIM/unified_profile_catalog.py` nối từng loại registry với bộ trường, đồng thời dùng lại FieldKey cho các cặp đã xác nhận cùng nghĩa. [Nguồn nghiên cứu](<Railway_BIM_Data_Research.md>)
- Giá trị seed đến từ catalog ray, catalog hạ tầng, catalog SO 201 và số liệu tuyến đã đối chiếu. Hai catalog hạ tầng ánh xạ qua đúng LegacyAssetID đã đăng ký. Giá trị bao local X/Y/Z và bao hình học theo catalog SO 201 có FieldKey riêng, được quy đổi từ m sang mm và khóa sửa. Bề dày thiết kế, khối lượng và số liệu nghiệm thu vẫn cần chứng từ riêng.
- Báo cáo chất lượng đo `Known`, `Unknown` và `NotApplicableInTypeProfile` trên các ô thuộc hồ sơ từng loại. Giá trị ngoài phạm vi từng loại được loại từ bước tạo cột. Các ô rỗng do loại trừ phạm vi không được tính thêm hàng triệu lần vào thống kê. Danh sách FieldKey cuối dòng chỉ ra các trường nghiệp vụ chưa có giá trị ở hồ sơ đại diện.
- Không có nhật ký kiểm tra hoặc bảo trì được tự tạo trong seed. Tab **Vòng đời** và sheet `NhatKy` tiếp nhận các lần ghi nhận về sau theo EventID và AssetID.

## Bằng chứng và phục hồi

- Cấu hình và dữ liệu seed nằm ở `Assets/Resources/UttUnifiedBimSeed.bytes`. Tệp tạo seed nằm ở `Tools/BIM/build_unified_seed.py`.
- SQLite ứng viên nằm ở `UserData/QuanLyVongDoiTaiSan.Unified.db`. Workbook rà soát hồ sơ theo loại ở `outputs/BIMUnifiedReview/YTHL-BIM-AIM-REVIEW-PROFILES.xlsx`, kèm snapshot để tái lập so sánh ba chiều trên đúng SQLite ứng viên này.
- Snapshot nhất quán của SQLite cũ ở `Backups/BimUnifiedCheckpoint/QuanLyVongDoiTaiSan.sqlite.gz`. SHA-256 bản giải nén là `9430fd6ddd7d83b41d6950a8063d3e1b9dff4fdc1a927107cc7688184ca608d9`. Legacy Desktop và IndexedDB được giữ riêng. Dữ liệu lịch sử cũ chưa đủ bằng chứng nguồn để tự nhập.
- Đối chiếu SHA-256 984 tệp thuộc baseline scene/hình học, không phát hiện tệp thay đổi. Log kiểm thử Unity nằm ở `Temp/BimUnifiedEngineResults.txt`, `Temp/BimUnifiedDiffResults.txt` và `Temp/BimUnifiedPlayResults.txt`.
- Dọn hai output kiểm thử của đợt này đã được thay thế, thu hồi 1.125.111.031 byte. Các bản Web đã có trước nhiệm vụ, các kho dữ liệu và cache Unity được giữ.
- Sau kiểm thử bộ hồ sơ mở rộng, đã dừng server và Chrome thử riêng, dọn 1.479.126.260 byte cache Chrome và 1.060.207.645 byte bản build thử đã được thay thế. Giữ hồ sơ Chrome/IndexedDB và các workbook tải xuống dùng làm bằng chứng.

## Kiểm thử Web

- Build rà soát mới ở `Builds/UTTVR_BIM_Profiles_Review_Web`. URL phải bật `bimUnified=preview` để kết nối kho preview. Người dùng đang dùng kho cũ vẫn tiếp tục luồng hiện có.
- Chrome headless trên máy phát triển, 1280 × 720, mở Viewer từ menu Web. Xuất toàn tuyến 21,55 s, xem trước lại cùng workbook 44,11 s với 0 thay đổi. Bộ nhớ managed tăng khoảng 57,5 MiB lúc xuất và 154,4 MiB lúc preview. Trong mẫu chung 2.465 lần gọi animation frame, p95 là 108,3 ms, frame dài nhất khoảng 6,02 s. Đây là số đo tác vụ Excel của phiên Chrome này.
- Chrome đã xác nhận lưu snapshot xuất và ghi thay đổi bằng IndexedDB. Xem bằng chứng gần nhất ở `Temp/BimUnifiedFinalWebEvidence/result.json` và ảnh cạnh log.
- Kiểm định ba workbook tải từ Chrome xác nhận `TK.StiffnessMin` của `YTHL-D06-TRK-TR-PAD-000001` từ `?` thành `37.125 kN/mm` sau reload, rồi thành ô trống khi xóa và reload lần nữa. Đây là dữ liệu kiểm thử trong hồ sơ Chrome riêng.
- Chrome hủy được tác vụ xuất mà không sinh file tải xuống. Khi mô phỏng quota còn 0 byte, trình chọn Excel từ chối đọc và hiển thị thông báo dung lượng. Sau khi bỏ mô phỏng, nhập và reload tiếp tục được.
- Bản rà soát trước bộ hồ sơ 562 trường từng ghi log lặp `NullReferenceException` sau Apply. Bản hồ sơ mở rộng thu hẹp refresh và bỏ chọn đối tượng UI trước khi đóng hộp thoại. Lượt Chrome sau thay đổi có 0 exception thuộc các loại theo dõi và lưu lại đúng dữ liệu.
- Lượt Chrome bộ hồ sơ mở rộng giữ nguyên giá trị thử `37.125` khi nâng schema, cập nhật `45.625` và đọc lại đúng sau reload. Xuất toàn tuyến 24,60 s, preview nguyên trạng 50,44 s. Peak managed tăng khoảng 193,1 MiB khi preview. p95 animation frame 109,6 ms, lớn nhất 7,22 s. Kiểm miền tối thiểu/danh định/tối đa đã đạt trên Unity. Bằng chứng tại `Temp/BimProfileWebEvidence/`.
- Bản build rà soát mới nhập cột `Bề dày rà soát QA` vào Thiết kế trong Chrome. Sau reload, workbook tải xuống có cùng FieldKey, kiểu `Number`, đơn vị `mm` và số `12.75` trong đúng hồ sơ. Xuất lại mất 25,20 s. Lượt này có 0 lỗi runtime thuộc loại theo dõi. Bằng chứng tại `Temp/BimProfileValidatedWebEvidence/`.

Để mở build rà soát, chạy lệnh dưới đây tại thư mục dự án. Mở `http://127.0.0.1:8799/?offline=1&bimUnified=preview` và chọn Quản lý vòng đời tài sản trong menu.

```powershell
node Documentation/PlatformCompatibility/WebTests/serve.mjs Builds/UTTVR_BIM_Profiles_Review_Web 8799
```
- Theo dõi các cổng nghiệm thu trong `Documentation/BIM_Rebuild_Acceptance.csv`. Chỉ quyết định cutover và phát hành `YTHL-BIM-AIM-R0001.xlsx` sau các phép thử bắt buộc và xác nhận T30.
