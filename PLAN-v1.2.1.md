# Fruit Streak v1.2.1 — Guide, campaign và tiến độ

Kế hoạch ngày 14/12/2026 · Mốc đối chiếu v1.2.0, commit `cf4f03f` · Đã triển khai, chờ nghiệm thu trên thiết bị

## Ghi nhận khi triển khai

- 70 board và guide bị lỗi khớp nguyên bản với MainExpansion. Có 62 trường hợp bị từ chối ngay bước 1, 3 ở bước 2 và 5 có nguồn hoặc đích không hợp lệ ở bước 1. Chưa xác định vì sao bank gốc chứa các bước đó.
- Dùng lại khóa clear theo ID của Unified. Không chuyển Stage hay Completed.Main sang ID mới vì chưa xác minh được ánh xạ. Người chỉ có save legacy có thể thấy ít mảnh hơn so với bộ đếm cũ. Các khóa legacy được giữ nguyên. Không thể tự phân biệt các clear từ bank thử nghiệm đã dùng chung khóa trước bản vá.
- Gộp công cụ sửa và kiểm tra guide vào CampaignGuideAudit. Các bài test tiến độ dùng dữ liệu trong bộ nhớ. Không chạy Reset Progress hoặc công cụ chụp tự ghi PlayerPrefs.
- Chạy CampaignRegressionTests.StartBatchSmoke trong Unity batch không kèm -quit. Test dùng Main.unity và board runtime. Việc nhập liệu bằng tay, gián đoạn lưu, nâng cấp APK, âm thanh, tốc độ khung hình và giao diện thiết bị cần kiểm tra riêng.

## Mục tiêu và giới hạn

Người chơi có thể đi từ màn 1 đến 200, dùng Hint, đóng và mở lại game mà Home, Chapters, Gallery và kết quả thắng vẫn khớp nhau. Mỗi lần thắng đầu chỉ nhận đúng một phần thưởng cơ bản. Mọi màn có lời giải được kiểm chứng bằng chính luật runtime.

Giữ nguyên ID, thứ tự, board, queue, quota, độ khó, luật di chuyển, điều kiện mở khóa và kinh tế hiện tại. Giữ Tutorial thủ công. Không xóa legacy, không thay renderer, không thêm SDK, không tạo art mới. Không sửa dữ liệu người chơi thật khi chạy QA. Nếu cần đổi luật, dừng riêng thay đổi đó và ghi lại trường hợp tái hiện.

## Mốc đo trước khi sửa

| Kiểm tra | Kết quả | Ý nghĩa |
|---|---|---|
| UnifiedCampaign | 200 ID, 20 chapter | Kiểm tiếp thứ tự và số thứ tự trong chapter |
| Chạy lại guide bằng Execute | 75 thắng, 70 bị từ chối, 55 thiếu | Kiểm lại cả trường size theo runtime trước khi ghi |
| Guide bị từ chối | 34 Normal, 18 Hard, 18 Boss | Các ID chẵn từ 28 đến 200 trừ đuôi 6. Đây là dấu hiệu để truy nguồn, chưa kết luận nguyên nhân |
| Thiếu guide | 35 Frozen, 18 Challenge, 1 Normal, 1 Hard | Kiểm riêng Ice và cơ chế đặc biệt |
| Solve với giới hạn 12.000 rồi chạy lại | 200/200 thắng từ board ban đầu | Chưa chứng minh Hint luôn đúng sau khi người chơi đi lệch |
| Story | 25 mảnh mỗi World, 6 tranh, MainCount mặc định 386 | Campaign 200 màn cần 8 World |

## Thứ tự triển khai

### 1. Chốt dữ liệu gốc và tái hiện lỗi

