# AIM 2.0 v3 · Bản thử đào tạo

Giải nén tệp ZIP rồi kiểm checksum SQLite theo BUSINESS_DB_MANIFEST.json. Dùng SQLite 3.37 trở lên, có JSON functions và STRICT tables. Xem hồ sơ bằng SQLite ở chế độ chỉ đọc hoặc tạo bản sao nhất quán để thử chỉnh sửa.

Trong Unity Editor, chọn **Tools → UTT → BIM → AIM 2.0 · Bật bản thử v3** trước Play Mode. Chọn SQLite đã giải nén để tạo bản sao bằng SQLite Backup API rồi mở Viewer. Dùng mục **Tắt bản thử v3** để trở về đường đọc hiện hành. Đóng Play Mode trước khi đổi chế độ. Các thao tác quản lý chỉ viết trong bản ứng viên.

Chạy generator từ thư mục gốc dự án, nơi có v2 đã chấp nhận và Tools/BIM. Sử dụng Python 3.12 trở lên. Gói chứa schema và code generator; generator đọc v2 làm nguồn theo fingerprint khai báo. XLSX offline cần openpyxl.

```powershell
python -B Tools/BIM/build_aim2_v3.py Backups/AIM2_Local/AIM2_BusinessShadow_v3.sqlite
python -B Tools/BIM/test_aim2_regressions.py
python -B Tools/BIM/test_aim2_v3.py
python -B Tools/BIM/report_aim2_v3.py
python -B Tools/BIM/aim2_excel_v3.py --help
```

Luồng XLSX trên bản sao v3 gồm thêm trường có quyền ở cấp D00, xuất phạm vi, mở và sửa giá trị, xem trước, rồi cung cấp checksum của lần xem trước cho apply. Một số thông số danh nghĩa vẫn Unknown và cần căn cứ thiết kế. Không sử dụng dữ liệu này làm ngưỡng thiết kế, vận hành hoặc nghiệm thu an toàn công trình thật.
