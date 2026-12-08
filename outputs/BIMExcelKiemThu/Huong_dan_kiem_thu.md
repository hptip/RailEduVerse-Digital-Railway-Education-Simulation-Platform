# Kịch bản kiểm thử Excel BIM

Mở đúng cửa sổ **Chrome kiểm thử UTTVR** đã được mở sẵn. Nếu đóng cửa sổ, chạy `Mo_Web_Kiem_Thu.cmd` trong thư mục này để mở lại đúng hồ sơ Chrome. Các workbook gắn với bản đối chiếu tại địa chỉ `http://127.0.0.1:8800/` trong hồ sơ đó.

Trong menu Web, mở **Quản lý vòng đời tài sản**. Dùng nút **Nhập Excel**, đọc hộp xem trước rồi bấm **Áp dụng đã chọn** khi kịch bản yêu cầu. Các thay đổi thử lưu riêng trong hồ sơ Chrome kiểm thử.

| Tệp | Cách thử và kết quả mong đợi |
| --- | --- |
| `00_Goc.xlsx` | Workbook gốc xuất từ Web, gồm 49.208 tài sản. Mở `01_DanhMuc` để lọc loại và tìm AssetID. Nhập lại sẽ báo **Không có thay đổi**. |
| `01_Doi_ten.xlsx` | Xem trước thấy hai thay đổi **Tên tài sản**. Áp dụng rồi tìm `YTHL-D06-TRK-TR-PAD-000002` và `YTHL-D05-BRG-00-BEM-000001` để kiểm tên mới. |
| `02_Sua_thong_so.xlsx` | Áp dụng hai giá trị thiết kế thử trên `YTHL-D06-TRK-TR-PAD-000003`. Chiều rộng 152 mm và bề dày 10,5 mm. Xem tại **Vòng đời → Thiết kế**. |
| `03_Them_cot.xlsx` | Áp dụng một trường số mới **Dung sai bề dày thử** với giá trị 0,75 mm cho `YTHL-D06-TRK-TR-PAD-000004`. Kiểm trường xuất hiện tại **Thiết kế** và trong workbook xuất sau đó. |
| `04_Nhat_ky.xlsx` | Áp dụng một sự kiện thử tại **Vận hành** cho `YTHL-D06-TRK-TR-PAD-000005`. Nhập lại cùng tệp sẽ báo **Không có thay đổi**. |
| `05_Sai_AssetID.xlsx` | AssetID có đuôi `999999` sẽ bị báo lỗi. Nút áp dụng bị khóa. |
| `06_Sai_don_vi.xlsx` | Bản thử ghi chiều rộng theo kg. Xem trước sẽ báo lỗi đơn vị và khóa áp dụng. |
| `07A_Xung_dot_gia_tri_41.xlsx` | Áp dụng độ cứng tĩnh tối thiểu 41 kN/mm cho `YTHL-D06-TRK-TR-PAD-000001`. Chờ thông báo đã lưu. |
| `07B_Xung_dot_gia_tri_47.xlsx` | Chạy ngay sau 07A. Xem trước phải hiện **Xung đột**, với giá trị lúc xuất là `?`, hiện tại là 41 và Excel mới là 47. Chọn **Hủy** để giữ 41 hoặc **Dùng Excel** rồi áp dụng để chọn 47. |
| `08_Xoa_thuoc_tinh.xlsx` | Áp dụng để chuyển trường chiều rộng đang là `?` của `YTHL-D06-TRK-TR-PAD-000008` thành không áp dụng. Trường sẽ ẩn ở chế độ xem. Khi xuất lại, ô tương ứng để trống. |

Các tệp 01–08 dùng những hàng cần cho từng kịch bản. Việc lược bớt các hàng và sheet còn lại giữ nguyên dữ liệu của chúng. Riêng 07A và 07B phải chạy theo thứ tự.

## Tự tạo một bản thử trong Excel

1. Sao chép `00_Goc.xlsx` và làm việc trên bản sao.
2. Trên `01_DanhMuc`, tìm AssetID rồi làm theo cột **Sheet nhập liệu**. Chỉnh tên ở sheet loại như `TS_TRK_PAD`.
3. Để nhập số, dùng đơn vị trên tiêu đề cột. Để thêm cột thử, dùng tiêu đề dạng `Thiết kế | Dung sai bề dày thử | Số | mm`. Để trống dòng mã ẩn của cột mới.
4. Giữ nguyên mã tài sản, mã cha, mã đoạn, dòng khóa cột ẩn và sheet `99_Metadata`. Lưu bằng định dạng `.xlsx` rồi nhập bản sao.
5. Nếu dùng hồ sơ Chrome hoặc địa chỉ Web khác, xuất một workbook mới từ đúng nơi đó trước khi tạo bản thử. Công cụ `Tools/BIM/make_excel_scenarios.py` nhận đường dẫn workbook vừa tải và một thư mục đích mới.

Các số và nhật ký trong tệp thử là dữ liệu QA.
