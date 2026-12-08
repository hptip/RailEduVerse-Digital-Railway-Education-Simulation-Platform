# Windows Standalone

Lần build đầu `build_5478fa976427` thất bại khi Roslyn không cấp phát được bộ nhớ cho CoreCLR (`0x8007000E`). Unity đang giữ hai worker import dùng khoảng 24 GiB bộ nhớ riêng. Đã tạm đưa số worker import về 0 cho lần thử lại `build_ad6f670496e5` với cùng 24 scene và seed v4.

**Build PASS.** Lần thử lại báo `Succeeded` sau 1.387 giây, 0 lỗi và 3.078.600.174 byte. `Builds/AIM2_CP04/StandaloneWindows64/AIM2.exe` và seed v4 đều tồn tại.

**Khởi động Player PASS trong phạm vi kiểm tra.** Đã chạy đúng `AIM2.exe` với `-aim2-candidate -batchmode -nographics` và thấy `[RailwayBim] Ready` trong `PC_STARTUP.log`. Log cũng ghi `XR_ERROR_FORM_FACTOR_UNAVAILABLE` và không kết nối được dịch vụ Unity bên ngoài. Đã đóng riêng tiến trình thử nghiệm. Chưa xác minh file làm việc v4, nhập Excel, GUI hay đóng/mở lại bằng Player. Kết quả Play Mode nằm trong báo cáo Unity.
