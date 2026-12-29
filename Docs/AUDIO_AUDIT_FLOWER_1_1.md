# Đối chiếu âm thanh Flower Streak 1.1 với Fruit Streak Unity

Ngày 29/12/2026 · Nguồn `Flower Streak1.1.xapk` và mã Unity tại `E:/SOrt` · Phạm vi giao diện Modern uGUI.

## Kết quả

XAPK có 177 tệp âm thanh đã kiểm tra được cả đường dẫn import và dữ liệu đóng gói. Trong đó 147 tệp gốc phục vụ 157 mã trong `SFX_PATHS`, 24 tệp là bản phối `balanced` và 6 tệp khác nằm ngoài bảng mã chính. Unity có 112 mục AudioClip trong `Assets/Resources/PolishRegistry.asset`, gồm 109 hiệu ứng và 3 bản nhạc. Tất cả 112 GUID trỏ tới tệp có thật.

| Theo mã hiệu ứng của XAPK | Số mã | Diễn giải |
|---|---:|---|
| Thiếu file | 67 | 66 tệp khác nhau chưa có tên tương ứng trong Assets. Hai mã hiệu ứng băng cùng dùng `mystery_material_ice_reveal.mp3`. |
| Thiếu mã | 2 | Đã có clip dùng chung nhưng thiếu tên gọi tương ứng trong AudioService. |
| Chưa thấy gọi | 43 | Có quy tắc và clip nhưng chưa thấy chỗ gọi đúng mã trong mã Unity Modern đã rà. |
| Có gọi | 45 | Tìm thấy lệnh phát hoặc bảng tên được dùng để phát. Cần chạy game để xác nhận từng điều kiện. |
| **Tổng** | **157** | **81/147 clip gốc có tên tương ứng trong registry. Trong đó 44 clip có chỗ gọi và 37 clip chưa thấy chỗ gọi.** |

Các số theo mã và theo tệp là hai cách đếm cùng tập hiệu ứng. Một clip có thể phục vụ nhiều mã. Đối chiếu theo tên, ánh xạ và tham chiếu, không kết luận âm thanh giống hệt nhau khi khác định dạng hoặc tên.

## Các điểm đáng kiểm tra trước

| Tình huống | Dữ liệu trong XAPK | Hiện trạng Unity |
|---|---|---|
| Chạm rương đang khóa ở Fruit Tree | `button_click` dùng `btn_click_2` | `ModernTowerView.cs:1346` gọi `btn_click`. Khóa này vắng trong cả quy tắc lẫn registry. Lệnh đó trả về false theo `AudioService.cs:348–361`. Một thành phần nút khác vẫn có thể phát âm riêng. |
| Nhấc và thả nhóm | `juice_game_page` dòng 19362–19384 chọn 3 cặp theo 1–2, 3–4, 5+ khi bật thử nghiệm | `ModernBoardView.cs:2932,1190` dùng `juice_pick` rồi `juice_move` hoặc `juice_merge_set1`. Thiếu 6 clip phân theo số quả. |
| Ghép và thu giỏ | Tùy cấu hình dùng `juice_move` hoặc `juice_merge_set2`, thu giỏ có `juice_burst` | Có hai clip `juice_merge_set2` và `juice_burst`. Unity gọi `juice_merge_set1` và `juice_burst_set1` ở `ModernBoardView.cs:1190,2700`. |
| Win và xe | `level_complete` hoặc 3 bản spirited tùy A/B. Xe có biến thể Hard/Super Hard khi bật giao diện tương ứng. | `ModernFinishView.cs:767–768` dùng `level_complete_rich` và `finish_cart_appear_iterated`. Đã có âm xe rời màn hình, ba thẻ kết quả và nhận thưởng. |
| Combo | `combo_feedback` có bộ cơ bản, hai bộ giọng human và bộ từ khen khác. | `AudioService.cs:440–452` có 7 lời khen cơ bản và lớp âm combo_set1. Thiếu 14 giọng human, 5 lời khen khác và `last_pot_full_bloom`. |
| Rank | Có âm khi vượt từng hạng, đổi hạng, chạm đích, kết mùa. | Có `rank_collect` và `rank_like_vote`. 19 clip Rank có sẵn nhưng chưa thấy phát trong Modern, kể cả 10 clip vượt hạng. Màn Rank cũ vẫn gọi riêng một số âm qua Resources. |
| Vật cản | Âm riêng cho khóa trong suốt, rã đông, ngọc và vật ẩn. | Thiếu 5 clip gốc. Unity có gọi `ice_shatter`, `mystery_material_reveal`, `wood_unlock` và `wood_break`. |
| Daily / tiến độ | Có âm mở bảng, mở rương, lời khen thắng đầu ngày, mở nền và nhận quà cảnh. | Unity dùng `daily_first_win_stamp` và `coin_fly`. Hai âm `outerloop_chapter_bg_unlock` và `outerloop_chapter_bg_claim` đã có nhưng chưa thấy gọi trong Modern. |
| Gold bay | `coin_fly` khi nhận vàng. `bonus_coin_impact` dùng chung `prop_reward_arrive` cho cơ chế bonus. | `ModernCoinFlights.cs:70` đã phát `coin_fly`. Chưa thấy gọi đúng mã `bonus_coin_impact`. Không có căn cứ bắt buộc phát thêm âm này cho mỗi đồng Gold ở màn thắng. |
| Fruit Tree | `tower_touch_reward` | Tìm thấy trong `WinPresentationRoutine` nhưng chưa thấy nơi gọi `PlayWinPresentation` trong mã game. Luồng thắng hiện dùng `PlayFruitTreeReward` và âm mở rương riêng. |

