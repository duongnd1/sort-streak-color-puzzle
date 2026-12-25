# Changelog

## [1.5.1] - 2026-12-25
### Added & Changed
- **Shop & Settings UI Polish** ([ModernShopView.cs](Assets/Scripts/Modern/ModernShopView.cs), [ModernPopupsView.cs](Assets/Scripts/Modern/ModernPopupsView.cs)):
  - Removed the bottom wooden footer bar (`SHOP` dock / `Restore Purchases` / simulated IAP note) from Shop so scrollable shelves extend edge-to-edge with dynamic bottom safe-area & banner padding (`UiViewportMetrics.ComputeBottomDockPad + 28f`).
  - Expanded card heights and vertical spacing on `Remove Ads` (`252`), `No Ads + Bundle` (`264`), `Starter Pack` (`252`), and `Piggy Bank` (`296`) so titles, descriptions, progress bar, and buttons sit cleanly separated.
  - Removed `Restore purchases` from the Settings popup and compacted the standard Settings modal height (`1080 -> 920`) for balanced `Language` + `OK` layout.
- **Gameplay, Finish & Rewarded Ads 1:1 Godot Parity** ([ModernBoardView.cs](Assets/Scripts/Modern/ModernBoardView.cs), [ModernFinishView.cs](Assets/Scripts/Modern/ModernFinishView.cs), [ModernPopupsView.cs](Assets/Scripts/Modern/ModernPopupsView.cs), [GameScreen.ModernBridge.cs](Assets/Scripts/GameScreen.ModernBridge.cs), [GameScreen.Verified.cs](Assets/Scripts/GameScreen.Verified.cs), [GodotAdManager.cs](Assets/Scripts/Ads/GodotAdManager.cs), [GodotAdManager.Mobile.cs](Assets/Scripts/Ads/GodotAdManager.Mobile.cs), [GodotAdManager.Preview.cs](Assets/Scripts/Ads/GodotAdManager.Preview.cs), [AdsRemoteConfig.cs](Assets/Scripts/Ads/AdsRemoteConfig.cs), [AdsConfig.asset](Assets/Resources/Ads/AdsConfig.asset)):
  - Scaled all in-game combo & praise callout wordmarks (`Nice!`, `Great!`, `Excellent!`, `Amazing!`, `Incredible!`, `Unstoppable!`, `Legendary!`, `Smart Move!`, `Full Basket!`, etc.) up by **+50% (×1.5)**.
  - Removed the legacy purple `RankChip` badge floating over `PERFECT!` on Finish to match Godot 1:1 (Rank collectibles are handled exclusively by the pre-Finish sliding `RankCollectBar` sequence).
  - Decoupled **Remove Ads (`No Ads`)** from opt-in **Rewarded Ads** so owning No Ads only suppresses forced ads (Banner, Interstitial, App Open, Native) while keeping Rewarded Ads available across Finish, Shop, Boosters, Special Challenge, and Keep Streak.
  - Set `finish_ad_only_hard_or_endless = true` (`1`) in `AdsRemoteConfig` & `AdsConfig.asset` to match Godot's Hard/Super Hard Finish Ad Reward rule.
  - Added the **Keep Streak (`keep_streak`)** Rewarded Ad option to the Restart popup whenever `WinStreak > 0`, letting players watch a Rewarded Ad to restart while preserving Win Streak, Rank streak multiplier, and Bloom Tower streak.
- **Unity 6.3 (`6000.3.30f1`) Zero-Warning API Modernization** (17 runtime & editor scripts):
  - Resolved all 32 `CS0618` deprecation warnings: migrated `TMP_Text.enableWordWrapping` → `textWrappingMode`, `Object.FindObjectOfType<T>()` → `FindFirstObjectByType<T>()`, `PlayerSettings` Android scripting/icon APIs → `NamedBuildTarget.Android` (`Adaptive` icons), and minimum Android API → `AndroidApiLevel25`.

