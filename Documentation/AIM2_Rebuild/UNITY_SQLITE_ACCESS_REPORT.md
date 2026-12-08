# Unity và SQLite · CP02

Tệp v1 tại `Backups/AIM2_Local` tồn tại, kích thước 61.935.616 byte, thuộc tính Archive. Không có WAL/SHM cạnh tệp v1. Windows ACL của tệp v1 chỉ liệt kê SYSTEM, Administrators và OWNER RIGHTS. Thư mục cha có các quyền kế thừa rộng hơn. Editor nhìn thấy tên tệp và kích thước, nhưng kết nối trả CannotOpen và thử đọc/sao chép trả Access denied. Bằng chứng phù hợp với quyền đọc của chính tệp, chưa có bằng chứng tiến trình khác giữ khóa.

Dùng SQLite Backup API tạo bản độc lập trong Temp với ACL kế thừa từ workspace. Không sửa ACL hay tệp v1. Unity SQLite 3.50.1 mở bản sao, trả integrity ok, 0 lỗi FK, 49.208 Assets, 49.208 ModelBinding, 143.298 GeometryMeasurements, đọc được D01–D06 và hai ga. Giao dịch ghi số 26 vào bảng probe, đóng và mở lại vẫn đọc được giá trị đó.

Xem `CP02_IdentityUnityProbe.json` và log kết nối từ CP01. Thử nghiệm database nghiệp vụ dùng một snapshot v2 riêng trong Temp.
