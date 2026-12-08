# Kiến trúc đích
Hai entry qua menu hiện có, giữ login và XR. Explore tải Viewer, prefab, Visual/Detailed và zone theo binding. Manage khởi tạo canvas, font, input, registry session; mở trực tiếp từ đầu chương trình không tải Scene đường sắt. Không tạo database theo Scene. Lối từ Viewer truyền ExploreContext(project,key,scope,tab,cameraBookmark) vào shell; ghi nhớ trạng thái điều hướng, giải phóng Scene nặng khi chuyển sang chế độ chỉ dữ liệu. Quay lại tải Scene, đợi zone owner/Visual, kiểm requestId trước focus. Nếu binding thiếu, trả lại hồ sơ và thông báo.

```mermaid
flowchart LR
 Menu --> Explore
 Menu --> Manage
 Explore --> SelectionContext
 Manage --> SelectionContext
 Explore --> ReadAPI
 Manage --> ReadAPI
 Manage --> WriteAPI
 ReadAPI --> Repository
 WriteAPI --> Repository
 Repository --> SQLite
 Excel --> ReadAPI
 Excel --> WriteAPI
 Explore --> ZoneLoader
```

Application biết khóa, DTO, actor, CancellationToken và interface lưu trữ. Adapter Unity biết RectTransform, camera và GameObject; adapter file biết picker PC, download Web và sync IndexedDB. Domain không gọi Application.dataPath hoặc SceneManager. Khởi tạo database một lần theo phiên; repository kiểm user_version, registry fingerprint, FK. Seed chỉ dùng khi chưa có dữ liệu. Lỗi mở DB hiện tên nguồn và hành động thử lại, tránh rơi sang kho khác. Chọn mặc định sau nghiệm thu reopen v4 có sửa đổi.

SQL transaction là đơn vị nhất quán. Trên Web, sau commit chờ flush bền vững thành công rồi báo đã lưu, giữ receipt pending và retry nếu lỗi quota. Chặn hai tab ghi đồng thời bằng single writer theo origin/database; tab còn lại đọc hoặc chờ. Mọi thay đổi bump revision, invalidates view/profile ở cả hai phân hệ. DTO và spec có version để tương lai thay adapter qua HTTP; PostgreSQL chưa thuộc triển khai.