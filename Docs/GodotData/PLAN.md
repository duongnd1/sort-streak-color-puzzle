# Đối chiếu dữ liệu Sort Streak 1.0.11 với Unity

Khảo sát ban đầu ngày 14/12/2026. Các bảng dưới đây mô tả mốc khảo sát. Xem [tiến độ triển khai và giới hạn kiểm thử](PROGRESS.md) để biết trạng thái hiện tại.

## Quyết định đề xuất

Ưu tiên bảo toàn tiến trình và số dư trước khi đổi cách chọn bàn hay trả xu. Bản đầu chỉ ghi nhận kỹ năng, tính thử bàn và tiền thưởng trong kiểm thử. Giữ nguyên bàn, giá và tiền thật khi chưa đối chiếu xong. Không gộp toàn bộ nội dung vào một bản vá.

- [Kiểm kê từng file](Inventory.csv) gồm 139 script, khóa, mặc định khai báo, thời điểm đọc, phiên bản, số hàm, tham chiếu ngoài data và giai đoạn xử lý.
- [Bảng biến thể](WorldVariants.csv) gồm 125 dòng, cột mã bàn mặc định và mã bàn ứng với lv1–lv5, độ khó gốc và nhãn Unity ở cùng số thứ tự.
- Nguồn [Godot data](../../sort_streak_kit/scripts_godot/data), [luồng chơi](../../sort_streak_kit/scripts_godot/main/pages/game/juice_game_page.gd), [Unity](../../Assets/Scripts), [ngân hàng Unity](../../Assets/Resources/Levels). Tham chiếu trong CSV tính từ scripts_godot. Kiểm kê bao phủ tất cả file, đọc sâu các đường chạy quan trọng. Chưa chạy 139 script bằng Godot, chưa đo cấu hình người dùng thực trên máy chủ hoặc so hai bản trên thiết bị.

## Phạm vi và cách hiểu số liệu

Trong abtest có 95 file gồm **92 cấu hình có key**, 1 bộ giải quyết thử nghiệm nội dung, 1 helper thay thưởng booster và 1 self-test. File mock_unikit_config.gd nằm ngoài abtest. Toàn thư mục có 7 self-test. Không quy đổi số file sang phần trăm hoàn thành.

Trong Inventory, related là 24 khóa có chức năng hoặc hình ảnh đáng đối chiếu bên Unity, review là 68 khóa còn phải kiểm tra riêng. Hai nhãn này dùng để sàng lọc, không kết luận đã triển khai hay thiếu chỉ từ tên. module là phần lõi hoặc helper, test là kiểm thử Godot. Tham chiếu được dò theo tên class, singleton hoặc trường ABManager trong các script ngoài data, bỏ debug và self-test. Số 0 vẫn có thể là gọi qua module trung gian. Mặc định khai báo có thể khác giá trị thực khi chạy, nhất là VALUE_UNRESOLVED, -1 và cấu hình phụ thuộc phiên bản.

