# Kiểm thử Unity CP03

Unity 6000.3.0f1, SQLite 3.50.1. Thử chế độ AIM2 v3 với ba bản sao SQLite riêng trong Temp. Viewer mở `QuanLyVongDoiTaiSan` và sử dụng luồng chọn/định vị/highlight hiện hữu.

- D01–D06: sáu ca định vị trong Play Mode, mỗi ca highlight một renderer. Panel runtime hiển thị đúng AssetID trong mọi ca. Hai ga và hồ sơ cấp tuyến resolve trực tiếp khi Zone đang là Zone_021.
- Mở và điền form qua đối tượng UI uGUI. Gọi các nút gửi, xác nhận kiểm tra, mở phiếu, giao việc và ghi kết quả. Bước xác nhận bảo trì được gọi trực tiếp tại repository với đúng phiếu. CDE được kiểm tại repository với ngày sai và revision lỗi thời, rồi lưu Shared → Published.
- Mở lại bản sao qua SQLiteConnection sau Play Mode. Đọc được phép đo 1,25 mm, phiếu Completed, CDE Published và không có lỗi khóa ngoại. Kết quả khớp service Python trên fixture cùng phiên bản.
- Khôi phục các scene `Zone_018` và `YenTuHaLongXanh` sau test. Không sửa prefab, scene, mesh, spline hoặc streaming.

Bằng chứng trong UNITY_PLAY.tsv, UNITY_CONTRACT.json, UNITY_REOPEN.json và PYTHON_CONTRACT_EXPECTED.json. Đây là Play Mode với event uGUI và repository thật. Chưa nghiệm thu thao tác chuột toàn bộ, PC Player, WebGL, Quest, mọi chế độ 3D hoặc một lượt chạy tàu hoàn chỉnh.
