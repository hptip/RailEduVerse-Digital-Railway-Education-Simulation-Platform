# RailEduVerse – Bàn giao: Thực hành bảo trì, UI/UX Web – VR, hiệu năng

Ngày 08/12/2026. Trạng thái: **chưa commit, chưa push** (chờ người dùng kiểm thử).

## 1. Việc đã làm

| Phần | Nội dung | File chính |
|---|---|---|
| Dọn scene Thực hành bảo trì | Bỏ 34 đoạn ray BIM Z021 ngoài rào, ray Track_Right/Left, cột + dây điện cũ; thay bằng 10 cột `pole.prefab` (model Yên Tử, 45 m/cột, cách tim đường 2,6 m) và dây tiếp xúc + dây treo gộp 1 mesh. Gắn vào trình dựng scene. | `Editor/RailPracticeSceneTrim.cs`, `RailPracticeSceneBuilder.cs`, `RayPipeline.cs` (bước `trim`) |
| A. Khảo sát nghiệp vụ | Phiếu giao nhiệm vụ (phạm vi, trình tự, an toàn) → quan sát → cờ vàng nghi vấn → kiểm tra bằng 5 dụng cụ (số đo theo tình trạng thật) → xác nhận (loại, mức độ, đề xuất; **phải đo trước**) → ảnh chi tiết + ảnh tổng thể → hồ sơ (xem lại, tới vị trí, xoá, nộp). Chấm: loại 50%, căn cứ đo 20%, mức độ 15%, đề xuất 10%, ảnh 5%. | `RailPracticeSurvey.cs` |
| B. Bảo trì thao tác thật | Chọn đúng biện pháp → Quy trình xử lý theo từng loại lỗi: ảnh trước → xe dụng cụ (đủ, không thừa) → giữ để làm sạch / nới / kích / siết (mô-men tăng dần) / mài → cầm – xoay – lắp vào bóng xanh (điểm lắp) / nhấc vật cản ra điểm tập kết → kiểm tra lại bằng dụng cụ đo → ảnh sau → hồ sơ bảo trì. Thao tác sai −2 điểm (tối đa −20). | `RailPracticeProcedure.cs` |
| Hồ sơ | Lưu trên máy (`persistentDataPath/HoSoThucHanh/<phiên>/hoso.json` + JPG) và máy chủ `POST /api/practice/dossier` → `Backend/practice_dossiers/<user>/<phiên>/`. | `Backend/server.py` |
| C. UI/UX Web | Bảng phím gọn theo ngữ cảnh (14 → 10 dòng, bỏ phím trùng F1≈E, gộp phím cùng nhóm); bảng thực hành luôn nổi trên cùng, không bị bảng hướng dẫn che; chữ thống nhất "hồ sơ" thay "cắm cờ / phiếu". | `UttWebView.cs`, `RailPracticeManager.cs`, `RailPracticeExtras.cs` |
| D. UI cho VR | Mọi giao diện Web (Screen Space Overlay) tự chuyển thành **bảng nổi** trước mặt (dùng `XRWorldSpaceCanvas` có sẵn; 1920 px ≈ 1,6 m ở 1,5 m), trỏ – bấm bằng tia tay phải. Một hệ UI duy nhất cho Web và VR. | `XR/UttVrRig.cs` |
| E. Điều khiển Quest | Nút tay cầm → phím ảo ⇒ toàn bộ logic phím Web dùng lại (chung logic). Menu nổi (nút ☰) theo từng scene. Thực hành bảo trì: tia tay phải thay chuột (bấm / giữ cò). | `XR/UttVrRig.cs`, `RailPracticeVr.cs` |
| Hiệu năng, rendering | 3 mức đồ hoạ Thấp / Trung bình / Cao (Web: F9; VR: menu nổi). Quest: foveated rendering cố định, độ phân giải mắt theo mức (giảm thêm 5% ở scene nặng), MSAA 4×, tắt HDR + hậu kỳ, bóng đổ 0/20/35 m, LOD bias 0,6–1,0. Web: render scale 0,7–1,0 (giảm khi màn hình > 2K), MSAA theo mức, bóng 25/50/80 m. Chỉ sửa **bản sao** URP Asset lúc chạy. | `UttRenderProfile.cs` |
| Tắt mô phỏng VR | `XRDeviceSimulatorSettings`: không tự tạo simulator; tắt đối tượng *XR Device Simulator* trong scene Login. | `XRI/Settings/Resources/XRDeviceSimulatorSettings.asset`, `Scenes/Login.unity` |

## 2. Bảng điều khiển Web / VR (Meta Quest 3/3S)

Giữ nguyên các mapping VR đang dùng; chỉ bổ sung, không có nút hai nghĩa trong cùng scene.

| Chức năng | Web | Quest |
|---|---|---|
| Di chuyển | W A S D | Cần trái |
| Quay / nhìn | Chuột | Cần phải trái/phải (quay), quay đầu |
| Trỏ, bấm, tương tác | Chuột trái | **Cò phải** (tia) |
| Giữ thao tác (siết, mài, kích) | Giữ chuột trái | Giữ cò phải |
| Nút chính (màu cam) | Enter | **A** |
| Đóng bảng / quay lại | Esc | **B** |
| Menu chuyển khu vực | E (Khu vực) / F1 | **Y** |
| Menu theo scene | phím tắt riêng | **☰ tay trái** (menu nổi) |
| Nhảy | Space | X (scene đi bộ) |
| Bảng tài sản BIM | F2 | X (scene BIM) hoặc menu ☰ |
| Lái tàu tăng / giảm tốc | W / S | Cần phải đẩy lên / kéo xuống |
| Dừng tàu, về góc nhìn | Space, Home | Menu ☰ |
| Lớp học: bảng lớp, giơ tay, phóng bảng | L, G, Z | Menu ☰ |
| Giảng viên: trình chiếu, slide | P, PageDown/Up | Menu ☰ |
| Thực hành: bảng nhiệm vụ, chụp ảnh, xoay cấu kiện | N, P, R | Menu ☰ |
| Bản đồ, hồ sơ cá nhân, chat | M, E, T | Menu ☰ (bản đồ, hồ sơ) |
| Chất lượng đồ hoạ | F9 | Menu ☰ |

