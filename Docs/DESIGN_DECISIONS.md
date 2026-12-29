# Nhật ký quyết định thiết kế của Fruit Streak

Bắt đầu ngày 28/12/2026. Ghi từng quyết định ngay khi phát sinh trong quá trình triển khai. Chỉ ghi phần người dùng để ngỏ, kể cả khi đã có ảnh tham chiếu. Nếu thay đổi lựa chọn, thêm mục mới và dẫn lại quyết định cũ.

## Cách ghi

Mỗi mục có ngày, màn hình hoặc tính năng, phần cần tự quyết, phương án đã chọn và lý do. Với từng phương án khác đã cân nhắc, ghi ưu điểm và lý do không chọn. Nếu chưa cân nhắc phương án khác thì ghi rõ. Phân biệt phương án mới đề xuất với thay đổi đã triển khai hoặc đã được người dùng duyệt.

Cuối mỗi lần triển khai, tổng hợp các quyết định mới cùng phương án thay thế trong câu trả lời cho người dùng.

## Các quyết định

### 28/12/2026 — Giỏ bay lên khay trong màn chơi

- Người dùng yêu cầu giỏ bay phía trước khay.
- Chọn giữ giỏ ở lớp trước suốt đường bay đến khi ô trên khay nhận giỏ, giữ nguyên quỹ đạo và thời gian. Cách này tránh hiện tượng đổi lớp đột ngột.
- Đã cân nhắc chỉ đổi lớp khi giỏ đến gần khay để giới hạn thời gian giỏ phủ lên giao diện. Cách này cần xác định điểm chuyển theo kích thước giỏ và có thể khiến mép giỏ bị che trước khi đổi lớp.
- Đã sửa trong mã nguồn, chưa xem trong Unity.

### 28/12/2026 — Phản hồi rung trên Android

- XAPK có nhiều bộ thông số. Giữ bộ Style1 V2 đang dùng mặc định trong Unity để giữ nhịp riêng khi nhấc, đặt, ghép và hoàn thành giỏ. Chưa xác định bộ thông số được bật trên từng máy của bản tham chiếu.
- Đã cân nhắc bộ Base có nhịp nhấc và đặt cùng dài 25 ms. Chọn Style1 V2 vì nhịp nhấc 50 ms và đặt 40 ms giúp phân biệt hai thao tác.
- Trên Android 7.1, giữ nhịp và khoảng nghỉ thay vì chỉ phát đoạn đầu, vì một số hiệu ứng bắt đầu bằng khoảng lặng. Chưa kiểm tra cảm giác rung trên máy thật.

### 28/12/2026 — Gợi ý khi hết nước đi

- Người dùng yêu cầu thông báo đè lên bàn chơi và thêm hiệu ứng cho Thêm dây cùng với Back.
- Chọn dùng chung nhịp nhún, lắc và hai vòng sáng của Back, lặp mỗi 2 giây. Chỉ nút có thể bấm mới phát hiệu ứng để tránh gợi ý một thao tác đang bị khóa.
- Đã cân nhắc cho hai nút nhún luân phiên để mỗi nút có thời điểm nổi bật riêng. Chọn cùng nhịp để người chơi thấy cả hai lựa chọn ngay khi thông báo xuất hiện và có khoảng nghỉ giữa các nhịp.
- Đã sửa trong mã nguồn, chưa xem trong Unity.

### 28/12/2026 — Giọng khen combo

- Dùng bảy câu MP3 có sẵn theo đúng chữ hiện trên màn hình, từ Nice đến Legendary. Chưa có bản Good cùng giọng và chưa truy cập được video để so sánh. Đã cân nhắc dùng giọng tổng hợp cho Good, nhưng có thể lệch giọng thu sẵn.
- Giữ tiếng hiệu ứng combo ở 45% khi có lời khen. Giữ nguyên âm lượng có thể lấn lời, còn tắt hẳn sẽ mất tiếng báo combo.
- Khi nhiều giỏ hoàn thành sát nhau, câu mới thay câu đang phát. Đã cân nhắc xếp hàng để nghe trọn từng câu nhưng lời khen có thể trễ so với chữ trên màn hình.
- Đã nghe riêng các tệp MP3 và kiểm tra liên kết tài nguyên. Chưa nghe bản phối trong Unity.

### 28/12/2026 — Hoạt ảnh Back

