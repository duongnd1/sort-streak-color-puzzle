# Fruit Streak v1.3.0 — Cảm giác chơi, chuyển động, UI và VFX

Ngày 14/12/2026 · Nền v1.2.1 trong workspace · Đã triển khai bản QA, chờ thử trên thiết bị

## Kết quả kiểm thử Unity

- Play Mode đối chiếu 200 màn với VerifiedBoard, 1.922 lượt thu giỏ, 53 nước có nhiều giỏ, 11 lần mở khóa và 211 lần lộ vật phẩm. Xem `Builds/QA130/collections.csv` để phát lại theo màn và bước.
- Thử 100 cặp thao tác chờ bằng mốc thời gian mô phỏng 60/120 Hz, Undo, Restart, thả sai và mất focus. Đây là kiểm tra logic thời gian, chưa đo FPS hay cảm ứng thật.
- Đã kiểm tra ảnh Hint ở 8 tỷ lệ màn hình với 3 skin và EN/VI. Mỗi tỷ lệ dùng một cấu hình mẫu. Clip màn 1 không có âm thanh, chạy bằng kịch bản trong Editor và tắt ghi thưởng. Clip 1.2.1 lấy mẫu theo nhịp Editor, clip 1.3.0 lấy mẫu theo thời gian thực. Chỉ đối chiếu hình ảnh, không so tốc độ bằng hai clip.
- Giữ tần số spring, damping, ngưỡng kéo và kinh tế cũ. Chưa thêm tùy chọn giảm chuyển động. Không có thiết bị ADB để thử cài nâng cấp, rung, âm thanh, cảm ứng nhiều ngón, nhiệt, GC và p95/p99.

## Mục tiêu

Người chơi thấy rõ mình đang cầm nhóm trái cây nào, thả được ở đâu và vì sao một nước đi được chấp nhận hoặc từ chối. Khi chơi nhanh, mỗi lần thu giỏ phải hiện đúng màu, đúng đích và không che nước đi tiếp theo. Cảm giác điều khiển nhất quán ở 60 và 120 Hz.

Giữ nguyên Sweet Picnic, IMGUI, GL.QUADS, 200 board, Guide, luật, phần thưởng, save và công cụ QA. Chưa đổi engine UI, thêm SDK, thiết kế lại Home hoặc sản xuất tranh mới. Các mốc thời gian dưới đây là đề xuất để thử, chưa phải kết quả đo.

## Những điểm cần xử lý trước

| Quan sát từ mã v1.2.1 | Rủi ro cần tái hiện | Hướng xử lý |
|---|---|---|
| GameScreen.Verified.cs dùng ngưỡng kéo 7 đơn vị ở cả lúc di chuyển và nhả | Chạm thành kéo, nhất là khi scale UI thay đổi | Dùng chung ngưỡng theo tọa độ logical. Đo trên máy thật trước khi đổi |
| Chuyến bay 170–230 ms, nhận input sớm 65 ms | Nước mới có thể thay hiệu ứng cũ ở cuối chuyến bay | Tách nhận ý định khỏi thực thi, kiểm lại trạng thái khi thả |
| Harvest bắt đầu sau 40 ms, kéo dài 440 ms, dùng chung một bộ biến | Hai lượt thu sát nhau có thể ghi đè. Victory có thể mở trước giỏ cuối | Theo dõi từng lượt thu. Chỉ chờ phản hồi thiết yếu trước khi hiện kết quả |
| Màu giỏ thứ hai trở đi được suy ra bằng phép cộng và modulo | Quota có thể hiển thị sai màu trong cascade | Dùng Slot, Color và QueueIndex từ MoveEffects.Collections của ExecuteTracked |
| VfxSystem có 84 hạt, 8 vòng sáng và một banner chính | Combo, quà và thắng có thể tranh nhau chỗ hiển thị | Giữ giới hạn ban đầu, phân ưu tiên, đo trước khi tăng |
| RopeSpringSystem có 10 đoạn, 1,85 Hz và damping 0,38 | Đổi đồng thời nhiều tham số khiến khó biết cải tiến nào có tác dụng | Giữ cấu hình gốc làm đối chứng, chỉ đổi từng nhóm |

