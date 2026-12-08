# Kiến trúc hiện hành

Repo RailEduVerse tại `F:\GITHUB\UTTVR`, baseline `fb82184e253ab08c4451de0d63492296249dd062`, nhánh `main`, Unity 6000.3.0f1. Worktree đã có thay đổi Viewer, bridge binding, SQLite, hai sidecar Classroom và các tệp công việc trước. Git LFS có mặt nhưng `git lfs status` không chạy được bước làm mới Git index trong môi trường hiện tại. Chưa tách nhánh hay commit.

- **Tuyến chạy tàu.** `YenTuHaLongXanh.unity` có danh sách scene additive riêng, Zone_010–026. Streaming và microchunk là lớp nạp và render. Số Zone và số batch hiển thị độc lập với tài sản BIM.
- **BIM Viewer.** Unity AssetDatabase xác nhận scene `QuanLyVongDoiTaiSan.unity` tham chiếu trực tiếp ba catalog ray Z021, hạ tầng production và SO201 Seven Span. `RailwayBimZoneViewer` dùng prefab Viewer theo Zone. `InfrastructureDetailedLoader`, `BimAssetProxy` và `BridgeBimIdentity` dẫn từ đối tượng chọn tới identity. `RailwayBimDashboard`, `RailwayBimTree` và controller hiển thị cây và hồ sơ.
- **Dữ liệu.** `RailwayBimController` còn đường mở kho cũ. `RailwayBimController.Unified.cs` và `UttUnifiedBimStore` dùng unified SQLite trong luồng preview. Seed nén GZip nằm trong Resources. Web preview mở bằng `bimUnified=preview`. `UttWebLinker` đổi cấu hình sang hàng đợi sync SQLite, qua VFS/IndexedDB trong cùng origin. Các bản lưu PC, Web và Quest chưa có cơ chế đồng bộ liên thiết bị được xác nhận.
- **Excel.** `UttUnifiedBimWorkbook` triển khai snapshot và so sánh ba phía. `UttBrowserWorkbook` và `UttWorkbook.jslib` là điểm cần kiểm tra giới hạn đọc và bộ nhớ trước khi bổ sung workbook AIM 2.0.
- **Phân hệ riêng.** Classroom backend và database tài khoản/lớp học nằm ngoài ownership. Pilot CDE Python từ yêu cầu trước còn rời và không được ghép vào runtime trong AIM 2.0.

Đã dùng lại kiểm định inventory của `Tools/BIM/build_unified_seed.py`. Đợt này đối chiếu identity với catalog/scene hiện tại. Các kết quả Web cũ ở `BIM_Rebuild_Status.md` chỉ làm baseline khi hồi quy.
