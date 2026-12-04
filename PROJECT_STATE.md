# Flower Sort Puzzle

## Sửa Pilot theo playtest

- Playtest người dùng PASS cho Tutorial 1, Collection 2, Undo 8 và Difficulty 20. FAIL cho Unlock 5, Add Rope 6, Difficulty 5/10/15/25, Preview Tests và UI. Giữ nguyên 20 bố cục, gồm 1/2/8/20.
- Các màn 5/10/15/25 dùng sáu màu, chậu nạp có màu phụ và số nước theo replay 24/28/27/25. Màn 6 có hoa gốc che và dây khóa theo điều kiện thu chậu đúng màu. Hint dựa trên witness đã phát lại trong nhánh đặc biệt. Thêm phản hồi mở khóa, Next level, animation dây vào và nhãn điều kiện khóa.
- Replay cơ bản và Add Rope PASS 25/25. Tám trạng thái hết nước trong mẫu chọn lọc đều phục hồi bằng Add Rope. Cần playtest bản cập nhật, chưa khóa Pilot, chưa mở rộng Main chính thức.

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

Gate hiện tại: Pilot SOLVABILITY_PASS, playtest bản trước FAIL, revision RETEST_REQUIRED về UX và độ khó. Main 26–125 chính thức còn BLOCKED. Campaign Legacy. [Đặc tả](GAMEPLAY_SPEC.json) · [QA](QA_RESULTS.json)
