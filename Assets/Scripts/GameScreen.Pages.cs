using System;
using UnityEngine;

namespace SortStreak
{
    public sealed partial class GameScreen
    {
        private enum Overlay
        {
            None, Settings, ConfirmRestart, Help, Privacy,
            DailyCheckIn, Reward, Result, Profile, RankInfo, RankResult, Rules, StoryAlbum, RopeUnlock, TestRewardedVideo, EntryStreak, EntryHard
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
        private AudioClip moveTone;
        private AudioClip collectTone;
        private AudioClip musicLoop;
        private AudioSource music;

        private const string BestKey = "SortStreak.BestTimed";
        private const int TimedDuration = 60;

        private const string CupsKey = "SortStreak.TotalCups";
        private const string RewardKey = "SortStreak.RewardCoins";
        private const string AvatarKey = "SortStreak.Avatar";

        private int RemainingSeconds { get { return Mathf.CeilToInt(timeLeft); } }

        private void Update()
        {
            EnsureFlow();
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

        private void Start()
        {
            sound = gameObject.AddComponent<AudioSource>();
            music = gameObject.AddComponent<AudioSource>();
            var apkMove = Resources.Load<AudioClip>("ApkAssets/Audio/button");
            var apkCollect = Resources.Load<AudioClip>("ApkAssets/Audio/reward_reveal");
            var apkBgm = Resources.Load<AudioClip>("ApkAssets/Audio/music/bgm1");
            apkAudioLoaded = apkMove != null || apkCollect != null || apkBgm != null;
            moveTone = apkMove != null ? apkMove : MakeTone("Move", new[] { 440f }, 0.08f);
            collectTone = apkCollect != null ? apkCollect : MakeTone("Collect", new[] { 523.25f, 659.25f, 783.99f }, 0.07f);
            musicLoop = apkBgm != null ? apkBgm : MakeTone("Menu music", new[] { 261.63f, 329.63f, 392, 329.63f,
                293.66f, 349.23f, 440, 349.23f, 261.63f, 329.63f, 392, 523.25f,
                293.66f, 349.23f, 392, 196 }, 0.45f);
            music.clip = musicLoop;
            music.loop = true;
            music.volume = apkBgm != null ? 0.30f : 0.13f;
            ApplyMusic();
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
            if (sound != null && Enabled("Sound"))
                sound.PlayOneShot(collected ? collectTone : moveTone);
#if UNITY_ANDROID || UNITY_IOS
            if (collected && Enabled("Vibration", 0))
                Handheld.Vibrate();
#endif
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
            showRopeUnlock = firstClear && flow.CurrentMode == Mode.Main && flow.Index + 1 == RopeUnlockLevel;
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
                startupDone = elapsed >= 1.4f || input.type == EventType.MouseUp;
                if (input.type == EventType.MouseUp) input.Use();
                DrawWordmark(269);
                if (elapsed >= 0.55f)
                    Text(new Rect(20, 356, 380, 39), "Preparing your game", 19, Muted, false, TextAnchor.MiddleCenter);
                return;
            }

            if (input.type == EventType.KeyDown && input.keyCode == KeyCode.Escape)
            {
                if (overlay != Overlay.None)
                    LeaveOverlay();
                else if (flow.CurrentPage == Page.Board)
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
            Fill(new Rect(0, 0, Width, canvasHeight), new Color32(25, 33, 52, 156), 0);

            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = previous * Matrix4x4.Translate(new Vector3(0, FooterOffset / 2, 0));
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
                case Overlay.Help: DrawInfo("How to play",
                    "Move the end group onto a matching color or an empty rope.",
                    "Fill a rope with the flower shown on its pot to collect a cup."); break;
                case Overlay.Privacy: DrawInfo("Privacy",
                    "Settings and progress are stored on this device.",
                    "This project uses local profiles and scores."); break;
                case Overlay.RankInfo: DrawInfo("Local ranking",
                    "Earn cups by completing new puzzles.",
                    "Your best Timed Endless run is recorded separately."); break;
            }
        }

