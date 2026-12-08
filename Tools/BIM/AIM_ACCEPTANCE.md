# Nghiệm thu tự động RailEduVerse AIM

Từ gốc UTTVR, chạy bằng Python 3 trên Windows. Runner dùng compiler của Unity và các assembly đã có trong Library của project.

```powershell
python Tools/BIM/run_aim_acceptance.py --editor F:/6000.3.0f1/Editor --seed Temp/AIM2_Master_A_Revision1.sqlite
```

Runner tạo một thư mục riêng dưới `Temp/AIM_Acceptance`. Mỗi ca biên dịch C# hiện tại rồi chạy trên bản sao SQLite riêng với workbook thật. Tệp nguồn mở chỉ đọc. Runner kiểm tra version, khóa ngoại, integrity và mã băm bảo vệ AssetKey, alias, bộ đếm, binding và phép đo hình học trước và sau. File `TEST_RESULTS.csv` và `results.json` ghi kết quả từng ca. Exit code 1 khi có lỗi. Database của ca thất bại được giữ để chẩn đoán. Log, workbook và kết quả đều để lại trong thư mục chạy.

Ba nhóm nghiệp vụ gồm thông số trên năm loại tài sản, nhập kết quả kiểm tra và nhập kết quả bảo trì. Ca kiểm tra lỗi bao gồm quyền, đơn vị, phiên bản, xung đột, giao dịch dở dang, nhập lại và đọc từ kết nối SQLite mới. Hoàn tác workbook thông số được kiểm tra. Hai nhóm sự kiện dùng quy tắc ghi chờ duyệt.

## Ca giao diện Unity Editor

Trong Classroom Play Mode với bản sao AIM v4, mở Quản lý thông tin. Đặt `UnityEditor.SessionState.SetInt("UITest.AIM.PointerStage",0)` rồi chạy `Tools/BIM/aim_editor_pointer.cs` qua Unity `script eval` bảy lần. Mỗi lần kiểm một trạng thái qua tọa độ màn hình, lớp raycast trên cùng và handler nhận click. Chạy riêng từng lần để Unity hoàn tất bố cục trước khi kiểm tra thao tác tiếp theo. Lần cuối trả `done: true`. Phần nhập chuỗi tìm kiếm được gán qua TMP InputField. Có thể chụp Game View để đối chiếu bố cục cuối.

## Phạm vi kết quả

Báo cáo kèm theo phân biệt native C# và Unity Editor Play Mode. Runner native để trạng thái ngoài nền tảng ở NOT_RUN. Windows Player, WebGL, Quest và kiểm thử tải S100K/S1M cần lần chạy độc lập bằng bản build tương ứng. Kết quả tự động của repo hoặc Editor không thay thế bằng chứng từ các nền tảng đó.