- Chọn ánh vàng nhạt trên đúng nhóm item vừa chuyển. Nhóm sáng tại chỗ trong khoảng 0,08 giây rồi bay theo cung nhẹ về dây cũ, tổng cộng 0,42 giây. Giữ nguyên kích thước để tránh nhầm với lỗi co giãn item.
- Đã cân nhắc cho item di chuyển ngay theo đường thẳng. Cách đó nhanh hơn nhưng khó nhận ra nhóm nào đang được hoàn tác khi có nhiều item cùng loại.
- Nếu giỏ đã được thu, chọn vị trí giỏ phục hồi làm điểm xuất phát thay vì bay từ khay trên cùng để tránh đường bay dài che các dây khác.
- Đã kiểm tra mã nguồn, chưa xem trong Unity.

### 28/12/2026 — Xe và tiêu đề màn thắng

- Xe đứng yên cả khi mở và đóng, hiện dần tại chỗ. Giữ chuyển động giỏ rơi xuống kệ và các đốm sáng để đánh dấu chiến thắng. Đã cân nhắc chỉ tắt nhún khi chờ, nhưng xe vẫn sẽ chạy ngang lúc mở và đóng.
- Theo khung hình 109,5 giây của video màn 179, dùng chữ trắng cong nhẹ, viền xanh sáng và bóng xanh đậm. Giữ nguyên lời khen theo kết quả thay vì dùng cố định “SUPERB!” để bảo toàn nội dung từng màn.
- Đã đối chiếu khung hình và kiểm tra mã, chưa xem trong Unity.

### 29/12/2026 — Thanh IQ và điểm màn chơi

- Giữ hình thức thanh cũ với ba khoảng bằng nhau. Mốc 40 có một đầu thanh vàng nhỏ, 90 và 140 nằm tại hai vạch chia, 180 mới đầy. Đã cân nhắc chia tuyến tính từ 40 đến 180 nhưng cách đó khiến hai vạch lệch với nhãn.
- Giữ 140 làm ngưỡng chung cho màn dâu tây và thẻ IQ. Đã cân nhắc giữ thẻ IQ từ 115, nhưng người chơi có thể thấy thẻ IQ trong khi chưa đạt mốc trên thanh.
- Chọn giữ điểm đã nhận sau Undo và chỉ thưởng combo cho các mốc giỏ mới. Cho cộng lại điểm combo như trong APK có thể tạo vòng lặp tích điểm từ cùng một nước đi.
- Lần đầu mở lại ván lưu theo hệ cũ, tính lại từ số giỏ đã thu thay vì giữ điểm xuất phát 95. Điểm thưởng và thời gian cũ không có đủ dữ liệu để khôi phục.
- Đã kiểm tra mã nguồn, chưa build hoặc chạy thử trong Unity.

### 28/12/2026 — Restart và hàng booster

- Chọn biểu tượng Restart tròn cùng kích thước với Back, cách nhau 14 đơn vị giao diện. Giữ nhãn “Chơi lại” sẽ dễ đọc hơn với người mới nhưng nhãn cũ rộng hơn nút và lấn sang vùng tiêu đề.
- Giữ khoảng cách cũ giữa ba booster và đặt Hint chính giữa. Đã cân nhắc giãn đều ra toàn chiều ngang, nhưng hai nút ngoài sẽ xa tâm hơn khi thao tác bằng một tay.
- Đưa WIN và LV xuống ngay dưới hai nút điều hướng trong bản Editor và QA để tránh che Restart. Đã kiểm tra bố cục trong mã, chưa xem trong Unity.

## 2026-12-29 — Rate Us
- Hiện một lần khi nút Next đã hiện sau chiến thắng từ màn 5. Nếu mất mạng, đợi lần thắng đủ điều kiện tiếp theo. Đã cân nhắc chỉ hiện đúng màn 5 nhưng người chơi ngoại tuyến sẽ bỏ lỡ.
- Dùng thư kem, phong bì xanh, sao xám chuyển vàng khi chạm. Chọn nút mở Google Play màu xanh lá và nút Đánh giá trong Cài đặt màu vàng. Đã cân nhắc dùng cùng màu xanh lam cho cả hai nhưng trong Cài đặt đã có nút ngôn ngữ màu này.
- Giữ nút Cài đặt sau khi mở cửa hàng thay vì ẩn ngay vì người chơi có thể quay lại trước khi gửi. Cho phép mở cửa hàng trực tiếp hoặc sau khi chọn sao, thay vì tự chuyển ngay khi chạm sao để người chơi có thể đổi lựa chọn.