## 66 tệp gốc thiếu theo nhóm

| Nhóm | Số tệp |
|---|---:|
| Nhấc và thả theo kích thước nhóm | 6 |
| Biến thể giọng combo, lời khen bổ sung và giỏ cuối | 20 |
| Thắng màn, xe Hard, kỷ lục, Big Victory | 6 |
| Điểm danh và thắng đầu ngày | 3 |
| Khóa, băng, ngọc và vật ẩn | 5 |
| Rank Glory và huy chương quay lại | 2 |
| Yarn | 3 |
| PK | 18 |
| Hundred Battle | 3 |

Nên đối chiếu tính năng đang bật trước khi bổ sung. Riêng PK và Hundred Battle chiếm 21 tệp. Những biến thể A/B không nhất thiết cùng phát trong một lượt chơi.

## Tra cứu đủ 157 mã

Cột APK ghi tên script Godot và dòng đầu tiên tìm thấy tham chiếu ngoài bảng âm thanh và cấu hình, tối đa hai script. Dấu — nghĩa là chưa thấy tham chiếu trực tiếp trong phần đã quét. Dòng AM lấy từ `assets/scripts/capability/audio/audio_manager.gdc`. Tên file tính từ `assets/assets/audio/sfx/`. Cột Unity ghi tối đa hai điểm gọi hoặc mã khác dùng chung clip.

### Thiếu file (67 mã)

