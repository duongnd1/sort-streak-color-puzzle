# GDD — Thử thách Leo Tháp (Tower Challenge)

**Version:** 0.1 — Draft | **Thể loại:** Casual Puzzle | **Feature:** LiveOps / Win Streak Event

## 1. Tổng quan

Người chơi thắng các màn puzzle liên tiếp để leo tháp, mở rương tại các milestone và nhận thưởng. Khi thua, người chơi tụt về chặng trước nhưng không mất phần thưởng đã nhận.

- Mục tiêu: tăng số màn chơi mỗi session, engagement và retention.
- Sự kiện cá nhân, giới hạn thời gian.
- Số chặng: 10; tiến độ tối đa: 60.
- Unlock level, thời lượng và chu kỳ mở sự kiện: TBD (config).

## 2. Core Gameplay

1. Người chơi mở event từ Home/Lobby, xem tutorial ở lần đầu và nhấn **Nhận thử thách**.
2. Thắng một màn hợp lệ: progress +1.
3. Đạt milestone lần đầu: mở rương và trao thưởng tương ứng.
4. Thua màn: tụt về milestone gần nhất thấp hơn progress hiện tại (rule đề xuất).
5. Phần thưởng đã nhận được giữ nguyên; mỗi milestone chỉ trả thưởng một lần trong mỗi kỳ event (đề xuất).
6. Đạt mốc 60: hoàn thành thử thách, hiển thị popup chúc mừng.

### 2.1. Quy tắc tụt chặng (đề xuất)

`milestones = [0, 2, 5, 8, 11, 16, 22, 28, 34, 42, 60]`

Khi thua: `progress = max({m | m < progress} ∪ {0})` với `m` thuộc danh sách milestone. Không giảm dưới 0; không áp dụng sau khi hoàn thành event.

| Progress trước khi thua | Progress sau khi thua |
|---:|---:|
| 0–2 | 0 |
| 3–5 | 2 |
| 6–8 | 5 |
| 9–11 | 8 |
| 12–16 | 11 |
| 17–22 | 16 |
| 23–28 | 22 |
| 29–34 | 28 |
| 35–42 | 34 |
| 43–59 | 42 |

Ví dụ: đã nhận thưởng mốc 8, progress = 8, thua về 5. Khi leo lại mốc 8, không nhận lại quà.

## 3. Milestone & Reward

| Chặng | Mốc | Số win thêm | Back | Hint | Xu | Trạng thái config |
|---:|---:|---:|---:|---:|---:|---|
| 1 | 2 | 2 | 0 | 0 | 100 | Tạm |
| 2 | 5 | 3 | 1 | 0 | 150 | Tạm |
| 3 | 8 | 3 | 0 | 1 | 200 | Tạm |
| 4 | 11 | 3 | 1 | 0 | 250 | Tạm |
| 5 | 16 | 5 | 0 | 1 | 300 | Tạm |
| 6 | 22 | 6 | 1 | 0 | 350 | Tạm |
| 7 | 28 | 6 | 1 | 0 | 400 | Tạm |
| 8 | 34 | 6 | 2 | 0 | 500 | Đã cung cấp |
| 9 | 42 | 8 | 0 | 2 | 700 | Đã cung cấp |
| 10 | 60 | 18 | 3 | 0 | 1000 | Đã cung cấp |
| **Tổng** | | **60** | **9** | **4** | **3950** | |

- `Back` và `Hint` là booster; xu là currency.
- Tổng thưởng khi nhận đủ 10 rương: 9 Back, 4 Hint, 3.950 xu.
- Mốc 42 → 60 cần 18 win, chiếm 30% tiến độ tối đa; cần kiểm tra balancing bằng dữ liệu win rate và giá trị booster.
- 60 là tiến độ tối đa, không phải tổng số màn thực tế cần chơi nếu có thua.

## 4. User Flow

```mermaid
flowchart TD
    A[Home / Lobby] --> B[Event Main Screen]
    B --> C{Lần đầu?}
    C -->|Có| D[Tutorial]
    C -->|Không| E[Nhận thử thách]
    D --> E
    E --> F[Chơi Puzzle]
    F --> G{Kết quả}
    G -->|Win| H[Progress +1]
    G -->|Lose| I[Tụt chặng; giữ quà cũ]
    H --> J{Milestone mới?}
    J -->|Có| K[Mở rương và trao thưởng]
    J -->|Không| L[Tiếp tục]
    K --> M{Đạt 60?}
    M -->|Có| N[Completion Popup]
    M -->|Không| L
    I --> L
    L --> F
```

