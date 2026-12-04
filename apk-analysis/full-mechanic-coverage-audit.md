# Full Mechanic Coverage Audit

Phạm vi là Unity hiện tại, build APK 381 được ghi trong GAMEPLAY_SPEC.json và các ca QA đã lưu. Build 480 chỉ có provenance và đối chiếu tĩnh. Tôi không tìm thấy nội dung Master Prompt V3 trong workspace hoặc các tệp đính kèm có thể truy cập. Phần thực thi dùng yêu cầu của lượt này và các quyết định D01–D10 đã duyệt.

## Mẫu số và Quality Gate

`COMPLETE` đòi hỏi các chiều áp dụng đã có chứng cứ, không còn sai lệch nghiệp vụ chưa chốt và Play Mode tương ứng đã PASS. `PARTIAL` là có đường triển khai hoặc chứng cứ một phần. `NOT_IMPLEMENTED` là chưa có Unity implementation cho cơ chế đã nhận diện. `BLOCKED` là cần điều kiện cụ thể để xác nhận. `UNKNOWN` là chưa xác nhận hành vi hoặc sự tồn tại. `N/A` chỉ dùng trong cột chức năng không áp dụng.

| Nhóm | Mẫu số độc lập | COMPLETE trước | COMPLETE sau | Trạng thái sau |
|---|---:|---:|---:|---|
| Core bàn chơi dự kiến | 10 | 0/10 | 0/10 | 10 PARTIAL |
| Cơ chế mở rộng theo mode thấy trong cấu hình | 2 | 0/2 | 0/2 | 2 NOT_IMPLEMENTED |
| **Gameplay Core gồm mở rộng đã nhận diện** | **12** | **0/12** | **0/12** | **10 PARTIAL, 2 NOT_IMPLEMENTED** |
| Ứng viên cơ chế chưa xác nhận | 2 | 0/2 | 0/2 | 2 UNKNOWN, ngoài mẫu số trên |
| Hệ thống level, tiến trình và vận hành | 12 | 0/12 | 0/12 | 11 PARTIAL, 1 BLOCKED |
| Chế độ chơi | 7 | 0/7 | 0/7 | 5 PARTIAL, 2 NOT_IMPLEMENTED |

Mười cơ chế lõi đều có code trong một phạm vi đã xác định; 8/10 tích hợp đủ đường Preview trong phạm vi đó trước thay đổi, 9/10 sau khi có trạng thái hết nước và phục hồi. Tại checkpoint audit, Hint trên nhánh còn hoa che ngoài witness chưa có đường tích hợp. Đợt tiếp theo bổ sung Hint nước hợp lệ chỉ dựa trên thông tin công khai; không tính đó là lời giải. Tỷ lệ 80%→90% này chỉ đo đường tích hợp chức năng của Preview. Solver, tích hợp và nghiệm thu APK là các chiều khác nhau. Headless của 1.262 màn đo khả năng replay kho Unity. Bằng chứng user đã chơi PASS một số màn Pilot cũ chỉ được dùng trong phạm vi kiểm tra cũ, không chuyển sang DNA V2.

## Cơ chế lõi

Viết tắt **V** là Verified Preview; **L** là Campaign và các mode Legacy. Cột Solver đánh giá đủ phạm vi nghiệp vụ, không lấy số lượng lời giải làm chứng minh bao phủ. Cột test ghi chỉ phần có fixture hoặc replay.