| Thư mục | File | Đã có bên Unity | Khoảng trống hoặc việc cần xác minh |
|---|---:|---|---|
| abtest | 95 | RankUnlockConfig, khóa PlayerPrefs của Rank, một số biến thể giao diện | Chưa thấy cơ chế chung đọc nhóm, kiểm tra phiên bản, thời điểm ghi nhận tiếp xúc, giữ cấu hình theo ván, cache và fallback. Cần tách cờ thật với tính năng chỉ có hình thức tương tự |
| user_state | 1 | CampaignProgress, RewardEconomy, RankSeason, nhiều khóa PlayerPrefs | 255 hàm Godot bao gồm khôi phục hoàn thành dở, daily, quà, lời mời chế độ, mốc cài đặt, kho và quảng cáo. Unity ghi rời nhiều nơi. Chưa thấy cơ chế phục hồi chung cho chuỗi thao tác này |
| level_data | 18 | UnifiedCampaign, CampaignCatalog, VerifiedBoard, tìm nước đi, guide, Frozen và bộ màn phụ | Thiếu đối chiếu chọn ứng viên theo tag, lưu bàn đang chơi, ưu tiên patch, tải/cập nhật, hạ/đẩy độ khó, Sunlight và chu kỳ Timed |
| user_level | 3 | Có chuỗi thắng và phân tích độ khó bàn | Chưa thấy thang kỹ năng cá nhân, cửa sổ dirty, tag và khôi phục tag. Tách khỏi 7 bậc Rank |
| ztime | 3 | Có thời gian, đếm nước và IQ ở một số luồng | Chưa thấy bộ đếm và chuẩn hóa ztime_v1 xuyên lần chơi lại. Chưa có căn cứ dùng nó làm khóa chọn bàn |
| coin_bonus_level | 2 | Thưởng qua màn, quà sự kiện, thưởng quảng cáo riêng | Chưa thấy quy tắc x2 theo lịch, gán cố định, hạn mức theo ngày và chống nhận lặp theo assignment |
| special_challenge | 3 | Có nguồn 158 bàn và nhãn Challenge | Chưa xác nhận lịch mời sau thắng, chọn phiên bản, lưu lượt, khôi phục và trả thưởng như gốc |
| rank_country | 1 | Có danh sách theo bậc, cờ, lưu đội hình và lựa chọn vùng | So mã vùng, thiếu tên, cờ dự phòng, dữ liệu lưu cũ. Tính điểm Rank chính nằm ngoài data, xem [kế hoạch Rank](../../PLAN-RankCollect.md) |
| ads | 3 | RewardedVideoSource, GoogleRewardedVideoSource, RewardedSpin | Chưa chứng minh Rewarded chạy ở mọi nhánh Campaign. Còn placement, banner, interstitial, bảo vệ người mới, cooldown, chẩn đoán và lỗi callback |
| auth | 2 | Có hồ sơ và cài đặt cục bộ | Kiểm tra consent, push, tín hiệu SDK và nhánh editor. Không suy ra cần tài khoản cloud chỉ từ tên auth |
| grt | 5 | Chưa thấy hệ thống tương đương trong mã game | Định nghĩa sự kiện, mốc cài đặt, cửa sổ đánh giá, số lần xem quảng cáo và chống gửi lặp. Chưa kết nối dịch vụ |
| unikit | 2 | Có cấu hình cục bộ riêng lẻ | Chưa thấy lớp thống nhất lấy tag, giá trị từ xa, trạng thái sẵn sàng và đồng bộ với phiên |
| mock_unikit | 1 | Có project QA và test C# | Cần bộ dữ liệu giả lập cho SDK trễ, offline, sai định dạng, nhóm đối chứng, đổi ngày và đổi phiên bản |

## 1. Bàn chơi và kỹ năng

### Đã tìm được dữ liệu phân nhánh

Đối chiếu [LevelIndex](../../sort_streak_kit/scripts_godot/data/level_data/level_index.gd), [LevelProvider](../../sort_streak_kit/scripts_godot/data/level_data/level_provider.gd), [LevelSource](../../sort_streak_kit/scripts_godot/data/level_data/level_source.gd) và [chapter_default_1_5.json](../../sort_streak_kit/assets/builtin/chapter_default_1_5.json).

- Hai kênh default và baseline cùng nội dung byte trong bản cục bộ. Bản sao dưới Assets/assets/builtin cũng trùng. Không cộng dồn các bản sao.
- 5 chapter × 25 màn, 587 bản ghi gồm 125 default và 462 bản ghi có tag. Có 392 chuỗi initialLayout khác nhau. Màn 23 và 73 dùng chung ít nhất một chuỗi. Không dùng riêng layout làm khóa tiến trình.
- 7 màn chỉ có một layout duy nhất trong từng màn, gồm 1–5, 10 và 12. Có 20 màn có 2 layout, 54 có 3, 36 có 4 và 8 có 5. Vậy **118/125 màn có từ hai layout**. Đếm bằng giá trị initialLayout theo is_same_level, chưa chứng minh tất cả bàn đã chuyển sang Unity hoặc giải được.
- Duyệt theo thứ tự, khớp đúng giá trị trong danh sách sau dấu hai chấm, nếu không có thì dùng default. lv1 không có tag riêng. Số màn chọn ID khác default ở lv1–lv5 lần lượt là 0, 51, 102, 115, 118. Từ màn 6 đã có nhóm gộp lv2–lv5. Nhiều ID lặp giữa các bậc, nên hạ một bậc chưa chắc đổi bàn.
- 25 màn default mang nhãn Hard. Trong cùng số màn, các bậc không làm thay đổi nhãn Hard/Normal trong hai file này. Mã bàn có thể thay đổi dù nhãn không đổi. Phải kiểm tra board sau giải mã, không suy ra độ khó chỉ từ thứ tự lv.
- Unity dùng 200 màn, 20 chapter × 10 và 8 World × 25. Đếm theo target có 82 Normal, 40 Hard, 35 Frozen, 18 Challenge, 18 Boss, 6 Easy, 1 Tutorial. Trường difficulty có 23 giá trị REFERENCE_DIFFICULTY_PROVISIONAL. Có 57/125 nhãn target khác difficultyType khi so chuỗi cùng số màn. Đây là khác biệt nhãn, chưa phải 57 bàn sai. Không chuyển trực tiếp mốc thưởng 10 màn sang 25 màn.
- 126–200 chưa có dữ liệu tag tương đương trong hai file trên. Giữ ngân hàng hiện tại cho các màn này. Chưa kết luận máy chủ không có. Không tự sinh biến thể hoặc lặp lại các màn đầu.

