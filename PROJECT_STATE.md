# Flower Sort Puzzle

## Phiên Gameplay Vision Main 25

- Đã chốt toàn bộ phiên với 1.445 frame, 51 thao tác chạm và 48 nước được APK chấp nhận. Main 25 kết thúc 10/10. Main 26 xuất hiện trong video nhưng chưa có nước đi được ghi. Có 6 cột nạp tự động, 1 dây mua để cứu bế tắc và 4 lần thu cuối khi queue đã hết.
- Xác minh khóa màu cam mở ở lượt thu đầu và khóa đếm mở khi bộ đếm từ 2 qua 1 đến 0. Video cho thấy lộ hoa ở gốc và ngoài gốc, trong đó lượt thu đầu còn đồng thời nạp cột. Thứ tự commit nội bộ còn mở.
- Verified Core tiếp nhận grant dây trung tính do host đã cho phép và thử được bằng Preview riêng. Badge khóa của Preview đọc bộ đếm hiện tại. Cửa gỗ che nội dung dây được bổ sung cho Gameplay Vision. [Đặc tả](GAMEPLAY_SPEC.json) · [Ma trận](apk-analysis/full-mechanic-coverage-audit.md)

## Xác minh bổ sung Main 23–24

- ADB qua Wi-Fi xác nhận APK 1.0.11 build 480. Main 24 đạt 10/10 và dừng tại lớp kết quả. Layout ID giữ qua lần Restart. Đã lưu 20 ca bổ sung, nâng tổng hồ sơ build 480 lên 39 ca. Sáu quy tắc có bằng chứng mới trong phạm vi ca. Hai Undo và một Hint miễn phí đã dùng. Số xu giữ 1970 qua các ca trợ giúp và tăng lên 2070 khi hoàn thành màn. [Hồ sơ runtime](apk-analysis/runtime-480-main23-24/cases.json)
- Hai fixture tổng hợp bổ sung bốn assertion cho Undo thu/nạp, phát lại cột nạp, rơi vào bế tắc và Undo phục hồi. Regression headless PASS. Movement 29 assertion, Verified 144 assertion, mechanics 409 transition và 1.243 assertion, Legacy 1.262/1.262 replay. Gameplay Completion Gate còn mở với 0/12 COMPLETE và Unity Play Mode chưa chạy. [Ma trận coverage](apk-analysis/full-mechanic-coverage-audit.md)
- Toàn tuyến thắng có sáu cột nạp, không thấy mask, khóa hoặc cơ chế đặc biệt trong variant Main 24 đã chơi. Chưa có trạng thái thử cascade hoặc thắng còn queue. Automatic approval review đã chặn cử chỉ bổ sung trên lớp kết quả vì có thể làm thay đổi màn hình. Bằng chứng cũ của build 381 và Main 23 build 480 vẫn được giữ.

## Bàn giao và runtime APK build 480

- [Sơ đồ kiến trúc, trạng thái và changelog](PROJECT_ARCHITECTURE.md). Mở thư mục Unity con trong Hub.
- Build 480 hoàn thành Main 23 đạt 8/8 sau khi queue đã hết, sau đó mở Main 24. Main 23 có cùng Layout ID và pool với archive 381, nhưng chưa có player tag và effective config đầy đủ. Main 24 xác nhận chặn quá sức chứa và chuyển đoạn pha màu vào dây trống. [Hồ sơ runtime cục bộ](apk-analysis/runtime-480-main23-24/cases.json)
- Build 480 cho phép kéo trực tiếp từ bông che sang dây trống và giữ mask. Cùng loại điểm cắt bị từ chối vào dây đã có hoa. Tách bằng chứng này khỏi guard D07 hiện hành. Dây trung tính đầy và chậu đầy sai màu giữ nguyên, khớp luật thiết kế Unity. Chưa có bằng chứng để kết luận về cascade, nạp dây khóa, lượt thắng còn queue hay Unity Play Mode.

## Coverage theo chiều và phần Core độc lập

- V3 chưa nhận được nguyên văn. MASTER_EXECUTION_V3.md là marker chờ nguồn, AGENTS.md yêu cầu đọc trước khi tiếp tục. Giữ quyền và luật đã xác nhận, không bổ sung quyền giả định.
- Preview có Hint ngoài witness chỉ tìm nước hợp lệ không thu trên hai dây nhìn thấy. UI đọc hiệu ứng settled từ một giao dịch Core duy nhất. Chưa chốt thứ tự hiệu ứng APK, cascade, thu nhiều chậu và lượt cuối còn queue. Đã cập nhật ma trận theo từng chiều, tích hợp Core 9/12 → 10/12, nghiệm thu Play Mode vẫn 0/12.
- 140 assertion PASS. Legacy 1.262/1.262 replay, Verified 1.170 SOLVED, 77 SEARCH_LIMIT và 15 UNSUPPORTED. Assembly runtime và Editor compile PASS. Smoke Play Mode chưa chạy được từ phiên này. Dùng **Tools → Sort Streak → Run Verified Play Mode Smoke** trên scene Main đã lưu. Pilot, Generator, kho LevelBank và Campaign giữ nguyên.