- Thêm công cụ Editor chỉ đọc ở `Assets/Editor/CampaignGuideAudit.cs`. Dùng chung kiểu dữ liệu và quy tắc giải mã với `GameScreen.Verified.cs`. Kiểm thử thêm bằng JsonUtility trong Unity, tránh khác biệt với phép đo C# ngoài Editor.
- Kiểm ID 1–200 liên tục, chapter 1–20, numberInChapter 1–10, board khởi tạo được, số dây và chỉ số hợp lệ. Kiểm tra nguồn dữ liệu nào thực sự được chọn khi mở Home và Chapters.
- Tạo báo cáo theo ID gồm nguồn ứng viên, hash board chuẩn hóa, target, số bước, bước lỗi đầu tiên, source/cut/destination, size, trạng thái trước bước lỗi, kết quả Inspect và Execute, Won. Tách thiếu, sai cấu trúc, bị từ chối, chưa thắng, thừa bước sau thắng và vượt ngân sách tìm kiếm.
- Đối chiếu màn 28/30/32 với màn hợp lệ 27/29 và màn thiếu 26. So board với bank nguồn theo nội dung thay vì chỉ ID. Kiểm tra thứ tự dây, chỉ số cắt, biến đổi khi ghép bank, queue và luật reveal. Tìm script tạo campaign nếu có. Nếu không xác định được nguồn, lưu bằng chứng và sửa tại dữ liệu xuất cuối, không suy đoán quy luật đổi index.
- Ghi lại hành vi Home, Go, Next, replay, save và coin trên profile QA riêng. Không dùng Reset Progress trên profile đang chơi.

**Điều kiện qua bước** — Có báo cáo cho 200 màn, giải thích mọi khác biệt so với mốc đo. Công cụ kiểm tra không ghi JSON hoặc PlayerPrefs.

### 2. Sửa dữ liệu Guide có kiểm soát

1. Giữ nguyên mọi guide hợp lệ. Đánh dấu riêng Tutorial và các bước dạy cơ chế. Nếu guide dạy cơ chế lỗi, giữ đoạn đầu hợp lệ và duyệt thủ công phần thay thế.
2. Ưu tiên khôi phục guide đúng từ nguồn nếu đối chiếu được. Nếu thiếu hoặc sai, chạy VerifiedBoard.Solve ngoại tuyến, bắt đầu với giới hạn 12.000. Ghi trạng thái timeout, limit, unsupported riêng. Không tự thêm dây hoặc sửa board để giải.
3. Chạy lại trên snapshot mới qua Inspect và Execute, kiểm size nếu có, không lặp trạng thái, không thừa bước, kết thúc Won. Đối chiếu thêm ExecuteTracked trên các màn có cascade, Mystery, Ice, lock và refill.
4. Xuất bản nháp và diff theo ID. Chỉ cập nhật trường guide trong UnifiedCampaign.json. So sánh sâu mọi trường ngoài guide, kể cả trường serializer không nhận diện. Giữ nguyên file nguồn và .meta. Không ghi nếu một màn chưa đạt.
5. Tách lệnh Validate All Guides, Repair Invalid Guides và Generate Missing Guides. Hai lệnh ghi có chế độ xem trước. Chạy lại lần hai phải không phát sinh diff. Nếu có pipeline sinh JSON, gắn validator sau bước ghép để tránh tái phát.

**Điều kiện qua bước** — 200/200 guide thắng, không thay đổi dữ liệu ngoài guide, không thay guide hợp lệ. Không tuyên bố lời giải tối ưu nếu chưa đo.

### 3. Đồng bộ Hint và Tutorial

- Trong TryVerifiedGuide hiện tại, một bước lỗi ở cuối làm cả chuỗi bị bỏ qua. Tách kiểm tra toàn chuỗi khỏi thao tác vẽ. Xác minh một lần khi cần, lưu ánh xạ StateKey sang bước kế tiếp theo màn. Kiểm StateKey có phân biệt queue, lock, ice và dây bổ sung. Hủy cache khi đổi board hoặc nguồn dữ liệu.
- Chỉ dùng bước khớp trạng thái hiện tại và qua Inspect. Nếu lệch đường, không ép người chơi quay lại. Với thông tin ẩn, chỉ đề xuất nước hợp lệ từ thông tin nhìn thấy. Kiểm tra cả guide đã tính sẵn để tránh dùng màu ẩn làm căn cứ. Thử hai board cùng phần nhìn thấy nhưng khác màu ẩn.
- Khi không có thông tin ẩn, giữ solver có giới hạn thời gian và số trạng thái. Tách hết thời gian khỏi hết nước đi. Không gọi tìm kiếm nặng mỗi OnGUI. Nếu không có gợi ý an toàn, không hiển thị mũi tên sai hoặc tự tuyên bố thua.
- Test Hint trước/sau Undo, Restart, thêm dây, đổi thứ tự hiển thị, reveal, phá băng, mở khóa, refill, đang bay và sau thắng. Kiểm Tutorial bằng thao tác chạm thật. Không thay logic tính phí Hint nếu chưa có quyết định sản phẩm.

