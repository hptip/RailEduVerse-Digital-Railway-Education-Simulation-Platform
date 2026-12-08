# Mở ứng viên AIM 2.0 CP02

Giải nén `AIM2_BusinessShadow_v2.zip` vào thư mục riêng. Dùng SQLite 3.37 trở lên có STRICT tables và JSON functions. Mở database ở chế độ chỉ đọc. Đối chiếu SHA-256, user_version = 2 và RegistryHash với BUSINESS_DB_MANIFEST.json.

Tái lập từ thư mục gốc project có checkpoint v1:

```powershell
python -B Tools/BIM/build_aim2_business.py Backups/AIM2_Local/AIM2_BusinessPilot_v2.sqlite --pilot
python -B Tools/BIM/test_aim2_business.py
python -B Tools/BIM/build_aim2_business.py Backups/AIM2_Local/AIM2_BusinessShadow_v2.sqlite
python -B Tools/BIM/validate_aim2_business.py Backups/AIM2_Local/AIM2_BusinessShadow_v2.sqlite
python -B Tools/BIM/report_aim2_business.py
python -B Tools/BIM/stage_aim2_unity.py
```

Generator yêu cầu tên đích chưa tồn tại. Chọn tên mới khi thử lại. Các lệnh kiểm thử, báo cáo và tạo bản thử Editor dùng tên mặc định ở trên.

Trong Unity Editor, mở công cụ **Tools → UTT → BIM → AIM 2.0 · Xem thử hồ sơ**. Nhập AssetID hoặc chọn một cấu kiện trong Viewer rồi bấm **Đọc lựa chọn BIM hiện tại**. Chuỗi thử ray có mã `YTHL-D06-TRK-TL-RAI-000020`. Bản thử riêng trong Temp có phép đo 1,25 mm và một phiếu vừa hoàn thành để kiểm persistence.

Các dữ liệu nghiệp vụ là dữ liệu đào tạo. Database mặc định của Viewer và bản build Player dùng cấu hình cũ cho tới khi có nghiệm thu riêng.