## Full Mechanic Coverage Audit

- Đã đếm 12 họ Gameplay Core gồm 10 nhóm bàn chơi và hai mở rộng có cấu hình APK. Trước/sau đều 0 COMPLETE với gate Play Mode, 10 PARTIAL, hai NOT_IMPLEMENTED. Chỉ số tích hợp Preview trong phạm vi luật đã chốt tăng 8/10 → 9/10 nhờ trạng thái hết nước và recovery. Trường hợp biên và ứng viên Root Swap/dây vô hình có hàng riêng, không tăng mẫu số. [Ma trận audit](apk-analysis/full-mechanic-coverage-audit.md)
- Preview phân biệt bàn thắng, hết nước, cấu hình lỗi và chỉ còn nhánh UNKNOWN. Khi xác nhận hết nước, UI nêu Undo, Restart và Add Rope nếu khả dụng. Hint không chạy trong bàn đã xác nhận hết nước; guard vẫn có thể kiểm thử. 133 assertion headless, Legacy 1.262/1.262, Verified 1.170 SOLVED, 77 SEARCH_LIMIT, 15 UNSUPPORTED. [Regression](apk-analysis/profile-regression-full-mechanic-audit.csv)
- Cả assembly runtime và Editor compile PASS. Chưa có kết quả Play Mode. Mở scene Main đã lưu và dùng **Tools → Sort Streak → Run Verified Play Mode Smoke** để xác minh scene, asset DNA V2, xử lý nước đi, thắng và reload. Test đó không bao phủ thao tác IMGUI thực. Không đổi level hay mở Campaign Verified.

## Core D05–D10 và DNA Pilot V2

- Luật thiết kế D05–D10 dùng chung Plan/Executor khi di chuyển, nạp cột, mở khóa và Undo. Đếm tổng chậu và chậu đúng màu độc lập. Cảnh IN-02, IN-03, HF-01 và POT-01 giữ các kết quả đã quan sát. Chọn hoặc so màu tại biên còn che, tự thu chậu còn che, cascade, dây khóa vào queue D11 và dây ẩn toàn bộ D12 vẫn ngoài phạm vi đã duyệt.
- Bộ sinh V2 chuẩn bị dependency và queue, vị trí mask, dạng khóa và ngưỡng từ từng variant trước replay. Xét 1.425 ứng viên và cập nhật 9 màn (6, 8, 13, 14, 16, 17, 19, 22, 23). Giữ các màn đã đạt và các màn chưa tìm được ứng viên cải thiện mà vẫn qua bộ lọc. Thử Solver có giới hạn và xác nhận lại qua Executor. DNA V1 là checkpoint không đổi; Current Pilot, LevelBank, Campaign Legacy và 24–25 giữ nguyên.
- Structural 21/23, Mechanic 5/23 trong phạm vi so sánh (4 PASS cũ giữ nguyên và 1 màn mới đạt profile variant đã chọn). Main 6/8 dựa riêng trên cấu hình runtime một phần, vẫn provisional về cấu trúc. Main 8 giữ hai khóa màu. Số hoa che đầu bàn 2→39, trong queue 0→50; 8 màn có nhiều hoa che trên một dây, 2 màn có khóa theo số chậu, 2 màn có nhiều khóa. Queue hoa lệch mục tiêu 281/568→343/553 (49,47%→62,03%). [Benchmark](apk-analysis/apk-dna-pilot-v2-benchmark.json)
- 126 assertion headless, 25/25 replay không cần Add Rope, 23/23 Hint theo witness, Undo và Add Rope. Solver độc lập tìm đường và replay 23/23 trong ngân sách. Unity compile PASS, Play Mode NOT TESTED. Chọn **Play → Verified Gameplay Preview → Pilot levels → DNA V2**; đối chiếu 6/8, 13 và 22/23.

## Sửa Pilot theo playtest

