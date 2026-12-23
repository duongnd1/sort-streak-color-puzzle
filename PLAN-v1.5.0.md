# Fruit Streak v1.5.0 — Kiến trúc, bộ nhớ, tải game và hiệu năng

Ngày 14/12/2026 · Kế hoạch, chưa sửa runtime · Mốc đối chiếu là workspace v1.4.0 hiện tại

## Quyết định ưu tiên

1. Giảm thời gian chờ sau khi thả trái cây, đặc biệt ở màn Challenge. Đo cả thời gian đến khi nhận được thao tác tiếp theo.
2. Giảm dữ liệu phải nạp trước khi Home có thể chơi và tránh chuyển thời gian chờ sang lần bấm Play đầu tiên.
3. Giảm dung lượng APK, lượng texture thường trú và bộ nhớ tăng sau nhiều lần mở album, đổi skin, xoay máy.
4. Tách trách nhiệm theo từng thay đổi có thể đo và hoàn tác. Giữ Main.unity, IMGUI, GL.QUADS và định dạng dữ liệu hiện tại trong bản này.

Không đổi độ khó, Guide, giá 1.200 xu từ dây đầu, phiếu ngày 5, quyền dùng lại dây đã mua, thưởng, save hoặc lịch điểm danh. Không loại bỏ legacy chỉ vì ít dùng. Chưa có lý do để chuyển toàn dự án sang Addressables, UI Toolkit, ECS hay thêm SDK.

## 1. Bằng chứng ban đầu

### Dung lượng

Đã đối chiếu GUID trong file .meta với từng mục assets/bin/Data trong ZIP của APK. Số dưới đây là dung lượng nén của từng mục trong APK. RAM, VRAM, dung lượng cài đặt và bộ nhớ đỉnh cần phép đo riêng.

| Nhóm | Kết quả | Hành động |
|---|---:|---|
| APK 1.3.0 → 1.4.0 | 47.469.721 → 55.197.602 byte | Tăng 7.727.881 byte |
| World 7 và 8 | 7.714.270 byte, bằng 99,82% phần tăng | Hai PNG 1.254 × 1.254, sáu tranh trước 512 × 512. Thử import riêng trên Android |
| Resources/Art | 12.885.351 byte | ClayFlowers được nạp trong CreateStyles, FinishFlowerCart có fallback. Không xóa cả thư mục |
| Năm ảnh Art còn lại | 10.218.004 byte | PastelGreenhouse, KittenFaces, StoryScenesA/B, CafeWindow. Đây là ứng viên kiểm tra, chưa xác nhận có thể bỏ |
| FruitSwipeArt | 23.356.624 byte, gồm hai tranh mới | Tách theo thời điểm dùng, giữ nguyên chất lượng chi tiết UI |
| ApkAssets và BotanicalArt | 7.233.293 byte | Lập danh sách fallback thực sự được gọi trước khi thay đổi |
| Toàn bộ Resources/Levels | 143.908 byte | Không ưu tiên nén JSON. Đo thời gian parse và cấp phát riêng |

Hai tranh mới tương đương khoảng 12 MiB nếu giải mã thành RGBA32 ở kích thước gốc, một bản, không mipmap. Đây chỉ là phép tính tham chiếu. Xác nhận định dạng thực, CPU copy, graphics memory và texture thường trú bằng Profiler trên thiết bị.

### CPU sau nước đi

Đã biên dịch riêng Board.cs và VerifiedBoard.cs qua PowerShell Add-Type. Làm nóng 6 màn rồi chạy hai lượt theo Guide của 200 màn. Đo bằng Stopwatch, lần lượt ExecuteTracked, GetPositionStatus và IsClosedDeadLoop khi Playable. Mỗi lượt 7.955 bước thắng đủ 200 màn. Không có kết quả bế tắc trên đường giải mẫu.

| Chỉ số | Lượt 1 | Lượt 2 |
|---|---:|---:|
| ExecuteTracked p95 | 0,003 ms | 0,003 ms |
| GetPositionStatus p95 | 0,027 ms | 0,028 ms |
| Kiểm tra bế tắc p50 | 0,300 ms | 0,308 ms |
| Kiểm tra bế tắc p95 | 7,444 ms | 7,580 ms |
| Kiểm tra bế tắc p99 | 12,143 ms | 12,245 ms |
| Số lần kiểm tra trên 8,33 ms | 276 | 298 |
| Số lần kiểm tra trên 16,67 ms | 45 | 43 |