## 3. Kết quả kiểm thử

| Môi trường | Kết quả |
|---|---|
| Unity Editor – playtest tự động `RayPlaytest` (Thực hành bảo trì) | **82/82 đạt**, 0 lỗi Console: khảo sát HD 8/8 bước theo đúng quy trình đo → xác nhận; khoá xác nhận khi chưa đo; số đo đúng/sai; hồ sơ + ảnh; chấm từng tiêu chí; quy trình bảo trì 8 loại lỗi (chuẩn bị thiếu bị báo, chi tiết không sửa ngay); bài được giao 100 điểm khi làm đủ. |
| Biên dịch | Sạch lỗi (Assembly-CSharp, Assembly-CSharp-Editor). |
| XR Simulator | Đã tắt theo yêu cầu – không dùng. |
| WebGL | Build lại thành công 08/12 21:22 (0 lỗi, 10 phút 32 giây, thư mục `Vuild`; đã gồm mã PIN, cầm bằng grip, bảng nổi thu nhỏ). Chạy: `Backend/start_backend.bat` + `node Documentation/PlatformCompatibility/WebTests/serve.mjs .\Vuild 8778` → http://127.0.0.1:8778/ |
| Backend (bản sao CSDL tạm) | Đăng nhập mật khẩu, tạo mã PIN, đăng nhập bằng PIN, dùng lại PIN bị từ chối, lưu hồ sơ + ảnh: đều đúng. |
| Kính Quest thật | **Người dùng kiểm thử** (Quest Link trong Editor hoặc bản Android). Kiểm tra: bảng nổi đọc rõ, tia bấm nút, A/B/☰/Y, giữ cò siết, đặt cấu kiện, menu nổi từng scene, khung hình ổn định ở mức Trung bình. |

Ảnh giao diện (Logs/): `rp_ui_phieugiao.png`, `rp_ui_kiemtra.png`, `rp_ui_xacnhan.png`, `rp_ui_hoso.png`, `rp_ui_ketqua.png`, `rp_ui_quytrinh_lap.png`, `rp_ui_xedungcu.png`; trước/sau dọn scene: `trim_trongrao.png`, `trim_toancanh.png`.

## 4. Đã xử lý thêm (21:00)

- **Cầm cấu kiện bằng nắm tay (grip) trên VR**: cấu kiện nằm trong tay phải, đưa tới bóng xanh và bóp grip (hoặc cò) để lắp; bấm cần phải để xoay 90°. Vật cản: bóp grip để nhấc, bóp lại ở vòng tập kết để đặt.
- **Bảng nổi lớn** (BIM…): tự thu nhỏ để rộng tối đa ~1,7 m.
- **Đăng nhập kính VR bằng mã PIN**: bản Web → E → Cá nhân → *Tạo mã đăng nhập kính VR* (6 số, dùng 1 lần, hạn 5 phút). Trong kính: nhập mã vào ô tài khoản, để trống mật khẩu, chọn đúng vai trò. API: `POST /api/auth/pin`, `POST /api/auth/login {pin}`.

## 5. Vấn đề còn tồn tại

- Số liệu đo, mô-men, danh sách dụng cụ, mức độ: **minh hoạ**, cần chuyên môn xác minh.
- Chưa audit bằng ảnh Play Mode các scene cần đăng nhập + mạng Fusion (Campus, Classroom, Showroom, Yên Tử, BIM) – cần kiểm thử thủ công trên Web/kính.
- Tần số quét Quest (72/90 Hz) dùng mặc định OpenXR.
- Chat trong VR vẫn dùng bàn phím hệ thống Quest.

## 6. Cập nhật 08/12 23:56 – điều khiển VR tối giản, Bảng điều khiển chung

Nút tay cầm (mọi scene): **cò phải** trỏ – bấm – giữ; **cần trái / phải** đi lại / quay (cần phải lên/xuống khi lái tàu); **Y (hoặc ☰)** một nút bật / tắt: đang mở bảng nào thì đóng bảng đó, không có thì mở **Bảng điều khiển**; **grip** cầm cấu kiện (thực hành); **X** nhảy. A và B không còn gán.

Bảng điều khiển (`UttActionPanel`) dùng chung Web (phím H) và VR: mỗi dòng là một nút bấm được, nội dung theo scene. Đã gỡ khỏi tay cầm các UI cũ: bảng lớp học cũ (A), menu chuyển khu vực cũ (Y), bảng tài sản BIM riêng (X), đổi góc nhìn tàu (B) – tất cả chuyển vào Bảng điều khiển. Bảng chi tiết tàu đổi sang giao diện Liquid Glass, Esc / Y đóng.

## 7. Cập nhật 09/12 00:01 – Y menu tổng, B bảng điều khiển

- **Y** (hoặc ☰) tay trái: **menu tổng** (cá nhân, chuyển khu vực, cài đặt – cùng menu E bản Web); bấm lại để đóng.
- **B** tay phải: **Bảng điều khiển** (nút chức năng của scene); bấm lại để đóng; đang mở bảng khác (bản đồ, bảng lớp, bảng thực hành, chi tiết tàu…) thì B đóng bảng đó trước.
- Trên kính, Bảng điều khiển không lặp mục Chuyển khu vực / Cá nhân (đã có ở Y).
