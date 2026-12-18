# Rank Collect · kế hoạch triển khai và đối chiếu

Mục tiêu là kiểm tra từng nhánh của Sort Streak 1.0.11 với project Unity. Kế hoạch tối ưu v1.5.0 vẫn tạm dừng.

| Hạng mục | Nguồn trong sort_streak_kit/scripts_godot | Cách kiểm tra |
| --- | --- | --- |
| Mở khóa và phiên sự kiện | gameplay/rank/rank_manager.gd, gameplay/rank/flow | Thử mốc 10, 15, 20, vào Home, tiếp tục từ màn thắng, đóng thông báo, vào lại và chuyển mùa |
| Tính điểm | main/pages/game/juice_game_page.gd, rank_round_tracker.gd | Đối chiếu số nhóm, sức chứa cột hợp lệ, fallback, thay đổi cấu hình giữa mùa, chơi lại, mất chuỗi, kết thúc mùa giữa ván |
| Bot và bảng hạng | gameplay/rank/core | So từng bot theo cùng ngày, bậc và thời điểm. Kiểm tra trường hợp bằng điểm, bám đuổi, tăng theo giờ, tuổi online, lưu và nạp |
| Thưởng | rank_settle_logic.gd, data/user_state/user_state.gd | Kiểm tra 7 bậc, ranh giới thăng và xuống, Top 3, đóng mở game trước và sau nhận thưởng |
| Hiển thị | gameplay/rank/view, main/dialogs/rank_*, main/pages/rank* | Chụp cùng màn và tỉ lệ, so thứ tự, vị trí, chữ, màu, âm thanh, nhịp hoạt ảnh. Kiểm tra thanh cuộn, nút quay lại và chạm nhanh |
| Android | XAPK 1.0.11 và APK test | So chuỗi thao tác từ Home qua một mùa, kiểm tra nền và khôi phục, đọc log thiết bị, đối chiếu cấu hình đang chạy |

## Cấu hình mở Rank

Sửa `rank_unlock_timing` trong [RankConfig.json](Assets/Resources/Rank/RankConfig.json) trước khi chạy Play hoặc build lại APK.

| Giá trị | Hoàn thành liên tiếp đến | Bắt đầu Rank |
| --- | --- | --- |
| `old` (mặc định) | 20 | 21 |
| `level_15` | 15 | 16 |
| `level_10` | 10 | 11 |

Ưu tiên khóa kiểm thử PlayerPrefs `SortStreak.Rank.UnlockLevel` (10, 15, 20), sau đó đến giá trị từ xa hợp lệ, cuối cùng là JSON cục bộ. Nếu JSON thiếu hoặc sai, dùng 20. Xóa riêng khóa kiểm thử để quay lại cấu hình chung. Người chơi đã mở Rank giữ quyền truy cập.

Chưa kết nối SDK. Khi tích hợp Remote Config, gọi `RankUnlockConfig.SetRemoteTiming(value)` trên luồng chính trước khi Home kiểm tra Rank. Truyền null khi không có giá trị. Game không tự chia nhóm.

## Phạm vi bằng chứng

- Tests/RunRankRules.cmd kiểm tra công thức, thứ hạng và tính ổn định khi tạo lại bot. Đây là kiểm thử nội bộ C#.
- Tests/RankUnityProbe.cs chạy trong project QA riêng có tên RankProbe và công ty SortStreakQA. Màn 21 chạy 28 nước đi qua Launch, AttemptVerified và StepMotion. Ca chốt thưởng dùng thời gian và điểm giả lập.
- ProbeRankCampaign chạy 180 màn từ 21 đến 200 cho từng chế độ. Nhật ký Builds/QA150/rank-campaign.log ghi nhận 540 ván, 21.879 nước đi, hai chế độ đầu cùng đạt 1.716 điểm. ColumnCount đạt 871 điểm trong lần chạy mới nhất, có một màn dùng lại số nhóm. Tổng điểm ColumnCount phụ thuộc cột được chọn.
- SortStreak.Rank.Animation dùng 0 cho tốc độ thường, 1 cho tốc độ nhanh, 2 cho tốc độ nhanh kèm nút bỏ qua khi xem thứ hạng.
- Tests/RankRenderProbe.cs xuất ảnh từng màn tại 432 × 768 trong Unity Editor. Các ảnh này chưa chứng minh độ khớp hình ảnh với thiết bị gốc.
- Các khóa PlayerPrefs dưới SortStreak.Rank gồm UnlockLevel (20, 15, 10), Collect (0 gốc, 1 thay hình, 2 sức chứa cột), Match (0 hoặc 1), Streak (0 tắt, 1 giảm một, 2 reset), Confetti (0 hoặc 1). Timing (0 thường, 1 thử 24 giờ, 2 thử 48 giờ) dùng cho QA. Mã gốc _season_parameters mặc định dùng mùa thường 48 giờ. Chưa xác minh nhóm phân phối từ SDK.
- Hint mở ở màn 3, có 3 lượt ban đầu. Phần thưởng Rank cộng vào cùng kho. Khi hết kho, một gợi ý hợp lệ tốn 400 xu. Kiểm thử gồm kho ban đầu, 399 và 400 xu, nhận thưởng rồi dùng Hint.
- Các biến thể dưới SortStreak.Rank mặc định tắt. Đặt CountryDisplay = 1 để hiện cờ và tên theo vùng, Like = 1 để bật lượt thích khi có điểm, OpponentStreak = 1 để hiện chuỗi thắng độc lập với hệ số điểm. Country lưu vùng đã chọn, DeviceCountry dùng để giả lập vùng khi kiểm thử.
- Unity QA kiểm tra danh sách quốc gia ở 7 bậc, lưu lại hồ sơ của 49 bot, lượt thích theo ván và chuỗi thắng sau khi nạp lại. Ảnh streaks.png kết hợp ba biến thể. Bộ tài nguyên có 249 cờ.
- Tham chiếu cách tạo seed của Godot 4.6 qua [Array](https://raw.githubusercontent.com/godotengine/godot/4.6/core/variant/array.cpp), [hàm băm](https://raw.githubusercontent.com/godotengine/godot/4.6/core/templates/hashfuncs.h), [Vector2i](https://raw.githubusercontent.com/godotengine/godot/4.6/core/math/vector2i.h) và [PCG](https://raw.githubusercontent.com/godotengine/godot/4.6/core/math/random_pcg.h).
- Còn cần đối chiếu với bản gốc trên thiết bị về RNG, thứ tự khi bằng điểm, hiệu ứng Spine, quốc gia, lượt thích, chuỗi bot và biến thể Top 3.