### Quy tắc khi chạy

1. [UserLevelTag](../../sort_streak_kit/scripts_godot/data/user_level/user_level_tag.gd) khởi tạo lv2 khi lần đầu đủ điều kiện hoàn thành màn ≥5. Màn khởi tạo không cộng luôn một thắng sạch. Trước đó chưa có bậc. Với save cũ vượt màn 5, không suy diễn quá khứ.
2. [UserLevelLadder](../../sort_streak_kit/scripts_godot/data/user_level/user_level_ladder.gd) dùng n = 2, 2, 3, 5, 5. Đủ n thắng sạch liên tiếp thì tăng, dirty trong n ván cuối lớn hơn n/2 thì giảm, không chờ đủ n. Đổi bậc xóa lịch sử, chặn 1–5. Dirty là cờ của cả màn, không tăng số lần chỉ vì cùng ván bị kẹt nhiều lần.
3. juice_game_page.gd dòng 5271, 8493, 9978, 9210 ghi nhận restart, dead, booster đã dùng ngoài Undo và Hint, sau đó chấm khi hoàn tất. Loại nhánh đặc biệt theo từng sự kiện. Mở popup, mua thất bại, xem trước guide hay khởi động lại ứng dụng không tự coi là dùng booster. Kiểm thử riêng trường hợp đã dirty rồi dùng Undo.
4. [LevelManager](../../sort_streak_kit/scripts_godot/data/level_data/level_manager.gd) dòng 560–603 xét từ lần restart thứ **4** khi được phép. Hạ dần theo tag và xét default, bỏ qua cùng layout. Giảm đầu ngày có mặc định tắt và lựa chọn 1/2/3 lượt mở màn mới, cần bậc trên lv1 và có bàn khác. Thắng sạch trên bàn thực sự được hạ đầu ngày bỏ qua tiến độ thăng bậc, dirty vẫn chấm. Không áp ngoại lệ này mặc nhiên cho mọi restart.
5. hard_up mặc định tắt. Chỉ xét Hard hoặc Super Hard, loại màn 5, cần đã có bậc. Kiểm tra nhánh chuỗi ≥10 hoặc lịch sử dùng vật phẩm trong 5 màn chính gần đây theo cấu hình. Chỉ đổi ứng viên cho màn đủ điều kiện, không tự nâng lv cá nhân.
6. ztime_v1 từ màn 2. Luồng thắng ở juice_game_page.gd:9216 truyền tổng số hoa. [ZtimeCalc](../../sort_streak_kit/scripts_godot/data/ztime/ztime_calc.gd) lấy (giây chơi + 10×Hint + 5×Undo + 20×Rope + 30×dead) chia hệ số chuẩn hóa, trả 0 nếu mẫu không dương, làm tròn lên và giới hạn 0–5. Hint và Undo ảnh hưởng chỉ số này dù không làm dirty. _current_user_tags trong LevelSource chỉ trả user_level_v1 ở bản đã đọc.

## 2. Xu, thưởng và phục hồi

[Luồng gốc](../../sort_streak_kit/scripts_godot/main/pages/game/juice_game_page.gd) dòng 9151–9216 tính số cốc × mức xu mỗi cốc, cơ sở 10, có thể nhận giá trị khác từ trạng thái ván. Chỉ nhân đôi phần này khi ván đủ điều kiện. bonus_coins riêng. [RewardEconomy.Finish](../../Assets/Scripts/RewardEconomy.cs) hiện trả 10 cho lần qua màn đầu, cộng 30 cuối Chapter và 100 cuối World khi đủ điều kiện. Quà 3/6/12 ở GameScreen.Verified.cs là luồng khác.