**Điều kiện qua bước** — Mọi Hint hiển thị đều hợp lệ tại thời điểm bấm. Hint không sửa board, không lộ màu ẩn. Ghi riêng tỷ lệ tìm được Hint khi đi lệch.

### 4. Một nguồn tiến độ cho campaign chính

Tách hai lớp C# nhỏ. CampaignCatalog đọc UnifiedCampaign, cung cấp ID, index, chapter và tổng màn. CampaignProgress đọc/ghi trạng thái theo ID, cung cấp số màn đã thắng, màn chưa thắng đầu tiên và trạng thái hoàn thành. Giữ PlayFlow.MainCount cho chế độ legacy.

| Thành phần | Quy tắc đề xuất |
|---|---|
| Home Play | Vào ID chưa thắng đầu tiên. Khi hoàn tất, mở Chapters để chọn chơi lại |
| Chapters | Đọc trạng thái từng ID, giữ luật khóa hiện hành. Go chỉ dùng trong QA |
| Next | Khi thắng bình thường đi tiếp theo thứ tự. Khi replay hoặc nhảy màn không bỏ qua khoảng trống. Không truy cập index 200 |
| Puzzle và Gallery | 1 lần thắng đầu = 1 mảnh. Tính số World bằng làm tròn lên tổng màn chia 25. Chặn chỉ số vượt giới hạn |
| World 7–8 | Tạm giữ cơ chế lặp tranh hiện tại. Không đưa sản xuất hai tranh mới vào bản vá |
| Sau màn cuối | Chỉ báo hoàn tất khi đủ 200 ID. Giữ World 8 ở 25/25, cho chơi lại, không cấp lại thưởng |
| Lỗi tải dữ liệu | Không dùng 386 thay cho 200, không ghi đè save. Hiển thị lỗi có thể thử lại và ghi log |

Rà các điểm đọc trong GameScreen.cs, GameScreen.Pages.cs, GameScreen.Story.cs và GameScreen.Verified.cs. Tách bank đang preview khỏi catalog chính. Cập nhật cache sau clear, reset QA, đổi nguồn và tải save. Kiểm tra cả nhãn gift, remainingLevels và chuỗi EN/VI.

### 5. Bảo vệ save và phần thưởng

- Kiểm tra khóa `SortStreak.MainExpansion.Clear.{id}` có từng dùng chung ID giữa các bank hay không. Đối chiếu `SortStreak.Stage` và `SortStreak.Completed.Main.{index}` với dữ liệu cũ. Hiện MainClears lấy max của hai tổng, không thể suy ra chính xác từng ID bằng phép tính này.
- Đọc thử và lập bảng trước/sau cho save mới, chỉ Unified, chỉ legacy, hỗn hợp, có lỗ hổng và stage vượt 200. Chỉ chuyển khi xác minh được mapping. Không biến tổng N thành N màn đầu đã thắng. Nếu không rõ nguồn, giữ nguyên khóa cũ, chặn migration tự động cho trường hợp đó và báo cáo ảnh hưởng trước phát hành.
- Nếu cần migration, ghi vào namespace có version, lưu bản sao các khóa liên quan, đọc kiểm lại rồi mới đánh dấu hoàn thành. Chạy lại không đổi kết quả. Không cộng thưởng hồi tố. Giữ coin, avatar, settings, gift và các mode khác.
- Hiện thắng đầu lưu +2 rồi +8 trong cùng luồng xử lý. Gom thưởng cơ bản +10 và cờ clear về một điểm xử lý theo ID. Tách thưởng event. Một lần gọi Save không đảm bảo giao dịch nguyên tử. Kiểm thử dừng app giữa các bước, dùng bản ghi phục hồi nếu phát hiện lệch.
- Kiểm tra double tap, callback lặp, replay, thoát khi animation đang chạy, mở lại và nâng cấp từ bản cũ. Phân biệt coin cơ bản với bonus sự kiện trong báo cáo.

