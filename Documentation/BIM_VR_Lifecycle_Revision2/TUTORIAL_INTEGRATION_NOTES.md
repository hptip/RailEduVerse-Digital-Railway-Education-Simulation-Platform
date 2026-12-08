# Hợp đồng nối thực hành khảo sát sau khi nhận source

1. Resolve AssetID chính xác từ lựa chọn model. Giữ cùng khóa cho từng lần gửi lại một phiên. Asset có binding cá thể có thể nhận hồ sơ, kể cả khi không nằm trong danh sách đại diện.
2. Ảnh trước/sau được xác nhận và đưa vào kho BIM qua AddTrainingMedia với nguồn VR_EVIDENCE. Nội dung ảnh và vai trò do ứng dụng khảo sát xác định. Hai ảnh phải có nội dung khác nhau.
3. Gọi SaveTrainingPractice với SessionID, AssetID, kịch bản, mã người học, ngày, vị trí bất thường, dấu hiệu, mô tả và phép đo nếu có, công việc, kết quả và hai MediaID. Hàm trả mã hồ sơ vận hành và bảo trì. Nếu nhận lại cùng SessionID với cùng payload, hàm trả lại cùng mã. Nội dung khác trên một SessionID đã dùng sẽ bị từ chối.
4. Hai bản ghi xuất hiện trong tab Vòng đời và dùng hồ sơ mẫu ở chế độ chỉ đọc đối với hiệu ứng của phiên. Reset bài tập chỉ reset trạng thái hiện hành; hồ sơ đã xác nhận nằm trong SQLite.
5. Dữ liệu kiểm thử dùng ảnh Game View cũ làm fixture trước/sau. Các ảnh này không mô tả bảo trì thực tế. QR, camera khảo sát, phép đo có kiểu và công cụ điều khiển tutorial là các bước tích hợp tiếp theo.