- Playtest người dùng PASS cho Tutorial 1, Collection 2, Undo 8 và Difficulty 20. FAIL cho Unlock 5, Add Rope 6, Difficulty 5/10/15/25, Preview Tests và UI. Giữ nguyên 20 bố cục, gồm 1/2/8/20.
- Các màn 5/10/15/25 dùng sáu màu, chậu nạp có màu phụ và số nước theo replay 24/28/27/25. Màn 6 có hoa gốc che và dây khóa theo điều kiện thu chậu đúng màu. Hint dựa trên witness đã phát lại trong nhánh đặc biệt. Thêm phản hồi mở khóa, Next level, animation dây vào và nhãn điều kiện khóa.
- Replay cơ bản và Add Rope PASS 25/25. Tám trạng thái hết nước trong mẫu chọn lọc đều phục hồi bằng Add Rope. Cần playtest bản cập nhật, chưa khóa Pilot, chưa mở rộng Main chính thức.

## Hoa ẩn và khóa — xác minh theo cơ chế

- Core bổ sung chuyển đoạn lộ ra khỏi dây có một hoa che ngoài gốc IN-02 và nạp cặp lộ vào chậu có hoa gốc che IN-03. Cả hai bảo toàn dấu che và màu cấu hình, dùng chung Plan/Executor cho Solver, Hint, snapshot và Undo. Nạp POT-01 và mở hai khóa khác màu qua hai pha tiếp tục nằm trong phạm vi hỗ trợ.
- Quét 23 màn có 0 bố cục phù hợp để thêm mask mới vừa có vai trò vừa có replay. DNA Pilot giữ nguyên. Structural 21/23, Mechanic 4/23. 118 assertion PASS, 25/25 replay không trợ giúp, 23/23 Hint theo witness, Undo và Add Rope. Full bank 1.262 Legacy PASS, 1.170 Verified SOLVED, 75 SEARCH_LIMIT và 17 UNSUPPORTED. Unity compile PASS, Play Mode NOT TESTED.
- Queue: 297/580 → 281/568 hoa sai mục tiêu (51,21% → 49,47%). Main 14 và 23 giảm tỷ lệ. Main 22 tăng tỷ lệ riêng nhưng queue ngắn từ 10 xuống 7. Xếp hạng sửa cấu trúc trước đây thiếu tỷ lệ lệch mục tiêu theo variant. Đã bổ sung vào xếp hạng ứng viên tương lai; dữ liệu reject cũ không chứng minh thiên lệch Solver.
- Preview: **Preview tests → Hidden / Lock test → Incoming cover → Mechanic cases**. Ca UNKNOWN giữ guard.

| Quyết định cần chốt nếu thiếu trace | Cấu hình đóng gói Main / hàng / ID | Quan sát APK và phần còn thiếu | Phương án đề xuất cần phê duyệt | Tác động |
|---|---:|---|---|---|
| Lộ ngoài gốc, nhiều hoa ẩn, kéo qua mask | Ngoài gốc 16/47/29, nhiều trên một dây 13/27/18 | IN-02 giữ mask ngoài gốc; HF-04 xác nhận một cú kéo được nhận. Chưa biết chọn trực tiếp, mask khi chuyển và lộ tuần tự. | Giữ guard đến trace phân biệt. Nếu chọn luật Unity, đề xuất mask đi cùng hoa và chỉ lộ hoa trở thành đầu có thể kéo. | Thay tập nước đi, replay và thông tin người chơi. |
| Hoa ẩn trong queue | 16/51/32; nhiều mask 14/45/29 | POT-01 chứng minh nạp có một mask; hậu nạp nhiều mask chưa đủ. | Giữ ca nạp đã biết; đối chứng hậu nạp. Nếu duyệt luật Unity, áp cùng quy tắc mask cho dây đầu bàn và dây nạp. | Thay áp lực theo pha và khả năng Solver dự báo. |
| Khóa theo số chậu | 3/15/8 | Main 22 ngưỡng 2, đóng tại 0 và mở trước hoặc tại 2; thiếu điểm 1 và phạm vi đếm. | Đối chứng 0→1→2. Nếu chọn luật Unity, đề xuất đếm từ đầu màn và mở khi ghi nhận lần thu đạt ngưỡng. | Thay dependency và trạng thái tại mốc thu. |
| Nhiều khóa cùng màu | 1/4/2 | Khóa khác màu mở riêng theo từng lượt đã xác minh. | Đối chứng thu đúng màu với hai khóa. Nếu chọn luật Unity, đề xuất mở mọi khóa cùng điều kiện sau lần thu hợp lệ. | Thay số lựa chọn mở ra và khả năng hồi phục. |
| Khóa trong queue / dây ẩn toàn bộ | 0/0/0 trong mẫu cho từng loại | Queue runtime thiếu đuôi. Chưa thấy cột biến mất khỏi UI vì bị ẩn. | Giữ UNKNOWN. Trước khi thiết kế, phân biệt che cả dây, che hoa hoặc khóa tương tác. | Có thể thay bố cục, hành vi nhập và khả năng giải. |

