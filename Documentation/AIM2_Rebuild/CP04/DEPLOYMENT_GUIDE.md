# Triển khai ứng viên v4

Gói SQLite có schema và generator. Từ thư mục gốc project, dùng Python 3.12 trở lên:

```powershell
python -B Tools/BIM/aim2_logical.py AIM2_BusinessShadow_v4.sqlite V4_BASELINE_MANIFEST.json
```

Lệnh đối chiếu toàn bộ schema/tables, integrity và identity. Nó kiểm được gói tách khỏi project, không cần v1. Muốn sinh lại v4, cung cấp đúng v3 đã ký checksum bằng `--source` cho `build_aim2_v4.py`. SHA tệp riêng được dùng kiểm gói phát hành, còn fingerprint logic dùng kiểm tái sinh.

Các bản build ứng viên có đúng một seed gzip dưới tên AIM2_BusinessShadow_v4.seed. Đây là file nhị phân nén, tên đuôi tránh server HTTP tự giải nén. Tệp làm việc AIM2_Working_v4.sqlite nằm ở persistentDataPath của nền tảng. Khi đã có working DB, mở lại không cài seed lần nữa. Dùng bản sao khác để reset. Không xóa IndexedDB hoặc dữ liệu người dùng để xử lý lỗi mở kho.

Standalone dùng tham số `-aim2-candidate`. Web bật thủ công `?offline=1&aim2=preview` và phục vụ bằng HTTP cùng origin. Android có nhánh bootstrap khi build với define UTT_AIM2_CANDIDATE. Trạng thái có build và kiểm thật của từng nền tảng nằm trong báo cáo Player.

```powershell
node Documentation/PlatformCompatibility/WebTests/serve.mjs Builds/AIM2_CP04/WebGL_V4Fix 8894
```

Mở `http://127.0.0.1:8894/?offline=1&aim2=preview`. Giữ nguyên host và cổng để kiểm thử IndexedDB qua lần mở lại.
