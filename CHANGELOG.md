# Changelog

## [1.1.0] - 2026-12-08
### Added
- **Unified Campaign (`UnifiedCampaign.json`)**: 200 levels (20 Chapters × 10 levels) following the APK linear progression:
  - Levels `1–25` from `PilotMainLevelBankDnaV2` (Tutorial, Mystery `?`, and 9 Locked Rope levels `8, 9, 13, 14, 16, 19, 21, 22, 23`).
  - Levels `26–200` interleaving `ApkFrozenLevels` (Ice `f` every 5th level), `ApkSpecialChallengeLevels` (every 10th level), `MainExpansion` (APK Fallback), and `GeneratedChapters`.
- **APK Visual & Audio Integration (`Assets/Resources/ApkAssets/`)**:
  - 10 flower sprites (`flower_*`), 10 clay pots (`pot_*`) + white park pot (`pot_park`), 3-part colored ropes (`rope_*_top/mid/bottom`), Mystery (`gp_flower_question`), Ice (`frozen_ice_cube`), and wooden shutter locks (`wood_door/*`).
  - Home screen hexagon scene puzzle (`home_hex_hex_frame`, `home_hex_hex_mask`, `home_hex_hex_grid_shadow`), `splash_logo`, 9-slice pill buttons, Settings dialog (`common_dialog_bg`), and 12-avatar Profile picker.
  - Real APK audio (`bgm1.mp3`, `button.mp3`, `reward_reveal.mp3`).
- **Spine-Unity 4.2 Runtime**: Converted 48 `.atlas` → `.atlas.txt` and 44 `.skel` → `.skel.bytes` in `Assets/assets/spine/` and registered Spine-Unity 4.2 packages.
- **Dead-Loop Detection (`VerifiedBoard.IsClosedDeadLoop`)**: Matches APK `JuiceDeathProbe` `LOOP` check to detect unwinnable back-and-forth cycles and enable `Add rope` / `Undo` / `Restart`.
- **QA & Build Tools (`Assets/Editor/ApkIntegrationVerify.cs`)**:
  - `Tools -> Sort Streak -> Reset Progress`
  - `Tools -> Sort Streak -> Build Test APK`
  - Level jump input (`Go`) in Chapters picker.

### Fixed
- Fixed 9-slice pill hairline seams (`DrawNineSlicePill` overlap + `Clamp`).
- Fixed Board background showing Home garden when launching from `UnifiedCampaign`.
- Fixed `DrawVerifiedFlower` for color IDs `4..9` to use APK flower sprites.
- Fixed rope capacity scaling and seamless mid-to-bottom rope rendering.
