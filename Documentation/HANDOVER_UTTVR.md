# UTTVR / RailEduVerse – Bản handover cho agent mới

> Cập nhật: 11/12/2026. Người viết: Claude (theo yêu cầu của Duy Anh).
> Đọc hết file này trước khi làm bất cứ việc gì. Sau đó đọc `AGENTS.md` ở gốc repo (luật bắt buộc) và tài liệu chuyên đề trong `Documentation/` liên quan đến việc được giao.

---

## 0. TL;DR – 10 điều phải nhớ

1. **Chỉ đề xuất trước, chỉ sửa code / build khi người dùng ra lệnh.** Khi được hỏi "đề xuất", chỉ viết đề xuất. Không tự build Unity/Web.
2. **Không tự `git commit` / `git push`.** Không xoá `Library/`. Không cài tool trả phí.
3. Thư mục làm việc chính thức: **`F:\Dowloand\UTTVR`** (máy desktop của Duy Anh). **Không** sửa `F:\Dowloand\UTTVR - Copy` (bản sao cũ). `F:\Dowloand\UTTGIT` không phải repo git.
4. Unity **6000.3.0f1**, URP, Git LFS. Repo: `github.com/hptip/RailEduVerse-Digital-Railway-Education-Simulation-Platform`, nhánh `main`.
5. Hai nền tảng: **Web (WebGL)** và **VR Meta Quest 3/3S (Android, OpenXR)**. Một hệ UI duy nhất cho cả hai (Web UI tự chuyển thành bảng nổi trong VR).
6. Phong cách UI đã khoá: **Liquid Glass** (`UttGlass.cs`), màu thương hiệu UTT (indigo + cam, logo UTT), **không dùng gradient**. UI mới phải theo đúng bộ này.
7. Điều khiển Quest đã chốt: **Y = menu tổng** (cá nhân, chuyển khu vực, cài đặt), **B = Bảng điều khiển của scene** (`UttActionPanel`), cò phải = trỏ/bấm/giữ, grip = cầm cấu kiện, X = nhảy. Càng ít nút càng tốt; ưu tiên nút bấm trên bảng thay vì phím tắt tay cầm.
8. Con trỏ Web: giữ **hệ con trỏ gốc của Duy Anh** (chuột tự do / ngôi 1 / ngôi 3, đổi bằng **V**), **không** chuyển sang `UttDesktopCursor` của hptip.
9. Không có XR Device Simulator: VR chỉ test trên kính thật (người dùng tự test). Báo "VR NOT_TESTED" nếu chưa có kính, không bịa PASS.
10. Hạn đề tài (đề cương) **13/1/2027**. Không xây cổng Web riêng; dự án Unity này là phần trải nghiệm 3D/VR + AI của đề tài.

---

## 1. Dự án là gì

**RailEduVerse (UTTVR)**: ứng dụng VR + Web phục vụ đào tạo đường sắt của Trường ĐH Công nghệ GTVT (UTT). Người dùng đăng nhập (sinh viên / giảng viên / quản trị), vào khuôn viên UTT, rồi chuyển giữa các không gian: Lớp học, Showroom, Tuyến Yên Tử – Hạ Long, Quản lý vòng đời tài sản (BIM), Thực hành bảo trì.

**Liên hệ với đề tài nghiên cứu** (file `De_cuong_Gửi nhóm nghiên cứu.docx` trong Claude Project "WEB UTT"):
- Đề tài: hệ sinh thái số phát triển năng lực số ngành đường sắt; hợp phần thí điểm "Dữ liệu số và Quản lý tài sản đường sắt".
- Dự án Unity này phục vụ chủ yếu **Nội dung 4** (BIM/GIS, môi trường 3D Unity, ≥05 học liệu, ≥05 tình huống đào tạo, **01 ứng dụng AI = chatbot hiện có**, ≥01 trải nghiệm VR) và một phần Nội dung 3 (dữ liệu tài sản SQLite/Excel) và Nội dung 5 (kiểm thử, đóng gói).
- Theo quyết định của nhóm: **không làm Nội dung 1** (kiến trúc tổng thể) và **bỏ phần xây Web của Nội dung 2**.
- Nhóm đề tài 3 người: **Dũng** (BIM, viết tài liệu, Excel), **Hùng** (làm phần Dũng giao), **Duy Anh** (phụ trách chung mọi việc còn lại). Hạn hoàn thành **13/1/2027**.