Đây là phép đo C# trên máy phát triển, không có Unity rendering, âm thanh, lưu tiến độ hoặc IL2CPP. Các con số trên không cho biết số frame bị rớt trên điện thoại. Ưu tiên tái hiện màn 27 bước 1–4 và 10, màn 87 bước 1–2, màn 137 bước 2–3, màn 177 bước 1. Bước được đánh số từ 1.

### Kiến trúc hiện tại

- GameScreen gồm 10 file partial, tổng 6.007 dòng ở mốc khảo sát. Các phần cùng giữ trạng thái điều khiển, animation, I/O, save, điều hướng và vẽ. Rủi ro chính là khó xác định ai sở hữu tài nguyên và thời điểm cache hết hiệu lực.
- EnsureApkArt có cờ chỉ nạp một lần, nhưng nạp đồng bộ cả Home, Board, nhiều skin, tranh và hiệu ứng. DrawWordmark cũng gọi đường nạp art. Mốc chờ 0,03 giây và splash 0,35 giây chưa chứng minh thời điểm có thể tương tác.
- GetBakedNineSlice lưu cả Color32[] nguồn và texture đích theo kích thước. Các ảnh nhỏ có thể được dựng ở hai lần chiều rộng và chiều cao. Có dọn khi OnDestroy, chưa thấy giới hạn byte trong vòng đời scene. Cần đo trước khi gọi đây là rò rỉ.
- RefreshVerifiedStateCache gọi kiểm tra bế tắc sau thay đổi board. Hint có nhánh dựng lại Guide và nhánh Solve giới hạn 4.000 trạng thái, 40 ms. Không chạy solver trên mỗi frame. Một lần gọi đồng bộ vẫn có thể vượt ngân sách frame.

## 2. Các đợt triển khai

### P0. Mốc chuẩn, công cụ đo và đường quay lại

- Chốt snapshot đầy đủ cả file chưa được Git theo dõi, file .meta, package lock, settings và APK. Không lấy HEAD cũ làm v1.4.0. Giữ nguyên bản cài thử 1.4.0 và profile người dùng. Tạo bản QA riêng, không chạy Reset Progress.
- Bổ sung marker cho startup, tải từng nhóm, JSON, lần vẽ Home đầu, Play sẵn sàng, Board nhận chạm, ExecuteTracked, kiểm tra bế tắc, Hint, lưu ví, tạo nine-slice và vẽ ribbon. Phân tách Update, Layout, Repaint và sự kiện input để tránh đếm một frame nhiều lần.
- Lưu CSV theo build, thiết bị, nhiệt độ, tần số thực, màn, bước, trạng thái, thời gian, byte cấp phát, số texture và số lần cache trượt. Dùng bản Development để tìm nguyên nhân và IL2CPP release tương đương để xác nhận. Không dùng Deep Profile làm số phát hành.
- Dựng bộ so sánh với v1.4.0 cho mọi thay đổi liên quan logic. Mỗi nhóm tối ưu có cờ độc lập trong bản QA. Không gộp đổi thuật toán và đổi nội dung level.

### P0. Tách kiểm tra bế tắc khỏi khung hình nhận input

1. Giữ hàm gốc làm đối chứng. Kiểm tra chi phí tạo snapshot, phục hồi, StateKey, duyệt Candidates và việc tính nước đi hai lần ở MovesAvailable rồi Execute. Thử dùng chung kết quả lập nước đi trong phép duyệt nội bộ. Không thay điều kiện hợp lệ.
2. Tách BoardAnalysis ra khỏi GameScreen.Verified. Ưu tiên phát hiện sớm nước tăng số giỏ hoặc giảm vật phẩm ẩn. Giữ thứ tự duyệt, điều kiện dừng và giới hạn 64 trạng thái của bản đối chứng.
3. Nếu vẫn có đỉnh CPU, chia phép duyệt thành các phần nhỏ, thử ngân sách 1 ms/frame ở 60 Hz và 0,5 ms/frame ở 120 Hz. Đo cả thời gian kết thúc phân tích. Không chia việc bằng cách tính lại từ đầu ở mỗi frame.
4. Mọi kết quả gắn với phiên và phiên bản board. Hủy khi di chuyển, Undo, Restart, thêm dây, chuyển màn hay về Home. Đang tính không được hiển thị thua, thu tiền hoặc chặn thao tác hợp lệ. Hết ngân sách một frame khác với hết giới hạn tìm kiếm. Chỉ khẳng định vòng kín khi duyệt hết tập trạng thái cần xét.
5. Với Hint, cache theo màn và trạng thái. Giữ kiểm tra Inspect tại lúc dùng, bảo vệ Mystery và hủy kết quả cũ. Nếu cần, chia solver 40 ms theo frame và giới hạn tổng công việc. Không gọi Unity API từ luồng nền.