| Mã XAPK | File XAPK | Dòng AM | Tham chiếu APK | Unity |
|---|---|---:|---|---|
| `pk_avatar_hit` | `pk_avatar_hit.wav` | 109 | `timed_pk_sfx#12` | — |
| `pk_avatar_hit_win` | `pk_avatar_hit_win.wav` | 110 | `timed_pk_sfx#11` | — |
| `pk_clock_bell` | `pk_clock_bell.wav` | 111 | — | — |
| `pk_clock_tick` | `pk_clock_tick.wav` | 112 | `timed_pk_sfx#9` | — |
| `pk_competition` | `pk_competition.wav` | 113 | `timed_pk_sfx#9` | — |
| `pk_count` | `pk_count.wav` | 114 | `timed_pk_sfx#7` | — |
| `pk_go` | `pk_go.wav` | 115 | `timed_pk_sfx#7` | — |
| `pk_match_close` | `pk_match_close.wav` | 116 | `timed_pk_sfx#6` | — |
| `pk_match_lock` | `pk_match_lock.wav` | 117 | `timed_pk_sfx#6` | — |
| `pk_portrait_pop` | `pk_portrait_pop.wav` | 118 | `timed_pk_sfx#6` | — |
| `pk_reel_tick` | `pk_reel_tick.wav` | 119 | `timed_pk_sfx#6` | — |
| `pk_result_draw` | `pk_result_draw.wav` | 120 | `timed_pk_sfx#11` | — |
| `pk_result_lose` | `pk_result_lose.wav` | 121 | `timed_pk_sfx#12` | — |
| `pk_result_win_bed` | `pk_result_win_bed.wav` | 122 | `timed_pk_sfx#11` | — |
| `pk_reveal` | `pk_reveal.wav` | 123 | `timed_pk_sfx#7` | — |
| `pk_score` | `pk_score.wav` | 124 | `timed_pk_sfx#12` | — |
| `pk_times_up` | `pk_times_up.wav` | 125 | `timed_pk_sfx#11` | — |
| `pk_vs_impact` | `pk_vs_impact.wav` | 126 | `timed_pk_sfx#7` | — |
| `hundred_battle_jump` | `hundred_battle_jump.mp3` | 127 | `survival_event_page#15` | — |
| `hundred_battle_island_break` | `hundred_battle_island_break.mp3` | 128 | `survival_event_page#16` | — |
| `hundred_battle_reward` | `hundred_battle_reward.mp3` | 129 | `survival_event_page#17` | — |
| `rank_glory_subtier_up` | `rank_glory_subtier_up.mp3` | 161 | `rank_glory_star_badge#198` | — |
| `combo_nice_human_1` | `combo_nice_human_1.mp3` | 170 | `combo_feedback#18` | — |
| `combo_great_human_1` | `combo_great_human_1.mp3` | 171 | `combo_feedback#18` | — |
| `combo_excellent_human_1` | `combo_excellent_human_1.mp3` | 172 | `combo_feedback#19` | — |
| `combo_amazing_human_1` | `combo_amazing_human_1.mp3` | 173 | `combo_feedback#19` | — |
| `combo_incredible_human_1` | `combo_incredible_human_1.mp3` | 174 | `combo_feedback#19` | — |
| `combo_unstoppable_human_1` | `combo_unstoppable_human_1.mp3` | 175 | `combo_feedback#20` | — |
| `combo_legendary_human_1` | `combo_legendary_human_1.mp3` | 176 | `combo_feedback#20` | — |
| `combo_nice_human_2` | `combo_nice_human_2.mp3` | 177 | `combo_feedback#21` | — |
| `combo_great_human_2` | `combo_great_human_2.mp3` | 178 | `combo_feedback#21` | — |
| `combo_excellent_human_2` | `combo_excellent_human_2.mp3` | 179 | `combo_feedback#22` | — |
| `combo_amazing_human_2` | `combo_amazing_human_2.mp3` | 180 | `combo_feedback#22` | — |
| `combo_incredible_human_2` | `combo_incredible_human_2.mp3` | 181 | `combo_feedback#22` | — |
| `combo_unstoppable_human_2` | `combo_unstoppable_human_2.mp3` | 182 | `combo_feedback#23` | — |
| `combo_legendary_human_2` | `combo_legendary_human_2.mp3` | 183 | `combo_feedback#23` | — |
| `combo_solid` | `combo_solid.mp3` | 184 | `combo_feedback#24` | — |
| `combo_brilliant` | `combo_brilliant.mp3` | 185 | `combo_feedback#25` | — |
| `combo_dominating` | `combo_dominating.mp3` | 186 | `combo_feedback#25` | — |
| `combo_outstanding` | `combo_outstanding.mp3` | 187 | `combo_feedback#25` | — |
| `combo_invincible` | `combo_invincible.mp3` | 188 | `combo_feedback#25` | — |
| `last_pot_full_bloom` | `last_pot_full_bloom.mp3` | 189 | `combo_feedback#12, juice_game_page#9449` | — |
| `record_break_praise` | `record_break_praise.mp3` | 206 | `juice_game_page#12376, record_break_praise#275` | — |
| `daily_first_win_praise_v2` | `daily_first_win_praise_v2.mp3` | 207 | `daily_first_win_praise#15` | — |
| `daily_win_checkin_appear` | `daily_win_checkin_appear.mp3` | 208 | `daily_win_checkin_view#32` | — |
| `daily_win_checkin_chest_open` | `daily_win_checkin_chest_open.mp3` | 209 | `daily_win_checkin_view#33` | — |
| `big_victory` | `big_victory.mp3` | 210 | `big_victory_feedback#57, juice_game_page#12915` | — |
| `recall_medal_appear` | `recall_medal_appear.mp3` | 211 | `recall_dialog#20` | — |
| `level_complete_spirited_1` | `level_complete_spirited_1.mp3` | 213 | `juice_game_page#20663` | — |
| `level_complete_spirited_2` | `level_complete_spirited_2.mp3` | 214 | `juice_game_page#20665` | — |
| `level_complete_spirited_3` | `level_complete_spirited_3.mp3` | 215 | `juice_game_page#20667` | — |
| `finish_cart_appear_hard` | `finish_cart_appear_hard.mp3` | 226 | `juice_game_page#8444` | — |
| `yarn_roll` | `yarn_roll.mp3` | 234 | `juice_game_page#9806` | — |
| `yarn_weave` | `yarn_weave.mp3` | 235 | `juice_game_page#9936` | — |
| `yarn_finish_flash` | `yarn_finish_flash.mp3` | 236 | `juice_game_page#10782` | — |
| `pick_light_1_2` | `pick_light_1_2.wav` | 240 | `juice_game_page#19367` | — |
| `drop_light_1_2` | `drop_light_1_2.wav` | 241 | `juice_game_page#19367` | — |
| `pick_medium_3_4` | `pick_medium_3_4.wav` | 242 | `juice_game_page#19366` | — |
| `drop_medium_3_4` | `drop_medium_3_4.wav` | 243 | `juice_game_page#19366` | — |
| `pick_heavy_5_plus` | `pick_heavy_5_plus.wav` | 244 | `juice_game_page#19364` | — |
| `drop_heavy_5_plus` | `drop_heavy_5_plus.wav` | 245 | `juice_game_page#19364` | — |
| `transparent_lock_break` | `transparent_lock_break.mp3` | 258 | `wood_door_lock#113` | — |
| `frozen_pot_thaw` | `frozen_pot_thaw.mp3` | 260 | `juice_board_view#1635` | — |
| `gem_flower_reveal` | `gem_flower_reveal.mp3` | 261 | `juice_board_view#245` | — |
| `gem_lock_arrive` | `gem_lock_arrive.mp3` | 262 | `juice_board_view#246` | — |
| `mystery_material_ice_flower_reveal` | `mystery_material_ice_reveal.mp3` | 265 | `juice_board_view#1311` | — |
| `mystery_material_ice_square_reveal` | `mystery_material_ice_reveal.mp3` | 267 | `juice_board_view#1313` | — |