Ví dụ giả lập màn có 8 cốc, mức 10, không có quà phụ. Phần thưởng gốc là 80 hoặc 160 xu. Unity hiện trả 10. Nếu chỉ nhân đôi 10 thành 20 sẽ khác gốc. Nếu nhân đôi toàn bộ Finish ở mốc trùng Chapter/World sẽ nhân cả phần quà. **Cần quyết định riêng việc chuyển công thức xu cơ sở sau khi mô phỏng 200 màn**. Giữ mua dây 1.200 xu ngay từ dây đầu, Hint dùng kho rồi 400 xu theo quyết định hiện có.

- [Luật](../../sort_streak_kit/scripts_godot/data/coin_bonus_level/coin_bonus_level_rules.gd) và [cấu hình](../../sort_streak_kit/scripts_godot/data/abtest/ab_configs/coin_bonus_level_rule/coin_bonus_level_rule_config.gd) tách thiếu cấu hình, đối chứng default và rule hợp lệ. Không có rule hợp lệ thì không tự bật x2. Màn 13 là mốc đủ điều kiện. Với ngày bắt đầu từ màn 13 và không gián đoạn, all xét 13/17/21/25, tối đa 4. hard xét màn hard thứ 1/4/7 đủ điều kiện trong ngày, tối đa 3. Không tự coi Boss, Challenge hoặc super_hard là hard.
- Xem ở Home không tiêu lượt. Lần vào mới ghi quyết định và tăng bộ đếm. Retry không tăng lại. Giữ quyết định khi qua ngày hoặc đổi cấu hình. Chỉ ghi hạn mức khi thực trả. Bảo toàn assignment cũ kể cả ngoại lệ màn 12. Kiểm tra đối chứng và thiếu SDK riêng.
- [UserState](../../sort_streak_kit/scripts_godot/data/user_state/user_state.gd) có begin_level_completion, finalize_level_completion và recover_pending_level_completion. Unity gọi CommitRankWin trước Economy.Finish ở [GameScreen.Verified.cs](../../Assets/Scripts/GameScreen.Verified.cs). Có rủi ro trạng thái lệch khi dừng giữa các lần ghi. Chưa tái hiện lỗi trên máy. Cần lưu quyết định thưởng trước hiệu ứng, có mã lần hoàn thành bền vững, kiểm tra từng khoản đã ghi và phục hồi khi khởi động. Không cộng lại giao dịch đã hoàn tất.
- Daily hiện có chu kỳ 7 ngày. Kiểm tra riêng điểm danh gắn thắng đầu ngày, lời khen, clear_progress_reward, bonus_level_2, thưởng video, thay prop bằng fill_pot, nhắc dụng cụ và các lượt miễn phí. Không gộp các cấu hình này vào Coin Bonus.

## 3. Nội dung và dịch vụ còn lại

