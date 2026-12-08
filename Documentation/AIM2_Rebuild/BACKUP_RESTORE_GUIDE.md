# Backup và phục hồi

Chạy Python 3.12 trở lên từ thư mục gốc. Công cụ chỉ backup hai SQLite BIM bằng SQLite Backup API. Các bản sao nằm trong `Backups/AIM2_Local` và được loại khỏi Git. Manifest ghi kích thước và SHA-256.

```powershell
python -B Tools/BIM/audit_aim2_registry.py
python -B Tools/BIM/build_aim2_shadow.py
python -B Tools/BIM/test_aim2_shadow.py
```

Script audit so sánh checkpoint unified với database hiện hành theo SQL dump. Nếu nguồn đã thay đổi, giữ checkpoint cũ và tạo một checkpoint mới ở thư mục khác sau khi xác minh nguồn. Script tạo shadow kiểm toàn vẹn trước khi đổi tên tệp tạm thành ứng viên. Chạy lại trên cùng checkpoint sẽ đối chiếu lại file đã tạo.

Ca phục hồi tự động tạo bản SQLite khác trong thư mục tạm của riêng tác vụ bằng Backup API. Kiểm tra integrity, FK, fingerprint và số dòng ở bản phục hồi. Hiện Viewer vẫn dùng đường dẫn cũ. Khi triển khai cutover sau này, sao lưu cả kho phụ thuộc của đúng nền tảng, gồm IndexedDB của origin Web, rồi thực hiện restore trên bản thử trước khi đổi đường dẫn mặc định.