## 5. UI/UX

| Screen | Thành phần và hành vi |
|---|---|
| Home Entry | Icon/banner event, countdown, CTA Chơi ngay. |
| Event Main | Tháp, thanh progress dọc, 10 milestone, rương, chim mascot, countdown, Info, Close, CTA. |
| Tutorial | Overlay tối, 3 bước hướng dẫn, Chạm để tiếp tục. Info mở lại tutorial. |
| Reward Preview | Danh sách mốc và quà, icon Back/Hint/Xu, Close. |
| Milestone Reward | Rương mở, danh sách quà, hiệu ứng nhận thưởng. Dùng layout tái sử dụng (chưa có mockup riêng). |
| Completion | Chúc mừng, chim ăn mừng, rương cuối, phần thưởng mốc 60, CTA Nhận thưởng. |
| Expired | Trạng thái hết hạn; UI và cách xử lý quà chờ nhận cần xác nhận. |

**Main screen:** đề xuất scroll dọc cho 10 chặng, tự căn camera theo progress hiện tại; CTA và header cố định, giữ bố cục tháp bên trái và nền trời bên phải theo reference. Mockup hiện tại hiển thị toàn bộ 10 mốc và bảng quà cùng lúc; đây là concept, không bắt buộc giữ nguyên layout khi triển khai.

### Tutorial copy

- Title: **Sự kiện đã bắt đầu!**
- Thắng các màn liên tiếp để leo tháp và nhận phần thưởng!
- Mỗi lần thua sẽ đưa bạn về chặng trước.
- Phần thưởng đã nhận vẫn thuộc về bạn.
- CTA: **Chạm để tiếp tục**.

### Animation & Feedback

| Trigger | Feedback đề xuất |
|---|---|
| Win | Progress tăng, chim bay lên. |
| Lose | Progress giảm, chim bay xuống, biểu cảm buồn. |
| Milestone mới | Rương phát sáng, mở nắp, quà xuất hiện. |
| Claim | Xu/booster bay về inventory. |
| Complete | Confetti, glow, chim ăn mừng. |

## 6. Event State & Data

| State | Ý nghĩa |
|---|---|
| Locked | Chưa đủ điều kiện mở khóa. |
| Available | Event đang mở, chưa tham gia. |
| In Progress | Đã tham gia và đang tích lũy progress. |
| Completed | Đạt 60, không tăng/giảm progress nữa. |
| Expired | Hết thời gian event. |

Dữ liệu cần lưu (đề xuất): `event_instance_id`, `state`, `progress`, `claimed_milestones`, `tutorial_seen`, `end_time`. Việc trao thưởng cần idempotent để tránh nhận trùng khi reconnect hoặc mở lại popup. Cần chốt thời điểm grant reward tự động hay khi bấm CTA; popup không được làm mất quà nếu đóng giữa chừng.

## 7. Event Config (draft)

```json
{
  "event_id": "tower_challenge",
  "unlock_level": null,
  "duration_hours": null,
  "event_cooldown_hours": null,
  "win_progress": 1,
  "lose_behavior": "previous_milestone",
  "reward_repeatable": false,
  "milestone_rewards": [
    {"milestone": 2, "back": 0, "hint": 0, "coin": 100},
    {"milestone": 5, "back": 1, "hint": 0, "coin": 150},
    {"milestone": 8, "back": 0, "hint": 1, "coin": 200},
    {"milestone": 11, "back": 1, "hint": 0, "coin": 250},
    {"milestone": 16, "back": 0, "hint": 1, "coin": 300},
    {"milestone": 22, "back": 1, "hint": 0, "coin": 350},
    {"milestone": 28, "back": 1, "hint": 0, "coin": 400},
    {"milestone": 34, "back": 2, "hint": 0, "coin": 500},
    {"milestone": 42, "back": 0, "hint": 2, "coin": 700},
    {"milestone": 60, "back": 3, "hint": 0, "coin": 1000}
  ]
}
```

## 8. Asset List

### 8.1. Concept đã tạo (7 ảnh PNG)

