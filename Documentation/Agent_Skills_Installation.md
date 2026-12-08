# Agent Skills cho UTTVR và tài khoản Windows

Codex CLI `0.171.0-alpha.13.2` đã trả về 16 skill của UTTVR và 12 skill người dùng khi gọi `skills/list` tại project. Ở `F:/UnityTemp`, Codex trả về 12 skill người dùng và không có skill riêng của UTTVR. Đường dẫn project theo quy ước phát hiện của Codex. [Tài liệu Codex](https://developers.openai.com/codex/skills)

## UTTVR

Thư mục `F:/GITHUB/UTTVR/.agents/skills`. Mỗi nguồn bên ngoài có commit đầy đủ trong `SOURCE.json` cạnh `SKILL.md`.

| Skill | Nguồn | Dùng khi |
| --- | --- | --- |
| `unity-cli`, `unity-package-management` | [Unity · 47e4261e24](https://github.com/Unity-Technologies/skills/commit/47e4261e24) | Kiểm Editor, scene, prefab, asset và package Unity |
| `create-ui`, `optimize-text-mesh-pro` | [Unity · 47e4261e24](https://github.com/Unity-Technologies/skills/commit/47e4261e24) | Chỉnh uGUI, UI và font TMP |
| `optimize-web`, `import-and-optimize-cad-models` | [Unity · 47e4261e24](https://github.com/Unity-Technologies/skills/commit/47e4261e24) | Đo chi phí WebGL, chuẩn bị bản hình học dẫn xuất |
| `unity-csharp-scripting`, `shader-programming` | [Gamedev Agent Skills · 93d39af187](https://github.com/gamedev-skills/awesome-gamedev-agent-skills/commit/93d39af187) | C# Unity, GUID/.meta và shader |
| `ifc-model-validation`, `bim-management` | [Construction Skills · a0e95e060d](https://github.com/felixkarevo/construction-skills/commit/a0e95e060d) | IFC/IDS và luồng quản lý thông tin ISO 19650. Use case DACH chỉ làm tham khảo quy trình |
| `uttvr-project-architecture` | UTTVR, hướng dẫn nội bộ | Entry point, ownership scene, prefab, Zone và streaming |
| `uttvr-bim-asset-registry` | UTTVR, hướng dẫn nội bộ | AssetID, AssetKey, IFC GlobalId và binding |
| `uttvr-bim-lifecycle-data` | UTTVR, hướng dẫn nội bộ | Dữ liệu theo loại, SQLite, sáu giai đoạn và nhật ký |
| `uttvr-bim-excel-roundtrip` | UTTVR, hướng dẫn nội bộ | XLSX, preview ba phía và IndexedDB |
| `uttvr-unity-web-optimization` | UTTVR, hướng dẫn nội bộ | Đo WebGL và đối chiếu build thực |
| `uttvr-regression-testing` | UTTVR, hướng dẫn nội bộ | Hồi quy có bằng chứng, checkpoint và dọn kết quả thử |

## Toàn cục cho người dùng

Thư mục `C:/Users/HungK75VR/.agents/skills`.

| Skill | Nguồn | Dùng khi |
| --- | --- | --- |
| `ponytail` | [Ponytail · ebd8654c2c](https://github.com/DietrichGebert/ponytail/commit/ebd8654c2c) | Giảm hệ thống thừa, tái sử dụng behavior có sẵn |
| `karpathy-guidelines` | [Karpathy Guidelines · 2c60614193](https://github.com/multica-ai/andrej-karpathy-skills/commit/2c60614193) | Làm rõ giả định, sửa đúng phạm vi và đặt tiêu chí kiểm chứng |
| `caveman` | [Caveman · 41d4d9afb0](https://github.com/JuliusBrussee/caveman/commit/41d4d9afb0) | Trao đổi ngắn, giữ lại nội dung kỹ thuật |
| `humanizer` | [Humanizer · a32f244073](https://github.com/blader/humanizer/commit/a32f244073) | Biên tập văn bản và giữ giọng tác giả |
| `systematic-debugging`, `verification-before-completion` | [Superpowers · 22f0b463e7](https://github.com/obra/superpowers/commit/22f0b463e7) | Điều tra nguyên nhân gốc và xác minh trước khi bàn giao |
| `code-review-and-quality`, `documentation-and-adrs` | [Addy Osmani · e997ac5b9a](https://github.com/addyosmani/agent-skills/commit/e997ac5b9a) | Review thay đổi, tài liệu kỹ thuật và bản ghi quyết định |
| `domain-modeling`, `handoff` | [Matt Pocock · fe3b143d81](https://github.com/mattpocock/skills/commit/fe3b143d81) | Mô hình miền và tiếp tục công việc qua phiên. Handoff dùng khi gọi đích danh |
| `playwright`, `security-best-practices` | [OpenAI · 49f948faa9](https://github.com/openai/skills/commit/49f948faa9) | Kiểm thử browser và rà soát phòng thủ cho stack được hỗ trợ |

## Phụ thuộc và phần giữ ngoài cài đặt

- Skill Playwright đã được nhận. Wrapper Bash đã được đọc và cần `npx` cùng `@playwright/cli` khi chạy. Hai binary `npm` và `npx` chưa có trên PATH của shell kiểm tra. Kho Microsoft đã được đối chiếu để tránh cài thêm skill Playwright trùng. [Microsoft Playwright CLI](https://github.com/microsoft/playwright-cli)
- Thao tác IFC cần IfcOpenShell và IfcTester nếu chạy validator Python. Python đi kèm Codex hiện chưa có hai module này. KTX2 có thể cần `toktx`. CLI Unity và những tool theo từng workflow chỉ sử dụng khi tác vụ yêu cầu.
- Context Mode dành cho Codex gồm plugin, MCP và hook. Cài riêng khi có yêu cầu và đã kiểm tra cấu hình/hook. Caveman được cài ở dạng skill văn bản. Runtime proxy, hook và trình cài npm của Caveman nằm ngoài bộ này. [Context Mode](https://github.com/mksglu/context-mode) · [Caveman](https://github.com/JuliusBrussee/caveman)
- Dùng tiếp kỹ năng PDF, tài liệu và bảng tính có sẵn. Bỏ qua Anthropic PDF/XLSX vì trùng chức năng. Bộ database-migration cộng đồng thiên về migration ORM, chưa tìm thấy license ở commit khảo sát. Tập Superpowers toàn bộ và các skill Vercel theo framework nằm ngoài bộ đã chọn. [Anthropic Skills](https://github.com/anthropics/skills) · [Database Architecture Skills](https://github.com/mulosbron/db-architecture-skills) · [Vercel Agent Skills](https://github.com/vercel-labs/agent-skills)
- Đợt cài đặt chỉ sao chép skill đã chọn, giữ script tham chiếu và giấy phép đi kèm. Không thực thi script từ nguồn bên ngoài, thêm MCP server, kích hoạt hook hoặc chỉnh `config.toml`.

## Bật hoặc tắt

Gọi một skill bằng `$tên-skill`, ví dụ `$uttvr-bim-excel-roundtrip`. Dùng `/skills` trong Codex CLI để xem danh sách. Khi cần vô hiệu hóa một skill, thêm mục tương ứng vào `C:/Users/HungK75VR/.codex/config.toml` và khởi động lại Codex. Giữ các mục hiện có. [Cấu hình Codex](https://developers.openai.com/codex/skills)

```toml
[[skills.config]]
name = "caveman"
enabled = false
```

Đổi thành `enabled = true` để bật lại. Với một lượt trao đổi dùng Caveman, có thể nói `stop caveman` để quay về cách viết bình thường.