## [1.5.0] - 2026-12-24
### Added & Changed
- **Full-Screen Market-Stall Shop & Piggy Bank System (Phase 1)** ([ShopCatalog.json](Assets/Resources/Shop/ShopCatalog.json), [ShopCatalog.cs](Assets/Scripts/Shop/ShopCatalog.cs), [IShopBillingProvider.cs](Assets/Scripts/Shop/IShopBillingProvider.cs), [ShopManager.cs](Assets/Scripts/Shop/ShopManager.cs), [ModernShopView.cs](Assets/Scripts/Modern/ModernShopView.cs), `Assets/Resources/FruitSwipeArt/Sprites/UI/Shop/`):
  - **Custom Market-Stall Art Pack (18 sprites)**: Red-and-cream scalloped fruit-stand awning header, warm striped market wall, dark-wood framed cream cards, cozy plank wood floor dock, AI-generated 6 progressive apple-embossed golden coin stacks (`shop_coins_1..6`), glossy `NO AD` sign, orchard Shop Stall icon (`shop_stall_icon`), and purple/coral starburst seals, auto-configured for ASTC 4x4 in [GameArtTexturePostprocessor.cs](Assets/Editor/GameArtTexturePostprocessor.cs).
  - **True Edge-to-Edge Full-Screen Shop**: Spans all 4 screen edges cleanly with SafeArea notch & gesture-bar adaptation.
  - **Complete 4-Section Catalog**:
    - *Special*: **Remove Ads** (`$2.99` / `75.000đ`: permanent No Forced Ads + `500 Coins`), **No Ads + Bundle** (`$4.99` / `125.000đ`: permanent No Forced Ads + `1,500 Coins + 3U/3H/1R`), **Starter Pack** (`$1.99` / `49.000đ`, `-75%`, 1-time), **Piggy Bank** (`$2.99` / `75.000đ`, saves `+100 Coins` per win via [GameScreen.CampaignSave.cs](Assets/Scripts/GameScreen.CampaignSave.cs), unlocks at `1,500` up to `3,000 Coins`), **Orchard Pack** (`$4.99`), and **Mega Harvest Chest** (`$9.99`).
    - *Coins & Daily Rewards (3-Column Grid)*: Daily Free `+100 Coins` gift, Ad Coin Bag (`+250 Coins`, 3/day), Ad Helper Box (`+1 Undo/Hint`, 2/day), and 6 Coin Packs (`1,000`–`75,000 Coins`, `$0.99`–`$49.99`).
    - *Booster Coin Shop*: Discounted coin packs (`3x Undo 1,000`, `3x Hint 1,000`, `1x Rope 1,100`, `3x Rope 3,000`, `Helper Combo 2,200`).
  - **Billing Architecture**: Clean `IShopBillingProvider` with `MockShopBillingProvider` active for instant testing and `UnityIapBillingProvider` (`#if SORTSTREAK_UNITY_IAP`) ready for Google Play Billing.
- **New Game Logo, Loading Screen & Blue-Cream Settings UI Kit** ([game_logo.png](Assets/Resources/FruitSwipeArt/Sprites/UI/game_logo.png), [ModernLoadingView.cs](Assets/Scripts/Modern/ModernLoadingView.cs), [ModernPopupsView.cs](Assets/Scripts/Modern/ModernPopupsView.cs), `Assets/Resources/FruitSwipeArt/Sprites/UI/Kit/`):
  - Replaced `game_logo.png` with the new glossy white-and-yellow `Fruit Streak` strawberry logo (`1024x663`) and enlarged the Loading screen logo (`78%` canvas width) with CanvasScaler resize tracking.
  - Rebuilt [loading_bar_track.png](Assets/Resources/FruitSwipeArt/Sprites/UI/Loading/loading_bar_track.png) and [loading_bar_fill.png](Assets/Resources/FruitSwipeArt/Sprites/UI/Loading/loading_bar_fill.png) with gently-rounded rectangular corners and flush `4px` inner fit.
  - Redesigned the **Settings** popup in a crisp blue-framed warm-cream style with sky-blue header plaque, warm-brown Music/Sound/Vibration icons + compact ON/OFF switches, and unified 3D gently-rounded rectangular buttons (`ui_btn_blue/orange/green/purple/red/gray`) across Settings, Popups, and Shop.
  - Temporarily hid the `Colorful Pictures` (`StoryAlbum`) popup on Home tap and kept Home/HUD Coin Pills clean (no `+` square badge) while remaining clickable to open Shop.
- **Security Hardening** ([SecureSaveGuard.cs](Assets/Scripts/Security/SecureSaveGuard.cs)):
  - Upgraded HMAC-SHA256 seal (`FS1` -> `FS2` seamless migration) to protect `NoAds`, `StarterBought`, and `PiggyCoins` alongside coins, boosters, and win streak.

