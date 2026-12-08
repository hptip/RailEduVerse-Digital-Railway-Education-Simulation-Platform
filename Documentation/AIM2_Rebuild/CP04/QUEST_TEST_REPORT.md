# Android / Quest

**Đã tạo và xác minh APK.** `Builds/AIM2_CP04/Android/AIM2.apk` có 1.102.336.663 byte. Kiểm tra trực tiếp gói có 24 mức scene (tính cả level chia file), `libil2cpp.so` và `libgilzoide-sqlite-net.so` cho `arm64-v8a`, cùng đúng một seed khớp SHA-256 SQLite v4. Android SDK `apksigner` xác minh chữ ký v2. Build dùng `UTT_AIM2_CANDIDATE` riêng cho lần đóng gói.

Unity báo `Succeeded`, kèm một `NullReferenceException` trong trình xác thực OpenXR tại `MetaQuestFeature.cs:538` qua `MockRuntime.GetValidationChecks`. Build tiếp tục và tạo được gói. Chưa xác nhận ảnh hưởng khi chạy trên kính. Cấu hình XR được giữ nguyên.

**Quest NOT TESTED.** ADB không có thiết bị khi kiểm tra sau khi tạo APK. Chưa cài, chạy, đọc SQLite v4, kiểm input XR hoặc thử mở lại trên kính. APK giữ package ID `com.utt.offlinevrdemo.quest`, nên cài cập nhật lên thiết bị đã có cùng package ID có thể thay ứng dụng đang cài. Chỉ nghiệm thu trên thiết bị dành riêng cho bản thử.
