# WebGL

## Bản sửa ngày 04/12/2026

`Builds/AIM2_CP04/WebGL_V4Fix` build thành công với 0 lỗi. Bản trước tái hiện lỗi `Could not find file ... AIM2_Working_v4.sqlite.<id>.tmp` khi chọn ray và mở Thông số. SQLite `idbvfs` tạo thư mục chứa các trang dữ liệu, trong khi bootstrap kiểm tra và đổi tên như tệp thường. Bản sửa dùng thao tác thư mục cho WebGL và đồng bộ seed sau khi chuyển vào vị trí làm việc.

Trên bản WebGL thật qua `127.0.0.1:8894`, console ghi `[AIM2] SQLite v4 ready.`. Hồ sơ `YTHL-D06-TRK-TR-RAI-000001` hiện mã và số đo bao X 125,120 mm trong Thông số. Vòng đời hiện dữ liệu quy hoạch. Đã xác minh đọc hồ sơ v4. Chưa nghiệm thu nhập Excel hay lưu thay đổi qua lần mở lại trong lần sửa này.

## Kết quả trước bản sửa

**Build PASS.** Unity tạo bản WebGL tại `Builds/AIM2_CP04/WebGL` trong 934 giây, 1.083.695.057 byte theo BuildReport, 0 lỗi và 1.063 cảnh báo. Có 24 scene gồm 17 Zone và Viewer ở đầu. HTTP loopback trả 200 cho seed v4, 22.022.760 byte, với `application/octet-stream`. SHA-256 seed sau giải nén khớp SQLite v4. Log build ghi nhận script Decal Projector bị thiếu trong UTTCampus. Scene đó nằm ngoài phạm vi sửa của CP04.

**Player BLOCKED.** Tab WebGL tới màn tải Unity và phát ra cảnh báo đồng bộ filesystem. Các lần đọc tiếp theo hết thời gian và công cụ Windows dừng vì không xác minh được URL của Chrome. Chrome headless từ shell cũng lỗi khởi tạo GPU (`0xc0000022`). Chưa xác nhận Viewer mở DB v4, sửa dữ liệu, reload, IndexedDB, quota hoặc thao tác Excel trong trình duyệt. Build và HTTP 200 chỉ xác minh bản phân phối, không xác minh runtime.

Để nghiệm thu, chạy server theo hướng dẫn triển khai, mở với `?offline=1&aim2=preview`, thực hiện UAT-01 và UAT-03 rồi reload trên cùng origin. Đối chiếu giá trị đã lưu và khóa `AIM2_Working_v4.sqlite` trong IndexedDB trước khi đánh dấu đạt.
