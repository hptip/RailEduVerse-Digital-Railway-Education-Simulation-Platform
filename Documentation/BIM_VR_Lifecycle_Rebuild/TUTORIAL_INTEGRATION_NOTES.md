# Kết nối chức năng khảo sát với BIM Viewer

- Dùng `AssetID` để ghi hồ sơ và tra cứu. Cổng hiện có là `Aim2CandidateRepository.Resolve`, trả về AssetKey, AssetID và thông tin vị trí. `InformationViewerKey` chuyển về khóa để `RailwayBimController.Locate` chọn và định vị model.
- Dùng quan hệ `AssetTypeAssignments` để lấy mẫu. Khi cấu kiện chưa có hồ sơ riêng, Viewer hiển thị danh tính của cấu kiện và dẫn tới hồ sơ đại diện qua `TrainingRepresentatives`.
- Phân hệ khảo sát có thể giữ SessionID, InspectionID, AssetID, thời điểm, vị trí, mô tả, đơn vị và các đường dẫn ảnh riêng của phiên. Hồ sơ mẫu nằm trong SQLite ứng viên. Dữ liệu khảo sát cần lưu riêng theo phiên để người học có thể làm lại.
- Sau khi nhận mã khảo sát, kiểm chứng luồng tra cứu và định vị trên một tình huống có mô hình và binding đã xác minh. Những thay đổi liên quan khảo sát để dành cho lúc tích hợp mã của thành viên phụ trách.