## Trình tự triển khai

### 0. Ghi mốc v1.2.1 và dựng ca tái hiện · P0 · 0,5 ngày

- Ghi hash của source và APK hiện tại vì workspace còn thay đổi chưa commit. Giữ riêng APK 1.2.1 và các báo cáo QA. Không ghi đè file người dùng.
- Chạy lại CampaignRegressionTests và ApkIntegrationVerify. Mốc đối chiếu là 200/200 Guide, 7.955 trạng thái trên đường giải có Hint hợp lệ và 189/199 ca đi lệch có gợi ý trong lần đo trước. Đo lại nhóm đi lệch vì solver có giới hạn thời gian.
- Duyệt 200 Guide bằng ExecuteTracked để tìm ID màn và bước thực tế có cascade, refill, mở khóa, Mystery, Ice, gift và thắng. Lưu ca tái hiện gồm ID, bước, snapshot đầu, thao tác, kết quả mong đợi. Dùng fixture QA riêng nếu campaign không có ca cần thử.
- Ghi video và profiler cùng kịch bản trên bản gốc và bản mới. Khi chưa có máy thật, đánh dấu phần đo còn thiếu.

**Qua bước khi** có thể phát lại cùng chuỗi thao tác, phân biệt được lỗi logic và lỗi hiển thị.

### 1. Đúng phản hồi khi chơi nhanh · P0 · 1–1,5 ngày

- Giữ VerifiedBoard là nguồn kết quả duy nhất. Sau mỗi ExecuteTracked thành công, ghi lại thứ tự dây trước và sau, vị trí nguồn, đích, các lần thu, refill và trạng thái thắng. Không thực thi lại nước đi để dựng hiệu ứng.
- Tách phần điều phối hiệu ứng trong GameScreen.Verified.cs thành lớp nhỏ nếu cần. Mỗi lượt có ID phiên và ID nước đi. Dùng bộ nhớ tái sử dụng cho các giỏ đang bay, giữ tham chiếu theo slot thay vì vị trí cột có thể thay đổi.
- Gắn từng giỏ với đúng màu và ô quota. Khi quota vượt số ô hiển thị, kiểm tra đích và số đếm. Không dùng màu suy đoán. Tách trạng thái hiển thị gift khỏi logic cộng thưởng.
- Giữ khả năng nhận chạm sớm. Không cho nước mới ghi đè chuyến bay chưa kết thúc. Nếu cần, chỉ giữ một thao tác chờ, kiểm tra lại bằng Inspect, bỏ khi đổi màn, Undo, Restart, Home, thêm dây, mất focus hoặc đổi overlay.
- Cập nhật animation một lần mỗi frame. Các lượt IMGUI Layout/Repaint không được phát thêm âm thanh, rung, cộng điểm hay xử lý lại input.
- Khi thắng, chờ giỏ cuối chạm quota rồi hiện kết quả. Không chờ confetti tắt. Tách thời điểm lưu chiến thắng khỏi callback animation.

**Nghiệm thu** — Chạy 50 chuỗi thao tác nhanh ở mỗi mức FPS. Không sai màu, mất giỏ, nhân đôi nước đi hoặc phát hiệu ứng từ màn cũ. Sau Undo và Restart, quota hiển thị khớp board.

### 2. Chạm, kéo thả và chuyển động dây · P0 · 1–1,5 ngày