### 29/12/2026 — Vẹt nhiệt đới trong Rank

- **Yêu cầu** — Thay tuần lộc bằng vẹt nhiệt đới, có viền ngoài cùng tông màu chính, và thay hộp bằng vật phù hợp với vẹt.
- **Lựa chọn hình ảnh** — Giữ mẫu đầu vẹt xanh ngọc, má vàng, thêm nét viền xanh ngọc đậm để tách khỏi nền sáng. Dùng viền ngay trên PNG để cả biểu tượng nhỏ ở trang chủ và bảng xếp hạng đều có viền. Đã cân nhắc vẽ viền bằng shader trên bàn chơi.
- **Vật nhận** — Chọn tổ đan vàng có lá và hoa, vẹt ló ra phía trên. Đã cân nhắc giỏ mây gắn huy hiệu như bản nháp và tổ trống có biểu tượng mờ. Tổ có sẵn vẹt dễ nhận ra ở khay nhỏ, nên bỏ lớp biểu tượng mờ riêng cho tổ.
- **Tỷ lệ** — Tổ rộng bằng giỏ thường, vẹt dùng 97% kích thước ô để chỏm lông không chạm vật phía trên. Giữ mức phóng to cũ của hộp và tuần lộc sẽ không hợp với hai ảnh mới có ít lề trong suốt.
- Giữ nguyên cơ chế tính điểm và chỉ số vật phẩm trong bản lưu. Kiểm tra nguồn và bản xem trước ngoài Unity, chưa build hoặc chạy Play Mode.

### 29/12/2026 — Khoảng cách giữa quả và chữ khen

- **Yêu cầu** — Đưa hai quả sát ký tự đầu và cuối của các hiệu ứng khen trong màn chơi.
- **Căn theo chữ** — Dùng mép viền nhìn thấy của từng từ, chừa khe nhỏ cạnh dấu chấm than. Đã cân nhắc dịch đều hai bên một khoảng, nhưng phần lề trong suốt của mỗi từ khác nhau. Giữ nguyên chữ, cỡ quả và chuyển động xoay. Dịch cả bóng, quầng sáng và các chi tiết phụ theo quả. Nice! chỉ có sao và không có quả hai bên nên giữ nguyên.
- **Khi chữ bật lên** — Bốn lời khen nối quả có nhịp phóng chữ và quả khác nhau. Tính lại vị trí theo cả hai tỉ lệ để tránh chồng lên chữ lúc phóng lớn. Đã cân nhắc đặt vị trí cố định như nhóm combo.
- Đã đối chiếu atlas, dữ liệu Spine và bản xem trước tĩnh. Chưa build hoặc chạy Play Mode.

### 29/12/2026 — Xe rời popup thắng khi bấm Next Level

- **Yêu cầu** — Khôi phục cảnh xe chở các giỏ trái cây chạy sang trái khi bấm Next Level. Thay phần đóng popup trong quyết định “Xe và tiêu đề màn thắng” ngày 28/12.
- **Phạm vi** — Giữ xe hiện dần tại chỗ khi mở và đứng yên khi chờ. Đã cân nhắc khôi phục cả lượt xe chạy vào để hai lượt đồng bộ, nhưng như vậy sẽ thay đổi cả cảnh mở đã chốt. Khi rời màn hình, dùng lại chuyển động cũ dài 0,9 giây, gồm lấy đà, nghiêng thân xe, quay bánh và bụi bánh xe.

### 29/12/2026 — Vàng bay về số dư