Các số trong bảng theo thứ tự số Main khác nhau, số hàng và số Layout ID riêng biệt. Số 0 trong mẫu không xác định toàn APK. [Số liệu và đối chiếu variant](apk-analysis/apk-dna-hidden-lock-evidence.json)

## Coverage cơ chế DNA Pilot

- Lưu checkpoint trước sửa. Cập nhật màn 1, 8, 9, 13, 14, 16, 19, 21, 22, 23. Structural 17→21/23, còn lệch 6 và 8 nơi giữ ca dạy cơ chế đã có replay. Mechanic giữ 4/23, số khóa theo màu đầu bàn 1→7. Tỷ lệ hoa sai mục tiêu trên các chậu nạp có target, gộp theo hoa, 51,21%→49,47%. Không nới tiêu chí. [Coverage theo màn](apk-analysis/apk-dna-pilot-coverage.json)
- 19/19 gap có sai lệch số lượng/vị trí hoa che đầu bàn và hoa che queue; 18 có nhiều hoa che trên cùng dây; 11 thiếu khóa theo màu đã hỗ trợ; 10 có thiếu nhiều dây khóa/tổ hợp; 6 có ngưỡng count lock chưa xác minh. Các nhóm chồng lấp. Schema hiện tại biểu diễn được mask và kiểu khóa trong mẫu; không quan sát schema dư thừa dây khóa trong queue.
- POT-01 được tích hợp ở phạm vi nạp một hoa che tại index serialize 1 trên cột đầy, không khóa. Solver dùng cùng validator và executor với HF-01 và khóa theo màu khác nhau. Tương tác hậu nạp ngoài phạm vi, nhiều hoa che, count lock, khóa trùng màu mở đồng lượt, dây khóa vào queue và dây ẩn toàn bộ giữ UNKNOWN.
- 25/25 replay serialized không trợ giúp; 23/23 Hint theo witness, Undo và replay có Thêm dây. 107 assertion headless, Legacy 1.262/1.262 và Verified 1.170/1.262. Compile Unity PASS, Play Mode NOT TESTED. Playtest DNA 1, 6, 8, 9, 13, 16, 19, 21 và Preview tests → Hidden / Lock test → Incoming cover.

## APK DNA Pilot 1–23

- Sinh 1.083 đề xuất có seed, 1.070 được đưa vào xếp hạng sau khi Solver hoặc witness cấu tạo xác nhận. Queue được sinh độc lập theo chu kỳ cấp màu, sức chứa khai báo và pha nạp; không sao chép layout APK hoặc queue Pilot cũ. Lọc ứng viên theo từng Main, variant và dải Main hội tụ, dùng áp lực qua các lần thu để xếp hạng.
- 23 màn mới, 24–25 giữ nguyên provisional trong kho DNA riêng. 25/25 replay không trợ giúp qua dữ liệu đã serialize, 23/23 Undo, Hint theo witness và replay có Add Rope. So với Pilot cũ trên 1–23, trung vị số cụm 7→20, phân mảnh 60%→92,9%, tỷ lệ hoa lệch mục tiêu chậu nạp 20%→60%, màu mới trong queue 1→3. Trung vị tỷ lệ hoa lệch mục tiêu **theo màn** khác tỷ lệ gộp theo hoa.
- Structural PASS 17/23 theo năm chỉ số màu, dây, dây trung tính, cụm và số hoa. Queue 21/23, cụm 19/23 trong dải. Mechanic PASS 4/23 với phạm vi bảo thủ qua các variant và phần runtime biết được; 19 còn gap. Pilot 6 có hoa gốc ẩn, Pilot 8 thêm một khóa theo màu. 134 nhánh lệch một nước ở các pha: 44 có lời giải replay, 2 hết nước cục bộ, 83 chưa phân loại trong ngân sách; 5 cạn không gian luật hiện hỗ trợ. Chưa đo player information difficulty.
- Mở **Play → Verified Gameplay Preview → Pilot levels → APK DNA Pilot**. Chọn **Current Pilot** để mở cùng Main ID trong kho cũ. Unity assembly compile PASS, Play Mode NOT TESTED. Kiểm thử màn 1, 5→6, 8 và 22–23. Không mở Campaign hoặc Main 26–125 chính thức. [Benchmark](apk-analysis/apk-dna-pilot-benchmark.json)