| Tình huống | Phản hồi cần đạt | Khoảng thử ban đầu |
|---|---|---|
| Chạm chọn | Đánh dấu chính xác đoạn từ vị trí cắt, giữ phần còn lại dễ đọc | Hiện ở frame vẽ kế tiếp, nhấc nhẹ 70–100 ms |
| Kéo | Giữ offset tại điểm chạm, đầu dây cố định, đuôi bám tay. Đích hợp lệ có viền và dấu riêng | So ngưỡng 7 hiện tại với 9 đơn vị logical |
| Thả đúng | Cung bay theo khoảng cách, đáp đúng vị trí, dây đích nảy một lần | Giữ 170–230 ms làm mốc |
| Thả sai | Trả về nguồn, phản hồi tại đích, không đổi board | 100–150 ms, một rung nhẹ nếu bật |
| Hủy kéo | Thả ngoài vùng, mất focus hoặc mở popup giải phóng trạng thái kéo | Không tính là nước sai |
| Thu giỏ | Giỏ đầy nảy nhẹ rồi bay về quota, các lượt liên tiếp lệch nhịp | Thử 320–440 ms, lệch 45–70 ms |
| Thắng | Quota chốt trước modal, nút bấm đúng vị trí hiển thị | Mục tiêu modal sẵn sàng trong 650 ms sau thả cuối thông thường |

- Tính đích hợp lệ khi đổi nguồn, vị trí cắt hoặc trạng thái board. Không chạy solver mỗi frame. Mystery chỉ dùng thông tin hiển thị. Không để highlight tiết lộ màu ẩn.
- Thử kéo ngắn, đổi hướng, kéo qua nhiều dây, thả sát rìa, chạm ngón thứ hai và mất focus. Bảo toàn cả tap–tap và drag–drop.
- Dùng thời gian thực cho spring, giới hạn bước thời gian sau khi app trở lại. Kiểm tra đường nối ribbon và vị trí móc khi lực kéo lớn. Không đổi đồng thời tốc độ bay, độ nảy và lực cản.

**Nghiệm thu** — Cùng chuỗi input ở 60/120 Hz tạo cùng kết quả board. Không kẹt trạng thái nhấn, nhảy vị trí, xuyên UI hoặc phát rung hai lần.

### 3. UI và khả năng đọc bàn chơi · P1 · 1 ngày

- Ưu tiên gameplay. Phân biệt nhóm đang chọn, đích hợp lệ, Hint và trạng thái khóa bằng hình dạng cùng màu sắc. Giữ rõ số lượng, quota, giỏ sự kiện và lớp băng. Kiểm tra đủ ba skin.
- Toolbar có trạng thái nhấn, vô hiệu hóa và số lượt còn lại. Đồng bộ vùng chạm với vị trí sau scale. Mục tiêu vùng tương tác khoảng 48 dp trên Android khi bố cục cho phép.
- Kiểm tra trạng thái không còn nước, vòng lặp, thêm dây, Hint chưa tìm được và Replay. Dùng thuật ngữ trái cây, giỏ, dây nhất quán trong UiText cho EN/VI. Không đổi ID dữ liệu nội bộ chỉ để đổi tên hiển thị.
- Home, Chapters, Gallery và Victory dùng chung phản hồi nút. Giữ bố cục hiện có. Thử nhãn dài, World 8, hoàn thành 200 màn, số coin lớn và quà 5/6.
- Kiểm tra 21:9, 20:9, 19.5:9 có banner, 16:9 dọc, 3:2, 4:3, 16:10 và 16:9 ngang. Chụp trạng thái thường, kéo, thu giỏ và thắng trên profile QA riêng.

**Nghiệm thu** — Không cắt chữ, che nút, tràn safe area hoặc dịch vùng chạm khi nhấn. Người chơi nhận ra trạng thái chính mà không chỉ dựa vào màu.

### 4. VFX, âm thanh và rung · P1 · 1 ngày

| Sự kiện | Hình ảnh | Âm thanh và rung |
|---|---|---|
| Chọn / nhả | Viền chọn, dây chuyển động nhẹ | Một phản hồi lúc bắt đầu thao tác |
| Đáp đúng / sai | Nảy cục bộ hoặc lắc ngắn | Phát đúng thời điểm đáp hoặc từ chối |
| Mở khóa / tan băng / lộ Mystery | Hiệu ứng đúng slot, không che thông tin mới | Gộp các âm trùng trong cùng lượt |
| Thu giỏ / gift | Hạt tại giỏ, quota phản hồi khi nhận | Một nhịp chính, không cộng thưởng qua VFX |
| Combo / thắng | Một banner nổi bật, thắng ưu tiên hơn combo | Không phát chồng fanfare và âm thu thường |