Nghiệm thu bằng 7.955 trạng thái theo Guide, các nhánh đi lệch, ca vòng kín thật, hết nước trực tiếp, có lối thoát muộn, Undo, khóa, băng và thêm dây. Không có khác biệt quyết định cuối với bản chuẩn. Mục tiêu giảm ít nhất 50% p95 tổng CPU phép dò hoặc chứng minh thời gian chiếm main thread nằm trong ngân sách mà không làm phản hồi chậm đi.

### P0. Loading theo nhu cầu

| Thời điểm | Nạp bắt buộc | Trì hoãn |
|---|---|---|
| Khởi động | Font, logo, nền tối thiểu, cài đặt | Skin phụ, album, Victory, âm thanh sự kiện |
| Home | Thanh trên, CTA, ví, progress, tranh hiện tại và mặt nạ 5×5 | Tranh chưa mở, vật phẩm trong popup chưa dùng |
| Sau frame Home đầu | Chuẩn bị board kế tiếp, skin đang chọn, âm thanh cơ bản | Chia nhỏ phần còn lại để không chặn chạm |
| Play | Board, dây, giỏ, booster và cơ chế của màn | Nạp trước Victory sau khi board hoạt động, xử lý cả trường hợp thắng cực nhanh |
| Gallery | Thumbnail đã mở, ảnh lớn khi chọn | Không nạp full-size của cả album chỉ để vẽ lưới |

- Tách AssetCatalog và bộ nạp theo nhóm. Dùng trạng thái chưa tải, đang tải, sẵn sàng, lỗi. Dùng chung request trùng, bỏ callback cũ khi đổi trang, retry có kiểm soát. Không đặt cờ sẵn sàng trước khi hoàn thành.
- Tách tải từ Resources khỏi khởi tạo GUIStyle. Loại đường tải ClayFlowers khỏi lần vẽ đầu nếu chỉ được chế độ cũ sử dụng. Kiểm tra Start nạp audio và trường hợp thiếu một clip phải tạo tone dự phòng.
- Thử Resources.LoadAsync cho nhóm lớn. Đo riêng phần hoàn tất trên main thread và JsonUtility. Giữ một campaign dùng chung. Chỉ tách theo chapter nếu phép đo xác nhận parse là vấn đề.
- Đo từ lúc mở app đến Home nhận Play, từ Play đến nước hợp lệ đầu tiên và tổng hai khoảng. Test bấm Play ngay, mở album ngay, bấm liên tiếp, đưa app ra nền rồi quay lại, lỗi tài nguyên và khởi động offline.

### P1. APK, texture và bộ nhớ

- So sánh riêng World 7–8 tại 512, 768 và 1.024 pixel, dùng cấu hình Android riêng và kiểm tra tương tác với FruitSwipeTexturePostprocessor. Giữ file gốc. Đánh giá ở thumbnail, Home 5×5 và ảnh toàn màn trên máy thật. Không nén hàng loạt ribbon, chữ hoặc overlay căn pixel.
- Với năm ảnh Art cần xác minh, kiểm tra chuỗi đường dẫn động, GUID, build report, scene, fallback và chế độ legacy. Chỉ chuyển khỏi Resources sau khi kiểm đủ, giữ .meta và khả năng phục hồi. Đo lại APK sau từng nhóm, không cộng dồn ước lượng thành cam kết.
- Ghi số entry và byte của nineSliceCache, readableTexCache. Khóa theo kích thước ổn định trước hiệu ứng nhấn, không theo từng frame scale. Thử giới hạn theo byte và loại mục ít dùng. Tránh giải phóng texture đang vẽ hoặc tạo lại liên tục.
- Đo ReadPixels trong ReadTexPixels. So sánh với dựng nine-slice trực tiếp bằng UV hoặc mesh. Nếu giữ đường cũ, khôi phục RenderTexture.active và giải phóng tạm trong finally. Xem xét từng AudioClip được tạo thay vì một cờ sở hữu chung.
- Phân biệt asset do Unity quản lý và texture/material tạo lúc chạy. Dọn theo vòng đời, có xử lý low-memory. Không gọi GC.Collect hay UnloadUnusedAssets sau mỗi màn.

### P1. Kiến trúc và rendering

