# Lộ trình Sol
TASKS.json là checklist máy đọc cho từng gói; các đường dẫn FilesToCreate là đích đề xuất, dùng partial hiện hành nếu đủ chức năng. Ghép WP01–04 thành lần bàn giao quản lý độc lập; WP05–07 bàn giao ghi hồ sơ và lịch sử; WP08–10 bàn giao Excel và liên thông đã đo. Chạy test ID của từng gói trước khi mở gói phụ thuộc.

- **WP01 Data contracts và repository** — Đưa truy vấn bảng và export về cùng spec. thêm cursor và thứ tự ổn định. đo EXPLAIN trước/sau. Nghiệm thu AT001, AT002.
- **WP02 Danh mục và ma trận** — Triển khai namespace và trạng thái. resolve rule theo lớp. thêm sửa ngừng dùng có revision và audit. Nghiệm thu AT003, AT004.
- **WP03 Shell và cây** — Thêm entry chỉ dữ liệu. lazy-load subtree. khôi phục path và selection sau điều hướng. Nghiệm thu AT005, AT006.
- **WP04 Bảng và hồ sơ** — Pool hàng và cột nhìn thấy. lưu filter/sort/width. liên kết cùng asset và kiểm quyền ngay khi mở. Nghiệm thu AT007, AT008.
- **WP05 Mẫu và sửa hàng loạt** — Join giá trị hiệu lực theo tập. preview affected/excluded. kiểm lại revisions rồi commit và làm mới bảng. Nghiệm thu AT009, AT010.
- **WP06 Sáu giai đoạn** — Đọc hồ sơ đúng cấp. dựng projection từ event. hiển thị timeline và supersession. rebuild thử. Nghiệm thu AT011, AT012.
- **WP07 Kiểm tra và bảo trì** — Form theo phương pháp. ghi số đo, phát hiện và kết quả trong transaction. xử lý phát lại EventID. Nghiệm thu AT013, AT014.
- **WP08 Trao đổi Excel** — Nối bốn chế độ với spec. stream các phần. map vào staging và so B/C/I. áp dụng hoặc hoàn tác rồi reopen. Nghiệm thu AT015, AT016.
- **WP09 Liên kết Viewer** — Viewer chỉ đọc. truyền context. chờ zone và binding trước focus. phục hồi camera và hủy request cũ. Nghiệm thu AT017, AT018.
- **WP10 Nghiệm thu tích hợp** — Chạy fixture, migration trên clone, Editor, PC và Web. lưu bằng chứng thao tác thật. đối chiếu hash bảo toàn. Nghiệm thu AT019, AT020.

## Protocol hiệu năng và cổng phát hành
S50K dùng bản v4 đã fingerprint. S100K và S1M là DB benchmark tách biệt: nhân các nhánh, cấp khóa/alias riêng biệt, giữ distribution loại, số con, mẫu dùng chung và tỷ lệ override/event đo từ S50K. Giữ một nhánh nhiều con để test tail latency. Không tạo model. Ghi CPU/RAM/ổ đĩa, phiên bản runtime, browser, isolation, origin, quota, hash seed, mã build. Một cold run sau mở DB và 30 warm run, median/p95; reset clone giữa các phép ghi. Native và Web có time-to-first-page và end-to-end riêng. Dùng SQL tracer để đếm statements, process peak working set, Unity Profiler managed/GC, browser heap/WASM, quota IndexedDB và long tasks. Đo profile/resolve đủ bảy nhóm, tree, tìm, trang đầu/cuối, 1k thay đổi, 10k dòng XLSX, stage/preview/apply/undo, cancel khi đang đọc và khi chuẩn bị commit. So cùng dữ liệu và thiết bị. Không dùng JS heap làm tổng bộ nhớ.

Mốc đề xuất S50K SQL warm: p95 <= max(2 × baseline đo trên cùng máy, 5 ms), substring <= max(2 × baseline, 20 ms). UI desktop trang đầu p95 ≤250 ms, thao tác hủy phản hồi ≤250 ms, grid không instantiate theo toàn bộ tập kết quả; budget Web ban đầu peak tăng ≤128 MiB cho job 10k dòng, hiệu chỉnh sau số đo đầu tiên có phê duyệt. Mục tiêu query count cho trang liên quan properties ≤8 statements/batch, độc lập số ô. S100K/S1M: thêm index sau EXPLAIN, báo latency thực, không quảng bá support khi chưa pass PC/Web. Dữ liệu lớn chia part theo kích thước và quota đo được. 