- Tách phản hồi thiết yếu khỏi hạt trang trí. Khi đầy bộ đệm, giảm hạt trước, không bỏ chỉ báo đích, quota hoặc trạng thái khóa.
- Kiểm tra bật/tắt nhạc, SFX và rung riêng biệt. Không phát lại âm hoặc rung khi quay về từ nền. Không thêm gói âm thanh mới trong phạm vi mặc định.
- Nếu còn ngân sách, thử tùy chọn giảm chuyển động. Giữ đủ phản hồi gameplay khi tắt hiệu ứng trang trí.

**Nghiệm thu** — Không có banner che vùng thả, âm lặp do OnGUI hoặc hiệu ứng còn sót khi chuyển màn. Có clip trước/sau cho nước thường, từ chối, cascade và thắng.

### 5. Kiểm thử và đóng gói · P0 · 1–2 ngày

| Nhóm | Ca bắt buộc |
|---|---|
| Logic | Replay 200/200, giữ nguyên JSON campaign, Undo trước/sau thêm dây, Hint đúng và lệch Guide, tiến độ 0–200, thưởng không trùng |
| Điều khiển | Màn 1, 3, 8, 24–26, 28, 30, 76, 199–200 và các bước đặc biệt tìm ở pha 0. Thêm chạm nhanh, kéo hủy và mất focus |
| Đồng bộ | So từng CollectionStep với giỏ hiển thị, số mảnh, coin, gift, thứ tự dây sau refill. Thử Undo khi giỏ đang bay và Home ngay sau thắng |
| Hiệu năng | Máy Android 60 Hz và máy 120 Hz tương thích. Đo cùng cấu hình, cùng kịch bản sau warm-up, ba lượt 60 giây và một phiên 15 phút |
| Bản cài | APK IL2CPP ARM64 riêng, kiểm chữ ký, cài mới và nâng cấp từ 1.2.1 trên profile QA. Không dùng Reset Progress trên save thật |

Mục tiêu đo trên máy tham chiếu là p95 thời gian frame không vượt 16,7 ms ở 60 Hz và 8,3 ms ở 120 Hz. Ghi thêm p99, GC Alloc, bộ nhớ, nhiệt và độ trễ chạm. Nhắm 0 B/frame cho vòng cập nhật spring và VFX sau warm-up. Đo IMGUI và toàn game riêng. Nếu vượt ngưỡng, phân tích profiler trước khi đổi chất lượng. Không coi targetFps là FPS đo được.

**Chặn phát hành** nếu có sai luật, mất input có thể tái hiện, sai quota, nhân thưởng, mất save, crash hoặc giao diện che thao tác bắt buộc. Nếu thiếu thiết bị, chỉ ghi nhận bản QA và liệt kê phép đo còn thiếu.

## Bàn giao và phạm vi thay đổi

- Tách thay đổi theo nhóm điều phối lượt, điều khiển, UI, VFX và QA để có thể hoàn tác từng nhóm. Tập trung vào GameScreen.Verified.cs, RopeSpringSystem.cs, VfxSystem.cs, ScreenLayout.cs, UiText.cs và công cụ Editor. Không sửa VerifiedBoard nếu chưa có ca chứng minh lỗi luật.
- Bàn giao APK test riêng, bảng kết quả theo thiết bị, clip trước/sau, báo cáo regression và CHANGELOG.md. Không đánh dấu hoàn thành trước khi có kết quả thực tế.
- Ước lượng 5–7 ngày công cho một người khi có thiết bị và dùng lại asset hiện tại. Nếu cần rút ngắn, giữ pha 0–2 và QA, giảm hiệu ứng trang trí trước.