## [1.4.5] - 2026-12-24
### Changed
- **Original Fruit Streak Rope-Completion Celebration Assets (Atlas-Region Skinning, 100% Spine Timing & 120 FPS Preserved)**:
  - **Combo & Praise Wordmarks** ([Combo_title03.png](Assets/GameArt/Spine/combo/Combo_title03.png), [Combo_confetti5.png](Assets/GameArt/Spine/combo_fullscreen/Combo_confetti5.png), [effect_combo_flower_clear.png](Assets/GameArt/Spine/effect_combo_flower_clear/effect_combo_flower_clear.png), [effect_smart_move.png](Assets/GameArt/Spine/effect_smart_move/effect_smart_move.png)): Redesigned all 11 celebratory wordmarks (`Nice!`, `Great!`, `Excellent!`, `Amazing!`, `Incredible!`, `Unstoppable!`, `Legendary!`, `Nice Link`, `Full Basket!` replacing `Full Bloom`, `Smart Move!`, `Perfect Match`) in a glossy 3D orchard-fruit candy style with warm cream-and-caramel sticker borders, refreshed glow/shadow layers, festive ribbons, and picnic confetti.
  - **Zero Flower Motifs Remaining in Rope Clear FX**: Replaced all 5-petal flower icons across `Combo_title03`, `Combo_confetti5`, and `effect_combo_flower_clear` with juicy Fruit Streak orchard charms (strawberry, blueberry, orange, grape, pear, banana, orchard leaf, 3D gold star, 4-pt sparkle), and replaced all three 3×3 burst particle sheets ([petal_mint_atlas.png](Assets/GameArt/Effects/petal_mint_atlas.png), [petal_gold_atlas.png](Assets/GameArt/Effects/petal_gold_atlas.png), [petal_pink_lilac_atlas.png](Assets/GameArt/Effects/petal_pink_lilac_atlas.png)) with AI-generated 3D fluttering orchard leaves.
  - **Empty Rope & Long Link Mascot/Props** ([empty_col_feedback.png](Assets/GameArt/Spine/empty_col_feedback/empty_col_feedback.png), [Horn_Flag.png](Assets/GameArt/Spine/long_link_horn_flag/Horn_Flag.png), [Rainbow.png](Assets/GameArt/Spine/long_link_rainbow/Rainbow.png), [Seed.png](Assets/GameArt/Spine/long_link_seed/Seed.png)): Replaced the empty-rope face & hat with an AI-generated juicy citrus sphere and striped picnic cone hat (`pma:true`, IoU-matched 19° orientation) plus warm peach-cream emerald-cuff gloves; refreshed the Long Link pennant flag (emerald-teal silk + gold trim), pastel rainbow + sunlit cream clouds, and apricot seed + AI twin-leaf sprout.

## [1.4.4] - 2026-12-23
### Added
- **Per-Fruit Completed Baskets in QuotaTray** ([ModernBoardState.cs](Assets/Scripts/Modern/ModernBoardState.cs), [GameScreen.ModernBridge.cs](Assets/Scripts/GameScreen.ModernBridge.cs), [ModernHudView.cs](Assets/Scripts/Modern/ModernHudView.cs)):
  - Displays the actual color-specific full fruit basket (`basket_full_*` / Sun / Rank gift) for each completed basket in the top `QuotaTray`, accurately syncing across cascades and Undo.
- **QA Test Build Mode (`SORTSTREAK_QA_TEST`)** ([ModernQaOverlay.cs](Assets/Scripts/Modern/ModernQaOverlay.cs), [ModernHomeView.cs](Assets/Scripts/Modern/ModernHomeView.cs), [ModernHudView.cs](Assets/Scripts/Modern/ModernHudView.cs), [ModernShellController.cs](Assets/Scripts/Modern/ModernShellController.cs), [VerifiedBoard.cs](Assets/Scripts/VerifiedBoard.cs), [AndroidApkBuilder.cs](Assets/Editor/AndroidApkBuilder.cs)):
  - Added Editor & Test-APK-only **Level Picker** (`QA: CHON LV` / `LV`, levels `1–999` + 10 milestone shortcuts + sync/keep-save toggle) and 1-tap **`WIN`** auto-win button wired through the real win/Finish/Rank/Tower pipeline.
  - Added dedicated `SortStreak/Build/Build Android TEST APK (Level Picker + Auto Win)` outputting `Builds/FruitStreak_v1.4.0_TEST.apk` while keeping Production Release builds (`Builds/FruitStreak_v1.4.0_Latest.apk`) 100% free of QA symbols.