| ID | Asset | Tỷ lệ | File PNG đã tạo |
|---|---|---|---|
| A01 | Event Main Screen | 9:16 | `sự_kiện_thử_thách_leo_tháp.png` |
| A02 | Tutorial Overlay | 9:16 | `sự_kiện_leo_tháp_bắt_đầu.png` |
| A03 | Home Event Banner | 16:9 | `sự_kiện_giới_hạn_thử_thách_leo_tháp.png` |
| A04 | Event Icon | 1:1 | `thử_thách_leo_tháp_аҩ.png` |
| A05 | Chest, Mascot & Reward Sheet | 4:3 | `bộ_biểu_tượng_game_hoạt_hình_bóng_bẩy.png` |
| A06 | Completion Popup | 9:16 | `chúc_mừng_hoàn_thành_thử_thách_leo_tháp.png` |
| A07 | Reward Preview Popup | 9:16 | `phần_thưởng_sự_kiện_leo_tháp.png` |

### 8.2. Asset production checklist

| Group | Asset cần tách/tạo | Trạng thái |
|---|---|---|
| Environment | Sky background, cloud layers, tower top/base, tile thân tháp, platform, hoa/lá | Chưa tách |
| Progress | Track, fill, milestone badge, locked/current/reached states | Chưa tách |
| Chest | Blue/silver, purple, red; closed, open, claimed; tách lid/body nếu animate | Concept một phần; cần bổ sung state |
| Mascot | Idle, fly up, fly down, happy, sad, celebrate; cloud/rain riêng | Concept happy/sad; chưa có animation |
| Reward | Back, Hint, Coin | Có concept sheet; chưa tách sprite |
| Tutorial | Win illustration, thumbs-up, check mark, arrows, reward illustration | Có mockup; chưa tách |
| UI | Event logo, CTA normal/pressed/disabled, close, info, clock, timer BG, modal BG, ribbon, reward row | Có mockup; chưa tách |
| VFX | Glow, sparkle, confetti, reward fly, rain | Chưa có asset động |
| Screen | Milestone reward popup, expired screen | Chưa có mockup riêng |

**Art direction:** casual 3D/cartoon, màu sáng, tháp đá kem, trời xanh, rương vàng/tím/đỏ, chim vàng-xanh, UI bo tròn. Đồng nhất biểu tượng trên rương và đồng xu giữa các màn.

**Handoff đề xuất:** PNG RGBA cho sprite, alpha sạch; text, countdown, số milestone và số lượng quà render động; tách background và UI, ưu tiên 9-slice cho panel/button. Dùng naming `tower_<group>_<name>_<state>.png`. Các ảnh đã tạo là concept raster, không phải bộ sprite production hoàn chỉnh. Tài liệu MD chỉ liệt kê tên file ảnh, không nhúng ảnh.

## 9. Tracking & Analytics

| Event | Trigger |
|---|---|
| `tower_event_impression` | Hiển thị event |
| `tower_event_join` | Nhận thử thách |
| `tower_progress_up` | Win hợp lệ |
| `tower_progress_down` | Lose hợp lệ |
| `tower_milestone_reached` | Đạt milestone |
| `tower_reward_claimed` | Grant reward thành công |
| `tower_event_completed` | Đạt 60 |
| `tower_event_expired` | Event hết hạn |

Properties đề xuất: `event_instance_id`, `level_id`, `progress_before`, `progress_after`, `milestone`, `reward_id`, `remaining_time`. KPI: join rate, completion rate, milestone reach rate, drop-off và tổng xu/booster phát ra.

## 10. Pending / QA

- [ ] Chốt 7 mốc quà tạm, unlock level, duration, cooldown.
- [ ] Xác nhận rule tụt chặng, đặc biệt khi progress đúng milestone.
- [ ] Xác nhận mode/level hợp lệ; Quit, Retry, Continue, replay xử lý thế nào.
- [ ] Xử lý hết hạn trong lúc chơi hoặc khi còn quà chưa nhận; chính sách chơi lại sau completion.
- [ ] Test progress tại 0, trước/đúng/sau milestone, leo lại milestone đã claim, đạt 60.
- [ ] Test crash/reconnect khi trao quà; không nhận trùng hoặc mất thưởng.
- [ ] Tách sprite, bổ sung state/animation còn thiếu và kiểm tra UI trên nhiều tỷ lệ màn hình.

**Phạm vi xác nhận:** 10 milestone và quà mốc 34/42/60 do người dùng cung cấp; 7 mốc còn lại là reward draft đã dùng trong concept. Các quy tắc triển khai chi tiết, UI bổ sung và config chưa xác nhận là đề xuất thiết kế.
