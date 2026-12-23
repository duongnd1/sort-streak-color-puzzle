# Frozen, Sunlight và Fill Pot

Ngày 15/12/2026. Phạm vi là luồng Campaign và Special có sẵn trong Unity. Chưa đối chiếu trực tiếp trên thiết bị.

## Cấu hình

| APK ARM64 1.4.0 (4) | Nhóm | SHA-256 |
|---|---|---|
| [Mặc định](../../Builds/SortStreak_Mechanics_Default.apk) | no, no, no | 147A8210FFFF1E84354F27A6E36B3E5B2121107F65BBA486A4D39F5128F13EA1 |
| [QA](../../Builds/SortStreak_Mechanics_QA.apk) | yes, yes, undo | 28F0B876BB862D8F04693378E9EEC1B0F9647597CA8CD1C2104F519AF794FBCA |

Bản QA dùng mã ứng dụng riêng com.DefaultCompany.SortStreakColorPuzzle.mechanicsqa. Đã kiểm tra chữ ký v1/v2, CRC và nội dung ba tệp mechanics.json, AfterFill.txt và experiments.json trong từng APK. Unity báo StackAllocator khi thoát sau build, chưa xác định ảnh hưởng trên thiết bị. Màn 26 đã qua kiểm thử tải lại sau Fill Pot và theo Hint đến khi thắng sau 15 nước.

Đọc [experiments.json](../../Assets/Resources/SkillBoards/experiments.json) và khóa cục bộ SortStreak.AB.<tên>. Không tự bật khi chưa có giá trị. Các ván đã lưu giữ nguyên biến thể và vị trí vật phẩm.

| Khóa | Mặc định | Giá trị thử nghiệm |
|---|---|---|
| frozen_gameplay | no | yes chọn bản Frozen từ màn 26 rồi cách 5 màn |
| sunlight_gameplay | no | yes xét danh sách 36 mốc gốc, công thức phải khớp màn, UID, tag và dữ liệu nguồn |
| prop_replace | no | undo thay Undo, hint thay Hint |
| prop_unlock | no | yes mở sớm, rope_2_undo_3_hint_5 đổi mốc mở cho nút được thay |

- Màn 26 có trái đóng băng. Không kéo đoạn chứa băng. Ghép đúng màu vào đầu dây có băng để phá băng. Undo trả lại trạng thái trước thao tác.
- Màn 41 với lv3 có giỏ mặt trời. Trái vẫn di chuyển trên dây của giỏ bị đóng băng. Khi giỏ mặt trời hoàn thành, tất cả giỏ bị đóng băng được mở và có thể thu tiếp trong cùng lượt. Công thức không hợp lệ sẽ được bỏ qua. Màn 42 có đủ 5 công thức sẵn sàng.
- Fill Pot kế thừa mốc mở của nút bị thay. Tặng một lần khi vào nhóm thay vật phẩm từ màn 2, sau đó dùng kho rồi trả 800 xu. Tìm theo thứ tự hiển thị, xét trái thường và băng trước trái ẩn. Không lấy trái từ cột khóa. Phân phối lại theo seed và thử tối đa 64 lần mỗi giỏ mỗi lượt xét. Nếu không có giỏ hợp lệ, giữ nguyên tiền và lượt. Sau khi dùng, xóa lịch sử Undo trước đó. Một lần dùng trong Campaign đánh dấu ván có trợ giúp.
- Tham chiếu trực tiếp [Game page](../../sort_streak_kit/scripts_godot/main/pages/game/juice_game_page.gd), [luật bàn](../../sort_streak_kit/scripts_godot/gameplay/juice_sort/core/juice_rules.gd), [chọn giỏ](../../sort_streak_kit/scripts_godot/gameplay/juice_sort/core/juice_solver.gd) và [thay thưởng](../../sort_streak_kit/scripts_godot/data/abtest/ab_configs/prop_replace/prop_replace_reward.gd).

## Dữ liệu và kiểm thử

Unity đã phát lại 14.994 nước đi từ bàn ban đầu và 13.404 nước từ trạng thái sau khi dùng Fill Pot ngay đầu màn. Hai tập đều hoàn thành 240/240 bố cục. Tệp [AfterFill.txt](../../Assets/Resources/SkillBoards/AfterFill.txt) lưu UID, giỏ, seed, cờ cho phép lật trái ẩn và đường đi. Trước khi gợi ý, game phát lại đường đi, đối chiếu trạng thái hiện tại và kiểm tra tính hợp lệ của nước. Khi còn trái ẩn, game chỉ gợi ý dựa trên thông tin nhìn thấy.

Để kiểm tra bằng hình ảnh, xem [Frozen 26](../../Builds/QA150/RankProbe/Renders/mechanic26.png), [hướng dẫn Sunlight 41](../../Builds/QA150/RankProbe/Renders/guide41.png) và [Fill Pot](../../Builds/QA150/RankProbe/Renders/fillFlight.png).

Chạy python Tools/ImportSkillBoards.py trước python Tools/ImportMechanics.py tại gốc dự án. Công cụ kiểm tra 180 hash đầu vào và 163 hash sau chuyển đổi. Đối chiếu 105 bản ghi với bảng chương 1–5. 17 công thức skipped không được áp dụng. 121 bản ghi Frozen và 163 công thức ready cho 240 bố cục khác nhau. [Lời giải](MechanicSolutions.tsv) được Unity phát lại, kiểm tra Undo từng bước và khôi phục Fill Pot theo seed trên 240 bàn lúc bắt đầu.

Các probe trong [SaveFlowProbe.cs](../../Tests/SaveFlowProbe.cs) chỉ dành cho bản sao QA. ProbeMechanicFlow kiểm tra mốc 26/41, ưu tiên Sunlight, đổi nhóm sau khi lưu, dùng miễn phí, trả xu, thiếu xu, thắng bằng Fill Pot và 8 trường hợp từ selftest Godot. ProbeMechanics kiểm tra toàn bộ bố cục. RankRenderProbe xuất ảnh hướng dẫn và chuyển động.

## Chưa xác minh

- Campaign Unity có 200 màn, dữ liệu phân nhánh theo UID và tag hiện đủ đến màn 125. Không tự gán công thức Sunlight cho 126–200 nếu không có UID và tag khớp. Không đưa ngân hàng 426 đề Sunlight độc lập vào lịch Campaign vì luồng chính đọc công thức.
- Thuật toán phát hiện vòng lặp, gợi ý khi hết nước, hiệu ứng băng, bản dịch, thời gian hoạt ảnh và thứ tự popup còn cần so với bản chạy Godot. Chưa chứng minh mọi trạng thái sau khi dùng vật phẩm đều giải được. Mã gốc có trường hợp trả về phương án đầu khi mọi phương án đều bế tắc.
- Chưa có Remote Config thật. Phần thưởng Special và Rank có ánh xạ vật phẩm. Các hệ thống thưởng chưa triển khai đầy đủ như Tower vẫn cần nối sau.
