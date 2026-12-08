# Checklist quản lý thông tin BIM phục vụ đào tạo

| Hạng mục | Trạng thái và bằng chứng |
| --- | --- |
| Định danh và liên kết model | PASS ở SQLite. Fingerprint sáu bảng registry khớp dữ liệu nguồn. |
| Phân loại và phân cấp | Cây hỗ trợ hệ thống, lớp, mẫu và đại diện. Các mẫu tách theo đoạn cần rà soát trước khi hợp nhất. |
| Kiểu, đơn vị và nguồn | Các trường số, ngày và nguồn có trong workbook. Chiều bao Unity ghi riêng với đơn vị mm. |
| Yêu cầu thông tin theo loại | Dùng catalog trường kỹ thuật của dự án. Cần chuyên gia rà độ đầy đủ từng loại. |
| Vòng đời | Sáu giai đoạn có hồ sơ mô phỏng, mốc thời gian riêng và khóa bản ghi ổn định. |
| Phiên bản và lịch sử | Workbook kiểm tra phiên bản ứng viên; thay đổi ghi SQLite trong transaction có sao lưu. |
| Trao đổi thông tin | Workbook chín sheet và metadata phiên bản. Phạm vi kiểm thử cụ thể nằm trong TEST_RESULTS.csv. |

Checklist áp dụng nội bộ theo định hướng ISO 19650. Kết quả phục vụ mô phỏng đào tạo.