### Thiếu mã (2 mã)

| Mã XAPK | File XAPK | Dòng AM | Tham chiếu APK | Unity |
|---|---|---:|---|---|
| `supply_pot_refill` | `juice_move.mp3` | 263 | `juice_board_view#1634` | `Dùng chung với juice_move` |
| `mystery_material_fog_reveal` | `empty_rope_light.mp3` | 266 | `juice_board_view#1312` | `Dùng chung với empty_rope_light` |

### Chưa thấy gọi (43 mã)

| Mã XAPK | File XAPK | Dòng AM | Tham chiếu APK | Unity |
|---|---|---:|---|---|
| `timed_endless_open` | `special_level_banner_appear.mp3` | 137 | `game_start_banner#352` | — |
| `timed_endless_result` | `juice_dead.mp3` | 138 | `finish_dialog#836, juice_game_page#8480` | `Dùng chung với juice_dead` |
| `rank_promote` | `rank_level_up.mp3` | 139 | `rank_change_dialog#255, rank_first_stats_dialog#544` | — |
| `rank_demote` | `rank_level_down.mp3` | 140 | `rank_change_dialog#259` | — |
| `rank_unchanged` | `rank_level_unchange.mp3` | 141 | `rank_change_dialog#240` | — |
| `rank_over_item_1` | `rank_over_item_level_1.mp3` | 143 | `rank_list_rise_anim#23` | — |
| `rank_over_item_2` | `rank_over_item_level_2.mp3` | 144 | `rank_list_rise_anim#23` | — |
| `rank_over_item_3` | `rank_over_item_level_3.mp3` | 145 | `rank_list_rise_anim#24` | — |
| `rank_over_item_4` | `rank_over_item_level_4.mp3` | 146 | `rank_list_rise_anim#24` | — |
| `rank_over_item_5` | `rank_over_item_level_5.mp3` | 147 | `rank_list_rise_anim#25` | — |
| `rank_over_item_6` | `rank_over_item_level_6.mp3` | 148 | `rank_list_rise_anim#25` | — |
| `rank_over_item_7` | `rank_over_item_level_7.mp3` | 149 | `rank_list_rise_anim#26` | — |
| `rank_over_item_8` | `rank_over_item_level_8.mp3` | 150 | `rank_list_rise_anim#26` | — |
| `rank_over_item_9` | `rank_over_item_level_9.mp3` | 151 | `rank_list_rise_anim#27` | — |
| `rank_over_item_10` | `rank_over_item_level_10.mp3` | 152 | `rank_list_rise_anim#27` | — |
| `rank_item_expand` | `rank_item_exp1_expand.mp3` | 153 | — | — |
| `rank_item_shrink` | `rank_item_exp1_shrink.mp3` | 154 | `rank_list_rise_anim#60` | — |
| `rank_finish_rise` | `rankfinish_rise_down.ogg` | 155 | `rank_list_rise_anim#194` | — |
| `rank_rise_begin` | `rankfinish_rise_begin.ogg` | 157 | `rank_finish_podium#284, rank_list_rise_anim#59` | — |
| `rank_rise_landed` | `rank_rise_touch_target_rank.mp3` | 158 | `rank_crown_animator#120, rank_list_rise_anim#156` | — |
| `rank_podium_landed` | `rank_level_up.mp3` | 159 | `rank_finish_podium#517, rank_game_finish_page#649` | — |
| `rank_season_win` | `rank_up_animation.mp3` | 160 | `scene_manager#30, rank_session_flow#6` | — |
| `empty_rope_applaud` | `empty_rope_applaud.mp3` | 192 | `empty_col_feedback#85` | — |
| `long_link_emoji_2` | `PuzzleLinkEmoji2.mp3` | 193 | `long_link_feedback#18` | — |
| `long_link_emoji_3` | `PuzzleLinkEmoji3.mp3` | 194 | `long_link_feedback#18` | — |
| `long_link_emoji_5` | `PuzzleLinkEmoji5.mp3` | 195 | `long_link_feedback#18` | — |
| `outerloop_chapter_bg_unlock` | `outerloop_chapter_bg_unlock.mp3` | 201 | `new_scene_page#151` | — |
| `outerloop_chapter_bg_claim` | `outerloop_chapter_bg_claim.mp3` | 202 | `new_scene_page#276` | — |
| `level_complete` | `game_completed.mp3` | 212 | `juice_game_page#1290` | — |
| `special_challenge_chest_fly` | `special_challenge_chest_fly.ogg` | 217 | `clear_progress_reward_view#441, special_challenge_reward_dialog#397` | — |
| `bonus_pig_fly` | `special_challenge_chest_fly.ogg` | 218 | `bonus_pig_smash#89` | — |
| `bonus_hammer_swing` | `bonus_hammer_swing.mp3` | 220 | `bonus_pig_smash#91` | — |
| `bonus_coin_impact` | `prop_reward_arrive.mp3` | 222 | `bonus_coin_entry_fx#231, juice_board_view#13244` | `Dùng chung với prop_reward_arrive` |
| `special_challenge_banner_appear` | `special_level_banner_appear.mp3` | 223 | `special_challenge_banner#62` | — |
| `finish_cart_appear` | `finish_cart_appear.mp3` | 225 | `finish_dialog#828, reward_layer#185` | — |
| `streak_celebration` | `finish_data_streak.ogg` | 233 | `streak_celebration#139, streak_tier_banner#236` | `Dùng chung với finish_data_streak` |
| `juice_merge_set2` | `juice_merge_set2.mp3` | 239 | `juice_game_page#19354` | — |
| `juice_slam_1` | `juice_slam_1.mp3` | 246 | — | — |
| `juice_slam_2` | `juice_slam_2.mp3` | 247 | — | — |
| `juice_slam_3` | `juice_slam_3.mp3` | 248 | — | — |
| `juice_slam_4` | `juice_slam_4.mp3` | 249 | — | — |
| `juice_slam_5` | `juice_slam_5.mp3` | 250 | — | — |
| `juice_burst` | `juice_burst.mp3` | 253 | `juice_game_page#19373, juice_board_view#12000` | — |