**Nhóm phát triển (README):** GVHD TS. Nguyễn Duy Cương; Phan Anh Hào, Nguyễn Duy Anh, Đinh Cao Hùng, Bùi Đoàn Tiến Dũng.
Tác giả commit trên git: `hptip` (Đinh Cao Hùng – chủ repo), `hao206` (Phan Anh Hào), `Ten cua ban` (chưa đặt git user.name – nhiều khả năng là máy của Duy Anh). Hai người hay sửa song song nên **luôn pull trước khi làm**.

---

## 2. Môi trường làm việc

| Thứ | Giá trị |
|---|---|
| Máy có project | Windows desktop `desktop-gga747t`, user `DuyAnhK76VR` |
| Repo | `F:\Dowloand\UTTVR` (remote `origin` = GitHub ở trên, `main`) |
| Tài nguyên tải về | `C:\Users\DuyAnhK76VR\Downloads` (model .glb/.fbx: `old_worker.glb`, `a_chinese_worker.glb`, Chisa, Master Chief…) |
| Unity | 6000.3.0f1, URP 17.3, Input System 1.20, XRI 3.7, OpenXR 1.19 + Meta OpenXR 2.7, Photon Fusion, glTFast 6.20, Splines, ProBuilder, sqlite-net, NuGetForUnity |
| Backend | `Backend/server.py` (Flask, cổng 5000, SQLite `classroom.db`), venv trong `Backend/venv` |
| Bản Web đã build | `Vuild/` (~736 MB; gói `.data` nén ~900 MB khi build release) |

**Script tiện ích ở gốc repo:**
- `CapNhatProject.bat` – bỏ thay đổi font TMP do Unity tự sinh, `git pull`, `git lfs pull`.
- `ChayBanWeb.bat` – bật backend + `Vuild/serve_web.py` cổng 8080 + mở trình duyệt (file này **chưa commit**).
- `ChayWeb_Offline.bat` – chạy `Vuild` ở cổng 8778 với `?offline=1` (không cần backend).
- Chạy thử Web chuẩn: `Backend/start_backend.bat` + `node Documentation/PlatformCompatibility/WebTests/serve.mjs .\Vuild 8778` → http://127.0.0.1:8778/

**Khi agent làm việc qua cầu nối thiết bị (Claude desktop bridge):**
- Thư mục được mount ở `$HOME/mnt/UTTVR`, `$HOME/mnt/Downloads`.
- Git cần **quyền xoá** trong thư mục repo (file `.lock`); nếu chưa có, `git pull/commit` để lại `.lock` và làm hỏng lần chạy sau. Xin quyền một lần trước khi chạy git ghi.
- Lệnh dài (pull lớn, build) có thể làm cầu nối timeout/mất kết nối; kiểm tra lại `git status` trước khi chạy lại.
- Máy có thể offline; khi đó đọc code từ GitHub (bản `origin/main`), nhớ rằng thay đổi chưa commit trên máy sẽ không có ở đó.

---

## 3. Cấu trúc project