| Nhóm | Bằng chứng | Kế hoạch kiểm tra |
|---|---|---|
| Frozen và Sunlight | [Ngân hàng nguồn](../../sort_streak_kit/data/levels) có 93 fallback, 121 Frozen, 426 Sunlight và 180 công thức chậu Sunlight. Unity có bộ 121 Frozen và 35 màn mang target Frozen trong Campaign | Đối chiếu điều kiện chọn, loại chậu, số bước, trạng thái khóa, thứ tự hiệu ứng và khả năng Undo. Sunlight phải khớp level, source_uid và tags. Không cộng số bản ghi thành số màn Campaign |
| Special Challenge | [Rules](../../sort_streak_kit/scripts_godot/data/special_challenge/special_challenge_rules.gd) có 200 bản v1 và 158 v2. Lịch kế thừa 27 rồi mỗi 10. Lịch theo nền tảng từ 17 rồi mỗi 5 trên Android, mỗi 10 trên iOS, có thể thay bằng special_timing | Phân biệt resume và mở mới ở LevelManager:927. Thử 16/17/22/27, từ chối lời mời, lưu case, đổi bank, quay lại sau tắt ứng dụng. Không đồng nhất 18 màn Challenge trong Unity với sự kiện phụ |
| Timed Endless | [Rules](../../sort_streak_kit/scripts_godot/data/level_data/timed_endless_rules.gd) xét mốc 30 rồi mỗi 10, có kiểm tra phiên bản. Unity có Mode.Timed, điểm cao và luồng riêng | Kiểm tra có đi được từ Home hiện tại hay chỉ còn menu cũ. So offer, checkpoint, gián đoạn, nhận quà, mức xu mỗi chậu chuyển về Campaign |
| Bloom Tower | win_streak_tower mặc định VALUE_NO, UserState lưu thời kỳ, intro, thắng, mất chuỗi, nhận thưởng. Có [GDD trong project](../../Tower_Challenge_GDD.md) | Chưa thấy triển khai tương ứng trong Assets/Scripts. Đối chiếu GDD với luật ngoài data, chốt chu kỳ và giữ hoặc mất tầng. Không reset cả điểm Rank khi mất chuỗi Tower |
| Rank | Mở khóa cục bộ 20/15/10, mô phỏng bot, mùa, quốc gia, lượt thích, streak và thưởng đã có | Kiểm tra rank_tip, rank_top3, hiệu ứng vật phẩm, phá chuỗi, chốt thưởng qua ngày. Giữ 20 avatar người chơi mới và avatar bot cũ. Không dùng lv1–lv5 cho thăng hạng mùa |
| Tắc bàn và booster | Unity có NoLegalMove, IsClosedDeadLoop, Undo, Hint, mua dây, xác nhận restart | So phân biệt dead và dead_tip, đề nghị hồi sinh, về trạng thái an toàn, nhớ ô đã lật, restart giữ chuỗi và khôi phục lựa chọn. Tách grant ở preview khỏi tính tiền Campaign |
| Dịch vụ | [ABManager](../../sort_streak_kit/scripts_godot/frame/abtest/ab_manager.gd) nằm ngoài data. Ads, auth, UniKit và Grt có cả đường chạy editor | Chỉ giả lập cục bộ trước. Không bật quảng cáo thật hay gửi dữ liệu. Lập bảng khóa, phiên bản, nhóm đối chứng và sự kiện ghi nhận. Kiểm tra điều kiện consent, khởi tạo muộn, offline, callback lặp, giới hạn theo ngày cài đặt |
| Cảm giác chơi | Có 36 mục xếp P7 gồm pickup, drop, link, haptic, âm thanh, intro, giao diện và VFX | Ưu tiên những mục có thể làm thay đổi nước đi hoặc vùng chạm. So video, thời gian và input. Giữ giao diện Picnic do chủ dự án chọn. Không chuyển mọi thử nghiệm mỹ thuật thành yêu cầu bắt buộc |

## 4. Kế hoạch thực hiện theo phụ thuộc

Các mã P là gói công việc, không phải phiên bản phát hành. P0 bao gồm xuyên suốt tiến trình, P1 và P2 có thể thực hiện song song sau khi chốt dữ liệu lưu. P3 dùng P0 và phân loại màn của P1. P4–P7 mở độc lập theo nhu cầu. Giữ v1.5.0 tối ưu tạm dừng.