| ID | Cơ chế độc lập | APK / thiết kế | Code và Unity | Solver | Hint / Undo | Automated | Play Mode | Trạng thái và sai lệch còn lại |
|---|---|---|---|---|---|---|---|---|
| C01 | Chọn điểm cắt và nối đoạn | R01–R05 cross-layout cho phần nhìn thấy | V chọn suffix bằng tap/drag; L dùng nhóm đuôi | Phần V hỗ trợ | Hint giữ điểm cắt; Undo restore | CV01–04, 29 assertion phần thường | UI V2 chưa xác minh; Pilot cũ Tutorial PASS | PARTIAL — tutorial APK, hitbox và biên che |
| C02 | Thu chậu, tiến độ, rút dây | R06/07, POT-01/02/03/13; D01–02 ở nhánh trung tính/sai màu | V thu đầy đúng màu lộ và giữ dây nguồn rỗng; L có cơ chế riêng | Phần thu đơn hỗ trợ | Theo Executor; Undo giữ thông tin | Golden đầy đúng/sai và undo PASS | Collection Pilot cũ PASS; V2 chưa xác minh | PARTIAL — tự thu sau lộ, cascade và điều kiện APK ngoài mẫu |
| C03 | Hàng đợi và nạp cột | R08/09 prefix; D03 capacity; D08 cover | V nạp theo thứ tự, hiển thị bên phải; L khác luật | Phần queue không cascade hỗ trợ | Hint dùng state; Undo khôi phục cursor | POT-01, capacity và queue replay PASS | V2 chưa xác minh | PARTIAL — marker x, queue có khóa, lượt cuối còn queue |
| C04 | Hoa ẩn | R10/IN-02/IN-03/HF-01/POT-01 cục bộ; D05–08 | V mask riêng, chuyển mask, lộ đầu mới; L không mô hình tương đương | Full-information cho luật đã hỗ trợ | Hint theo witness khi che; Undo mask | Bảo toàn mask, lộ, chuyển, nạp PASS | V2 chưa xác minh | PARTIAL — biên che, chọn trực tiếp và tự thu đầy còn che chưa biết |
| C05 | Dây khóa | R11 khóa hai đầu và màu ngưỡng 1; D09–10 | V bộ đếm tổng và theo màu, mở đúng điều kiện | Có key cho mask, lock và counter | Witness/solver theo scope; Undo và snapshot restore | Ngưỡng tổng/màu, nhiều khóa và kết hợp PASS | V2 chưa xác minh | PARTIAL — khóa trong queue và APK threshold tổng/cùng màu chưa được cô lập |
| C06 | Trạng thái kết thúc và hết nước | R13 có thắng; APK no-move và post-win còn một phần | V thắng có trước; thêm phân loại hết nước / UNKNOWN và UX phục hồi; L banner hiện có | Tách no-move, exhaustive supported search và search limit | Hủy Hint khi không có nước xác nhận; Undo/Add Rope phục hồi | Fixture thắng, UNKNOWN, hết nước, Undo/Add Rope PASS | V2 chưa xác minh hết nước | PARTIAL — chưa chứng minh terminal parity/cascade |
| C07 | Undo | R14 APK UNKNOWN; Unity design hiện có | V snapshot dây, mask, cursor, counter, Add Rope, thứ tự hiển thị | N/A với đường giải cơ bản | Undo cho các giao dịch đã hỗ trợ | Undo/rewind cả 23 V2 PASS | Pilot cũ màn 8 PASS, V2 chưa xác minh | PARTIAL — phí/giới hạn và hành vi Undo APK |
| C08 | Thêm dây | D04 phê duyệt; R15 APK UNKNOWN | V mở sau thắng màn 5, config riêng, một dây miễn phí; L có booster riêng | Tìm trên bàn đã thêm dây | Undo khôi phục lượt; Hint trên state mới | Golden và 23 V2 PASS | Pilot cũ L5/6 FAIL; V2 chưa xác minh | PARTIAL — cần kiểm tra lại flow và APK parity |
| C09 | Hint | Bằng chứng APK UI/triển khai đầy đủ chưa xác định | V witness, solver khi không còn che và một nước hợp lệ dựa trên thông tin lộ ngoài witness; L chọn theo Board | Có lời giải full info theo ngân sách, không phải player policy đầy đủ | V không gợi ý màu che; Undo làm sạch selection | Hint witness 23/23 PASS; fixture đổi màu che không đổi Hint lộ | V2 chưa xác minh | PARTIAL — ngoài witness khi còn che và thuật toán APK |
| C10 | Restart lượt chơi | Restart APK từng giữ Layout ID; chưa chốt mọi tác động | V load pristine snapshot; L xác nhận và xử lý chuỗi thắng | N/A | State mới, lịch sử Hint/Undo được reset | Fixture pristine và replay PASS | V2 chưa xác minh | PARTIAL — APK retry biến thể, tài nguyên và persistence |

## Biến thể cơ chế và trường hợp biên