```
Assets/
├── ProjectLopHoc/                 Mã nguồn chính
│   ├── Scenes/                    Login, UTTCampus, Classroom, Showroom, YenTuHaLongXanh,
│   │                              QuanLyVongDoiTaiSan, ThucHanhBaoTri (+ vài bản phụ/thử)
│   ├── Scripts/                   Script runtime (xem bảng mục 5)
│   │   ├── Lifecycle/             BIM vòng đời tài sản (RailwayBim*)
│   │   ├── RailPractice/          Thực hành bảo trì (RailPractice*)
│   │   └── XR/                    VR rig, tay cầm, bảng nổi
│   ├── Features/                  Authentication, Lecture, Presentation, Quiz
│   ├── AIChatbot_Phase3_MetaConnect_Final_Unity6/   Chatbot AI (xem mục 6.7)
│   ├── Editor/                    Công cụ dựng scene, RayPipeline, RayPlaytest…
│   ├── Generated/RuntimeZones/    118 scene Zone_xxx (streaming tuyến Yên Tử)
│   ├── Resources/                 Avatars/ (Chisa, MasterChief), Npc/ (OldWorker.glb)…
│   └── Multiplayer/               Prefab/script Photon Fusion
├── ChiTietSaBan/                  Sa bàn chi tiết (đang TẮT trong build Web ở máy)
├── ShowroomIntegration/           Sa bàn tuyến trong Showroom, robot chat
├── ExternalBIM/                   Sandbox cầu SO201, hạ tầng G1/G2 (theo AGENTS.md)
└── _Recovery/                     Scene khôi phục tự động – không dùng
Backend/                           Flask + SQLite (đăng nhập, quiz, slide, hồ sơ thực hành)
Documentation/                     Tài liệu kỹ thuật từng mô-đun (rất nhiều – chỉ đọc phần liên quan)
Vuild/                             Bản Web đã build gần nhất
```

**Build profile:**
- `Assets/BuildProfiles/UTTVR Web.asset` (Web): Login, Classroom, UTTCampus, Showroom, YenTuHaLongXanh, QuanLyVongDoiTaiSan, ChiTietSaBan (tắt ở máy), Zone_010…Zone_026, ThucHanhBaoTri.
- `Assets/Settings/Build Profiles/Android™.asset` (Quest) – hptip thêm 09/12: Target SDK 34, màn hình ngang.

---

## 4. Điều khiển và UI

### 4.1 Web
| Chức năng | Phím |
|---|---|
| Di chuyển / nhìn | WASD / chuột; **V** đổi chuột tự do – ngôi 1 – ngôi 3 |
| Menu tổng (cá nhân, khu vực, cài đặt) | **E** (F1 tương đương) |
| Bảng điều khiển của scene | **H** |
| Chat chữ | **T** mở, **Enter** gửi, **Esc** thoát |
| Bản đồ (minimap) | M |
| Lớp học: bảng lớp / giơ tay / phóng bảng | L, G, Z |
| Giảng viên: menu quản lý bài giảng + quiz → nút "Trình chiếu"; chuyển slide | **L**, P, PageDown/PageUp |
| Thực hành: bảng nhiệm vụ / chụp ảnh / xoay cấu kiện | N, P, R |
| Lái tàu | W/S tăng giảm tốc, Space dừng, Home về góc nhìn |
| Ngồi ghế hành khách / đứng dậy | F |
| Chất lượng đồ hoạ | F9 (hoặc E → Cài đặt) |
| Bảng tài sản BIM | F2 |

### 4.2 Meta Quest 3/3S (đã chốt 09/12)
| Nút | Chức năng |
|---|---|
| **Y** (tay trái) | Menu tổng = menu E của Web; bấm lại để đóng |
| **B** (tay phải) | Bảng điều khiển scene (`UttActionPanel`); nếu đang mở bảng khác thì đóng bảng đó trước |
| Cò phải | Tia trỏ / bấm / giữ (siết, mài, kích) |
| Grip | Cầm cấu kiện, nhấc vật cản (thực hành) |
| Cần trái / phải | Đi / quay (cần phải lên-xuống khi lái tàu) |
| X | Nhảy |

Nguyên tắc: ít nút nhất có thể; chức năng nằm trong bảng có nút bấm, không thêm phím tắt tay cầm; UI riêng của VR cũ đã gỡ.

