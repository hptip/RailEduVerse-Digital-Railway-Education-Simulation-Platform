# Nguồn gốc AIM 2.0

- **MODEL_MEASURED** lưu catalog, key, trục, đơn vị và phương pháp đo. Tách bao mô hình khỏi chiều dài chế tạo, kích thước thiết kế, thể tích và khối lượng.
- **DERIVED** lưu công thức, đầu vào, phiên bản phép tính và đơn vị. Lý trình chỉ kế thừa ở mức phạm vi nếu catalog cung cấp khoảng chung.
- **REFERENCE** lưu tài liệu, phiên bản và phạm vi áp dụng. Tài liệu Rail Baltica và Network Rail dùng để định hướng trường. Chưa gán các trị số của tuyến khác cho YTHL.
- **SIMULATED** lưu kịch bản, phiên bản, giả định và ngày hiện trạng. Các sự kiện, số đo và chi phí tạo cho đào tạo phải truy vết được về kịch bản.
- **UNKNOWN** biểu diễn trường áp dụng còn thiếu giá trị. Not Applicable và Not Yet Due có nghĩa riêng. Số 0 và FALSE là giá trị đã biết.

Từ điển giai đoạn này có trường dự thảo cho từng loại registry. Các trường cần được kiểm định ý nghĩa và phạm vi áp dụng tới từng mẫu, đặc biệt các lớp IFC phân loại rộng và nhóm phụ kiện hỗn hợp. Chưa gán ngưỡng an toàn, cấp bê tông, mác thép, điện áp hay tải trọng.