        private void DrawSettings()
        {
            EnsureApkArt();
            bool inGame = flow.CurrentPage == Page.Board;
            Rect card = new Rect(23, 124, 374, 520);
            if (apkDialogBg != null)
                DrawNineSliceBox(card, apkDialogBg, 32f);
            else
            {
                Surface(card, PlayBlue, SkyBlue, 27);
                Fill(new Rect(30, 203, 360, 434), Cream, 20);
            }
            ShadowText(new Rect(57, 137, 262, 56), "Settings", 30, Color.white);
            Rect closeRect = new Rect(332, 139, 44, 44);
            bool closed;
            if (apkBtnClose != null)
            {
                GUI.DrawTexture(closeRect, apkBtnClose, ScaleMode.ScaleToFit, true);
                closed = GUI.Button(closeRect, GUIContent.none, GUIStyle.none);
            }
            else
                closed = RoundAction(closeRect, "×", new Color32(202, 63, 68, 255));
            if (closed)
            {
                overlay = Overlay.None;
                return;
            }

            DrawToggle("Sound", 101, 1);
            DrawToggle("Music", 210, 0);
            if (Application.isMobilePlatform) DrawToggle("Vibration", 319, 0);

            if (Button(new Rect(57, 365, 306, 56), "How to play", true, true))
            {
                overlay = Overlay.Help;
                return;
            }
            Rect privacy = new Rect(57, 435, 306, 54);
            if (apkBtnOrange != null)
            {
                DrawNineSlicePill(privacy, apkBtnOrange);
                ShadowText(privacy, "Privacy", 18, Color.white);
            }
            else
            {
                Surface(privacy, Cream, Honey, 16);
                Text(privacy, "Privacy", 18, Ink, true, TextAnchor.MiddleCenter);
            }
            if (GUI.Button(privacy, GUIContent.none, GUIStyle.none))
            {
                overlay = Overlay.Privacy;
                return;
            }

            if (inGame)
            {
                string backLabel = flow.BoardReturn == Page.Home ? "Home" : ModeName(flow.CurrentMode);
                if (Button(new Rect(49, 535, 154, 52), backLabel, true))
                {
                    Back();
                    overlay = Overlay.None;
                    return;
                }
                if (Button(new Rect(217, 535, 154, 52), "Restart", true))
                    ShowRestart();
            }
            else if (Button(new Rect(86, 535, 248, 52), "Done", true))
                overlay = Overlay.None;
            Text(new Rect(40, 600, 340, 24), "v1.0.12", 13, Muted, false, TextAnchor.MiddleCenter);
        }

        private void DrawToggle(string setting, float centerX, int defaultValue)
        {
            EnsureApkArt();
            bool value = Enabled(setting, defaultValue);
            Rect icon = new Rect(centerX - 32, 226, 64, 64);
            Texture2D circle = value ? apkCircleGreen : apkCircleGrey;
            if (circle != null)
                GUI.DrawTexture(icon, circle, ScaleMode.ScaleToFit, true);
            else
                Surface(icon, Color.white, value ? new Color32(27, 149, 76, 255) : new Color32(211, 225, 226, 255), 32);

            Texture2D glyph = setting == "Sound"
                ? (value ? apkSoundOn : apkSoundOff)
                : (value ? apkVibOn : apkVibOff);
            if (glyph != null)
                GUI.DrawTexture(new Rect(icon.x + 14, icon.y + 14, 36, 36), glyph, ScaleMode.ScaleToFit, true);
            else
                Text(icon, value ? "On" : "Off", 17, value ? Color.white : Ink, true, TextAnchor.MiddleCenter);

            Text(new Rect(centerX - 52, 296, 104, 31), setting, 15, Ink, true, TextAnchor.MiddleCenter);
            if (!GUI.Button(icon, GUIContent.none, GUIStyle.none))
                return;

            PlayerPrefs.SetInt("SortStreak." + setting, value ? 0 : 1);
            PlayerPrefs.Save();
            if (setting == "Music") ApplyMusic();
        }

        private int StreakAtRisk()
        {
            if (flow.CurrentMode != Mode.Main || IsMainComplete(flow.Index))
                return 0;
            return Mathf.Max(0, PlayerPrefs.GetInt(WinStreakKey, 0));
        }

        private void DrawRestartConfirm()
        {
            int streak = StreakAtRisk();
            var coral = new Color32(235, 112, 91, 255);
            var pink = new Color32(255, 224, 218, 255);

            Surface(new Rect(23, 176, 374, 388), new Color32(182, 67, 60, 255), coral, 25);
            Fill(new Rect(30, 252, 360, 305), Cream, 20);
            Text(new Rect(49, 187, 267, 57), "Đặt lại màn chơi", 27, Color.white, true, TextAnchor.MiddleCenter);
            if (RoundAction(new Rect(332, 192, 45, 45), "×", new Color32(193, 60, 62, 255)))
            {
                overlay = restartReturn;
                return;
            }

            string detail = streak > 0
                ? "Bạn đang có chuỗi " + streak + " trận thắng. Chơi lại sẽ làm mất chuỗi!"
                : "Bạn có muốn chơi lại màn này từ đầu?";
            Text(new Rect(54, 269, 312, 94), detail, 22, Ink, true, TextAnchor.MiddleCenter);

            if (RestartDialogButton(new Rect(64, 377, 292, 61), "Khởi động lại",
                new Color32(195, 61, 56, 255), Color.white))
            {
                ConfirmRestart(streak);
                return;
            }

            if (RestartDialogButton(new Rect(64, 453, 292, 58), "Hủy", pink, Ink))
                overlay = restartReturn;
        }