### 4.3 Bộ UI
- `UttGlass.cs`: kit Liquid Glass (sprite bo góc `Round14`, font `UttGlass.Font` tiếng Việt SDF…). Mọi UI mới dùng kit này, **không gradient**.
- `XR/UttVrRig.cs`: tự chuyển mọi Canvas Screen Space Overlay thành bảng nổi trước mặt trong VR (`XRWorldSpaceCanvas`), tia tay phải để bấm.
- `UttActionPanel.cs`: Bảng điều khiển chung Web (H) / VR (B), nội dung theo scene.
- `UttWebView.cs`: bảng phím gợi ý theo ngữ cảnh trên Web.
- `UttCreditWatermark.cs` (hptip 09/12): dòng ghi công "Trung tâm công nghệ BIM&AI, Viện CNĐS & GTVT" tự xuất hiện ở mọi scene.
- `UttRenderProfile.cs`: 3 mức đồ hoạ Thấp/TB/Cao cho Web và Quest (chỉ sửa bản sao URP Asset lúc chạy).

---

## 5. Bản đồ script theo hệ thống

| Hệ thống | File chính |
|---|---|
| Đăng nhập, phiên, vai trò | `Features/Authentication/*`, `Scripts/UttSession.cs`, `Plugins/WebGL/UttSession.jslib`, `UttEditorAutoLogin.cs` |
| Menu tổng, hồ sơ cá nhân | `UttProfilePanel.cs`, `SceneQuickMenu.cs`, `SceneTeleporter.cs` |
| Chat chữ, minimap | `UttChat.cs`, `UttMinimap.cs` |
| Avatar (3 model: mặc định, Chisa, Master Chief) | `UttAvatarCatalog.cs`, `UttWebAvatar.cs`, `UttWebSkins.cs`, `Editor/UttAvatarImport.cs`, `Resources/Avatars/` |
| Lớp học: trình chiếu, Quiz Live | `UttPresenter.cs`, `UttWebPresentation.cs`, `UttQuizLive.cs`, `UttClassPanel.cs`, `Features/Lecture|Presentation|Quiz`, `LectureDashboardUI.cs`, `StudentSlideReviewUI.cs` |
| Tàu Yên Tử – Hạ Long | `TrainSplineMover.cs`, `TrainDriverHUD.cs`, `TrainExteriorView.cs`, `UttTrainSeats.cs`, `TrainSeatInteractable.cs`, `TrainPassengerCarrier.cs` |
| Streaming tuyến | `RailwayZoneStreamingManager.cs`, `RailwayMicroChunkStreamer.cs`, `DynamicTrackStreamer.cs`, `SceneryStreamer.cs`, `StationStreamer.cs`, `TunnelStreamer.cs`, `Generated/RuntimeZones/` |
| Multiplayer | Photon Fusion; `NetworkManager.cs`, `PlayerSpawner.cs`, `Multiplayer/` |
| BIM vòng đời tài sản | `Scripts/Lifecycle/RailwayBim*.cs` (Store = SQLite, Workbook = Excel, Stages = 6 giai đoạn, VrPresentation/VrKeyboard cho VR), `UttBrowserWorkbook.cs` + `UttWorkbook.jslib` (Excel trên Web/IndexedDB) |
| Thực hành bảo trì | `Scripts/RailPractice/*` (Manager, Survey, Procedure, Extras = đốc công + bảng nhiệm vụ, Vr, CrackFx, InspectFx), `Editor/RailPracticeSceneBuilder.cs`, `RailPracticeSceneTrim.cs`, `RayPipeline.cs`, `RayPlaytest.cs` |
| VR | `Scripts/XR/UttVrRig.cs`, `XRNodePoseDriver.cs`, `QuestRayControllerInput.cs`, `XRWorldSpaceCanvas.cs`, `XRRigFollowPanel.cs` |
| Chatbot AI | `ProjectLopHoc/AIChatbot_Phase3_MetaConnect_Final_Unity6/.../Unity/Assets/AIChatbot_Phase2_Final_Unity6/` |