**Điều kiện qua bước** — Không mất tiến độ đã xác minh, không nhận trùng thưởng, không làm thay đổi mode khác. Có đường quay lại bản cũ trên profile thử nghiệm.

## Ma trận nghiệm thu

| Ca | Kỳ vọng |
|---|---|
| Cài mới | Màn 1, World 1 ở 0/25, Tutorial hoạt động |
| Màn 3, 8, 9, 13, 14, 16, 19, 21–23 | Kiểm nước đi, lock, Undo và phát hiện bế tắc |
| 10→11, 20→21, 190→191 | Đổi chapter đúng, không tự đổi World |
| 24→25→26, 49→50→51 | Sau đủ 25 hoặc 50 lần thắng đầu, World mới ở 0/25. Gallery cũ đủ 25/25 |
| 150→151, 175→176 | World 7 và 8 có tranh, không lỗi chỉ số |
| Đã thắng 1, 2, 4 | Có 3 mảnh, Play vào 3, replay 4 không tăng mảnh |
| Chỉ thắng 200 bằng QA | Không báo hoàn tất toàn campaign |
| 199→200, đã thắng đủ | 8 World hoàn thành, không có màn 201. Mở lại và replay không tăng thưởng |
| Gift 5/6 rồi nhận quà | Phân biệt thưởng event và +10 cơ bản, không phát lại khi reload |
| Save cũ, hỗn hợp, nâng cấp hai lần | Không mất dữ liệu, không nhân đôi tiến độ hoặc coin |
| Guide lỗi giả lập, JSON thiếu, ID trùng | Báo lỗi rõ, không crash, không ghi save sai |

## Build, bàn giao và rollback

1. Commit riêng cho audit, dữ liệu guide, Hint, progression, save và test. Có thể hoàn tác dữ liệu guide độc lập. Không dùng thao tác hoàn tác source để khôi phục PlayerPrefs.
2. Mở rộng ApkIntegrationVerify.Run vì hiện chỉ đếm số level ở phần campaign. Giữ smoke legacy riêng, thêm smoke Unified từ Main.unity, đọc lại JSON sau import, chạy tự động 200 guide và mô phỏng tiến độ 0–200.
3. Chạy Unity 2022.3.62f2 Play Mode và APK IL2CPP ARM64. Thử cài mới và nâng cấp cùng package/signing trên thiết bị QA. Kiểm touch, kéo thả, banner, safe area, EN/VI, 60/120 FPS nếu thiết bị hỗ trợ. So thời gian Hint và GC với v1.2.0.
4. Chặn phát hành nếu còn crash, mất save, sai thưởng, sai màn tiếp theo, Hint bất hợp lệ, lộ Mystery hoặc guide chưa đạt 200/200. Ghi rõ ca chưa chạy và thiết bị đã thử.
5. Bàn giao báo cáo trước/sau theo ID, diff dữ liệu, kết quả migration và smoke, APK test, changelog. Chỉ đánh dấu v1.2.1 hoàn tất sau khi qua nghiệm thu.

## Ước lượng

Một người thực hiện khoảng 4–6 ngày công nếu mapping save rõ ràng và có thiết bị QA. Audit và Guide 1–1,5 ngày, Hint 0,5–1 ngày, campaign và save 1,5–2 ngày, QA và build 1–1,5 ngày. Đánh giá lại sau bước 1 nếu phải phục hồi dữ liệu legacy hoặc sửa pipeline sinh level.
