# BIM Final 106

Hồ sơ phục vụ đào tạo, không sử dụng thay thế hồ sơ kỹ thuật thực tế. Bản dựng dữ liệu lấy định danh, liên kết và kích thước bao từ Revision 2. Thông số danh nghĩa, ngày và kết quả nghiệp vụ dùng cho bài tập đào tạo. Nguồn của từng giá trị được lưu trong SQLite và hiển thị trong workbook.

- `BIM_Final_106.sqlite` và thư mục `BIM_Media` đi cùng nhau. Ảnh gốc được giữ ngoài SQLite và kiểm SHA-256 khi mở. Hệ thống giữ khả năng gắn ảnh với tài sản, mẫu, đoạn tuyến và hồ sơ vòng đời. Ảnh QA chỉ được dùng trong bản sao kiểm thử.
- `BIM_Data.xlsx` chứa mười sheet nghiệp vụ và một sheet metadata ẩn. Khi nhập, giữ sheet metadata và các khóa. Ô trống giữ nguyên giá trị. Số đo từ model và nội dung tham chiếu được bảo vệ. Có bước xem trước, kiểm kiểu, sao lưu và áp dụng trong transaction.
- Registry, binding và phép gán loại được giữ để nhận diện và thao tác trên toàn bộ mô hình. Viewer chỉ mở hồ sơ BIM cho 106 tài sản trong danh sách. Bản Revision 2 và các kho người dùng trước đây được giữ riêng để đối chiếu hoặc khôi phục.
- Editor dùng bản làm việc tại `UserData/BIM_Final_106/`. Player khởi tạo từ seed đi kèm và lưu bản làm việc trong dữ liệu ứng dụng. Việc đổi seed không tự ghi đè bản làm việc đã có.
- Chưa nghiệm thu ghi Excel vào SQLite trên WebGL. Nhập Excel có thể xem trước trên Web và ghi trên nền tảng native. Chưa kiểm thử bàn phím, ray, đọc ảnh và nhập Excel trên thiết bị Quest thật.
- Khi cần tái tạo, chạy `Tools/BIM/build_final_106.py` với SQLite Revision 2, thư mục đầu ra mới và tham số `--backup`. Giữ bản sao lưu SQLite cùng thư mục ảnh tương ứng.

Dọn nội bộ 12 mục thử và bản sao trùng, thu hồi 850072372 byte. Giữ bản sao SQLite trước khi chuyển đổi và bản thử roundtrip cuối.