---

## 6. Chi tiết từng không gian / tính năng

### 6.1 Đăng nhập và backend
- Web mặc định đăng nhập qua backend; `?offline=1` để chạy không backend. Đăng nhập xong vào **Classroom** (theo yêu cầu người dùng) / UTT Campus.
- Mục tiêu: nhiều tài khoản đăng nhập cùng lúc trên bản Web.
- **Đăng nhập kính VR bằng mã PIN**: Web → E → Cá nhân → "Tạo mã đăng nhập kính VR" (6 số, dùng 1 lần, hạn 5 phút); trong kính nhập mã vào ô tài khoản, bỏ trống mật khẩu.
- API (`Backend/server.py`): `/api/auth/login|pin|logout`, `/api/me`, `/api/quiz/submit|results`, `/api/students/scores`, `/api/slide/update|current`, `/api/practice/submit|dossier|my|results|assignment`, trang quản trị `/admin` (thêm user, nhập CSV, xoá user). Đổi mật khẩu mặc định trước khi đưa ra ngoài.

### 6.2 Lớp học (Classroom)
- Chế độ trình chiếu trên Web: giảng viên bấm **L** → chọn bài giảng + quiz → **Trình chiếu**; sinh viên thấy slide trực tiếp, có **Quiz Live**. Hành vi khác nhau theo vai trò.
- Màn chiếu 3D **để trống** khi chưa trình chiếu và trống lại khi kết thúc; khi chiếu, slide **phủ kín toàn bộ** màn 3D.

### 6.3 Showroom
- Mô hình tàu + bảng thông số; sa bàn tuyến Yên Tử – Hạ Long (tàu chạy, x1–x4, 8 lớp bản đồ); robot trợ lý AI đi theo người chơi.

### 6.4 Tuyến Yên Tử – Hạ Long (multiplayer)
- 58 đoạn, chỉ tải các đoạn quanh tàu.
- Đồng bộ tàu **từ phía người ngồi ghế lái**; **chỉ chủ phòng (host) được lái** – đây là tính năng, không phải lỗi.
- Ghế hành khách: tối đa 20, **mỗi ghế 1 người**; người trên tàu không bị văng khi tàu chạy; đứng dậy (F) vẫn ở trong toa.

### 6.5 Quản lý vòng đời tài sản (QuanLyVongDoiTaiSan – BIM)
- 2 tuyến ray: 34 đoạn, 334 mô-đun, 33.066 cấu kiện; mã cố định dạng `Z021-TR-S001-B001-C005`; 6 giai đoạn (quy hoạch, thiết kế, thi công, vận hành, bảo trì, nâng cấp).
- Dữ liệu SQLite; nhập/xuất Excel có kiểm tra và rollback toàn bộ nếu lỗi.
- Scene này **không** nằm trong đợt làm UI cá nhân/bản đồ/UI chung (người dùng loại trừ).
- Luật riêng cho hạ tầng/BIM: xem `AGENTS.md` (G1/G2/G3, Design_Baseline, không tạo BIM leaf giả).

