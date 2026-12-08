# Quyết định ở checkpoint hiện tại

**CP02.** Phạm vi 49.208 hồ sơ đã được chấp nhận cho việc xây dữ liệu. Phần chưa định danh theo dõi riêng. Candidate v2 giữ v1 độc lập, triển khai quy trình giả lập theo scope và bổ sung preview chỉ đọc trong Editor. Đọc trực tiếp Backups bị giới hạn ACL. Sử dụng SQLite Backup API để tạo bản thử trong Temp, không sửa quyền. Các quyết định CP01 được lưu bên dưới.

1. Nhiệm vụ AIM 2.0 dùng database nghiệp vụ mới. Dữ liệu mô phỏng cũ được giữ trong backup và kho Viewer hiện hành. Seed shadow lấy identity từ checkpoint đã so khớp với catalog và đo hình học từ nguồn, bỏ qua các giá trị nghiệp vụ cũ.
2. Giữ Unity và SQLite, VFS/IndexedDB hiện hành. Các thử nghiệm CDE Python trước đó chưa được đăng ký vào backend và chưa được chọn cho AIM 2.0. Chưa có cơ chế đồng bộ server.
3. Tách ownership logic và vị trí Visual của C056. Giữ hai ga cấp công trình và chờ bằng chứng cho các chi tiết chưa có danh mục.
4. Làm schema identity riêng để kiểm định sớm đường copy và phục hồi. Các phần nghiệp vụ được thêm sau khi chốt từ điển và yêu cầu thông tin.
5. Chưa đổi nhánh trong worktree đang có thay đổi trước đó và Git metadata chỉ đọc. Giữ trạng thái riêng bằng checkpoint kiểm định và báo cáo.