### Có gọi (45 mã)

| Mã XAPK | File XAPK | Dòng AM | Tham chiếu APK | Unity |
|---|---|---:|---|---|
| `tower_touch_reward` | `tower_touch_reward.mp3` | 130 | `survival_event_page#594, bloom_tower#277` | `ModernTowerView.cs:1259` |
| `tower_top` | `tower_top.mp3` | 131 | `bloom_tower_complete_dialog#92, tower_pass_track#465` | `ModernTowerView.cs:1505` |
| `tower_fail` | `tower_fail.mp3` | 132 | `survival_event_page#598, bloom_tower#278` | `ModernTowerView.cs:1296` |
| `first_link_perfect_match` | `first_link_perfect_match.wav` | 133 | `first_link_feedback_player#15` | `ModernBoardView.cs:1198` |
| `first_link_nice_link` | `first_link_nice_link.wav` | 134 | `first_link_feedback_player#16` | `ModernBoardView.cs:1198` |
| `first_link_smart_move` | `first_link_smart_move.wav` | 135 | `first_link_feedback_player#17` | `ModernBoardView.cs:1198` |
| `first_link_full_bloom` | `first_link_full_bloom.wav` | 136 | `first_link_feedback_player#18` | `ModernBoardView.cs:1198, ModernBoardView.cs:2718` |
| `rank_collect` | `rank_collect.mp3` | 142 | `rank_list_collect_anim#25, rank_change_dialog#379` | `ModernBoardView.cs:2819` |
| `iq_genius_feedback` | `iq_genius_feedback.ogg` | 156 | `iq_genius_feedback#57, iq_genius_sunflower_effect#180` | `GodotIqGeniusOverlay.cs:194` |
| `rank_like_vote` | `rank_like_vote.mp3` | 162 | `rank_finish_item_view#190` | `ModernRankView.cs:484` |
| `combo_nice` | `combo_nice.mp3` | 163 | `combo_feedback#16` | `AudioService.cs:446` |
| `combo_great` | `combo_great.mp3` | 164 | `combo_feedback#16` | `AudioService.cs:447` |
| `combo_excellent` | `combo_excellent.mp3` | 165 | `combo_feedback#16` | `AudioService.cs:448` |
| `combo_amazing` | `combo_amazing.mp3` | 166 | `combo_feedback#17` | `AudioService.cs:449` |
| `combo_incredible` | `combo_incredible.mp3` | 167 | `combo_feedback#17` | `AudioService.cs:450` |
| `combo_unstoppable` | `combo_unstoppable.mp3` | 168 | `combo_feedback#17` | `AudioService.cs:451` |
| `combo_legendary` | `combo_legendary.mp3` | 169 | `combo_feedback#17` | `AudioService.cs:452` |
| `smart_move` | `smart_move.mp3` | 190 | `juice_game_page#1817, first_link_feedback_state#11` | `ModernBoardView.cs:1221` |
| `empty_rope_light` | `empty_rope_light.mp3` | 191 | `empty_col_feedback#61` | `ModernBoardView.cs:1255` |
| `long_link_horn` | `long_link_horn.mp3` | 196 | — | `ModernBoardView.cs:1211` |
| `long_link_rainbow` | `long_link_rainbow.mp3` | 197 | — | `ModernBoardView.cs:1211` |
| `long_link_seed` | `long_link_seed.mp3` | 198 | — | `ModernBoardView.cs:1211` |
| `outerloop_pieces_unlock` | `outerloop_pieces_unlock.mp3` | 200 | `classic_puzzle_board#110, hex_board#118` | `GodotVfxLibrary.cs:761` |
| `button_click` | `btn_click_2.mp3` | 204 | `rank_finish_item_view#190, recall_dialog#22` | `ModernHudView.Tutorial.cs:239, UiMotion.cs:338` |
| `move_rejected` | `merge_reject.mp3` | 205 | `juice_game_page#2274, juice_board_view#526` | `GameScreen.ModernBridge.cs:679, GameScreen.ModernBridge.cs:890` |
| `special_challenge_chest_open` | `special_challenge_chest_open.mp3` | 216 | `clear_progress_reward_view#523, rank_first_stats_dialog#709` | `ModernFinishView.cs:951, ModernFinishView.Streak.cs:81` |
| `bonus_pig_shatter` | `bonus_pig_shatter.mp3` | 219 | `bonus_pig_smash#90` | `ShopManager.cs:349` |
| `prop_reward_arrive` | `prop_reward_arrive.mp3` | 221 | `rank_change_dialog#595, rank_first_stats_dialog#1184` | `GameScreen.ModernBridge.cs:900, GameScreen.ModernBridge.cs:976` |
| `coin_fly` | `coin_fly.mp3` | 224 | `daily_win_checkin_view#34, finish_ad_reward_motion#192` | `ModernCoinFlights.cs:70, GodotFinishAdButton.cs:135` |
| `finish_cart_exit` | `finish_cart_exit.mp3` | 227 | `reward_layer#967` | `ModernFinishView.cs:992` |
| `finish_reward` | `finish_reward.mp3` | 228 | `finish_dialog#728, recall_dialog#21` | `ModernFinishView.cs:649` |
| `finish_ad_reward_btn` | `finish_ad_reward_btn_edited.mp3` | 229 | `finish_ad_button#216` | `GodotFinishAdButton.cs:357` |
| `finish_data_time` | `finish_data_time.ogg` | 230 | `game_data_layer#366` | `ModernFinishView.cs:803` |
| `finish_data_steps` | `finish_data_steps.ogg` | 231 | `game_data_layer#367` | `ModernFinishView.cs:803` |
| `finish_data_streak` | `finish_data_streak.ogg` | 232 | `game_data_layer#368` | `ModernFinishView.cs:803` |
| `juice_pick` | `juice_pick.mp3` | 237 | `juice_game_page#10177, juice_board_view#6321` | `GameScreen.ModernBridge.cs:1036, GameScreen.ModernBridge.cs:1075` |
| `juice_move` | `juice_move.mp3` | 238 | `juice_game_page#9826, juice_board_view#7489` | `ModernBoardView.cs:1190` |
| `juice_whoosh` | `juice_whoosh.mp3` | 251 | `juice_game_page#3069, juice_board_view#14019` | `ModernBoardView.cs:596` |
| `start_petals` | `start_petals.mp3` | 252 | `juice_game_page#21358` | `GodotVfxLibrary.cs:264` |
| `juice_quota` | `juice_quota.mp3` | 254 | `juice_game_page#10025` | `ModernBoardView.cs:2725` |
| `juice_dead` | `juice_dead.mp3` | 255 | `juice_board_view#14944` | `ModernHudView.cs:505` |
| `wood_unlock` | `wood_unlock.mp3` | 256 | `wood_door_lock#916` | `GameScreen.ModernBridge.cs:1129, GodotWoodDoorLock.cs:437` |
| `wood_break` | `wood_break.mp3` | 257 | `wood_door_lock#1308` | `GodotVfxLibrary.cs:717, GodotWoodDoorLock.cs:496` |
| `ice_shatter` | `ice_shatter.mp3` | 259 | `juice_ice_shatter_fx#426` | `ModernBoardView.cs:1307, GodotVfxLibrary.cs:628` |
| `mystery_material_reveal` | `ice_shatter.mp3` | 264 | `juice_board_view#1310` | `GodotVfxLibrary.cs:518` |