## Định lượng DNA cho Generator

- Đã đo riêng 77 hàng đóng gói và 49 Layout ID, theo Main, tag và năm dải mô tả. Với mẫu 49 ID, min/trung vị/max là 3/5/7 màu, 4/7/7 dây, 0/1/1 dây trống, 3/10/12 ô trống danh nghĩa và 0/6/10 cột bổ sung. 77 hàng cho trung vị dây trống bằng 0, cho thấy tác động của hàng lặp. Không sử dụng dải này như Difficulty Curve.
- Queue đóng gói có 509 cột thật theo hàng và 319 theo ID, tất cả trộn màu trong mẫu. Ở 49 ID, 72,6% hoa trong chậu có mục tiêu của queue lệch màu, 34,8% cột mang màu chưa thấy trong cấu hình ban đầu và các mục trước, 148/319 cột có hoa ẩn. Queue runtime thiếu đuôi giữ nhãn prefix. Đồ thị nguồn màu/khóa biểu diễn dependency tiềm năng; không chứng minh thứ tự bắt buộc.
- So cùng Main 1–23, Pilot có 23/23 bố cục dưới dải số cụm và trung bình màu mỗi dây, 19/23 dưới dải phân mảnh, 19/23 trên dải số dây trung tính, 21/23 dưới dải tỷ lệ hoa lệch mục tiêu trong queue. Trung vị số màu mới trong queue là 1 so với 4 của APK theo ID. Pilot có ít ô trống danh nghĩa hơn ở tổng thể, nên thiếu thách thức không thể quy đơn giản cho nhiều ô trống. Các sai lệch gợi ý giảm áp lực buộc đổi chỗ và tái sử dụng màu, chưa chứng minh quan hệ nhân quả về độ khó.
- Sẵn sàng tạo prototype nguyên bản với phân bố đồng thời theo nhóm Main, hàng đợi tái cấp màu, cụm hoa và phân tích nhánh qua nhiều pha. Nghiệm thu tương đương cần payload runtime trọn, trace đi sai/phục hồi và đối chứng variant khi xác minh mốc hoặc routing. Lượt này chỉ phân tích và không sửa Gameplay Core, Generator, Pilot hay LevelBank. [Tiêu chuẩn định lượng](apk-analysis/apk-level-design-standard.json) · [Đối chiếu Pilot](apk-analysis/apk-pilot-comparison.csv)

## Audit DNA APK Main 1–23

- Build 381 có 77 hàng đóng gói, 49 Layout ID khác nhau. Runtime ghi 1 cấu hình đầy đủ, 19 phần đầu/prefix, 2 màn có trace một phần và 1 tutorial chỉ có ID. Mô hình quan sát là pool dựng sẵn, tag bản ghi, experiment theo chapter và patch hiệu lực. Thuật toán sinh bố cục, gán tag, DDA và dây ẩn toàn bộ chưa xác minh.
- Audit đủ làm căn cứ cho prototype và chọn ca xác minh. Chưa đủ nghiệm thu mức tương đương APK. Không đổi luật, Pilot hoặc LevelBank. [Audit](apk-analysis/apk-level-design-audit.md) · [Profile](apk-analysis/apk-main-1-23-reference-profile.json) · [DNA](apk-analysis/apk-level-design-dna.json)


## Pilot D04 và nghiệm thu

- Add Rope DESIGN_APPROVED hoạt động sau khi vượt Pilot 5. Mỗi lượt một dây trung tính trống miễn phí ở bên phải. Snapshot chứa số lần dùng. Undo khôi phục dây và lượt, Restart đặt lại lượt và giữ mở khóa. Sức chứa riêng là 2–4. Bố cục, mục tiêu, queue và lời giải của Pilot giữ nguyên.
- Core có 94 assertion PASS. Pilot 25/25 có replay không dùng trợ giúp, replay có Thêm dây, Hint sau khi thêm và Undo PASS. 137 trạng thái chọn lọc ở Pilot 1, 2, 5, 6, 8, 10, 15, 20, 25 đều giải được không cần dây bổ sung. Một ngõ cụt thực trong fixture hai dây được giải bằng Thêm dây. [Regression Pilot](apk-analysis/pilot-regression.csv) · [Benchmark](apk-analysis/pilot-benchmark.json)
- Playtest trong **Play → Verified Gameplay Preview → Pilot levels**. Kiểm tra màn 1 với Tap, Drag, điểm cắt, Hint và thắng; màn 2/8 với nạp cột, animation và Undo; màn 5 thắng rồi sang 6 để kiểm tra khóa/mở, dây bên phải, hết lượt, Undo, Restart. Kiểm tra nhịp Hard tại 5/10/15/20/25, Prev/Next, Show metrics và hoa ẩn/khóa ở Preview tests. Unity compile PASS. Play Mode NOT TESTED.
- Main 26–125 đã xác minh input witness cho cả bốn batch. Chạy thử sinh provisional 26–50 tại thư mục tạm, 25 replay PASS. Chưa xuất kho Main chính thức hoặc mở Campaign Verified. Formal freeze chờ nghiệm thu giới thiệu cơ chế, độ khó trải nghiệm và tích hợp Play Mode.