        private bool RestartDialogButton(Rect rect, string text, Color face, Color ink)
        {
            Surface(rect, Color.white, face, 19);
            Text(rect, text, 24, ink, true, TextAnchor.MiddleCenter);
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private void ConfirmRestart(int streakAtRisk)
        {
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
            Rect card = new Rect(24, 117, 372, 546);
            if (apkDialogBg != null)
                DrawNineSliceBox(card, apkDialogBg, 32f);
            else
                PanelTitle("Profile", "");

            ShadowText(new Rect(40, 134, 340, 52), "Profile", 28, Color.white);
            Rect closeRect = new Rect(334, 137, 42, 42);
            if (apkBtnClose != null)
            {
                GUI.DrawTexture(closeRect, apkBtnClose, ScaleMode.ScaleToFit, true);
                if (GUI.Button(closeRect, GUIContent.none, GUIStyle.none))
                {
                    overlay = Overlay.None;
                    return;
                }
            }

            int savedIdx = Mathf.Clamp(PlayerPrefs.GetInt("SortStreak.AvatarIdx", 10), 0, 11);
            Rect preview = new Rect(54, 206, 74, 74);
            if (apkAvatars != null && apkAvatars[savedIdx] != null)
                GUI.DrawTexture(preview, apkAvatars[savedIdx], ScaleMode.ScaleToFit, true);
            if (apkAvatarFrame != null)
                GUI.DrawTexture(preview, apkAvatarFrame, ScaleMode.ScaleToFit, true);

            Rect namePill = new Rect(142, 220, 224, 46);
            if (apkNameBg != null)
                DrawNineSlicePill(namePill, apkNameBg);
            else
                Surface(namePill, Biscuit, Cream, 14);
            Text(namePill, "Player_" + PlayerPrefs.GetInt(CupsKey, 0), 18, Ink, true, TextAnchor.MiddleCenter);

            for (int i = 0; i < 12; i++)
            {
                int col = i % 4;
                int row = i / 4;
                Rect cell = new Rect(52 + col * 82, 298 + row * 82, 72, 72);
                if (apkAvatars != null && apkAvatars[i] != null)
                    GUI.DrawTexture(cell, apkAvatars[i], ScaleMode.ScaleToFit, true);
                else
                    Surface(cell, Biscuit, Colors[i % Colors.Length], 12);
                if (i == savedIdx && apkAvatarFrame != null)
                    GUI.DrawTexture(new Rect(cell.x - 3, cell.y - 3, cell.width + 6, cell.height + 6),
                        apkAvatarFrame, ScaleMode.ScaleToFit, true);
                if (GUI.Button(cell, GUIContent.none, GUIStyle.none))
                {
                    PlayerPrefs.SetInt("SortStreak.AvatarIdx", i);
                    PlayerPrefs.Save();
                    if (apkAvatars != null && apkAvatars[i] != null)
                        apkAvatar = apkAvatars[i];
                }
            }

            if (Button(new Rect(56, 560, 308, 56), "Confirm", true, true))
                overlay = Overlay.None;
        }

        private void DrawInfo(string title, string line1, string line2)
        {
            PanelTitle(title, "");
            Text(new Rect(44, 280, 332, 58), line1, 17, Ink, false, TextAnchor.MiddleCenter);
            Text(new Rect(44, 362, 332, 58), line2, 17, Muted, false, TextAnchor.MiddleCenter);
            if (Primary("Back")) LeaveOverlay();
        }

        private void PanelTitle(string title, string subtitle)
        {
            EnsureApkArt();
            Rect card = new Rect(24, 117, 372, 546);
            if (apkDialogBg != null)
            {
                DrawNineSliceBox(card, apkDialogBg, 32f);
                ShadowText(new Rect(40, 135, 340, 56), title, 28, Color.white);
                Text(new Rect(40, 206, 340, 42), subtitle, 17, Muted, false, TextAnchor.MiddleCenter);
                return;
            }
            Surface(card, Toast, Cream, 22);
            Fill(new Rect(33, 127, 354, 71), Panel, 12);
            Flower(new Rect(42, 149, 23, 23), 0);
            if (overlay != Overlay.Settings)
                Flower(new Rect(354, 149, 23, 23), 3);
            Text(new Rect(40, 144, 340, 56), title, 31, Ink, true, TextAnchor.MiddleCenter);
            Text(new Rect(40, 202, 340, 42), subtitle, 17, Muted, false, TextAnchor.MiddleCenter);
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