## [1.4.3] - 2026-12-23
### Performance, Size Optimization & Security
- **Android ASTC Compression & Asset Pruning (~54% Smaller APK, ~80% Lower GPU VRAM)**:
  - Added [AndroidTextureOptimizer.cs](Assets/Editor/AndroidTextureOptimizer.cs) and updated [GameArtTexturePostprocessor.cs](Assets/Editor/GameArtTexturePostprocessor.cs) to apply Android hardware ASTC overrides (`ASTC 4x4` for crisp UI/fruits/baskets/icons/9-slice, `ASTC 6x6` for backgrounds/Spine/VFX), disable 2D mipmaps, cap oversized small-display icons, and turn off `includeInBuild` on 4 redundant unreferenced `SpriteAtlasV2` files (`74.1 MB`).
  - Pruned 17 provably-dead Spine folders and unreferenced bulky duplicate textures from [PolishRegistryBuilder.cs](Assets/Editor/PolishRegistryBuilder.cs) while retaining 100% active Spine/Sprites/Audio/Shaders (`verify_all_fx_parity.py`: 0 errors, 0 warnings).
  - Reduced final Android APK from **269.09 MB → 124.71 MB** (`-144.38 MB`), uncompressed GPU Texture footprint from **929.4 MB → ~188 MB**, and `classes.dex` from **3.73 MB → 1.20 MB**.
- **Release Security Hardening**:
  - Added hardened [AndroidManifest.xml](Assets/Plugins/Android/AndroidManifest.xml) (`allowBackup="false"`, `usesCleartextTraffic="false"`, `screenOrientation="portrait"`, `resizeableActivity="false"`).
  - Added [SecureSaveGuard.cs](Assets/Scripts/Security/SecureSaveGuard.cs) with HMAC-SHA256 integrity sealing on `RewardCoins`, `Hint`, `Undo`, `Ribbon`, and `WinStreak` (seamless first-launch migration for existing saves), monotonic UTC clock protection against rollback exploits on Daily Check-In, and automatic `Debug.unityLogger` suppression in non-development Release builds.
  - Enabled Android **R8 Release Minify** ([ProjectSettings.asset](ProjectSettings/ProjectSettings.asset), [AndroidApkBuilder.cs](Assets/Editor/AndroidApkBuilder.cs)) with [proguard-user.txt](Assets/Plugins/Android/proguard-user.txt) and [link.xml](Assets/link.xml) preserving Firebase, Spine, TMP, and AdMob reflection targets.
- **Runtime 120Hz & Memory Polish**:
  - Enhanced `AdaptiveFrameRate` in [RopeSpringSystem.cs](Assets/Scripts/RopeSpringSystem.cs) to scan `Screen.resolutions` for maximum hardware refresh rate so Android 90Hz/120Hz devices consistently lock to 90/120 FPS.
  - Added periodic `Resources.UnloadUnusedAssets()` cleanup every 3 Home returns in [GameScreen.ModernBridge.cs](Assets/Scripts/GameScreen.ModernBridge.cs).

## [1.4.2] - 2026-12-23
### Added & Changed
- **Strict Portrait Orientation Lock** ([ProjectSettings.asset](ProjectSettings/ProjectSettings.asset), [AndroidApkBuilder.cs](Assets/Editor/AndroidApkBuilder.cs), [GameScreen.Pages.cs](Assets/Scripts/GameScreen.Pages.cs), [GameScreen.Motion.cs](Assets/Scripts/GameScreen.Motion.cs)):
  - Locked `defaultScreenOrientation` to `Portrait` (`0`), disabled landscape/upside-down autorotation in build settings, and enforced `ScreenOrientation.Portrait` at startup and on `OnApplicationFocus(true)` after video ads.
- **Calm Low-Detail Home Background** ([common_homepage_bg.png](Assets/Resources/FruitSwipeArt/Sprites/UI/FruitHome/common_homepage_bg.png), [bg_home_sky_meadow.png](Assets/Resources/FruitSwipeArt/Sprites/UI/bg_home_sky_meadow.png)):
  - Replaced the dense farm/windmill Home artwork with a serene hand-painted pastel sky, soft clouds, and distant sunlit meadow so the logo, hexagon puzzle, and Play button stand out cleanly.