- **Yêu cầu** — Khi nhận vàng, cho vàng bay về biểu tượng trên thanh số dư. Đối chiếu XAPK Flower Streak 1.1.
- **Thời điểm** — XAPK có cả lượt bay từ bộ đếm giỏ và lượt bay từ Next. Chọn Next cho thưởng thắng để người chơi nhìn thấy lúc nhận và giữ nguyên nhịp IQ. Tăng tốc riêng lượt này để vàng về kịp lúc xe rời màn hình trong 0,9 giây. Các phần thưởng khác bay từ nơi nhận.
- **Nơi nhận** — Dùng biểu tượng thật trên màn chơi, Home và Shop. Khi có lớp che hoặc màn không có thanh vàng, hiện tạm thanh cùng kiểu phía trên để nhìn thấy số tăng. Đã cân nhắc luôn bay tới một tọa độ cố định, nhưng thanh của từng màn có vị trí khác nhau.
- **Phản hồi** — Chọn vệt sáng và nhịp phóng 1,2 lần khi chạm. XAPK còn có biến thể quầng sáng và hạt bổ sung theo A/B, chưa xác định nhóm đang chạy. Chọn hiệu ứng nhẹ để số dư dễ đọc.
- **Nhịp bay** — Dùng tốc độ gấp đôi cho Next và 1,35 lần cho Fruit Tree để đồng cuối về trước khi xe hoặc bảng quà biến mất. Giữ tốc độ thường ở hai chỗ này có thể làm vàng bay sang cảnh kế tiếp. Dùng tối đa 5 đồng cho một lượt thưởng thông thường và 6 đồng cho điểm danh, theo các thông số trong XAPK.
- **Kiểm tra** — Đã biên dịch C# và kiểm tra riêng phép tính số dư, đường cong, thời gian bay. Chưa chạy Play Mode hoặc so từng khung hình với ứng dụng trên điện thoại.

### 29/12/2026 — Sửa icon vàng đang bay

- **Yêu cầu** — Dùng đúng đồng vàng hình quả táo của thanh Gold. Bỏ hình vương miện trong hiệu ứng bay.
- **Chuyển động** — Giữ mặt quả táo hướng về người chơi, nghiêng nhẹ tối đa 16° rồi thẳng lại khi tới đích. Đã cân nhắc giữ kiểu lật đồng xu cũ, nhưng góc nhìn nghiêng cạnh sẽ che hình quả táo.

### 29/12/2026 — Âm thanh khi chơi và nhận thưởng

- **Yêu cầu** — Bổ sung tiếng nhấc và thả theo số quả, vượt hạng, ghép và thu giỏ, vật cản, thắng màn, kỷ lục, giỏ cuối, phần thưởng, mở cảnh và điểm danh.
- **Thao tác** — Dùng ba cặp âm 1–2, 3–4 và từ 5 quả. Giữ tiếng đặt khi ghép và giảm âm lượng tiếng ghép cùng màu. Đã cân nhắc chỉ phát tiếng ghép nhưng khi ấy không còn phân biệt được số quả vừa thả.
- **Rank** — Theo vị trí trên bảng, từ âm 1 đến 10 rồi lặp âm 10 như XAPK. Khi nhiều đối thủ bị vượt trong cùng khung hình, phát một tiếng theo mốc mới nhất để tránh chồng tiếng. Đã cân nhắc phát bù đủ mọi mốc nhưng âm dễ kéo dài sau khi thẻ đã dừng.
- **Thắng màn** — Chọn ba bản spirited theo thứ tự Normal, Hard và Super Hard, thay vì bốc ngẫu nhiên giữa các bản thử nghiệm. Dùng âm xe Hard cho hai độ khó cao. Giữ nhịp combo ở giỏ cuối và ưu tiên lời khen riêng của giỏ cuối, tránh hai giọng cùng lúc. Chỉ phát một lần phá kỷ lục khi có huy hiệu Rise, kể cả khi nhiều thẻ cùng đạt.
- **Điểm danh** — Gắn tiếng vào các sự kiện mở bảng và nhận quà thành công. Đánh dấu âm thắng đầu ngày độc lập với quyền nhận quà. Đã cân nhắc tự bật lịch sau khi thắng, nhưng điều đó thay đổi luồng màn chơi ngoài yêu cầu âm thanh.
- **Nhận quà** — Mỗi đợt Gold bay phát một tiếng khi đồng cuối tới ví. Đã cân nhắc phát theo từng đồng nhưng các lần chạm ví quá sát nhau. Nút xem quảng cáo dùng tiếng bấm, tiếng Gold chỉ phát sau khi nhận được Gold.
- **Chống trùng tiếng** — Khi giao diện Modern đang chạy, giao diện cũ vẫn xử lý chuyển động. Giữ các âm thả, từ chối và thắng cũ cho giao diện cũ để chúng không phát chồng lên âm Modern.