## 24 bản phối balanced

XAPK có 26 mã chọn giữa bản gốc và 24 bản phối. Không thấy bộ thư mục hoặc logic chọn bản phối tương ứng trong Unity. Các tệp này được tách riêng để tránh đếm lặp âm gốc.

| Tệp trong sfx/balanced | Mã dùng bản phối |
|---|---|
| `button_click.ogg` | `button_click`, `juice_pick` |
| `coin_fly.ogg` | `coin_fly` |
| `combo_amazing.ogg` | `combo_amazing` |
| `combo_excellent.ogg` | `combo_excellent` |
| `combo_great.ogg` | `combo_great` |
| `combo_incredible.ogg` | `combo_incredible` |
| `combo_legendary.ogg` | `combo_legendary` |
| `combo_nice.ogg` | `combo_nice` |
| `combo_unstoppable.ogg` | `combo_unstoppable` |
| `empty_rope_applaud.ogg` | `empty_rope_applaud` |
| `empty_rope_light.ogg` | `empty_rope_light` |
| `finish_cart_appear.ogg` | `finish_cart_appear` |
| `finish_cart_exit.ogg` | `finish_cart_exit` |
| `finish_data_steps.ogg` | `finish_data_steps` |
| `finish_data_streak.ogg` | `finish_data_streak`, `streak_celebration` |
| `finish_data_time.ogg` | `finish_data_time` |
| `iq_genius_feedback.ogg` | `iq_genius_feedback` |
| `juice_burst.wav` | `juice_burst` |
| `juice_dead.wav` | `juice_dead` |
| `juice_move.ogg` | `juice_move` |
| `juice_quota.wav` | `juice_quota` |
| `juice_whoosh.ogg` | `juice_whoosh` |
| `level_complete.ogg` | `level_complete` |
| `move_rejected.ogg` | `move_rejected` |

