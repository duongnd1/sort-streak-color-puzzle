# Sinh màn Campaign từ 201

Đây là thiết kế mới trong Unity. Không thay đổi 200 màn gốc, không dùng GeneratedChapters.json hay chế độ Timed Endless.

## Nhịp mỗi chương

| Vị trí | Cơ chế | Giỏ | Số bước trong lời giải |
| --- | --- | --- | --- |
| 1, 2, 3, 9 | Thường, có thể khóa theo số giỏ | 8 | 29–42 |
| 4, 7 | Mystery | 8 | 29–42 |
| 5, 8 | Hard | 9 | 43–55 |
| 6 | Frozen | 8 | 29–42 |
| 10 | Boss có cả Mystery và Frozen | 11 | 56–74 |

Màn có phần dư 9 khi chia 20 dùng Sunlight, bắt đầu ở 209. Giỏ đầu tiên trong lời giải là giỏ mặt trời. Các giỏ ban đầu còn lại phải chờ tan băng mới thu được. Lịch này cố định, không phụ thuộc nhóm thử nghiệm hay bậc kỹ năng. Số bước là độ dài đường giải đã kiểm chứng, không phải số bước tối ưu.

## Dữ liệu và cách ghép

- Tests/BuildWaveBank.cs chạy trong Unity Editor ở bản sao SaveProbe, tạo 240 đợt mở đầu và 120 đợt bổ sung bằng cách trộn màu, đặt chướng ngại, giải và loại mẫu không đạt. Tệp đầu ra đã duyệt nằm tại Assets/Resources/SkillBoards/waves.json.
- CampaignGenerator dùng seed theo ID, chọn hai đợt, hoán vị cột và màu, tính sức chứa hai dây tạm, rồi chạy ExecuteTracked để xác định vị trí giỏ đến. Mỗi giỏ bổ sung có ít nhất hai màu. Mục Retire đánh dấu đóng dây, không phải giỏ mới.
- Chỉ sinh khi mở màn. Không cần cấp phát toàn Campaign. Hình dạng có thể lặp do thư viện hữu hạn. Giữ ổn định thứ tự dữ liệu và thuật toán v1 khi cập nhật để khôi phục ván đang chơi.
- Sau khi đủ 200 màn, khóa SortStreak.Generated.v1.LastCompleted lưu mốc hoàn tất cùng giao dịch thưởng. Chương tiếp tục theo nhóm 10 màn. Gallery giữ 8 tranh. Hint dùng thông tin nhìn thấy nếu còn ô ẩn. Sau Fill Pot, không có sẵn lời giải riêng cho trạng thái mới.
- Trong QA chọn Thử màn, nhập 201–999999. Auto, Base và Frozen chỉ chọn biến thể của màn 1–200. Có thể đổi cặp công cụ thử nghiệm.

## Kiểm tra

Chỉ chạy GameScreen.ProbeGenerated ở bản sao SortStreakQA/SaveProbe vì phép thử xóa PlayerPrefs của bản sao. Kiểm tra lời giải cho 201–1200 và 999999, khoảng độ dài, giỏ nạp, trùng trạng thái ban đầu và tính ổn định của mẫu. Chạy 10 lượt ngẫu nhiên mỗi màn 201–300, tối đa gấp đôi số bước lời giải. Kiểm tra này phát hiện màn quá dễ, không dự báo tỷ lệ thắng của người chơi.
