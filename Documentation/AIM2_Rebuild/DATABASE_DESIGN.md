# Database shadow AIM 2.0

## CP02 · Schema nghiệp vụ v2

Backup API dùng v1 làm nền, sau đó áp migration `Tools/BIM/aim2_business_v2.sql` vào tệp mới. Script sinh dữ liệu tải những mốc trong SCENARIO_CONFIG.json và áp khóa ngoại. Candidate giữ các bảng identity bằng trigger chỉ đọc, mở rộng type/instance, cung ứng, giao việc, lifecycle và CDE. Revision CDE giữ digest/author bất biến, quyết định và audit chỉ được ghi nối tiếp qua service. Tệp DB trực tiếp là môi trường đào tạo offline, không phải kho phân quyền máy chủ.

Mỗi gói vật tư/lắp đặt có quan hệ với nhiều cấu kiện. Kế hoạch và cost quản lý theo scope hoặc phiếu, lịch sử không cộng dồn lặp trên con. Lô không được áp cho hạng mục không vật lý. Quan hệ layout v1 giữ nguyên. ReplacementStock cung cấp ID nghiệp vụ cho bài tập thay thế, không tự phát sinh AssetKey hoặc liên kết 3D.

Xem DATA_DICTIONARY.md. Nội dung dưới đây là baseline đã bàn giao tại CP01.

## CP01 · Identity shadow

Schema v1 nằm tại `Tools/BIM/aim2_schema.sql`. Database được tạo mới trong `Backups/AIM2_Local/AIM2_IdentityShadow_v1.sqlite`. Script copy nguyên vẹn sáu bảng identity rồi đối chiếu EXCEPT theo hai chiều. Schema tạo bảng quản lý class, mẫu, quy tắc thuộc tính và giá trị có kiểu. Giá trị nghiệp vụ mới để trống ở checkpoint này.

| Nhóm | Quyết định |
| --- | --- |
| AssetKey, AssetID, parent, alias và counter | Nhập nguyên từ snapshot identity đã kiểm. |
| Logical section và Runtime Zone | Section thuộc asset. Zone coverage thuộc bảng liên kết và có thể nhiều giá trị. |
| ModelBinding | Bảo toàn representation, reference và ownership của từng dòng. |
| GeometryMeasurements | Mỗi asset/axis có một kích thước bao theo mm, kèm phương pháp đo. |
| AssetTypes và AssetTypeAssignments | Mẫu có khóa riêng và liên kết occurrence. Chờ thư viện mẫu có căn cứ để cấp record. |
| PropertyDefinitions, ClassPropertyRules và PropertyValues | Định nghĩa có kiểu/đơn vị. Cột giá trị phụ thuộc kiểu. Unknown, NotApplicable và NotYetDue biểu diễn độc lập với Known. |

Checkpoint này chưa có các bảng nghiệp vụ sự kiện, vật tư, CDE, báo cáo hoặc snapshot Excel. Native SQLite của Editor là 3.50.1. Phiên bản SQLite trong từng player cần được xác minh trước khi chọn triển khai DDL này trong runtime.
