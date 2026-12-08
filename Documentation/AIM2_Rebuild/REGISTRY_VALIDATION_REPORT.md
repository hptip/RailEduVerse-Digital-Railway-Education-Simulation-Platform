# Kiểm định registry

**PASS trong phạm vi danh mục đã đăng ký.** Đối chiếu 49.208 AssetKey, AssetID, khóa cha và binding với inventory đã duyệt, ba catalog Unity và các tệp scene tham chiếu. Có 47.766 lá thuộc 41 loại, 1.442 hồ sơ cấp cha và tổng 57 loại.

| Đoạn | Cấu kiện lá |
| --- | ---: |
| D01 | 856 |
| D02 | 5.756 |
| D03 | 5.698 |
| D04 | 1.048 |
| D05 | 1.342 |
| D06 | 33.066 |

- Z021 có 334 block, 34 phân đoạn và 99 part catalog cho mỗi block. Lần kiểm đầu gom nhầm 34 ID phân đoạn vào block vì hai danh sách dùng chung trường `id`. Đã giới hạn parser theo từng mục YAML và chạy lại.
- Catalog SO 201 có 196 occurrence với khóa occurrence duy nhất. Bộ kiểm kê lưu `SourceGlobalId` riêng. 196 ID từ prefab Detailed khớp từng khóa occurrence của catalog và đều có Renderer. Prefab truy vết về `Bridge_SO201.dae`. Unity cũng xác nhận đủ 99 mesh chi tiết ray và 334 mesh overview tham chiếu, 167 block mỗi bên TR/TL.
- Unity mở preview Zone_010 và Zone_026, resolve GUID/fileID thành `Station_Start_TrainRide` và `Station_End_TrainRide`. Mỗi root có một MeshRenderer trong cây con. Giữ hồ sơ cấp công trình.
- C056 có 10 binding lưu OwnerZone Zone_015 và VisualZone Zone_016, 7 cửa hầm và 3 mối nối. Unity trả cùng GUID/fileID cho hai mesh trong scene Zone_016 và prefab Viewer Zone_016. Vị trí world của prefab Viewer dùng gốc khác với scene tuyến. Giữ placement và hai trường ownership như hiện trạng.
- 143.298 dòng kích thước đo từ bao catalog. Ray lấy gấp đôi local extent, hạ tầng và cầu lấy `modeledBounds`, đổi m sang mm. Các giá trị là kích thước bao hình học. Hình học nguồn và scale scene giữ nguyên.

Chưa kiểm hết đối tượng ngoài catalog và hành vi tải chi tiết từng occurrence trong Play Mode. Các phạm vi này nằm trong `UNVERIFIED_ASSETS.csv` và chưa đủ điều kiện cấp ID mới.