## Pilot cân bằng và tích hợp

- Seed 74125 tạo 1.152 đề xuất cho 24 màn thường. Chọn 23 bố cục mới, giữ Pilot 1 và 18, loại 1.129 đề xuất. Mục tiêu là 1 Tutorial, 6 Easy, 13 Normal và 5 Hard. Cả 25 qua ngưỡng đo thiết kế. Độ khó trải nghiệm ở trạng thái PROVISIONAL. [Target profile](apk-analysis/pilot-difficulty-targets.json)
- Trung bình lựa chọn mở đầu 12,44 → 10,60. Độ sâu thu đầu trên replay 5,68 → 3,48. Độ dài replay 19,24 → 17,80. Năm màn Hard có trung bình 5,8 lựa chọn mở đầu và thu đầu ở bước 5–7. Mỗi lời giải Hard có ít nhất một trạng thái tối đa 3 lựa chọn và từ 2 đến 6 trạng thái còn queue nhưng không có dây trống. [Benchmark](apk-analysis/pilot-benchmark.json)
- Kiểm tra các đường chơi đến 12 nước. Trong 4.239 trạng thái, 431 có lời giải phát lại, 3.808 chưa xác định trong ngân sách, 2 có tối đa 1 nước và chưa gặp ngõ cụt cục bộ. Kho Unity đọc lại được bằng runner 25/25, hash cấu hình, Hint trên lời giải, replay và Undo đều PASS. [Regression](apk-analysis/pilot-regression.csv)
- Vào **Play → Verified Gameplay Preview → Pilot levels**. Playtest Pilot 1 để kiểm tra hướng dẫn cắt, Hint và kết thúc; Pilot 2 và 8 để kiểm tra cột từ phải và Undo; Pilot 5, 15, 25 để thử thứ tự lưu trữ. Thử Previous/Next, chọn màn trực tiếp, Restart và Show metrics. Unity compile PASS, **Play Mode NOT TESTED**. Mốc này được cập nhật với D04 ở trên.

## Checkpoint Reference-Based Game Design

- Ba quyết định D01–D03 có nguồn DESIGN_APPROVED. Hai loại dây đầy sai điều kiện được giữ và có thể chuyển hoa ra. Cột mới dùng sức chứa trong cấu hình của chính nó. Guard cho cascade, kết thúc còn queue và các nhánh cơ chế chưa duyệt vẫn có hiệu lực. Bằng chứng APK lịch sử giữ riêng. [Đặc tả](GAMEPLAY_SPEC.json)
- Main hiện có 25/25 và 100/100 màn SOLVED + replay PASS. Full bank: 1.262 Legacy PASS, 1.140 verified witness cũ PASS, thêm 30 lời giải thay thế, 75 SEARCH_LIMIT, 17 UNSUPPORTED. Bản LevelBank gốc và Campaign Legacy giữ nguyên. [Regression](apk-analysis/profile-regression-design.csv)
- Pilot có 25 candidate PROVISIONAL trong kho riêng. Candidate 1 có một nước mở đầu. Candidate 2–25 phát triển từ bố cục Unity với vị trí hoa mở đầu mới và queue gốc của seed. Tổng 7.554 trạng thái kế cận đã kiểm tra, không gặp trạng thái chỉ còn 0–1 nước trong tập đó. Toàn bộ replay và Undo PASS. [Pilot](apk-analysis/pilot-main-levelbank.json) · [Benchmark Main](apk-analysis/main-difficulty-benchmark.jsonl)
- Quality Gate: Main solver/replay PASS; Pilot PROVISIONAL; nghiệm thu Hard, giới thiệu tính năng và Play Mode còn mở. Cả 311 nước mở đầu của Pilot có lời giải, nên chưa có số liệu chứng minh mức phạt do chọn sai thứ tự. Có thể siết ngân sách lưu trữ và đổi thứ tự queue trong vòng cân bằng Pilot tiếp theo. Không cần Root Swap, marker x, cascade, hoa ẩn hoặc khóa để giải 25 candidate này. Các nhánh chưa xác minh và mốc Tutorial/Thêm dây tiếp tục giữ trong blocker register.

