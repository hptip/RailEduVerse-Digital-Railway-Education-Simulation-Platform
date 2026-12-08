# Kiểm thử Unity v4

Đã chọn ray D06 trong Viewer đang chạy bằng bản sao v4. Đường chọn và highlight cho một renderer đúng mẫu. Kiểm bằng nút xuất/nhập và preview, chọn thay đổi, ghi một ô rồi hoàn tác. Xem UNITY_EXPORT.json và UNITY_ROUNDTRIP.json.

Repository C# trong Play Mode tạo được kế hoạch đo ngang cho ray và tài liệu WIP với thân revision trong SQLite. Xuất danh mục toàn tuyến bằng writer hiện hành mất 383 ms trong một lần đo Editor, chênh bộ nhớ managed đo trước/sau toàn chuỗi kiểm khoảng 11,45 MB. Kiểm XLSX bằng openpyxl xác nhận 49.208 ID.

Không chạy đầy đủ các thao tác 3D hoặc tuyến tàu trong checkpoint này. Đối chiếu identity model không phát hiện thay đổi schema dữ liệu hình học. Kết quả này khác nghiệm thu Player.