- **Gameplay Board & HUD Polish** ([ModernBoardView.cs](Assets/Scripts/Modern/ModernBoardView.cs), [ModernHudView.cs](Assets/Scripts/Modern/ModernHudView.cs), [play_basket_peg.png](Assets/Resources/FruitSwipeArt/Sprites/UI/PlayHud/play_basket_peg.png)):
  - Added a 3D glossy brass round-head nail + J-hook (`play_basket_peg.png`) nailed to the horizontal wooden rail and gripping each basket handle apex, plus increased the wooden rail thickness by ~45%.
  - Reduced satin ribbon width by 30% (`30px -> 21px`) with matched top/bottom caps and sway geometry.
  - Balanced 4-column (Level 1) board proportions (`pitchWorld <= 1.22`, `potTargetWorld <= 1.02`, `slotStepWorld <= 0.95`, `_flowerTargetWorld <= 0.90`) to match 5–6 column levels.
  - Hid the redundant in-game Settings button on the gameplay HUD (Settings remains accessible on Home).

## [1.4.1] - 2026-12-22
### Added & Changed
- **100% Clean-Room Original Audio Suite (Zero Copyright Risk)** (`Assets/GameArt/Audio/`, `Assets/Resources/Rank/`, [PolishRegistryBuilder.cs](Assets/Editor/PolishRegistryBuilder.cs)):
  - Replaced all 112 game audio files (3 original seamless-loop stereo Fruit Picnic BGMs: *Sunny Orchard Morning*, *Sweet Picnic Breeze*, *Golden Berry Sunset* + 109 original SFX covering gameplay, 8-step pentatonic combo scale, wood/ice obstacles, Finish slot-reel/cart/fanfare, 10-step Rank ladder, Bloom Tower, Check-in, and Album) and synced 7 clean Rank SFX to `Assets/Resources/Rank/`.
  - Removed legacy `Assets/Resources/ApkAssets/Audio/` (~3.5 MB) and its fallback path in [GameScreen.Pages.cs](Assets/Scripts/GameScreen.Pages.cs); automated mobile Vorbis `AudioImporter` optimization (`Streaming` Q=0.60 for BGMs, `DecompressOnLoad` Q=0.70 for SFX).
  - Verified 0 MD5 collisions against `Assets/assets/audio/`, 0 legacy XMP/ID3 metadata, and 106/106 `AudioService` stem coverage.
- **Official App Branding** ([ProjectSettings.asset](ProjectSettings/ProjectSettings.asset), [AndroidApkBuilder.cs](Assets/Editor/AndroidApkBuilder.cs)):
  - Updated `productName` to **`Fruit Streak`**, `companyName` to **`CHP Games`**, and APK output name to `Builds/FruitStreak_v1.4.0_Latest.apk`.
- **Unified PlayHud Booster Icons** ([GodotFinishAdButton.cs](Assets/Scripts/Polish/GodotFinishAdButton.cs), [ModernFinishView.cs](Assets/Scripts/Modern/ModernFinishView.cs), [ModernPopupsView.cs](Assets/Scripts/Modern/ModernPopupsView.cs)):
  - Replaced legacy Hint, Undo, and +Rope icons in the Finish Ad slot-reel, Finish 9/9 gift tooltip, and Daily Check-In popup with the official gameplay sprites (`play_btn_hint`, `play_btn_undo`, `play_btn_rope`) alongside `game_coin_icon`.

## [1.4.0] - 2026-12-22
### Added
- **Bloom Tower (Leo Tháp Quả)** ([BloomTowerCore.cs](Assets/Scripts/Tower/BloomTowerCore.cs), [ModernTowerView.cs](Assets/Scripts/Modern/ModernTowerView.cs)):
  - Full 1:1 Godot port with 10 reward tiers (threshold 60), 3-day local calendar cycle with clock-rollback immunity, Spine chest idle/open animations, mascot climbing motion, milestone reward popups (custom Hint/Undo/Rope icons), and streak-reset flow.
  - Strictly gated behind Godot unlock rules: unlocks after clearing Level 10 (from Level 11 onward).
- **1:1 Godot Finish Screen (Fruit Theme)** ([ModernFinishView.cs](Assets/Scripts/Modern/ModernFinishView.cs), [GodotFruitCartHero.cs](Assets/Scripts/Polish/GodotFruitCartHero.cs), [GodotFinishAdButton.cs](Assets/Scripts/Polish/GodotFinishAdButton.cs), [GodotResultBadgeView.cs](Assets/Scripts/Polish/GodotResultBadgeView.cs), [GodotIqGeniusOverlay.cs](Assets/Scripts/Polish/GodotIqGeniusOverlay.cs)):
  - Separate pre-finish `IQ GENIUS!` celebration phase before cart roll-in, custom fruit cart hero + orchard grass mound, 3 stat cards with `S`/`A`/`B`/`Rise` stamp animations (`FinishRiseSweep.shader`), `NICE`/`GREAT`/`LUCKY` slot-reel Ad Reward button (`FinishAdBadgeFlash.shader`), fruit-coin icons (`game_coin_icon.png`), and localized `"ĐÃ NHẬN!"` / `"CLAIMED!"` single-line claimed state.