| Loại | Phạm vi | Nguồn và trạng thái hiện tại |
|---|---|---|
| M01 — hiệu ứng Sunlight/ice | Cơ chế mở rộng theo mode | CONFIG_VERIFIED có sunlight/iceMode và dấu hiệu iced từ dữ liệu Task 01. Chưa có runtime semantics đủ để triển khai trong V/L. Solver, Hint, Undo và Play Mode N/A ở Unity. NOT_IMPLEMENTED. |
| M02 — mục tiêu công thức Sunlight | Cơ chế mở rộng theo mode | Có kho recipe riêng và marker dữ liệu cấu hình. Unity không có luật thu theo recipe. Không suy diễn điều kiện từ dữ liệu tĩnh. NOT_IMPLEMENTED. |
| U01 — Root Swap | Ứng viên thao tác độc lập | Symbol/ca đối chứng chưa chốt điều kiện. V/L không thực thi nhánh này; Solver/Hint/Undo chưa có. UNKNOWN. |
| U02 — ẩn cả dây | Ứng viên cơ chế độc lập | Không thấy bằng chứng tách riêng với từng hoa che hoặc khóa. UNKNOWN. |
| R01–R05 | Cạnh của movement | Same rope, full destination, không đủ chỗ, biên sai màu, điểm cắt, giữ thứ tự. PASS headless trong phạm vi kiểm chứng. |
| R06–R09 | Cạnh thu/nạp | Dây trung tính đầy, sai mục tiêu, queue cạn, marker x, cascade, lượt cuối còn queue. D01–03 có thiết kế đã duyệt; ba nhánh marker/cascade/terminal pending còn guard. |
| R10–R12 | Cạnh hoa ẩn, khóa và hiệu ứng chung | Nhiều mask, khóa theo count/cùng màu đã có D05–10. Chọn trực tiếp hoa che, dùng biên che, reveal tự thu và khóa trong queue vẫn guard. Thứ tự commit nội bộ của APK UNKNOWN. |
| D04 | Cạnh recovery | Trước/sau unlock, quá lượt, undo, restart và rescue kiểm tra theo booster, không đếm thêm cơ chế. |

## Hệ thống level, tiến trình và vận hành

| Hệ thống | APK / thiết kế và code tích hợp | Solver và Hint / Undo | Automated và Play Mode | Trạng thái |
|---|---|---|---|---|
| LevelBank và schema | Task 01 kho theo mode; Unity LevelBank, RopeSnapshot port cấu hình hẹp | Có replay theo profile; không thay thế layout APK | 1.262 legacy replay; V2 25/25; Play Mode chưa toàn kho | PARTIAL |
| Variant, tag, remote patch | 381 quan sát build/experiment/tag; Unity dùng kho cục bộ và selector Preview | Giải từng asset; N/A với lựa chọn biến thể | Audit có chứng cứ; runtime parity chưa | PARTIAL |
| Generator và cấu trúc DNA | Có V2 reference-driven và mechanic-first | Replay bởi Executor, giữ V1 | 21/23 Structural, 5/23 Mechanic; Play Mode chưa nghiệm thu | PARTIAL |
| Độ khó và xếp hạng tham chiếu | VerifiedDifficulty, bench, RoundRanking; thiếu trace đối chứng | Search bounds, full info không phải player info | Exact/lower-bound fixture; curve và ranking người chơi chưa xác nhận | PARTIAL |
| Tutorial và gợi ý nhận biết | APK tutorial layout hiệu lực chưa đủ; Unity intro, Pilot 1 witness | V guide trên witness; Undo Core | One opening headless, Pilot cũ PASS; V2 chưa nghiệm thu | PARTIAL |
| Lưu/tiếp tục và tiến trình Main | PlayFlow, PlayerPrefs, session và các khóa tách Preview | N/A cho persistence; Board replays riêng | Snapshot headless; parity giữa phiên chưa | PARTIAL |
| Chuỗi thắng và thông báo Hard | LevelIntro, entry overlay, Restart streak | N/A | Có logic local; chưa đủ trace và Play Mode hiện tại | PARTIAL |
| Tổng kết, IQ, timer, số bước | IqRound, RoundRanking, GameScreen.Result/Pages | N/A | Core replay không chứng minh thông số xếp hạng/percentile | PARTIAL |
| Xu, kho trợ giúp và mốc quà | Reward/Result/Pages, PlayerPrefs | Aid-free replay tách khỏi quà | D04 PASS; chưa xác nhận tiến trình quà ngoài Core | PARTIAL |
| Tranh ghép theo tiến độ | StoryProgress, GameScreen.Story | N/A | Có code; Play Mode và mapping APK chưa đủ | PARTIAL |
| Daily check-in và cài đặt | Overlay, Preferences, ngày địa phương | N/A | Chưa có chứng cứ nghiệm thu end-to-end bản này | PARTIAL |
| Rewarded offer và SDK | RewardedSpin, source thử và adapter Google | N/A | Luồng mock và code có sẵn; callback thật, cấu hình SDK và quyền quảng cáo chưa kiểm | BLOCKED |