### 6.6 Thực hành bảo trì (ThucHanhBaoTri) – scene mới nhất
- Bám vào **đường ray**, người chơi bị giới hạn trong một khu vực (rào), không đi xa.
- 2 giai đoạn: **Khảo sát** → **Bảo trì**; mỗi giai đoạn có chế độ **Hướng dẫn** và **Ngẫu nhiên**; bảo trì ngẫu nhiên dựa trên kết quả khảo sát trước; nhiều biến thể cho mỗi loại lỗi; thanh tiến độ %.
- Khảo sát: phiếu giao → quan sát → cờ nghi vấn → đo bằng 5 dụng cụ → xác nhận (phải đo trước) → ảnh → hồ sơ. Chấm: loại 50%, căn cứ đo 20%, mức độ 15%, đề xuất 10%, ảnh 5%.
- Bảo trì: chọn biện pháp → quy trình theo loại lỗi (ảnh trước, xe dụng cụ, làm sạch/nới/kích/siết/mài, lắp vào bóng xanh, đo lại, ảnh sau, hồ sơ). Sai thao tác −2 điểm (tối đa −20).
- Hồ sơ lưu ở `persistentDataPath/HoSoThucHanh/...` và `POST /api/practice/dossier` → `Backend/practice_dossiers/`.
- **Đốc công (NPC)**: dựng trong `RailPracticeExtras.cs` (khoảng dòng 1448+). Từ 10/12 dùng model `Resources/Npc/OldWorker.glb` qua `TryBuildNpcModel()` (co về cao 1,75 m, chân chạm đất; `NpcModelYaw` để chỉnh hướng); nếu thiếu model thì dựng hình khối như cũ. Model không có animation.
- Kiểm thử tự động: `Editor/RayPlaytest.cs` (lần gần nhất 82/82 đạt, 08/12).
- Số liệu đo, mô-men, dụng cụ hiện là **minh hoạ**, cần chuyên môn xác minh.
- Dự định: dùng lại / làm đẹp model ray có sẵn; nếu ổn sẽ tối ưu rồi tích hợp vào QuanLyVongDoiTaiSan và Yên Tử.
- Tài liệu: `Documentation/BanGiao_ThucHanh_UIUX_VR.md`.

### 6.7 Chatbot AI (ứng dụng AI của đề tài)
- Unity **không gọi thẳng** dịch vụ AI; mọi thứ đi qua Cloudflare Worker `https://bim-tts-proxy.bim4d-ai.workers.dev`, header **`X-App-Key`**.
  - `POST /v1/chat/completions` → Xkiro, model `mistralai/mistral-medium-3.5` (`XkiroBrain.cs`, nhớ 10 lượt).
  - `POST /v1/audio/transcriptions` → Groq Whisper `whisper-large-v3-turbo` (`GroqSpeechToText.cs`), câu nhận dạng không tự gửi.
  - `POST /v1/tts`, `GET /v1/tts/voices` → MetaConnect (`MetaConnectTTSClient.cs`), `tts-vi`/`tts-en`, giọng mặc định "Trúc Ly"; giọng tiếng Anh chưa cấu hình.