- **44-Language Godot Localization System** ([GodotLocalization.cs](Assets/Scripts/Polish/GodotLocalization.cs)):
  - Binary `.translation` (`OptimizedTranslation` FNV-1a + SMAZ) loader supporting all 44 Godot locales (41 verified LTR locales selectable in Settings), system locale auto-detection, live `OnLocaleChanged` refresh across all screens, Fruit-theme vocabulary overrides (EN/VI), and localized country names.
- **AdMob-Only Ads & Firebase SDK 14.2.0** ([GodotAdManager.cs](Assets/Scripts/Ads/GodotAdManager.cs), [AdsRemoteConfig.cs](Assets/Scripts/Ads/AdsRemoteConfig.cs), [GodotAdPolicy.cs](Assets/Scripts/Ads/GodotAdPolicy.cs), [AdsConfigSetup.cs](Assets/Editor/AdsConfigSetup.cs)):
  - Implemented all 9 Godot ad placements (`game_end`, `game_restart`, `game_page` banner, `undo`/`hint`/`rope`/`finish_ad_reward`/`special_challenge` rewarded) plus AdMob AOA (launch & resume), Collapsible Banner, and Native fallback (AppLovin MAX skipped).
  - Integrated `google-services.json` (`com.chp.watersort`), Firebase Analytics, and Firebase Remote Config (including live `rank_unlock_timing` override: `"level_10"` / `"level_15"` / `"old"`).
- **Custom Splash / Loading Screen & App Icon** ([ModernLoadingView.cs](Assets/Scripts/Modern/ModernLoadingView.cs), [AndroidApkBuilder.cs](Assets/Editor/AndroidApkBuilder.cs)):
  - Full-bleed loading art (`loading_bg.png`) synced as AOA Flash Ad backdrop, 3D rounded progress bar, localized sleep tip across 44 languages, and `SplashScreen.isFinished` handoff into a smooth 2.50s scripted curve (`8% -> 75% -> 99% -> 100%`).
  - Generated and applied Android Adaptive, Round, and Legacy 3D fruit app icons; automated APK build pipeline (`SortStreak/Build/Build Android APK`, IL2CPP ARM64, Min SDK 24).
- **First-Time Level 1 Tutorial & Godot Hint Planner** ([GodotHintPlanner.cs](Assets/Scripts/Polish/GodotHintPlanner.cs), [GodotWoodDoorLock.cs](Assets/Scripts/Polish/GodotWoodDoorLock.cs)):
  - New players (`Cleared == 0`) enter Level 1 directly behind the loading screen with a 3-step interactive hand + curved dot tutorial and localized guidance banner.
  - Ported Godot A* hint planner (`juice_solver.gd` parity) with visible-move support on Mystery `?`, Ice, and Locked Crates, plus full 3D wooden shutter door lock + shatter VFX.
- **UI Polish & Responsive Viewport System** ([UiViewportMetrics.cs](Assets/Scripts/Polish/UiViewportMetrics.cs), [UiDropShadowEnhancer.cs](Assets/Scripts/Polish/UiDropShadowEnhancer.cs)):
  - Enforced 11% minimum bottom reserve across gameplay/UI views, multi-aspect-ratio layout scaling (`21:9`..`4:3`), automatic layered drop shadows on UI elements, animal-only avatar roster (`avatar_animal_01..12`), and redesigned Settings, World Story Album, Restart Warning, and No Moves Left popups.

### Changed & Fixed
- **Gameplay HUD & Clean Picnic Background** ([ModernHudView.cs](Assets/Scripts/Modern/ModernHudView.cs), [ModernBoardView.cs](Assets/Scripts/Modern/ModernBoardView.cs)):
  - Locked game to the Fruit Streak theme (Flower theme hidden) using pure `bg_board_picnic.png` without the wooden bottom dock; removed sub-labels under the 4 booster buttons and centered `AD +1` / `1200` pills cleanly with zero text overlap.
  - Upgraded 1:1 Godot `RankCollectBar` post-win slide-in/out flow (hidden during play, gift box collects in `QuotaTray`, slides in on win to receive flying collectibles).