| Gói | Thay đổi dự kiến | Điều kiện nghiệm thu |
|---|---|---|
| P0 · Trạng thái và phục hồi | Lập danh mục khóa PlayerPrefs, bọc đọc/ghi có phiên bản lưu, nguồn thời gian giả lập, dữ liệu quyết định đầu ván và bản ghi hoàn tất. Tách tính thưởng khỏi phần hiển thị GameScreen. Cấu hình cục bộ từng tính năng, mặc định giữ hành vi hiện tại | Save mới, save cũ ở màn 4/20/125/200, save dở và dữ liệu thiếu. Tắt ứng dụng trước/sau từng bước cộng xu, ghi clear, Rank, chuỗi và World. Khôi phục 2 lần cho kết quả như 1 lần. Không mất kho, avatar hay cờ đã mở |
| P1 · Dữ liệu màn | Tạo bộ chuyển đổi ngoại tuyến từ builtin sang schema Unity, lưu ánh xạ chapter, levelIndex, UID, tag, nguồn, phiên bản và guide. So patch, cache, default, tag gộp và tag lạ. Thử trước 1–25, mở rộng 1–125. Tách dịch vụ tải từ xa thành việc sau | 125 × 6 lựa chọn gồm default và 5 lv khớp WorldVariants. Kiểm tra 392 layout theo nội dung và từng cặp màn/guide. Chạy lại lời giải bằng VerifiedBoard. Không dùng guide cũ cho layout mới. Màn lỗi hoặc thiếu dùng bảng hiện tại. Màn 126–200 không đổi |
| P2 · Kỹ năng và hỗ trợ | Tách luật thuần, sự kiện theo ván và nơi lưu. Ghi thử kết quả User Level, Ztime, số restart, lịch sử booster, lựa chọn bàn. Sau khi P1 đạt mới bật đổi bàn. Chốt thứ tự theo luồng gọi thực tế giữa restore, hard_up, daily, Frozen, Sunlight và thử nghiệm | Màn 5→9 cho lv2, lv2, lv3, lv3, lv2 theo ca sạch/sạch/dirty/dirty. Test biên lv1/lv5, hạ ngay dirty thứ 3 ở lv4, retry 3/4/5, thiếu ứng viên khác, hạ đầu ngày 0–3, khôi phục sau nửa đêm. Không đếm thêm khi replay |
| P3 · Thưởng | Tách xu ván, chapter, World, quà sự kiện, video, Rank. Tính song song ngân sách cũ/mới trước khi đổi mức nền. Thêm quyết định x2 ở Home, vào bàn và kết quả. Xử lý daily và thưởng phụ riêng | So 200 màn từng chế độ tắt/all/hard, ngày bắt đầu giữa Campaign, 12/13, hard và super_hard, thiếu SDK, rule lỗi, đổi ngày, retry, save cũ, nhận lặp. Lập báo cáo số xu tích lũy và số lượt đủ mua Hint/dây. Không x2 thưởng ngoài phạm vi |
| P4 · Chế độ | Chia thành nhánh Frozen/Sunlight, Special, Timed, Tower. Mỗi nhánh có cờ bật, điều kiện mời, trạng thái lưu riêng và thứ tự popup | Thử mốc trùng Rank, World, Daily và sự kiện. Một lần thắng không tạo hai lời mời cùng loại. Chế độ phụ không ghi nhầm main clear hoặc dirty |
| P5 · Rank | Bổ sung kiểm thử dữ liệu quốc gia, tag và biến thể hiển thị còn thiếu, xác minh thưởng, đổi mùa, danh tính | Giữ bộ test 540 ván của Rank, thử cùng hạt giống, nạp lại, hết mùa giữa ván, nhận thưởng lặp. So trên Android khi có thiết bị |
| P6 · SDK | Giao diện cung cấp cấu hình và tag, mô phỏng editor, sau đó mới tích hợp dịch vụ được chọn. Xác định chỗ cần bảo vệ quảng cáo và chính sách gửi sự kiện | Không SDK vẫn chơi được. Không cấp đôi khi callback lặp. Phân biệt nhóm đối chứng với không có cấu hình. Không ép gắn 92 cờ nếu chưa cần |
| P7 · Trình bày | Gom các biến thể theo thao tác, phản hồi âm thanh, bố cục, hướng dẫn và hiệu ứng | So ảnh ở nhiều tỉ lệ, hai ngôn ngữ, chạm nhanh, chế độ âm thanh/rung tắt. Không ảnh hưởng luật đã duyệt |

### Bản đầu đề xuất

1. P0 và test luật P2/P3, chưa đổi gì người chơi nhìn thấy. Dùng bản sao QA, tuyệt đối không xóa tiến trình thật.
2. Chuyển thử 25 màn đầu, tạo bảng so lựa chọn cho các ca có/không có bàn khác. Kiểm chứng ID, số cốc, điều kiện thắng và guide. Ghi lại các trường chưa ánh xạ được.
3. So sánh Economy hiện tại với công thức theo cốc và phương án giữ cơ sở 10, mô phỏng cả trường hợp x2 tắt. Chỉ bật cấp xu sau khi chọn được ngân sách. Không thay giá booster.
4. Mở dần bằng cấu hình nội bộ và chạy lại test Campaign 200 màn, Rank, Hint, Undo, quà và save cũ. Khi tắt cờ, hoàn thành ván đã gán theo quyết định ban đầu, dùng mặc định cho ván mới.

### Ranh giới bằng chứng

Các file self-test Godot gồm content_level_experiment, coin_bonus_level_rules, hard_level_up, level_experiment_overlay, repeat_fail_downgrade, user_level_ladder và ztime_calc. Dùng chúng làm ca đối chiếu khi triển khai. Báo cáo này chưa chạy lại game, chưa giải mã hay xác minh lời giải 392 layout, không xác nhận nhóm thử nghiệm trực tuyến, không khẳng định tương đương 100%.