- Cấu hình: `Resources/BIMTTSSettings.asset` – **`appKey` đang trống** trong repo → build hiện tại chat/STT/TTS đều báo thiếu App Key.
- Web: micro bị tắt có chủ ý (chỉ gõ phím). **Nguy cơ**: `MetaConnectTTSClient.cs` dòng ~109 dùng `Task.Run` không có nhánh WebGL → TTS trên Web có thể treo (chưa xác nhận bằng test).
- Quest: micro xin quyền lúc chạy, Worker là https → về lý thuyết chạy được; cần test trên kính.
- Mã nguồn Worker không nằm trong repo; có thể ở `C:\Users\DuyAnhK76VR\bim-tts-proxy`.
- **11/12/2026: đã viết Worker mới `utt-ai-proxy`** (`C:\Users\DuyAnhK76VR\Downloads\utt-ai-proxy`, hướng dẫn trong `HUONG_DAN.md`): chat + STT qua **Groq** (`openai/gpt-oss-120b`, `whisper-large-v3-turbo`), TTS qua MetaConnect nếu có secret `METACONNECT_API_KEY`. Giữ nguyên 4 đường + header `X-App-Key` mà Unity đang gọi ⇒ Unity chỉ cần đổi `proxyUrlEditorWindows` và `appKey` trong `BIMTTSSettings.asset`. Thư mục `~/bim-tts-proxy` cũ chỉ là bản thử (`/tts`, `X-Proxy-Token`), **không** dùng được.
- **11/12/2026 – trạng thái chạy thật:** Worker v2 đã deploy tại `https://utt-ai-proxy.alex-nguyn.workers.dev` (tài khoản Cloudflare `alex-nguyn`). Secret: `APP_KEY` (đã đổi, chỉ người dùng giữ), `GROQ_API_KEY`, `METACONNECT_API_KEY` (MetaConnect org `Utt-TTS`, key `uttvr-tts`, chỉ quyền TTS, **hết hạn 11/3/2027** – nhớ tạo key mới trước ngày này; gói Free chỉ **50 lượt TTS/tháng**). Worker có luật phạm vi (chỉ đường sắt/BIM/UTT/app, ngoài lề trả câu từ chối cố định) + bảng thuật ngữ, `reasoning_effort: medium`. Test bằng `Downloads\utt-ai-proxy\test.ps1` đều đạt.
- Unity (đã sửa, chưa commit): `BIMTTSSettings.asset` trỏ Worker mới, `autoSpeakDefault: 1`; `VoiceInputController.autoSendTranscript = true` (nói xong tự gửi → trả lời → tự đọc); `AIChatbotUIController` không tự focus ô nhập khi có kính VR (tránh bật bàn phím hệ thống). Micro + TTS nằm sẵn trong `AIChatbot_Prefab` (Showroom, Yên Tử); trên Quest nói bằng **giữ Grip trái** hoặc giữ nút Mic. App Key dán tay qua Tools > BIM AI > Create or Select TTS Settings – **không commit** asset có key.
- **Quyết định mới nhất (12/2026): làm lại chatbot từ đầu.** Người dùng tự lấy key Groq, dựng Cloudflare Worker mới và tạo App Key cuối cùng; sau đó giao phần tích hợp Unity + APK Quest cho agent. Đừng tối ưu sâu chatbot cũ trước khi có Worker mới.

---

## 7. Trạng thái hiện tại (11/12/2026)

- Máy desktop ở commit **`b5694ed8` "fixed ray" (hptip, 09/12)**, ngang `origin/main`.
- Thay đổi **chưa commit** trên máy:
  - `Assets/BuildProfiles/UTTVR Web.asset` – tắt `ChiTietSaBan` trong build Web (chủ ý của Duy Anh).
  - `RailPracticeExtras.cs` + `Resources/Npc/OldWorker.glb` (+ .meta) – đốc công dùng model ông thợ (10/12). **Chưa chạy thử trong Unity.**
  - `Mobile_RPAsset.asset`, `UniversalRenderPipelineGlobalSettings.asset`, `ProjectSettings.asset`, `UnityConnectSettings.asset`, xoá `Assets/XR/Resources/XRSimulation*` – nhiều khả năng do Unity tự ghi lại khi mở project; **kiểm tra với người dùng trước khi commit/khôi phục**.
  - `Backend/classroom.db-shm`, `classroom.db-wal` bị xoá (file tạm SQLite đang bị git theo dõi).
  - `ChayBanWeb.bat` chưa được theo dõi.
- Commit 09/12 của hptip: tia VR theo aim pose OpenXR (`XRNodePoseDriver`), watermark ghi công, profile Android, Unity Connect bị **bật** (cần hỏi lại có cố ý không), `PrefilterXRKeywords` 1→0 (kiểm tra shader trên Quest).

---

## 8. Việc đang mở / backlog

Ưu tiên cao:
1. Test đốc công OldWorker trong ThucHanhBaoTri (chiều cao, hướng, tư thế T-pose?) → có thể cần animation idle.
2. Chatbot mới: chờ người dùng giao Worker + App Key → tích hợp Unity, test Web + APK Quest; xử lý `Task.Run` trên WebGL.
3. Test toàn bộ trên Quest 3/3S (người dùng test): Y/B, tia, grip, bảng nổi, khung hình ở mức Trung bình, shader sau khi tắt `PrefilterXRKeywords`.
4. Tối ưu hiệu năng / rendering theo từng scene (Web + Quest), không làm vỡ chức năng.
5. UI/UX: đồng bộ mọi scene theo UI Web (Liquid Glass) và dùng lại trong VR; gỡ UI cũ chỉ dành cho VR.

