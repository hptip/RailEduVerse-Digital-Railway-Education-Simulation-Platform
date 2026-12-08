# Backup và phục hồi

SQLite v4 được tạo từ backup SQLite v3 trong đường dẫn riêng. Gói database có SHA-256 theo tệp để kiểm phát hành và manifest logical cho từng bảng. Bản v3 đã duyệt có SHA-256 được ghi trong manifest. Công cụ validator chạy từ gói v4, dùng các fingerprint identity đã xác minh và không cần SQLite v1.

Tắt Viewer trước khi thay đường dẫn bản thử. Sao lưu kho đang mở bằng SQLite Backup API để giữ giao dịch đã commit. Phục hồi vào đường dẫn mới, chạy integrity, foreign keys và đối chiếu mã tài sản trước khi dùng. Trên Web, kiểm dữ liệu IndexedDB theo đúng origin trước khi nâng cấp. Không đổi định danh origin trong cùng một kiểm thử persistence.

Ứng viên player dùng AIM2_Working_v4.sqlite và seed chỉ dùng khi chưa có tệp. Schema/registry không hợp lệ báo lỗi rõ. Khi tái cài hoặc tái phát hành cùng v4, giữ working DB. Kiểm thử nâng phiên bản working DB qua v5 và rollback khi có version mới chưa có trong checkpoint này.