## Điểm kiểm tra hiện tại

- Master Prompt V2 áp dụng từ phiên này. Các hồ sơ lịch sử trong `apk-analysis/` giữ nguyên.
- Movement thường R01–R05 có freeze theo bằng chứng Main 22/23, APK 1.0.10 build 381. Mở **Play → Verified Gameplay Preview** để dùng profile mới với kéo theo điểm cắt, animation, Hint, Undo và thu chậu. Campaign và các mode cũ dùng profile Legacy.
- `VerifiedBoard` dùng cùng bộ kiểm tra cho executor, generator và Solver prototype. Hỗ trợ thu/nạp đơn, lộ gốc màu đã biết trong trạng thái HF-01, chặn dây khóa và mở một khóa collect_type ngưỡng 1. Nhánh chưa hỗ trợ trả Unsupported. Solver từ chối trạng thái hoa ẩn/khóa.
- Thu chậu và queue R06–R09, hoa ẩn và khóa R10–R12 có kết quả từng nhánh. Kiểm runtime mới còn thiếu môi trường 381.
- Solver Verified dùng best-first, khử trạng thái hoán vị của dây thường theo khóa chính xác và phát lại bằng chỉ số thật. Không bảo đảm đường ngắn nhất. Có snapshot có phiên bản và bộ đo độ khó theo lời giải đã phát lại, chưa dùng cho curve chính thức.
- Trong 1.060 witness dừng ở guard, có 635 dây trung tính đầy đồng màu, 286 dây đầy đồng màu khác target, 102 ca chỉ khác sức chứa cột mới, 24 ca cột mới có khả năng tự thu, 8 ca có dây đầy đồng thời và 5 ca tổ hợp. Automatic approval review từ chối bản nới guard vì thiếu bằng chứng xác định hành vi. Hướng xử lý hiện tại là giữ guard và tìm đường đi thay thế.
- R13 nhánh thắng có thêm đối chiếu archive Main 22. Ảnh 10/10 và màn kết quả, log xác nhận Main 22 cùng Layout ID. Chưa có phép thử APK sau thắng.
- Legacy replay đạt 1.262/1.262. Lời giải cũ phát lại theo Verified đạt 171, không tương thích 31 và chạm guard 1.060. Solver tìm và phát lại thêm 623 lời giải (606 từ nhóm guard và 17 từ nhóm không tương thích), nâng tổng số màn có lời giải Verified lên 794/1.262. Lượt đo trước ghi 395 TIMEOUT và 73 UNSUPPORTED trong lượt tìm thay thế; chưa có ca PROVEN_UNSOLVABLE hoặc lỗi gameplay được xác nhận. [Hồi quy](apk-analysis/profile-regression.csv)

- Benchmark 31 màn, tối đa 100.000 states và 700 ms mỗi màn, tăng từ 8 lên 17 lời giải phát lại thành công; tổng thời gian 15.405 → 4.280 ms. Bộ nhớ managed đỉnh quan sát tăng 54.358.816 → 61.038.792 byte. Thử thêm mốc 1 triệu cho 3 ca TIMEOUT không có lời giải mới. [Benchmark](apk-analysis/verified-solver-benchmark.csv)

## Kiểm tra các nhánh gameplay ảnh hưởng lớn

- Coverage Verified giữ 794/1.262. Trong lượt có telemetry, 390 ca hết thời gian khi vẫn còn trạng thái chờ và đã gặp guard. 78 ca duyệt hết đường hỗ trợ tìm được và gặp guard. Năm ca chuyển từ TIMEOUT sang UNSUPPORTED trong cùng ngân sách thời gian. Chưa có bằng chứng ca nào vô nghiệm, lỗi cấu hình hoặc lỗi thực thi. Không tăng ngân sách hoặc điều chỉnh thuật toán dựa riêng trên các số này.
- Main 1–25 có 1 SOLVED, 13 TIMEOUT và 11 UNSUPPORTED. Mapping đã xác nhận đầy đủ Main 2, 19 bản ghi một phần, 1 chưa rõ và 4 màn ngoài mapping này. Main 22–23 có trace từng nhánh. Main 26–125 có 4 SOLVED, 63 TIMEOUT và 33 UNSUPPORTED. Chưa có mapping runtime trong hồ sơ 02A.2 cho nhóm này. Có thể đo theo lời giải Unity tại 5 màn đã giải. Chưa đủ điều kiện nghiệm thu curve.
- 50 assertion Verified headless bao gồm fixture đo độ khó và phân loại ngõ cụt với guard. Độ sâu đến lần thu đầu tiên ghi theo replay. Thống kê nhánh và số nước bắt buộc có thể là cận dưới. [QA](QA_RESULTS.json)
- Ba ca APK P0 tối thiểu nằm trong đặc tả. Ghi trước/sau thao tác, Layout ID, loại dây, target, số hoa, tiến độ chậu và cột nạp. ADB chỉ thấy điện thoại hiện có và không phát hiện emulator/AVD riêng. Desktop Editor có log entitlement thành công nhưng chưa chạy được tự động hóa Play Mode từ phiên này. [Đặc tả](GAMEPLAY_SPEC.json)

