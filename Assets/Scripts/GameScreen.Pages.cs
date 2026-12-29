using System;
using UnityEngine;

namespace SortStreak
{
    public sealed partial class GameScreen
    {
        private enum Overlay
        {
            None, Settings, ConfirmRestart, Help, Privacy,
            DailyCalendar, RibbonOffer, WorldPrize, DailyCheckIn, Reward, Result, Profile, RankInfo, RankResult, Rules, StoryAlbum, RopeUnlock, TestRewardedVideo, EntryStreak, EntryHard
        }

        private Overlay overlay;
        private Overlay restartReturn;
        private float startupAt;
        private bool startupDone;
        private float timeLeft;
        private int timedCups;
        private int resultCups;
        private bool timedBlocked;
        private bool showRankResult;
        private bool showRopeUnlock;
        private AudioSource sound;
        private AudioClip buttonTone;
        private AudioClip moveTone;
        private AudioClip collectTone;
        private AudioClip pickTone;
        private AudioClip rejectTone;
        private AudioClip unlockTone;
        private AudioClip iceTone;
        private AudioClip winTone;
        private AudioClip musicLoop;
        private AudioSource music;

        private const string BestKey = "SortStreak.BestTimed";
        private const int TimedDuration = 60;

        private const string CupsKey = "SortStreak.TotalCups";
        private const string RewardKey = RewardEconomy.Wallet;
        private const string AvatarKey = "SortStreak.Avatar";

        private int RemainingSeconds { get { return Mathf.CeilToInt(timeLeft); } }

        private bool HasActiveGameplayMotion()
        {
            if (!startupDone) return true;
            if (Time.unscaledTime < verifiedFlightEnd || Time.unscaledTime < verifiedHarvestAnimEnd) return true;
            if (verifiedPressed >= 0) return true;
            if (ropeSprings != null && ropeSprings.IsAnimating) return true;
            if (vfx != null && vfx.IsAnimating) return true;
            if (flow != null && flow.CurrentPage == Page.Board && (flow.CurrentMode == Mode.Timed || RopesAnimating))
                return true;
            return false;
        }

        private void Update()
        {
            EnsureFlow();
            if(saveFault) return;
            if (verifiedPreview != null) StepMotion(Time.unscaledTime);
            if (verifiedPreview != null && ropeSprings != null)
                ropeSprings.Step();
            if (vfx != null)
                vfx.Step();
            ModernBridgeUpdate();
            AdaptiveFrameRate.Tick(HasActiveGameplayMotion());

            if (overlay == Overlay.EntryStreak || overlay == Overlay.EntryHard)
            {
                if (Application.isFocused && Time.unscaledTime >= introUntil)
                    AdvanceEntryNotice();
                return;
            }
            if (flow.CurrentPage != Page.Board || overlay != Overlay.None || !Application.isFocused || board.Won)
                return;

            if (flow.CurrentMode == Mode.Timed)
            {
                if (!timedBlocked && board.HasMove())
                    timeLeft = Mathf.Max(0, timeLeft - Time.unscaledDeltaTime);
            }
            else
                CurrentStats.Seconds += Time.unscaledDeltaTime;
        }

        private bool apkAudioLoaded;

        private static AudioClip LoadBotanicalAudio(string botanicalName)
        {
            return Resources.Load<AudioClip>("BotanicalArt/Audio/" + botanicalName);
        }

        private static void EnforcePortraitOrientation()
        {
            Screen.autorotateToPortrait = true;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = false;
            Screen.autorotateToLandscapeRight = false;
            Screen.orientation = ScreenOrientation.Portrait;
        }