- **Strict Godot Unlock Gates** ([RankConfig.json](Assets/Resources/Rank/RankConfig.json), [RankUnlockConfig.cs](Assets/Scripts/RankUnlockConfig.cs), [GameScreen.Rank.cs](Assets/Scripts/GameScreen.Rank.cs), [GameScreen.ModernBridge.cs](Assets/Scripts/GameScreen.ModernBridge.cs), [ModernHomeView.cs](Assets/Scripts/Modern/ModernHomeView.cs)):
  - Removed test bypasses for Rank and Bloom Tower; Rank now defaults to unlocking after Level 10 (`rank_unlock_timing = "level_10"`, remotely adjustable via Firebase), and Bloom Tower unlocks from Level 11 onward with dynamic Home icon positioning.
- Fixed booster stock deduction, extra rope cap parity, Undo button opacity, Finish Ad button `"CLAIMED!"` text wrapping/localization, and Gradle `-Xss8m` desugaring for Firebase 14.2.0 ARM64 APK builds.

## [Unreleased] Generated Campaign after level 200
- Home, Next, chapter browsing and save recovery now continue at 201 after all authored levels are cleared. Generated wins share the Campaign transaction and chapter rewards. The Gallery stays at eight Worlds.
- Added a deterministic two-wave generator backed by 360 solved wave templates. Mixed incoming baskets, parked fruit, locks, Mystery, Frozen and Sunlight are supported. Hard levels occupy slots 5 and 8, Boss slot 10.
- The QA picker accepts 1–999999. Enter 204, 206, 209 or 210 to try Mystery, Frozen, Sunlight or Boss. Authored variant selection applies only to the first 200 levels.
- See [generation and validation notes](Docs/GodotData/GENERATOR.md) for proof lengths, rollout checks and limitations.

## [Unreleased] Level picker for testing
- Added a Test 1–200 button below the Home logo in Editor, development and QA builds. Enter the level number, use the paginated grid or jump to Frozen 26 and Sunlight 41/42.
- Auto prefers a ready Sunlight recipe, then scheduled Frozen, then the base Campaign board. Frozen prioritizes ice on overlapping levels. Base loads the existing UnifiedCampaign layout. Test play bypasses experiment eligibility, uses free tools, and leaves the saved Campaign, inventory and Rank untouched.
- The test APK uses the same Android application ID as the Mechanics QA build. Normal Play and the chapter menu still use their existing flows.

## [Unreleased] Frozen, Sunlight and Fill Pot
- Added scheduled ice variants, Sunlight basket thawing, first-use instructions and persisted board selection. Verified all 240 distinct layouts from 121 Frozen records and 163 applicable Sunlight recipes.
- Added the original prop replacement groups. Fill Pot replaces Undo or Hint, inherits that slot's unlock level, grants one initial use and costs 800 coins thereafter. A successful fill clears Undo history and records the selected placement for replay.
- Kept all three experiment defaults off. See [mechanics verification](Docs/GodotData/MECHANICS.md) for rollout, coverage and outstanding differences.

## [Unreleased] Campaign and Special Challenge
- Added a sealed campaign journal, move recovery, player skill tracking and local experiment overrides. Adaptive chapter data covers levels 1–125.
- Campaign first clears pay 10 coins per cup. The optional double reward applies only to cups. Chapter and World bonuses remain separate.
- Added Special Challenge entry, separate saves, 200 V1 and 158 V2 boards, randomized rewards and protection against duplicate claims. Android defaults to a challenge after level 17 and every five clears thereafter.
- Undo unlocks at level 2 with three uses and costs 400 coins after stock runs out. See [verification and open work](Docs/GodotData/PROGRESS.md).

## [Unreleased] Home
- Picnic Profile now offers 20 portraits in a 5×4 grid. Home and Rank use the same saved player selection. Rank bots retain their existing portraits. Old numeric selections now point to the new art.
- Adjusted the World plaque rim, replaced the clipped gift with a separate red box, aligned its progress fill and centered the counter. Enlarged the Daily button for Vietnamese and English.
- Updated the 5×5 Home card with eight paintings, Vietnamese and English world names, and separate empty, in-progress and complete counters. Home uses a centered square crop of each portrait painting. Gallery and reward screens retain their existing artwork.