| Thành phần | Trách nhiệm được tách | Điều kiện |
|---|---|---|
| CampaignCatalog | DTO và kiểm tra cấu trúc dữ liệu độc lập GameScreen | Giữ JSON, tên trường và test import |
| BoardAnalysis | Phân tích vòng lặp, Hint, hủy kết quả cũ | Không sửa board thật hoặc quyền mua |
| AssetCatalog và cache giao diện | Nạp, fallback, kích thước và giải phóng tài nguyên | Một chủ sở hữu cho mỗi tài nguyên tạo lúc chạy |
| Trạng thái hiển thị | Lưu giá trị đã định dạng cho coin, giá dây, ngôn ngữ, skin, quota | Cập nhật ngay sau mua, nhận quà, đổi ngôn ngữ và đổi ngày |
| GameScreen | Nhận input, điều hướng và gọi vẽ | Giữ thứ tự IMGUI, hitbox, safe area và GL.QUADS |

Đo cấp phát từ RibbonPrice, string UI, PlayerPrefs, danh sách tạm, ToArray, GetMaxBoardCapacity và phép duyệt cột. Chỉ đổi những điểm đã có mẫu profiler. Không dùng lại mảng còn thuộc Undo hoặc hiệu ứng đang bay. Kiểm tra CPU/GPU trước khi gộp draw call. Giữ animation, spring và VFX cập nhật một lần mỗi frame. Không trì hoãn lưu giao dịch chỉ để cải thiện số liệu.

## 3. Nghiệm thu

Các ngưỡng dưới đây là mục tiêu ban đầu, chưa phải kết quả đo điện thoại.

| Nhóm | Phép đo và mục tiêu |
|---|---|
| APK | Thử đạt ≤ 48 MB theo hệ thập phân. Không hy sinh chất lượng Gallery hoặc fallback để đạt con số |
| Loading | 10 lượt cold process và 10 lượt warm mỗi máy. So median và p95. Mục tiêu giảm 25% median tới Home tương tác, Play đầu không chậm thêm quá 5%, tổng thời gian tới Board giảm |
| Bộ nhớ | So PSS, managed heap, native và graphics riêng, không cộng trùng. Mục tiêu giảm 15% PSS tại Home. Sau làm nóng, 30 vòng Home → Board → Gallery → đổi skin → Home, không tăng liên tục. Điều tra nếu chênh trên 5 MiB ở cùng trạng thái |
| Frame | Tách 60 và 120 Hz thực tế. Báo p50/p95/p99, số frame vượt 16,67/8,33 ms, frame trên 33,3 ms và độ trễ chạm. Mục tiêu p95 trong ngân sách tương ứng trên máy tham chiếu |
| GC | Đo riêng nền tĩnh, kéo, nhả, thu giỏ và mở popup. Mục tiêu 0 B/frame cho vòng cập nhật spring/VFX sau warm-up, giảm ít nhất 50% cấp phát lặp lại của code game ở trạng thái tĩnh nếu có |
| Độ bền | 3 lượt 60 giây cùng kịch bản và 15 phút liên tục mỗi máy. Ghi nhiệt, tụt xung, pin, app resume và lỗi đồ họa |
| Gameplay | 200/200 thắng. Đối chiếu 1.922 giỏ, 53 cascade, 100 cặp thao tác chờ, 7.955 trạng thái Hint, 199 ca đi lệch. Không biến timeout thành thua. Chạy lại EN/VI, 3 skin và 8 tỷ lệ |
| Economy | 1.199 xu bị chặn, 1.200 mua đúng một lần, bấm lặp, phiếu, Undo, restart, mở lại màn, thắng, đổi ngày, 20 chapter, 8 World. Nâng cấp trên profile thử, không mất ví hoặc trả thưởng trùng |

## 4. Bàn giao và quyết định phát hành

- Tách các thay đổi thành nhóm đo lường, phân tích board, tải tài nguyên, texture và cache, UI, QA. Sau từng nhóm chạy lại cùng kịch bản. Nếu chậm hơn hoặc lỗi hình ảnh, hoàn tác riêng nhóm đó.
- Bàn giao APK QA v1.5.0, bảng trước/sau theo thiết bị, ảnh đối chiếu World và UI, kết quả regression, danh sách thay đổi asset và changelog. Nếu chưa có máy Android, chỉ xác nhận những chỉ số đã đo được.
- Dữ liệu khảo sát tại `Builds/QA150/apk-assets-1.4.0.csv` và `Builds/QA150/board-probe.csv`. Thư mục Builds đang được Git bỏ qua. SHA-256 APK đối chiếu là `15e01fef9341c88ba853489db079d22ca9deb4704a8f2b3eaffa858ae46845fa`.