## Sáu file khác và nhạc nền

Sáu file ngoài bảng SFX chính đều có tên tương ứng trong Unity. `button.mp3`, `check_confirm.ogg`, `hero_reveal.ogg`, `reward_reveal.mp3`, `sfx/finish_ad_reward_btn.mp3`, `sfx/flower_rope_streak.mp3`. Mã `finish_ad_reward_btn` thực tế ánh xạ sang bản `finish_ad_reward_btn_edited` ở cả hai bên.

Không thấy tệp BGM riêng trong XAPK này. Bảng `MUSIC_STREAMS` không có bài được khai báo. Unity gọi danh sách `bgm1`, `bgm2`, `bgm3` ở `GameScreen.ModernBridge.cs:259`. Không suy ra trạng thái nhạc tải từ xa.

## Phạm vi kiểm tra

- Đã duyệt các APK con, đường dẫn import, bảng mã Godot, tham chiếu script, tệp âm thanh và GUID trong Assets, quy tắc `AudioService` và nơi gọi `PlaySfx` trong mã nguồn. Đã tính các mảng phát động cho combo, First Link, Long Link và thẻ kết quả.
- Không tính `FxShowcaseController` hoặc luồng IMGUI cũ là bằng chứng phát trong Modern. Có chỗ gọi trong mã chưa bảo đảm người chơi sẽ nghe. Các bộ lọc, điều kiện giao diện, giới hạn số âm đồng thời và thiết lập A/B có thể thay đổi kết quả.
- Chưa chạy hai game để thu và nghe đối chiếu, chưa xác định nhóm A/B thực tế. Không sửa code, audio hoặc cấu hình game.