        private void Start()
        {
            Security.SecureSaveGuard.InitializeOnBoot();
            InitializeBoosterStock();
            EnforcePortraitOrientation();
            AdaptiveFrameRate.EnsureInitialized();
            sound = Polish.AudioService.CreateSfxSource(transform, "Gameplay SFX");
            music = gameObject.AddComponent<AudioSource>();
            buttonTone = LoadBotanicalAudio("sfx_button");
            var apkMove = LoadBotanicalAudio("sfx_drop");
            var apkCollect = LoadBotanicalAudio("sfx_harvest");
            var apkBgm = LoadBotanicalAudio("bgm_garden");
            pickTone = LoadBotanicalAudio("sfx_pick");
            rejectTone = LoadBotanicalAudio("sfx_reject");
            unlockTone = LoadBotanicalAudio("sfx_unlock");
            iceTone = LoadBotanicalAudio("sfx_ice");
            winTone = LoadBotanicalAudio("sfx_win");

            apkAudioLoaded = apkMove != null || apkCollect != null || apkBgm != null;
            moveTone = apkMove != null ? apkMove : MakeTone("Move", new[] { 440f }, 0.08f);
            collectTone = apkCollect != null ? apkCollect : MakeTone("Collect", new[] { 523.25f, 659.25f, 783.99f }, 0.07f);
            musicLoop = apkBgm != null ? apkBgm : MakeTone("Menu music", new[] { 261.63f, 329.63f, 392, 329.63f,
                293.66f, 349.23f, 440, 349.23f, 261.63f, 329.63f, 392, 523.25f,
                293.66f, 349.23f, 392, 196 }, 0.45f);
            music.clip = musicLoop;
            music.loop = true;
            music.volume = (apkBgm != null ? 0.34f : 0.13f) * Polish.AudioService.MusicGain;
            ApplyMusic();
            InitModernShell();
        }

        private void PlaySfx(AudioClip clip, float volume = 0.85f)
        {
            if (clip != null && sound != null && Enabled("Sound"))
                sound.PlayOneShot(clip, volume);
        }

        private void OnDestroy()
        {
            if (!apkAudioLoaded)
            {
                if (moveTone != null) Destroy(moveTone);
                if (collectTone != null) Destroy(collectTone);
                if (musicLoop != null) Destroy(musicLoop);
            }
            if (sky != null) Destroy(sky);
            if (gardenSky != null) Destroy(gardenSky);
            if (bakedHexTex != null) Destroy(bakedHexTex);
            if (ribbonStripMat != null) Destroy(ribbonStripMat);
            ClearArtCaches();
        }