## Chế độ chơi

| Mode | APK / Unity | Solver, Hint, Undo / QA | Trạng thái |
|---|---|---|---|
| Main | APK có pool + patch. Campaign dùng L, ba bộ Pilot tách trong V. | Legacy replay và Pilot replay; chưa nghiệm thu V2 trên Campaign | PARTIAL |
| Daily | Có dữ liệu APK ngày; Unity chọn theo ngày địa phương và kho Daily. | Legacy replay từng record không chứng minh UTC, rotation hoặc các hiệu ứng Daily | PARTIAL |
| Advanced | Unity có route mode và kho riêng; đối chiếu mốc unlock và nguồn APK chưa đủ. | Replay L, Hint/Undo L; Play Mode chưa | PARTIAL |
| Bonus | Unity có route, quà và kho; gate APK chưa tương đương. | Replay L, Hint/Undo L; Play Mode chưa | PARTIAL |
| Timed Endless | Unity dùng timer 60 giây và tái dùng kho Advanced; hành vi Endless APK có cấu hình/symbol, parity chưa rõ. | Board replay có, timer và transition end-to-end chưa | PARTIAL |
| Special Challenge | APK có trace cổng sau Main 22. Dữ liệu liên quan được khảo sát, Unity không có cổng mode tương ứng đã xác thực. | Không có mode replay, Hint/Undo và Play Mode riêng | NOT_IMPLEMENTED |
| Sunlight | APK có cấu hình Sunlight, ice và recipe. Kho thay thế không mô phỏng loại mode này. | Không có Solver/Hint/Undo mode-specific hay Play Mode | NOT_IMPLEMENTED |

## Blocker thực sự

- **APK evidence:** build 381 runtime riêng hoặc archive phân biệt giúp chốt biên che, root swap, marker x, cascade, lượt cuối còn queue, khóa trong queue và hành vi Undo/Add Rope/Hint APK. Bằng chứng từng ca có trong GAMEPLAY_SPEC.json và QA_RESULTS.json; không cần chơi lại toàn bộ kho.
- **Play Mode:** smoke test theo [QA](../QA_RESULTS.json); vẫn cần kiểm thử IMGUI hitbox, thiết bị, recovery, mode, UX và cấu hình SDK. Headless hoặc build không thay thế các ca này.
- **Giới hạn thiết kế:** Không mở Campaign Verified, không đổi LevelBank và chưa sinh Main 26–125. Những thay đổi hữu ích đã thực thi gồm trạng thái hết nước dùng chung, phục hồi Preview và test hồi quy.

Nguồn chính: [Source Unity](../Sort%20Streak%20Color%20Puzzle/Assets/Scripts), [Đặc tả](../GAMEPLAY_SPEC.json), [QA](../QA_RESULTS.json), [APK Main 1–23](apk-main-1-23-reference-profile.json), [DNA định lượng](apk-level-design-standard.json), [bằng chứng ẩn/khóa](apk-dna-hidden-lock-evidence.json), [R06–R09](task-02b.2a-pot-collection-runtime-v1/collection-rule-specification.md), [R10](task-02b.2b-hidden-lock-runtime-v1/hidden-flower-rule-specification.md), [R11](task-02b.2b-hidden-lock-runtime-v1/lock-rule-specification.md), [regression D05–D10](profile-regression-dna-v2.csv).


## Tỷ lệ theo chiều sau checkpoint bổ sung

Mẫu số tổng giữ 12 họ Core. Solver có 10 họ áp dụng, loại Undo và Restart vì không phải hành động tìm lời giải. Có hỗ trợ nghĩa là tồn tại một đường đã chứng minh trong phạm vi đặc tả, không chấm PARTIAL theo tỷ lệ mặc định. Hai họ Sunlight/ice và recipe nằm trong mẫu số vì có dữ liệu cấu hình. Root Swap và dây vô hình toàn bộ đứng ngoài vì chưa xác thực.