Ý tưởng đã nêu, **chưa làm** (đừng tự triển khai):
- Chọn model theo vai trò (model sinh viên / giảng viên).
- Chơi LAN: máy khác trong cùng mạng vào bản Web host cục bộ.
- Đưa bản Web lên tên miền riêng (có `Documentation/Deploy/DEPLOY_WEB.md`, nhưng chưa phải trọng tâm).
- Voice chat trên Web: chưa quyết.

Đề tài (đến 13/1/2027): sản phẩm Nội dung 4 cần ≥05 học liệu số, 05 tình huống đào tạo/nghiên cứu, 01 use case AI, 01 trải nghiệm VR, kèm mã nguồn – phần lớn có thể lấy từ các scene hiện có (BIM, thực hành bảo trì, lớp học, chatbot).

---

## 9. Cạm bẫy đã gặp

- **Font TMP vỡ sau khi pull**: Unity tự ghi lại font tiếng Việt; dùng `CapNhatProject.bat` (bỏ thay đổi font trước khi pull). Font tiếng Việt đã được đóng băng Static.
- **WebGL**: không có luồng phụ (`Task.Run`/thread có thể treo), không có `Microphone`; vật liệu hồng trên WebGL từng xảy ra do shader không được đưa vào build.
- **Gói Web lớn** (~900 MB): lần đầu tải lâu; máy yếu dùng đồ hoạ Thấp.
- Không dùng XR Device Simulator (đã tắt trong `XRDeviceSimulatorSettings` và scene Login).
- `Library/`, `UserData/`, CSDL SQLite, Excel, IndexedDB: không xoá. Dọn dẹp theo `Documentation/Project_Cleanup_Report.md`.
- Có nhiều scene thử/khôi phục (`YenTuHaLongXanh 1`, `_Recovery/`, `ExternalBIM/*`) – đừng nhầm với scene chính.

---

## 10. Cách làm việc với người dùng

- Trả lời bằng **tiếng Việt**, gọn, có bảng khi so sánh.
- Quy trình: đọc → đề xuất (nêu file sẽ sửa, rủi ro) → **chờ lệnh** → sửa nhỏ nhất đủ dùng, dùng lại code có sẵn → tự kiểm tra (biên dịch, playtest nếu có) → báo cáo kết quả thật, ghi rõ phần chưa test.
- Không commit/push, không build Web/APK nếu người dùng chưa bảo.
- Khi đổi điều khiển hay UI: giữ nguyên mapping đã chốt ở mục 4, không tạo nút hai nghĩa trong cùng scene.

---

## 11. Tài liệu nên đọc theo việc

| Việc | Đọc |
|---|---|
| Mọi việc | `AGENTS.md`, `README.md` |
| Thực hành bảo trì, UI Web/VR, điều khiển Quest | `Documentation/BanGiao_ThucHanh_UIUX_VR.md` |
| Hạ tầng / cầu / BIM | `Documentation/InfrastructureDesign/*`, `BIM_*`, `RailwayLifecycle/`, `Huong_Dan_Nhap_Lieu_BIM.md` |
| Web build, deploy, test | `Documentation/Deploy/DEPLOY_WEB.md`, `TEST_LOCAL.md`, `PlatformCompatibility/WebTests/QUICKSTART_WINDOWS.md` |
| Dọn dẹp | `Documentation/Project_Cleanup_Report.md`, `Cleanup_2026-12-08.md` |
| Skill agent | `Documentation/Agent_Skills_Installation.md` |
| Đề tài | `De_cuong_Gửi nhóm nghiên cứu.docx` (Claude Project "WEB UTT") |
