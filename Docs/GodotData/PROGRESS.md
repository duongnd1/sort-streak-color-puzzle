# Tiến độ đối chiếu APK ngày 15/12/2026

Bản thử nghiệm Unity. Chưa xác nhận tương đương toàn bộ APK gốc. [Kế hoạch và khảo sát ban đầu](PLAN.md).

| Hạng mục | Phạm vi chạy được | Giới hạn |
|---|---|---|
| Lưu ván | CampaignLedger lưu bản ghi có mã hóa và kiểm tra tính toàn vẹn. Khôi phục nước đi, Undo và giao dịch đang ghi | PlayerPrefs còn giữ khóa và dữ liệu tương thích. Cần thử mất điện, hết dung lượng và File.Replace trên Android |
| Kỹ năng | lv1–lv5, user_level_v1, ztime_v1, chọn bàn theo tag, giảm khó đầu ngày, tăng khó và chơi lại | Có 587 dòng ứng viên và 392 bàn khác nhau ở màn 1–125. Màn 126–200 dùng UnifiedCampaign |
| Xu | Thắng lần đầu nhận 10 xu/cốc. x2 theo coin_bonus_level_rule từ màn 13, không nhân thưởng chương và World | Dùng nhóm thử nghiệm cục bộ. Chưa có dữ liệu chia nhóm từ máy chủ |
| Vật phẩm | Undo từ màn 2, Hint từ màn 3. Mỗi loại bắt đầu với 3 lượt rồi 400 xu. Dây giá 1.200 xu từ lần mua đầu theo yêu cầu riêng, vé thưởng vẫn dùng được. [Fill Pot và hai cơ chế băng](MECHANICS.md) | Còn quay lại nhiều bước khi hết nước và các biến thể quảng cáo |
| Special | Android sau 17, 22, 27… iOS sau 17, 27… Có special_timing, special_level2.0=yes và special_reward=new. Tách trạng thái ván, cố định thưởng khi thắng, nhận x1 hoặc qua callback x2 | Chưa xác minh quảng cáo thật, giao diện gốc, ưu tiên Timed, liên kết Daily và Tower. Chưa chuyển save Godot cũ |

## Kiểm tra trong bản sao Unity

Bản thử nghiệm [SortStreak_Special_Test.apk](../../Builds/SortStreak_Special_Test.apk) ARM64 có dung lượng 78.465.157 byte. Manifest giữ 1.4.0 (4), SDK 22–36, chữ ký v1/v2 hợp lệ. SHA-256 `CC1C8E46F54527599746D2D29E47347AEEA29808BE210621C4678DE03D8B0015`. ADB chưa thấy thiết bị. Unity ghi cảnh báo StackAllocator khi thoát sau build. Chưa đánh giá được ảnh hưởng trên thiết bị.

Đã đối chiếu UID, sức chứa, màu đích và thứ tự hoa của 3.255 cột trong 358 bàn Special. Phát lại 13.469 nước đi. Kiểm tra 200 kết quả quay thưởng trên hai cấu hình và 404 lượt luân phiên ngân hàng, bao gồm quay vòng V1 và V2.

- Chạy `python Tools/ImportSkillBoards.py` từ gốc dự án với cryptography và hai bảng lời giải TSV. Bộ nhập đọc chỉ mục hai ngân hàng Special và giữ sức chứa từng cột V2.
- `Tests/SaveFlowProbe.cs` kiểm tra 392 hướng dẫn, chơi màn 1–25, mốc x2, mua dây, thay nhóm, kho Undo và hai lần Special. Kiểm tra tải lại sau 3 bước, sau thắng, trước nhận, hủy video, từ chối x3 và callback lặp. Chạy riêng ProbeSpecialBoards để phát lại 358/358 lời giải Special.
- `Tests/RankRenderProbe.cs` chạy kiểm thử Rank và xuất ảnh 432×768. Đã kiểm tra Home, bàn Special và hộp thưởng. Đợt 540 ván Rank trên ba chế độ diễn ra trước thay đổi thưởng x2 và Special.
- Chỉ chạy các probe trên bản sao QA có tên ứng dụng riêng vì chúng xóa PlayerPrefs thử nghiệm. Nhật ký nằm trong `Builds/QA150`.
- Nhóm cục bộ đọc từ `Assets/Resources/SkillBoards/experiments.json` hoặc khóa PlayerPrefs `SortStreak.AB.<key>`. Bản vá nội dung chỉ chọn UID đã có ở đúng màn.

## Còn phải đối chiếu

Kiểm thử thiết bị và so khung hình với APK, các trường hợp thoát khi đang nhận thưởng, Daily và thưởng tiến trình, Timed Endless, Bloom Tower, cấu hình từ xa, đồng bộ Rank và thứ tự popup khi trùng sự kiện. Tối ưu v1.5.0 vẫn tạm hoãn.