## [Unreleased] Rank Collect
- Configure the Rank unlock threshold in `Assets/Resources/Rank/RankConfig.json`. Existing unlocks survive later threshold increases.
- Added optional country flags and regional opponent names, round likes and opponent win streaks. Profiles and voting state persist across reloads. The leaderboard now scrolls through rank 50.
- Added a seasonal leaderboard to the main Campaign. The default gate is clearing level 20. Home presents an introduction on first entry and a new season notice for later seasons.
- Added 49 local simulated opponents, seven tiers, promotion and relegation, a win summary with a podium, and Top 3 coin and Hint rewards.
- Campaign Hints unlock at level 3. The initial stock is three. A successful hint uses stock before charging 400 coins. If neither is available, the board and wallet stay unchanged. Rank rewards replenish the same inventory.
- The test build now targets `Builds/SortStreak_RankCollect_Test.apk` to preserve the previous APK.
- Local settings and outstanding parity checks are documented in `PLAN-RankCollect.md`. Remote experiment assignments and on-device equivalence remain unverified.

## [1.4.0] - 2026-12-14
### Worlds and rewards
- Eight original world images including Picnic Orchard and Berry Cove. The two-column album shows progress, completed artwork and locked worlds. Tap the puzzle on Home to open it.
- Each first clear earns 10 coins. The last missing level of a chapter adds 30 coins. Every 25 unique clears adds 100 coins and opens the world completion celebration. Completed milestones from older saves are not paid retroactively.
- Home now includes a seven-day offline check-in. Days 1–7 grant 20, 30, 40, 50 coins, one ribbon voucher, 80 and 150 coins. Missed days do not reset progress. Hints remain free.
- The first and subsequent extra ribbons in the main campaign cost 1,200 coins each. There is no automatic free ribbon on deadlock. Players may explicitly redeem a daily voucher instead. The board supports up to ten total columns.
- A purchase is attached to its level until victory. After Undo, restart or reopening, use the plus button again to reapply owned ribbons without another charge. Purchases expire on winning that level, including a replay.
- Uses the existing coin balance. Daily claim state, vouchers and level-specific purchases use local PlayerPrefs. A local calendar check prevents duplicate claims and backwards-date repeats but cannot validate a device clock against a server.

### QA
- Added tests for insufficient balance, exact payment, duplicate confirmation, rejected grants, a second purchase, vouchers, check-in across a year boundary, restart, Undo, chapter and world rewards. Android test version code 4.

## [1.3.0] - 2026-12-14
### Gameplay and feedback
- Added a single buffered move during the last 65 ms of flight. Drag releases start from the lifted fruit position. Rejected drops return in 135 ms. Focus loss, conflicting touches and overlays cancel pending input.
- Added an 85 ms selection lift, gold outlines and a destination check mark. Cached drop validation per selection and board state. Kept the 7-unit drag threshold.
- Scheduled each basket from its actual collection slot and color, including cascades. The quota shelf now advances on arrival, keeps the latest 12 baskets and restores its history on Undo.
- Moved combo banners below the main play area, reduced particle counts and prioritized landing and victory feedback. Victory waits for the last delivery, draws confetti once and reads the same campaign progress as Home.
- Adjusted the shelf mascot to avoid covering the last basket. Updated English and Vietnamese hint and difficulty text.

### QA
- Added motion replay checks and an Editor capture harness. Android QA build uses version code 3. Physical-device input, haptics, upgrade and sustained performance measurements remain pending.

## [1.2.1] - 2026-12-14
### Fixed
- Repaired 70 unusable guides and added 55 missing guides in UnifiedCampaign. Preserved the 75 valid guides and all board data.
- Home, chapter selection, Next and Gallery now use the same campaign clear flags. Completing 200 levels leaves World 8 at 25/25 and opens Chapters for replay. Worlds 7 and 8 reuse existing artwork.
- Cached validated guide steps per level. Mystery hints use visible features. Off-path search has a 4,000-state and 40 ms budget.
- Consolidated the first-clear award into one 10-coin update. Preview banks now have separate clear keys. Legacy stage counts remain separate from campaign completion.
- Kept move history when adding a vine and aligned the displayed rope order with Undo after a deadlock grant.

### QA
- Added guide preview, repair, validation and regression commands under Tools > Sort Streak > Campaign. CSV reports are written under Builds/Campaign.
- The test APK includes the QA level jump. Normal release builds omit the jump. Android version code is 2.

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