| Chiều | Trước → sau | Bằng chứng chấm |
|---|---:|---|
| Specification Coverage | 10/12 → 10/12 | R01–R15 trong phạm vi quan sát và D01–D10 đã duyệt; chưa có đặc tả Sunlight/ice/recipe đủ để thực thi. |
| Implementation Coverage | 10/12 → 10/12 | Có đường code trong Core; có mở rộng Hint và dữ liệu hiệu ứng trong hai họ đã đếm. |
| Solver Support | 8/10 → 8/10 | Có đầu vào và đường tìm/replay hoặc phân loại được trên phạm vi chính thức; không ước tính phần biên. |
| Automated Test Coverage | 10/12 → 10/12 | Mỗi họ có fixture hoặc replay có bằng chứng; tăng lên 140 assertion Verified. |
| Unity Integration | 9/12 → 10/12 | Preview nay có hướng dẫn nước hợp lệ trên nhánh che ngoài witness. Có thể vẫn không có gợi ý nếu chỉ còn thao tác cần suy đoán. |
| Play Mode Acceptance | 0/12 → 0/12 | Chưa có kết quả smoke Play Mode bản hiện tại. |
| APK Fidelity | 7/12 → 7/12 trong phạm vi ca đối chiếu | Movement, thu, nạp, hoa che, khóa, thắng và restart giữ Layout ID trên ca quan sát. Toàn diện: 0/12. |

Cùng phạm vi này, chế độ có đường tích hợp Unity là 5/7; 4/7 có replay kho Legacy. Special Challenge và Sunlight chưa có mode implementation tương ứng. Đếm theo ngân sách full-bank: 1.170 Verified SOLVED, 77 SEARCH_LIMIT, 15 UNSUPPORTED; 1.262 Legacy PASS. [CSV](profile-regression-v3-independent.csv)

**Hiệu ứng và Terminal.** Preview nhận dữ liệu về thu, nạp, số khóa mở và lộ hoa từ giao dịch đã commit. Khi bị guard, không sinh cờ hiệu ứng hoặc đổi bàn; giao dịch thành công vẫn có đúng một snapshot Undo. Đây là kết quả settled. Thứ tự hiệu ứng nội bộ APK, cascade/multiple collection và lượt cuối còn queue chưa được chốt.

**Hint.** Một nước gợi ý ngoài witness được liệt kê bằng Validator, chỉ dùng hai dây không có hoa che và không kích hoạt thu. Thay riêng màu dưới mask không đổi gợi ý trong fixture. UI không gắn nhãn lời giải thắng cho kết quả này.
# Bổ sung runtime build 480 — Main 23–24

| Phạm vi | Bằng chứng 480 | Đánh giá |
|---|---|---|
| Hoa che tại điểm cắt | HF480-01/02/03. Dây có hoa từ chối. Dây trống nhận đoạn sáu hoa và giữ mask. | VERIFIED_480_ONLY. Khác guard D07 trong Unity. |
| Lộ hoa sau chuyển | HF480-04/05 và ROUTE480-27. Lộ hoa vừa ra đầu tự do, cả ở gốc lẫn giữa dây. | Trường hợp lộ ở gốc khớp HF-01 build 381. |
| Thu chậu, nạp và khóa | POT480-01/02/03. Cột nạp bên phải. Hai lần thu đầu có mở khóa. | Khớp dạng chuyển trạng thái 381 trong ca được đối chiếu. Chưa có thứ tự commit nội bộ. |
| Dây đầy | NEUTRAL480-01 và WRONG480-01. Trung tính đầy và đầy sai mục tiêu đều giữ dây. | VERIFIED_480_ONLY. Phù hợp quy tắc Unity đã duyệt. |
| Kết màn | WIN480-01. Main 23 đạt 8/8 khi hàng đợi đã hết. Mở Main 24. | Chưa đủ dữ liệu cho lượt thắng còn queue. |

Coverage kỹ thuật giữ như checkpoint trước. Các quan sát bổ sung nằm trong những họ cơ chế đã được tính. [Ca kiểm thử](runtime-480-main23-24/cases.json)
