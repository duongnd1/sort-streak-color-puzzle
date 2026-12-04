# Sort Streak Color Puzzle

Dự án Unity nằm trong thư mục `Sort Streak Color Puzzle/`. Thêm thư mục này vào Unity Hub và mở bằng Unity 2022.3.62f2. Scene khởi động là `Assets/Scenes/Main.unity`.

## Sơ đồ kiến trúc

```mermaid
flowchart TD
    Main["Assets/Scenes/Main.unity"] --> UI["GameScreen"]
    UI --> Legacy["Campaign và các mode Legacy"]
    Legacy --> Board["Board / RopeOrder"]
    Bank["Assets/Resources/Levels/LevelBank.txt"] --> Legacy
    UI --> Preview["Verified Gameplay Preview"]
    Preview --> Core["VerifiedBoard"]
    Pilot["Current Pilot và DNA Pilot V2"] --> Preview
    Core --> Rules["Validator / Executor / Snapshot"]
    Core --> Solver["Move Generator / Solver"]
    Solver --> Difficulty["VerifiedDifficulty"]
    Preview --> Tools["Hint / Undo / Add Rope / Restart"]
    Tools --> Core
    QA["Headless regression và Play Mode Smoke"] --> Core
    QA --> Board
```

## Trạng thái để tiếp tục trên máy khác

| Hạng mục | Trạng thái |
|---|---|
| Campaign | Đang dùng Legacy |
| Gameplay Core | Verified chạy trong Preview. Gate nghiệm thu còn mở |
| Pilot | DNA V2 có 25/25 lời giải phát lại, Structural 21/23 và Mechanic 5/23 theo phạm vi đối chiếu. Độ khó còn provisional |
| Unity Play Mode | NOT TESTED cho checkpoint hiện tại |
| Kho Main 26–125 | Chưa nghiệm thu sản xuất |
| Headless | 140 assertion Verified, 409 transition và 1.243 assertion mechanic, 1.262/1.262 Legacy replay |

Chạy hồi quy bằng `powershell -ExecutionPolicy Bypass -File apk-analysis/run-gameplay-regression.ps1`. Trong Editor, mở Main rồi chọn **Tools → Sort Streak → Run Verified Play Mode Smoke**. Để kiểm thử thao tác kéo/thả, vào **Play → Verified Gameplay Preview** trong Game View.

## Hồ sơ và quy tắc làm việc

- [AGENTS.md](AGENTS.md) và [MASTER_EXECUTION_V3.md](MASTER_EXECUTION_V3.md) ghi quy tắc tiếp tục dự án.
- [PROJECT_STATE.md](PROJECT_STATE.md) theo dõi checkpoint và blocker. [GAMEPLAY_SPEC.json](GAMEPLAY_SPEC.json) ghi quy tắc cùng nguồn xác minh. [QA_RESULTS.json](QA_RESULTS.json) ghi kết quả theo ca.
- `apk-analysis/` lưu hồ sơ tham chiếu và dụng cụ QA. Git chỉ lấy các mục được liệt kê trong `.gitignore`. APK/XAPK, ảnh chụp runtime, log thiết bị và các hồ sơ phân tích cục bộ có thể cần chuyển riêng nếu dùng máy khác.

## Changelog

| Checkpoint | Thay đổi |
|---|---|
| Gameplay Legacy | Tạo kho 1.262 bố cục Unity, điều hướng mode và baseline replay |
| Verified Preview | Chọn điểm cắt, chuyển đoạn, thu chậu, thêm cột từ phải, snapshot và Undo dùng chung Core |
| Pilot | Tách kho thử nghiệm, hỗ trợ Add Rope miễn phí theo cấu hình, duy trì lời giải bằng cơ chế cơ bản |
| DNA V2 | Bổ sung mask và điều kiện khóa theo từng variant, đo cấu trúc và hàng đợi |
| Core và QA | Bổ sung trạng thái hết nước, Hint chỉ dùng thông tin hiển thị ngoài witness và Play Mode Smoke |
| 2026-12-04 | Thu trace APK 1.0.11 build 480 tại Main 23–24. Main 23 đạt 8/8. Xác nhận dây trung tính đầy và chậu đầy sai màu giữ nguyên. Ca kéo trực tiếp từ hoa che sang dây trống khác guard D07 hiện tại, chờ quyết định tích hợp |