### 29/12/2026 — Kích thước giỏ trong màn chơi

- **Yêu cầu** — Phóng lớn mọi giỏ trong màn chơi cho đến khi các giỏ gần chạm nhau.
- **Giỏ trên dây** — Dùng toàn bộ khoảng cách tâm hai dây cho ảnh giỏ, để mép trong suốt tạo khe khoảng 3–5%. Bù lề của giỏ mặt trời, quà Rank và lớp băng theo kích thước ảnh. Đã cân nhắc tăng đồng loạt theo phần trăm nhưng mức tăng phù hợp màn ít dây lại làm các giỏ ở màn nhiều dây chồng lên nhau.
- **Khay trên** — Chọn tăng cả giỏ trống và đầy, gom hàng ngắn vào giữa, giới hạn mỗi ô rộng 107 đơn vị để chừa chỗ dưới thanh IQ. Đã cân nhắc giữ nguyên tâm mỗi ô và phóng cho kín khay, nhưng khi chỉ có vài ô thì quai giỏ sẽ che thanh IQ.
- **Chuyển động** — Giảm độ nở theo chiều ngang khi đáp và thu giỏ. Giữ độ nở trước đây sẽ khiến thành giỏ đè lên các giỏ kế bên.

### 29/12/2026 — Tiêu đề thẻ kết quả

- **Yêu cầu** — Hạ Time, Steps và Win Streak vào giữa phần màu phía trên mỗi thẻ.
- **Căn chữ** — Cả ba nền đều có dải tiêu đề từ hàng 28 đến 110 trên ảnh cao 300 px. Chọn tâm hàng 69 theo chiều cao thẻ, tương ứng Y ≈ 68 trên thẻ cao 252. Đã cân nhắc hạ theo ước lượng từ ảnh chụp nhưng vị trí đo trực tiếp trên nền dùng được cho cả ba độ khó. Giữ nguyên số liệu và huy hiệu.

### 29/12/2026 — Khoảng cách giỏ trên khay hoàn thành

- **Yêu cầu** — Giãn cách giỏ xám và giỏ đầy theo số ô trên khay, thay cho khoảng cách cố định 1 đơn vị ở lần chỉnh trước. Giữ nguyên giỏ trên dây.
- **Bố cục** — Giữ hàng ở giữa, tính theo tổng số ô để giỏ không dịch chuyển khi được lấp đầy. Với hàng dài, dành 10% chiều rộng mỗi ô cho khoảng cách. Với hàng ngắn, giới hạn khoảng cách bằng hai phần ba chiều rộng giỏ. Đã cân nhắc chia đều hết khay cho mọi số lượng, nhưng hai hoặc ba giỏ sẽ cách nhau quá xa.

### 29/12/2026 — Hình vẽ mười vật phẩm

- **Yêu cầu** — Đối chiếu các ảnh hoa trong Flower-Streak-Art.zip và làm lại mười vật phẩm theo phong cách đó.
- **Hình và màu** — Giữ sáu loại trái cây và bốn món ngọt theo giỏ hiện tại. Dùng khối tròn, bóng đổ trong các rãnh và ánh sáng mềm từ phía trên bên trái. Đã cân nhắc dùng đủ mười màu hoa, nhưng màu kem của ốc quế cần khớp giỏ kem và dễ phân biệt với kem que xanh ngọc.
- **Kích thước** — Giữ khung 256 × 256 px và cạnh dài phần hình nhìn thấy xấp xỉ 230 px. Đã cân nhắc dùng khung 200 × 200 px cùng lề của ảnh hoa, nhưng khi đó vật phẩm sẽ nhỏ đi trên dây. [Mẫu, câu lệnh và bản đối chiếu](FRUIT_ITEMS_ART.md).

### 29/12/2026 — Bố cục ảnh loading

- **Yêu cầu** — Đổi bố cục ảnh loading.
- **Bố cục** — Đặt vẹt và xe trái cây giữa vườn, dùng đường cong dẫn tới cối xay gió. Giữ vùng trời cho lời nhắn và logo, chừa nền đường dưới bánh xe cho thanh tải. Bản cận cảnh có thể bị cắt tay kéo xe trên màn hình dài nên chọn bản góc rộng. Giữ nguyên giao diện và thời gian tải. [Ảnh và câu lệnh tạo hình](LOADING_ART.md).