        private static AudioClip MakeTone(string name, float[] notes, float seconds)
        {
            const int rate = 22050;
            int length = Mathf.RoundToInt(rate * seconds);
            var samples = new float[length * notes.Length];
            for (int note = 0; note < notes.Length; note++)
            {
                for (int i = 0; i < length; i++)
                {
                    float t = (float)i / length;
                    float envelope = Mathf.Min(1, t * 30) * (1 - t) * (1 - t);
                    samples[note * length + i] = 0.25f * envelope *
                        Mathf.Sin(2 * Mathf.PI * notes[note] * i / rate);
                }
            }
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static bool Enabled(string setting, int defaultValue = 1)
        {
            return PlayerPrefs.GetInt("SortStreak." + setting, defaultValue) != 0;
        }

        private void ApplyMusic()
        {
            if (Enabled("Music", 0))
            {
                if (!music.isPlaying) music.Play();
            }
            else
                music.Stop();
        }

        private void PlayMoveFeedback(bool collected)
        {
            PlaySfx(collected ? collectTone : moveTone);
            if (collected) HapticFeedback.HeavyTick();
            else HapticFeedback.MediumTick();
        }

        private int NextMain()
        {
            return flow.NextMain(IsMainComplete);
        }

        private void StartTimed()
        {
            timeLeft = TimedDuration;
            timedCups = 0;
            timedBlocked = false;
            flow.Restart();
        }

        private void FinishTimed()
        {
            if (timedBlocked)
                return;
            timedBlocked = true;
            PrepareVictoryAd(false);
            showRopeUnlock = false;
            resultOpenedAt = -1;
            milestoneThisRound = false;
            resultCups = timedCups + board.Cups;
            PlayerPrefs.SetInt(BestKey, Mathf.Max(PlayerPrefs.GetInt(BestKey, 0), resultCups));
            PlayerPrefs.Save();
            overlay = Overlay.Reward;
        }

        private string CheckInKey()
        {
            return "SortStreak.CheckIn." + DateTime.Today.ToString("yyyyMMdd",
                System.Globalization.CultureInfo.InvariantCulture);
        }

        private void FinishBoard()
        {
            if (flow.CurrentMode == Mode.Timed)
            {
                timedCups += board.Cups;
                flow.AdvanceTimed();
                ClearBoardInput();
                return;
            }

            RecordHardAttempt(true);
            resultCups = board.Cups;
            resultOpenedAt = -1;
            milestoneThisRound = false;
            bool firstClear = !IsComplete(flow.Index);
            showRopeUnlock = firstClear && flow.CurrentMode == Mode.Main && flow.Index + 2 == RewardEconomy.RopeUnlockLevel;
            PrepareVictoryAd(firstClear);
            showRankResult = firstClear && flow.CurrentMode == Mode.Main && flow.Index > 0;
            PlayerPrefs.SetInt(CompletionKey(flow.Index), 1);
            if (firstClear && flow.CurrentMode == Mode.Main)
                OnMainClear();
            if (firstClear)
            {
                PlayerPrefs.SetInt(CupsKey, PlayerPrefs.GetInt(CupsKey, 0) + resultCups);

                if (flow.CurrentMode == Mode.Bonus || flow.CurrentMode == Mode.Advanced)
                    PlayerPrefs.SetInt(RewardKey, PlayerPrefs.GetInt(RewardKey, 0) + RewardCoins());
            }
            RecordRoundRanking();
            PlayerPrefs.Save();
            InvalidateProgressCache();
            overlay = PlayerPrefs.GetInt(CheckInKey(), 0) == 0 ? Overlay.DailyCheckIn : ResultStart();
        }

        private Overlay ResultStart()
        {
            if (showRankResult)
                return Overlay.RankResult;
            return flow.CurrentMode == Mode.Advanced || flow.CurrentMode == Mode.Bonus
                ? Overlay.Reward : Overlay.Result;
        }

        private int RewardCoins()
        {
            return flow.CurrentMode == Mode.Bonus ? 3 : flow.CurrentMode == Mode.Advanced ? 2 : 0;
        }

        private void ShowSettings()
        {
            ClearSelection();
            overlay = Overlay.Settings;
        }

        private void ShowRestart()
        {
            restartReturn = overlay;
            overlay = Overlay.ConfirmRestart;
        }

        private void DrawCurrentScreen(Event input)
        {
            if (!startupDone)
            {
                float elapsed = Time.realtimeSinceStartup - startupAt;
                // Pre-warm art and UnifiedCampaign after first splash frame so Home opens in <1ms
                if (elapsed >= 0.03f)
                {
                    EnsureApkArt();
                    EnsureUnifiedCampaignLoaded();
                }
                startupDone = elapsed >= 0.35f || input.type == EventType.MouseUp || input.type == EventType.MouseDown;
                if (input.type == EventType.MouseUp || input.type == EventType.MouseDown) input.Use();
                DrawWordmark(269);
                return;
            }

            if (input.type == EventType.KeyDown && input.keyCode == KeyCode.Escape)
            {
                if(overlay==Overlay.None && (TestingLevel || testPicker && mainExpansionPicker && flow.CurrentPage==Page.Mode))
                {
                    if(TestingLevel) OpenTestPicker();
                    else
                    {
                        testPicker=mainExpansionPicker=false;
                        while(flow.CurrentPage!=Page.Home) flow.Back();
                    }
                    input.Use();
                    return;
                }
                if (overlay==Overlay.None && HandleRankBack()) { input.Use(); return; }
                if (overlay != Overlay.None)
                    LeaveOverlay();
                else if (flow.CurrentPage == Page.Board || verifiedPreview != null)
                    ShowSettings();
                else
                    Back();
                input.Use();
            }

            if (overlay == Overlay.None)
            {
                DrawPage(input, true);
                return;
            }

            bool enabled = GUI.enabled;
            GUI.enabled = false;
            DrawPage(input, false);
            GUI.enabled = enabled;
            // Full-Bleed dim backdrop across 100% of physical screen (no undimmed margins on iPad/Tablets!)
            Rect dimRect = fullScreenLogical.width > 0f ? fullScreenLogical : new Rect(0, 0, canvasWidth, canvasHeight);
            Fill(dimRect, new Color32(14, 26, 18, 168), 0);

            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = previous * Matrix4x4.Translate(new Vector3((canvasWidth - Width) * 0.5f, FooterOffset * 0.5f, 0));
            try { DrawOverlay(); }
            finally { GUI.matrix = previous; }
        }

        private void DrawPage(Event input, bool interactive)
        {
            switch (flow.CurrentPage)
            {
                case Page.Home: DrawHome(); break;
                case Page.Play: DrawPlay(); break;
                case Page.Mode: DrawMode(); break;
                case Page.Board:
                    if (interactive) DrawGame(input);
                    else DrawGameBody();
                    break;
                case Page.Rank: DrawRank(); break;
            }
        }

        private void LeaveOverlay()
        {
            switch (overlay)
            {
                case Overlay.StoryAlbum: CloseAlbumPage(); break;
                case Overlay.ConfirmRestart: overlay = restartReturn; break;
                case Overlay.EntryStreak:
                case Overlay.EntryHard: AdvanceEntryNotice(); break;
                case Overlay.Rules: overlay = Overlay.None; Back(); break;
                case Overlay.Help:
                case Overlay.Privacy: overlay = Overlay.Settings; break;
                case Overlay.DailyCheckIn: ClaimCheckIn(); break;
                case Overlay.Reward:
                case Overlay.RankResult: overlay = Overlay.Result; break;
                case Overlay.RopeUnlock: overlay = Overlay.Result; break;
                case Overlay.TestRewardedVideo: CloseTestRewardedVideo(false); break;
                case Overlay.Result: ContinueAfterResult(false); break;
                default: overlay = Overlay.None; break;
            }
        }

        private void DrawOverlay()
        {
            switch (overlay)
            {
                case Overlay.Settings: DrawSettings(); break;
                case Overlay.EntryStreak: DrawEntryStreak(); break;
                case Overlay.EntryHard: DrawEntryHard(); break;
                case Overlay.DailyCalendar: DrawCalendar(); break;
                case Overlay.RibbonOffer: DrawRibbonOffer(); break;
                case Overlay.WorldPrize: DrawWorldPrize(); break;
                case Overlay.StoryAlbum: DrawStoryAlbum(); break;
                case Overlay.TestRewardedVideo: DrawTestRewardedVideo(); break;
                case Overlay.ConfirmRestart: DrawRestartConfirm(); break;
                case Overlay.DailyCheckIn: DrawCheckIn(); break;
                case Overlay.Reward: DrawReward(); break;
                case Overlay.Result:
                    if (showRopeUnlock)
                    {
                        showRopeUnlock = false;
                        overlay = Overlay.RopeUnlock;
                        DrawRopeUnlock();
                    }
                    else
                        DrawResult();
                    break;
                case Overlay.RopeUnlock: DrawRopeUnlock(); break;
                case Overlay.RankResult: DrawRankResult(); break;
                case Overlay.Rules: DrawRules(); break;
                case Overlay.Profile: DrawProfile(); break;
                case Overlay.Help: DrawInfo(UiText.HowToPlay,
                    UiText.Pick("Drag or tap a matching fruit group onto a ribbon of the same color or an empty ribbon.",
                                "Kéo hoặc chạm cụm trái cây ngoài cùng sang ruy-băng cùng màu hoặc dây trống."),
                    UiText.Pick("Fill a ribbon completely with the fruit on its picnic basket (or Event Gift Box!) to harvest!",
                                "Lấp đầy dây bằng đúng loại quả trên giỏ mây (hoặc Hộp Quà Sự Kiện!) để thu hoạch!")); break;
                case Overlay.Privacy: DrawInfo(UiText.Privacy,
                    UiText.Pick("All settings, world progress and event gifts are stored locally on this device.",
                                "Toàn bộ cài đặt, tiến độ vùng đất và hộp quà sự kiện được lưu cục bộ trên thiết bị."),
                    UiText.Pick("Fruit Streak · Sweet Picnic Saga Edition.",
                                "Phiên bản Fruit Streak · Sweet Picnic Saga.")); break;
                case Overlay.RankInfo: DrawInfo("Local ranking",
                    "Earn cups by completing new puzzles.",
                    "Your best Timed Endless run is recorded separately."); break;
            }
        }

        private void DrawSettings()
        {
            EnsureApkArt();
            bool inVerifiedGame = verifiedPreview != null && !mainExpansionPicker && !pilotPicker;
            bool inLegacyGame = flow.CurrentPage == Page.Board;
            bool inGame = inVerifiedGame || inLegacyGame;

            Rect card = new Rect(23, 102, 374, 574);
            Rect closeRect;
            DrawFruitSwipePopup(card, UiText.Settings, out closeRect, true);
            if (ClickButton(closeRect))
            {
                overlay = Overlay.None;
                return;
            }

            // 4 Horizontal Pill Toggle Switches (Sound, Music, Haptics, 120 FPS) matching Fruit Swipe Settings!
            DrawToggle("Sound", UiText.Sound, 78, 1, 174);
            DrawToggle("Music", UiText.Music, 160, 0, 174);
            DrawToggle("Vibration", UiText.Haptics, 242, 1, 174);
            DrawToggle("HighFps", AdaptiveFrameRate.DeviceMaxFps >= 90 ? "120 FPS" : "60 FPS", 324, 1, 174);

            // Live Bilingual Switcher (English <-> Tiếng Việt)
            Rect langRect = new Rect(54, 266, 312, 46);
            string langTitle = UiText.LanguageLabel + ":  " + (UiText.IsVi ? "Tiếng Việt (VI)" : "English (EN)");
            if (DrawCandyPillButton(langRect, langTitle, apkBtnSecondary, new Color32(14, 64, 148, 230), 17))
            {
                UiText.IsVi = !UiText.IsVi;
                RefreshVerifiedStateCache();
                return;
            }

            // Live Rope Skin Switcher (Satin Swallowtail Ribbon <-> Twisted Candy Cord <-> Cream Minimal)
            Rect skinRect = new Rect(54, 322, 312, 46);
            if (DrawCandyPillButton(skinRect, UiText.RopeSkinLabel(ActiveRopeSkinMode), fsBtnPurple != null ? fsBtnPurple : apkBtnSecondary, new Color32(84, 28, 142, 230), 16))
            {
                ActiveRopeSkinMode = (ActiveRopeSkinMode + 1) % 3;
                return;
            }

            if (DrawCandyPillButton(new Rect(54, 378, 312, 46), UiText.HowToPlay, apkBtnPrimary, new Color32(22, 98, 12, 230), 17))
            {
                overlay = Overlay.Help;
                return;
            }

            if (DrawCandyPillButton(new Rect(54, 434, 312, 46), UiText.Privacy, apkBtnOrange, new Color32(142, 64, 12, 230), 17))
            {
                overlay = Overlay.Privacy;
                return;
            }

            if (inGame)
            {
                if (DrawCandyPillButton(new Rect(48, 496, 156, 48), UiText.Home, apkBtnSecondary, new Color32(14, 64, 148, 230), 17))
                {
                    overlay = Overlay.None;
                    if (inVerifiedGame)
                    {
                        BreakRankStreak();
                        mainExpansionPicker = false;
                        verifiedPreview = null;
                        mainExpansionIndex = -1;
                        while (flow.CurrentPage != Page.Home) flow.Back();
                    }
                    else
                        Back();
                    return;
                }
                if (DrawCandyPillButton(new Rect(216, 496, 156, 48), UiText.Resume, apkBtnPrimary, new Color32(22, 98, 12, 230), 17))
                {
                    overlay = Overlay.None;
                    return;
                }
            }
            else if (DrawCandyPillButton(new Rect(84, 496, 252, 48), UiText.Done, apkBtnPrimary, new Color32(22, 98, 12, 230), 19))
            {
                overlay = Overlay.None;
            }
            Text(new Rect(40, 554, 340, 20), "Fruit Streak · Sweet Picnic Saga v3.0", 12, BarkInk, false, TextAnchor.MiddleCenter);
        }

        private void DrawToggle(string setting, string displayLabel, float centerX, int defaultValue, float yTop = 178)
        {
            EnsureApkArt();
            // The game is intentionally locked to 60 FPS on every display refresh rate.
            bool value = setting == "HighFps" ? false : Enabled(setting, defaultValue);
            // Horizontal Pill Switch matching Art Check/Vidu Settings!
            Rect pill = new Rect(centerX - 33f, yTop + 10f, 66f, 38f);
            Rect pv = PressVisualRect(pill);
            Texture2D swTex = value ? fsToggleOn : fsToggleOff;
            if (swTex != null)
                GUI.DrawTexture(pv, swTex, ScaleMode.ScaleToFit, true);
            else
                Surface(pv, Color.white, value ? Toast : new Color32(214, 68, 68, 255), 19f);

            Text(new Rect(centerX - 42f, yTop + 52f, 84f, 22f), displayLabel, 13, BarkInk, true, TextAnchor.MiddleCenter);
            if (!ClickButton(pill))
                return;

            if (setting == "HighFps")
                return;

            bool nextVal = !value;
            PlayerPrefs.SetInt("SortStreak." + setting, nextVal ? 1 : 0);
            PlayerPrefs.Save();
            if (setting == "Vibration" && nextVal) HapticFeedback.LightTick();
            if (setting == "Music") ApplyMusic();
            if (setting == "HighFps") AdaptiveFrameRate.HighFpsEnabled = nextVal;
        }

        private int StreakAtRisk()
        {
            if (InCampaign && AllowRewards && !verifiedPreview.Won) return Mathf.Max(0,PlayerPrefs.GetInt(WinStreakKey));
            if (verifiedPreview != null) return 0;
            if (flow.CurrentMode != Mode.Main || IsMainComplete(flow.Index))
                return 0;
            return Mathf.Max(0, PlayerPrefs.GetInt(WinStreakKey, 0));
        }

        private void DrawRestartConfirm()
        {
            int streak = StreakAtRisk();
            Rect Scaled(float x, float y, float width, float height) =>
                new Rect(210f + (x - 210f) * 0.8f, 322f + (y - 322f) * 0.8f, width * 0.8f, height * 0.8f);
            void DrawPart(string part, Rect rect) =>
                GUI.DrawTexture(rect, Resources.Load<Texture2D>(UiText.RestartArt + part));

            DrawPart("card", Scaled(23, 194, 374, 335));
            DrawPart("title", Scaled(27, 154, 366, 75));
            Rect close = Scaled(353, 151, 48, 50);
            DrawPart("close", close);
            Text(Scaled(52, 240, 316, 98), UiText.RestartWarning(streak), 16, BarkInk, false, TextAnchor.MiddleCenter);
            Rect restart = Scaled(70, 344, 280, 80);
            Rect cancel = Scaled(70, 426, 280, 80);
            DrawPart("restart", restart);
            DrawPart("cancel", cancel);
            if (ClickButton(close) || ClickButton(cancel))
                overlay = restartReturn;
            else if (ClickButton(restart))
                ConfirmRestart(streak);
        }

        private void ConfirmRestart(int streakAtRisk)
        {
            if (verifiedPreview != null)
            {
                RestartCurrentVerifiedLevel();
                overlay = Overlay.None;
                return;
            }
            if (flow.CurrentMode == Mode.Timed)
                StartTimed();
            else
            {
                if (CurrentStats.Moves > 0 || board.HasExtraRope)
                    RecordHardAttempt(false);
                flow.Restart();
                CurrentStats.IntroSeen = true;
                PlayerPrefs.Save();
            }

            if (streakAtRisk > 0)
            {
                PlayerPrefs.SetInt(WinStreakKey, 0);
                PlayerPrefs.Save();
            }

            ClearBoardInput();
            overlay = Overlay.None;
        }

        private void DrawCheckIn()
        {
            PanelTitle("Daily check-in", "First win today");
            Text(new Rect(44, 310, 332, 48), "+1 coin", 34, Mint, true, TextAnchor.MiddleCenter);
            if (Primary("Claim"))
                ClaimCheckIn();
        }

        private void ClaimCheckIn()
        {
            string key = CheckInKey();
            if (PlayerPrefs.GetInt(key, 0) == 0)
            {
                PlayerPrefs.SetInt(key, 1);
                PlayerPrefs.SetInt(RewardKey, PlayerPrefs.GetInt(RewardKey, 0) + 1);
                PlayerPrefs.Save();
                InvalidateProgressCache();
            }
            overlay = ResultStart();
        }

        private void DrawReward()
        {
            bool timed = flow.CurrentMode == Mode.Timed;
            PanelTitle(timed ? "Time's up" : "Challenge complete",
                timed ? resultCups + " cups collected" : "Coins in your balance");
            string detail = timed ? "Best run  " + PlayerPrefs.GetInt(BestKey, 0)
                : PlayerPrefs.GetInt(RewardKey, 0) + " coins";
            Text(new Rect(44, 310, 332, 48), detail, 34, Mint, true, TextAnchor.MiddleCenter);
            if (Primary("Continue")) overlay = Overlay.Result;
        }

        private void DrawRopeUnlock()
        {
            PanelTitle("New tool", "Extra rope");
            var card = new Rect(154, 274, 112, 128);
            Surface(card, Cream, Panel, 22);
            Fill(new Rect(207, 295, 6, 78), GoldEdge, 3);
            Fill(new Rect(208, 296, 2, 77), Honey, 1);
            Surface(new Rect(202, 291, 16, 13), GoldEdge, Cream, 7);
            Surface(new Rect(203, 365, 14, 12), GoldEdge, Honey, 6);
            Text(new Rect(160, 298, 39, 44), "+", 36, Mint, true, TextAnchor.MiddleCenter);
            Text(new Rect(42, 423, 336, 72), "Add one empty rope to make room for any flower color.",
                19, Ink, true, TextAnchor.MiddleCenter);
            if (Primary("Got it"))
                overlay = Overlay.Result;
        }

        private void ContinueAfterResult(bool advance)
        {
            if (rewardedSpin != null && rewardedSpin.Waiting) return;
            overlay = Overlay.None;
            if (advance && flow.CurrentMode == Mode.Timed)
                OpenBoard(0);
            else if (advance && flow.Index + 1 < flow.Count)
                OpenBoard(flow.Index + 1);
            else
                Back();
        }

        private void DrawRules()
        {
            PanelTitle(ModeName(flow.CurrentMode), flow.Level.Name);
            Text(new Rect(44, 286, 332, 80), ModeDescription(flow.CurrentMode), 19, Ink,
                false, TextAnchor.MiddleCenter);
            if (Primary("Start"))
            {
                overlay = Overlay.None;
                StartEntryNotices();
            }
            if (Secondary("Back"))
            {
                overlay = Overlay.None;
                Back();
            }
        }

        private void DrawRankResult()
        {
            PanelTitle("Rank update", "Local profile");
            Text(new Rect(44, 296, 332, 47), "+" + resultCups + " cups", 34, Mint, true,
                TextAnchor.MiddleCenter);
            Text(new Rect(44, 349, 332, 37), "Total cups  " + PlayerPrefs.GetInt(CupsKey, 0), 19, Muted,
                false, TextAnchor.MiddleCenter);
            if (Primary("Continue")) overlay = Overlay.Result;
        }

        private void DrawRank()
        {
            if (RankUnlocked) { DrawSeasonPage(); return; }
            if (DrawBack("Home")) return;
            Text(new Rect(25, 90, 370, 64), "Rank", 43, Ink, true);
            Text(new Rect(27, 153, 366, 30), "Local profile", 19, Muted);
            int avatar = Mathf.Clamp(PlayerPrefs.GetInt(AvatarKey, 0), 0, Colors.Length - 1);
            if (MenuRow(new Rect(24, 218, 372, 91), "Player " + Symbols[avatar],
                "Edit avatar", Colors[avatar], true)) overlay = Overlay.Profile;
            Surface(new Rect(24, 328, 372, 172), Biscuit, Cream, 16);
            Text(new Rect(44, 346, 332, 40), "Total cups   " + PlayerPrefs.GetInt(CupsKey, 0), 21, Ink, true);
            Text(new Rect(44, 392, 332, 35), "Timed best   " + PlayerPrefs.GetInt(BestKey, 0), 18, Muted);
            Text(new Rect(44, 438, 332, 35), "Coins   " + PlayerPrefs.GetInt(RewardKey, 0), 18, Muted);
            if (Button(new Rect(24, 526, 372, 52), "How ranking works", true)) overlay = Overlay.RankInfo;
        }

        private void DrawProfile()
        {
            EnsureApkArt();
            float w=Mathf.Min(378,canvasWidth-24,(canvasHeight-60)/1.44f);
            float s=w/378f;
            Rect card=new Rect((canvasWidth-w)/2,(canvasHeight-544*s)/2,w,544*s);
            Rect At(float x,float y,float width,float height) =>
                new Rect(card.x+x*s,card.y+y*s,width*s,height*s);
            DrawFruitSwipePopup(card,UiText.Profile,out var closeRect,true);
            if (ClickButton(closeRect)) { overlay=Overlay.None; return; }
            int selected=SelectedAvatar;
            DrawPicnicAvatar(At(35,78,73,73),selected);
            Rect namePill=At(119,94,221,42);
            Surface(namePill,new Color32(239,180,92,255),new Color32(255,249,224,255),20*s);
            Text(namePill,"Picnic_"+(NextUnifiedLevelIndex()+1),
                Mathf.RoundToInt(18*s),BarkInk,true,TextAnchor.MiddleCenter);
            Fill(At(20,164,338,279),new Color32(255,226,178,255),18*s);
            for (int i=0;i<PicnicAvatarCount;i++)
            {
                float x=31+64*(i%5),y=173+67*(i/5);
                Rect cell=At(x,y,60,60);
                if (i==selected)
                {
                    Fill(At(x-3,y-3,66,66),new Color32(63,161,32,255),33*s);
                    Fill(At(x-1,y-1,62,62),Color.white,31*s);
                }
                DrawPicnicAvatar(PressVisualRect(cell),i);
                if (i==selected)
                {
                    Fill(At(x+41,y+41,20,20),Color.white,10*s);
                    Fill(At(x+43,y+43,16,16),new Color32(63,161,32,255),8*s);
                    Fill(At(x+48,y+48,6,6),Color.white,3*s);
                }
                if (ClickButton(cell) && i!=selected)
                {
                    PlayerPrefs.SetInt(PicnicAvatarKey,i);
                    PlayerPrefs.Save();
                }
            }
            if (DrawCandyPillButton(At(45,461,288,54),UiText.Confirm,apkBtnPrimary,new Color32(22,98,12,230),19))
                overlay=Overlay.None;
        }

        private void DrawInfo(string title, string line1, string line2)
        {
            PanelTitle(title, "");
            Text(new Rect(44, 260, 332, 78), line1, 17, BarkInk, false, TextAnchor.MiddleCenter);
            Text(new Rect(44, 356, 332, 78), line2, 16, BarkInk, false, TextAnchor.MiddleCenter);
            if (Primary(UiText.Done)) LeaveOverlay();
        }

        private void PanelTitle(string title, string subtitle)
        {
            EnsureApkArt();
            Rect card = new Rect(24, 122, 372, 528);
            Rect unusedClose;
            DrawFruitSwipePopup(card, title, out unusedClose, false, fsGirlSmile);
            if (!string.IsNullOrEmpty(subtitle))
                Text(new Rect(40, 184, 340, 36), subtitle, 17, BarkInk, true, TextAnchor.MiddleCenter);
        }

        private bool Primary(string text)
        {
            return Button(new Rect(46, 546, 328, 52), text, true, true);
        }

        private bool Secondary(string text)
        {
            return Button(new Rect(46, 606, 328, 48), text, true);
        }
    }
}
