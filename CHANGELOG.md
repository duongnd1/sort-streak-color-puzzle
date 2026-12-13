# Changelog

## [1.2.0] - 2026-12-14
### Added
- **Fruit Streak · Sweet Picnic Theme (`Assets/Resources/FruitSwipeArt/`)**:
  - 287+ custom transparent PNG sprites locked to native pixel dimensions (`npotScale: None`, `mipmapEnabled: false`, `alphaIsTransparency: true`) via `FruitSwipeTexturePostprocessor`.
  - 10 glossy 3D Fruits, 10 Empty Picnic Baskets + 10 Full Overflowing Baskets, 11 Swallowtail Satin Ribbons (`Skin 0`), 11 Twisted Candy Cords (`Skin 1`), Cream Minimal (`Skin 2`), 3D 5-petal capacity knots, and Event Gift Box progression (`rank_collectible`: open/closed gift boxes, 5 sweets, royal red-gold ribbon).
  - Expressive mascots (Hot-Air Balloon, Shelf Peeking Bunny, Blonde Girl & Bunny Victory Picnic Cart), IQ Genius Gauge, 3D Combo Praise Banners (`Nice!` → `Unstoppable!`), and Confetti VFX (`VfxSystem.cs`).
  - Static `FruitSwipeBold.ttf` (`Montserrat-ExtraBold`) with full English & Vietnamese (`VI`) bilingual support (`UiText.cs`).
- **Redesigned Home Screen (Puzzle-First Layout)**:
  - Unified 3D sticker Logo (`game_logo.png`), Top Bar (`90% W`: Avatar, Coin wood-gold pill, Settings button, symmetrical Chapters button), and 3-layer glossy golden Gift `4/6` progress bar (`home_gift_pill`, `home_gift_fill`, `home_gift_box_front`).
  - Hero `World 1` + `5×5` beveled 3D Puzzle Card (`home_puzzle_card_full` + pixel-exact 25-hole rounded overlay `home_puzzle_card_overlay`) with 6 clean scenic Saga World paintings (`saga_world_0..5`) and attached `6/25` pill.
  - Coral-orange primary `Play!` CTA (`78% W`, `87–94% H`) and bottom-anchored `bg_home_meadow_hills.png` for wide/landscape aspect ratios.
- **60/120 FPS & Silky Spring Physics (`RopeSpringSystem.cs`)**:
  - Continuous locked `AdaptiveFrameRate` (`60`/`120 FPS` toggleable in Settings without dropping to `30 FPS` when idle).
  - Zero-allocation 10-segment damped harmonic ribbon spring physics (`1.85 Hz`, damping `0.38`) with smooth entrance wave, drag pull, drop bounce, reject shake, and Android JNI haptics (`HapticFeedback`).
- **Seamless `GL.QUADS` Ribbon Mesh (`GameScreen.Verified.cs`)**:
  - Continuous shared-vertex sheared quad-strip rendering from peg hook (`ribbon_top`) through satin strip (`ribbon_mid`) to swallowtail V-tip (`ribbon_bottom`), eliminating all stair-step discontinuities during pulls and sways.

### Fixed
- **ARM64 Build & Multi-Aspect-Ratio Responsiveness (`ScreenLayout.cs`)**:
  - Enforced `IL2CPP` + `ARM64` in `BuildTestApk` and verified zero-overlap layout across `21:9`, `20:9`, `19.5:9 + Banner`, `16:9`, `3:2 Foldable`, `4:3 iPad`, `16:10`, and `16:9 Landscape`.
- **1:1 Basket & Gift Box Proportions (`FitBottomAnchoredAspect`)**:
  - Locked all shelf baskets, open event gift boxes, and quota mini-baskets to exact native aspect ratios sized proportionally to fruit diameter, with clean vertical clearance below the `0/N` Quota Shelf.
- **UI Hover/Touch Text Stability**:
  - Fixed stuck `InputStateIsPressed` state when releasing outside GameView (`InputPressOrigin` tracking + `0.5px` coordinate snapping + zero `GUIStyle` padding) so labels never shift or jitter on mouse move or touch drag.
- **Level 3 Move Legality & Dead-Loop Checks**:
  - Preserved 100% of verified core rules (`VerifiedBoard`) across all 200 campaign levels.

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