## Main 1–25 và kiểm thử Preview

- Build 381 vẫn là chuẩn mặc định. Bản đọc build 480 qua ADB cho thấy dữ liệu chương và self-test sức chứa giống theo SHA-256. Luật gameplay, parser và self-test thu cột khác. Tương đương cả ba quy tắc P0 vẫn UNKNOWN. Hai build có bằng chứng riêng trong QA.
- Thêm nút **Hidden / Lock test** trong Verified Gameplay Preview. Fixture dùng lại VerifiedBoard để thử dây khóa, lộ hoa gốc, thu, mở khóa, thắng và Undo. 54 assertion headless PASS và assembly Unity compile PASS. Play Mode NOT TESTED.
- Ưu tiên Main 1–25. Kết quả hồi quy còn hiệu lực là 1 SOLVED, 13 TIMEOUT, 11 UNSUPPORTED. Main 26–125 là 4 SOLVED, 63 TIMEOUT, 33 UNSUPPORTED. Pilot và nghiệm thu độ khó chờ chuẩn quy tắc và cấu hình runtime đủ. Campaign tiếp tục chạy Legacy.

## Blocker đang mở

| ID | Mức | Phạm vi và dependency | Phần độc lập tiếp tục được | Điều kiện gỡ |
|---|---|---|---|---|
| ENV-381 | P0 | Runtime APK mới cho R06–R15 và tutorial. Điện thoại đã thấy build 480. | Archive, fixture thuần, regression Unity hiện tại. | Thiết bị Android ARM64 riêng có ADB và build 381. |
| TRANSITION | P0 | Kích hoạt movement mới trong gameplay và solver đầy đủ. Còn nhánh thu, marker x, hoa ẩn, khóa, cascade, thắng/thua, Undo và Thêm dây. | Kiểm chứng riêng phép chọn, so màu, sức chứa của đoạn thường. | Trace kiểm soát từng chuyển trạng thái, xác định nhánh chuẩn và tương thích dữ liệu cũ. |
| ROOT-SWAP | P0 | Thêm nhánh swap vào tập nước hợp lệ. | Các ca chuyển một chiều đã freeze và test độc lập. | Có bằng chứng điều kiện kích hoạt và thứ tự hoa trước/sau; giữ UNKNOWN trong thời gian chờ. |
| BUILD-EDITOR | P2 | Xác nhận hitbox, timing và Game View trên Unity Editor. | Biên dịch và hồi quy C# headless. | Chạy Unity 2022.3.62f2 qua phiên desktop có giấy phép. |
| BALANCE-125 | P1 | Cân bằng Main 1–125 và biến thể/mode theo APK. | Giữ baseline dữ liệu và độ khó; kiểm tra replay luật Unity cũ. | Solver theo APK đạt gate chuyển trạng thái và replay hợp lệ trước khi cân bằng. |

## Checkpoint và rollback

Rollback vận hành bằng cách chơi các mode Legacy. Preview là màn thử riêng, không dùng save hoặc phần thưởng campaign. Cập nhật trực tiếp Board diện rộng bị automatic approval review từ chối vì rủi ro áp dụng nhánh chưa xác minh, nên engine thực thi được triển khai riêng. SHA-256 LevelBank vẫn là `772273B1C31C2CBD04D67040CD874AA18DE9171AF38FBF372E8563DFC41FDEB8`.

Gate hiện tại: DNA V2 25/25 SOLVABILITY_PASS, Structural 21/23 và Mechanic 5/23 trong phạm vi đối chiếu. Độ khó provisional, Play Mode NOT TESTED. Chưa sản xuất Main 26–125. [Đặc tả](GAMEPLAY_SPEC.json) · [QA](QA_RESULTS.json)
