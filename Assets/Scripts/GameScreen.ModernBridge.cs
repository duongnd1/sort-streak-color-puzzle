using System;
using System.Collections.Generic;
using SortStreak.Modern;
using SortStreak.Polish;
using UnityEngine;

namespace SortStreak
{
    public sealed partial class GameScreen
    {
        [Header("Modern uGUI + SpriteRenderer + Spine Backend")]
        [SerializeField] public RenderBackendMode renderBackend = RenderBackendMode.ModernUGUI;

        private ModernShellController modernShell;
        private ModernScreenKind lastModernScreen = (ModernScreenKind)(-1);
        private ModernPopupKind lastModernPopup = ModernPopupKind.None;
        private int lastModernBoardHash = -1;
        private int modernBoardVersion;
        private bool modernShowingRank;
        private bool modernDeadPopupShown;
        private bool modernAdClaimed;
        private bool modernForceBoardIntro;
        private int modernHintFrom = -1;
        private int modernHintCut = -1;
        private int modernHintTo = -1;
        private int modernRankRoundCollected;
        private readonly HashSet<int> modernJustArrived = new HashSet<int>();

        public bool IsModernBackendActive =>
            renderBackend == RenderBackendMode.ModernUGUI && CaptureRenderTarget == null;

        public ModernShellController ModernShell => modernShell;

        private const string VisualThemePrefKey = "SortStreak.VisualTheme";

        private void InitModernShell()
        {
            if (!IsModernBackendActive || modernShell != null) return;

            var shellGo = new GameObject("ModernShellController");
            // Keep at world origin (0,0,0), NOT parented under the Camera GameObject at z=-10!
            shellGo.transform.position = Vector3.zero;
            modernShell = shellGo.AddComponent<ModernShellController>();
            modernShell.Initialize(GetComponent<Camera>() ?? Camera.main);

            // Restore persisted visual theme (default: GodotFlower)
            var savedTheme = (BoardVisualTheme)Mathf.Clamp(PlayerPrefs.GetInt(VisualThemePrefKey, (int)BoardVisualTheme.GodotFlower), 0, 1);
            modernShell.ApplyTheme(savedTheme);

            // Wire Home events
            modernShell.HomeView.OnPlayClicked += ModernPlayCampaign;
            modernShell.HomeView.OnRankClicked += ModernOpenRank;
            modernShell.HomeView.OnSpecialClicked += () => SetModernPopup(ModernPopupKind.SpecialChallenge);
            modernShell.HomeView.OnDailyCheckInClicked += () => SetModernPopup(ModernPopupKind.DailyCheckIn);
            modernShell.HomeView.OnStoryAlbumClicked += ModernOpenStoryAlbum;
            modernShell.HomeView.OnSettingsClicked += () => SetModernPopup(ModernPopupKind.Settings);
            modernShell.HomeView.OnThemeToggleClicked += ModernToggleTheme;

            // Wire Board & HUD events
            modernShell.BoardView.OnMoveRequested += (from, cut, to) =>
            {
                if (verifiedPreview == null) return;
                modernHintFrom = modernHintCut = modernHintTo = -1;
                AttemptVerified(from, cut, to);
                modernBoardVersion++;
                SyncModernShell(true);
            };
            modernShell.BoardView.OnSelectChanged += (slot, cut) =>
            {
                verifiedSource = slot;
                verifiedCut = cut;
            };
            modernShell.BoardView.OnRankCollectArrived += added =>
            {
                modernRankRoundCollected += Mathf.Max(1, added);
                modernShell.HudView.PulseRankCollect(added);
            };
            modernShell.BoardView.OnQuotaHarvestArrived += () =>
            {
                modernShell.HudView.PulseQuotaHarvest();
            };

            modernShell.HudView.OnHomeClicked += ModernReturnHome;
            modernShell.HudView.OnSettingsClicked += () => SetModernPopup(ModernPopupKind.Settings);
            modernShell.HudView.OnUndoClicked += () =>
            {
                if (verifiedPreview == null) return;
                UndoVerifiedMove();
                modernDeadPopupShown = false;
                modernBoardVersion++;
            };
            modernShell.HudView.OnHintClicked += ModernRequestHint;
            modernShell.HudView.OnAddRopeClicked += ModernRequestAddRope;
            modernShell.HudView.OnRestartClicked += () => SetModernPopup(ModernPopupKind.ConfirmRestart);

            // Wire Finish events
            modernShell.FinishView.OnNextClicked += ModernNextLevel;
            modernShell.FinishView.OnHomeClicked += ModernReturnHome;
            modernShell.FinishView.OnAdRewardClicked += () =>
            {
                if (modernAdClaimed) return;
                modernAdClaimed = true;
                PlayerPrefs.SetInt(RewardKey, PlayerPrefs.GetInt(RewardKey, 0) + 20);
                PlayerPrefs.Save();
                InvalidateProgressCache();
                AudioService.Instance.PlaySfx("coin_fly");
                modernShell.FinishView.Show(BuildFinishSnapshot());
            };

            // Wire Rank events
            modernShell.RankView.OnCloseClicked += () =>
            {
                modernShowingRank = false;
                SyncModernShell(true);
            };
            modernShell.RankView.OnPlayClicked += () =>
            {
                modernShowingRank = false;
                ModernPlayCampaign();
            };
            modernShell.RankView.OnLikeRowClicked += ModernLikeRankMember;
            modernShell.RankView.OnClaimSeasonClicked += () =>
            {
                ClaimSeason();
                InvalidateProgressCache();
                AudioService.Instance.PlaySfx("coin_fly");
                SyncModernShell(true);
            };

            // Wire Popups events
            modernShell.PopupsView.OnClosePopup += () => SetModernPopup(ModernPopupKind.None);
            modernShell.PopupsView.OnConfirmRestart += () =>
            {
                SetModernPopup(ModernPopupKind.None);
                ModernRestartBoard();
            };
            modernShell.PopupsView.OnDeadUndo += () =>
            {
                SetModernPopup(ModernPopupKind.None);
                if (verifiedPreview != null && verifiedPreview.CanUndo)
                {
                    UndoVerifiedMove();
                    modernDeadPopupShown = false;
                    modernBoardVersion++;
                }
            };
            modernShell.PopupsView.OnDeadAddRope += () =>
            {
                SetModernPopup(ModernPopupKind.None);
                ModernRequestAddRope();
            };
            modernShell.PopupsView.OnPlaySpecialChallenge += ModernPlaySpecialChallenge;
            modernShell.PopupsView.OnClaimSpecial += ModernClaimSpecialReward;
            modernShell.PopupsView.OnClaimDailyCheckIn += ModernClaimDailyCheckIn;
            modernShell.PopupsView.OnToggleSfx += enabled => AudioService.Instance.SetSfxEnabled(enabled);
            modernShell.PopupsView.OnToggleMusic += enabled => AudioService.Instance.SetMusicEnabled(enabled);
            modernShell.PopupsView.OnToggleHaptics += enabled => HapticService.Instance.Enabled = enabled;
            modernShell.PopupsView.OnThemeChanged += ModernSetTheme;
            modernShell.PopupsView.OnFullJuiceChanged += fj =>
            {
                modernShell.BoardView.FullJuiceEnabled = fj;
                HapticService.Instance.ActiveStyle = fj ? HapticService.ShakeStyle.Style1V2 : HapticService.ShakeStyle.Base;
            };

            // Start Godot BGM playlist via AudioService (silencing legacy procedural AudioSource)
            if (music != null) music.Stop();
            AudioService.Instance.PlayMusicPlaylist("bgm1", "bgm2", "bgm3");

            startupDone = true;
            SyncModernShell(true);
        }

        private void ModernBridgeUpdate()
        {
            if (!IsModernBackendActive)
            {
                if (modernShell != null && modernShell.gameObject.activeSelf)
                    modernShell.gameObject.SetActive(false);
                return;
            }

            if (modernShell == null)
                InitModernShell();
            if (modernShell == null) return;
            if (!modernShell.gameObject.activeSelf)
                modernShell.gameObject.SetActive(true);

            SyncModernShell(false);
        }

        private void SyncModernShell(bool force)
        {
            if (modernShell == null) return;
            EnsureFlow();

            ModernScreenKind desired;
            if (modernShowingRank)
            {
                desired = ModernScreenKind.Rank;
            }
            else if (verifiedPreview != null)
            {
                desired = verifiedPreview.Won ? ModernScreenKind.Finish : ModernScreenKind.Board;
            }
            else
            {
                desired = ModernScreenKind.Home;
            }

            int boardHash = verifiedPreview != null
                ? (verifiedPreview.Moves * 397 ^ verifiedPreview.Cups * 17 ^ verifiedOrder.Count * 31 ^ modernBoardVersion ^ (modernHintFrom * 7))
                : 0;

            bool needsRefresh = force || desired != lastModernScreen || (desired == ModernScreenKind.Board && boardHash != lastModernBoardHash);
            if (!needsRefresh) return;

            bool screenChanged = desired != lastModernScreen;
            lastModernScreen = desired;
            lastModernBoardHash = boardHash;

            if (desired == ModernScreenKind.Finish && screenChanged)
                modernAdClaimed = false;

            switch (desired)
            {
                case ModernScreenKind.Home:
                    modernShell.SetScreen(ModernScreenKind.Home, BuildHomeSnapshot());
                    break;
                case ModernScreenKind.Board:
                {
                    var snap = BuildBoardSnapshot();
                    modernShell.SetScreen(ModernScreenKind.Board, null, snap, null, null, modernForceBoardIntro || screenChanged);
                    modernForceBoardIntro = false;
                    modernJustArrived.Clear();
                    if (snap.IsDead && !modernDeadPopupShown)
                    {
                        modernDeadPopupShown = true;
                        SetModernPopup(ModernPopupKind.GameDeadToast);
                    }
                    break;
                }
                case ModernScreenKind.Finish:
                    modernShell.SetScreen(ModernScreenKind.Finish, null, null, BuildFinishSnapshot());
                    break;
                case ModernScreenKind.Rank:
                    modernShell.SetScreen(ModernScreenKind.Rank, null, null, null, BuildRankSnapshot());
                    break;
            }
        }

        private void SetModernPopup(ModernPopupKind popup)
        {
            lastModernPopup = popup;
            if (modernShell != null)
                modernShell.SetPopup(popup, BuildHomeSnapshot(), verifiedPreview != null ? BuildBoardSnapshot() : null);
        }

        public void ModernPlayCampaign()
        {
            EnsureFlow();
            EnsureUnifiedCampaignLoaded();
            EnsureModernRankSeasonReady();
            int nextIdx = NextUnifiedLevelIndex();
            specialMode = false;
            modernShowingRank = false;
            modernDeadPopupShown = false;
            modernForceBoardIntro = true;
            modernRankRoundCollected = 0;
            flow.OpenMode(Mode.Main);
            OpenExpansionSource(0);
            if (Progress.Count > 0 && mainExpansion != null && mainExpansion.levels != null && nextIdx < ExpansionCount)
            {
                // Always launch the Main Campaign level directly (never let an unfinished Special Challenge hijack Main Play!)
                LoadMainExpansion(nextIdx);
            }
            else
            {
                StartVerifiedPreview(false, false);
            }
            modernBoardVersion++;
            SyncModernShell(true);
        }

        public void ModernNextLevel()
        {
            if (ledger != null && !saveFault && ledger.Current.special.phase == SpecialChallenge.Phase.WinPending)
                FinalizeSpecial();
            specialMode = false;
            modernDeadPopupShown = false;
            modernForceBoardIntro = true;
            modernAdClaimed = false;
            modernRankRoundCollected = 0;
            int nextIndex = mainExpansionIndex >= 0 && mainExpansionSource == 0 ? NextUnifiedLevelIndex() : mainExpansionIndex + 1;
            if (mainExpansion != null && mainExpansion.levels != null && nextIndex < ExpansionCount)
            {
                LoadMainExpansion(nextIndex);
            }
            else if (pilotIndex >= 0 && pilotBank != null && pilotIndex + 1 < pilotBank.levels.Length)
            {
                LoadPilot(pilotIndex + 1);
            }
            else
            {
                StartVerifiedPreview(false, false);
            }
            modernBoardVersion++;
            SyncModernShell(true);
        }

        public void ModernReturnHome()
        {
            if (ledger != null && !saveFault && ledger.Current.special.phase == SpecialChallenge.Phase.WinPending)
                FinalizeSpecial();
            specialMode = false;
            modernShowingRank = false;
            modernDeadPopupShown = false;
            SetModernPopup(ModernPopupKind.None);
            mainExpansionPicker = false;
            verifiedPreview = null;
            mainExpansionIndex = -1;
            while (flow != null && flow.CurrentPage != Page.Home) flow.Back();
            SyncModernShell(true);
        }

        public void ModernRestartBoard()
        {
            modernDeadPopupShown = false;
            modernForceBoardIntro = true;
            modernHintFrom = modernHintCut = modernHintTo = -1;
            modernRankRoundCollected = 0;
            verifiedSource = -1;
            verifiedCut = -1;
            RestartCurrentVerifiedLevel();
            modernBoardVersion++;
            SyncModernShell(true);
        }

        public void ModernRequestHint()
        {
            if (verifiedPreview == null || verifiedPreview.Won) return;
            Board.SegmentMove hint;
            bool found = TryVerifiedGuide(out hint);
            if (!found)
            {
                List<Board.SegmentMove> sol;
                if (verifiedPreview.Solve(1500, out sol) == VerifiedSearchStatus.Solved && sol != null && sol.Count > 0)
                {
                    hint = sol[0];
                    found = true;
                }
            }
            if (found)
            {
                modernHintFrom = hint.Source;
                modernHintCut = hint.StartIndex;
                modernHintTo = hint.Destination;
                AudioService.Instance.PlaySfx("juice_pick");
                HapticService.Instance.Trigger(HapticEvent.PickUp);
                modernBoardVersion++;
                SyncModernShell(true);
            }
            else
            {
                AudioService.Instance.PlaySfx("move_rejected");
                modernShell?.HudView?.ShowToast("No direct hint available — try Undo or +Rope!");
            }
        }

        public void ModernRequestAddRope()
        {
            if (verifiedPreview == null || verifiedPreview.Won) return;
            var settings = new VerifiedBoard.AddRopeSettings { UnlockLevel = 1, UsageLimit = 2, Cost = 0 };
            int cap = PlayingLevel != null && PlayingLevel.addRopeCapacity > 0 ? PlayingLevel.addRopeCapacity : 4;
            if (verifiedPreview.AddRope(settings, cap, Mathf.Max(1, CurrentLevelId)) == VerifiedMoveStatus.Applied)
            {
                ShowVerifiedExtraRope();
                modernJustArrived.Add(verifiedPreview.Count - 1);
                modernDeadPopupShown = false;
                AudioService.Instance.PlaySfx("wood_unlock");
                HapticService.Instance.Trigger(HapticEvent.CupDone);
                modernBoardVersion++;
                SyncModernShell(true);
            }
            else
            {
                AudioService.Instance.PlaySfx("move_rejected");
                modernShell?.HudView?.ShowToast("Maximum extra ropes reached");
            }
        }

        public void ModernSetTheme(BoardVisualTheme theme)
        {
            PlayerPrefs.SetInt(VisualThemePrefKey, (int)theme);
            PlayerPrefs.Save();
            if (modernShell != null)
            {
                modernShell.ApplyTheme(theme);
                modernBoardVersion++;
                SyncModernShell(true);
            }
        }

        public void ModernToggleTheme()
        {
            var current = modernShell != null ? modernShell.BoardView.ActiveTheme : BoardVisualTheme.GodotFlower;
            var next = current == BoardVisualTheme.GodotFlower ? BoardVisualTheme.FruitSwipeArt : BoardVisualTheme.GodotFlower;
            ModernSetTheme(next);
        }

        public void ModernOpenRank()
        {
            EnsureModernRankSeasonReady();
            modernShowingRank = true;
            SyncModernShell(true);
        }

        public void ModernOpenStoryAlbum()
        {
            SetModernPopup(ModernPopupKind.StoryAlbum);
        }

        public void ModernPlaySpecialChallenge()
        {
            SetModernPopup(ModernPopupKind.None);
            EnsureFlow();
            EnsureUnifiedCampaignLoaded();
            flow.OpenMode(Mode.Main);
            OpenExpansionSource(0);

            if (ledger != null && !saveFault)
            {
                var tx = ledger.Begin();
                if (tx.special.phase == SpecialChallenge.Phase.Idle)
                {
                    tx.special.instance = "special:direct:" + (tx.special.completed + 1);
                    tx.special.phase = SpecialChallenge.Phase.Playing;
                    tx.special.bank = 0;
                    tx.special.number = tx.special.completed % 200 + 1;
                    tx.special.round = new CampaignRound();
                    Persist(tx);
                }
                LoadSpecial(false);
            }
            else
            {
                PlayNext(NextUnifiedLevelIndex());
            }

            modernShowingRank = false;
            modernDeadPopupShown = false;
            modernForceBoardIntro = true;
            modernRankRoundCollected = 0;
            modernBoardVersion++;
            SyncModernShell(true);
        }

        public void ModernClaimSpecialReward()
        {
            if (ledger != null && !saveFault && ledger.Current.special.phase == SpecialChallenge.Phase.RewardPending)
            {
                ClaimSpecial(ledger.Current.special.instance, 1);
                InvalidateProgressCache();
                AudioService.Instance.PlaySfx("prop_reward_arrive");
                AudioService.Instance.PlaySfx("coin_fly");
            }
            SetModernPopup(ModernPopupKind.None);
            SyncModernShell(true);
        }

        public void ModernClaimDailyCheckIn()
        {
            UpdateCalendar();
            if (Economy.Claim(DateTime.Today))
            {
                claimReady = false;
                InvalidateProgressCache();
                AudioService.Instance.PlaySfx("coin_fly");
                SyncModernShell(true);
                // Refresh open Calendar popup live so the user immediately sees today's checkmark!
                SetModernPopup(ModernPopupKind.DailyCheckIn);
            }
            else
            {
                SetModernPopup(ModernPopupKind.None);
            }
        }

        private void ModernLikeRankMember(int memberId)
        {
            string seasonId = season != null && !string.IsNullOrEmpty(season.id) ? season.id : "local";
            string key = $"SortStreak.Rank.ModernLike.{seasonId}.{memberId}";
            if (PlayerPrefs.GetInt(key, 0) == 0)
            {
                PlayerPrefs.SetInt(key, 1);
                PlayerPrefs.Save();
            }
        }

        private void EnsureModernRankSeasonReady()
        {
            if (PlayerPrefs.GetInt("SortStreak.Rank.Unlocked", 0) == 0)
            {
                PlayerPrefs.SetInt("SortStreak.Rank.Unlocked", 1);
                PlayerPrefs.Save();
            }
            if (EnsureSeason() && season != null)
            {
                bool dirty = false;
                if (!season.guided)
                {
                    season.Begin(RankNow, RankSeason.Collect.ColumnCount, false);
                    PlayerPrefs.SetInt(RankEverPlayed, 1);
                    dirty = true;
                }
                // Ensure seasonal collectible item (elk/tree/snow/gingerbread/bell) is active for Rank Collect!
                if (season.collect == RankSeason.Collect.Original || season.item < 0)
                {
                    season.collect = RankSeason.Collect.ColumnCount;
                    season.item = season.cycle >= 0 ? (season.cycle % RankItems.Length) : 0;
                    dirty = true;
                }
                if (dirty) StoreSeason();
                RefreshScores(RankNow, true);
            }
        }

        private void EnsureModernRankColorForBoard()
        {
            if (!InCampaign || verifiedPreview == null || season == null || season.item < 0) return;
            if (rankColor >= 0) return;
            // Fallback if level has duplicate pot colors so player still gets a live seasonal Rank Collectible on every Campaign level!
            for (int i = 0; i < verifiedOrder.Count; i++)
            {
                var r = verifiedPreview.Get(verifiedOrder[i]);
                if (r != null && r.Target >= 0 && r.Target != sunColor && r.Target != verifiedEventColor)
                {
                    rankColor = r.Target;
                    if (rankBase <= 0) rankBase = Mathf.Max(4, r.Capacity);
                    break;
                }
            }
        }

        /// <summary>
        /// Invoked by AttemptVerified in GameScreen.Verified.cs so both user input and Reflection tests
        /// trigger 100% authentic Godot visual/audio/haptic polish!
        /// </summary>
        private void NotifyModernMoveFx(MoveFxEvent ev)
        {
            if (!IsModernBackendActive || modernShell == null) return;
            if (ev.ArrivalSlots != null)
            {
                for (int i = 0; i < ev.ArrivalSlots.Length; i++)
                    modernJustArrived.Add(ev.ArrivalSlots[i]);
            }
            modernBoardVersion++;
            modernShell.BoardView.PlayMoveEffects(ev);
        }

        private HomeSnapshot BuildHomeSnapshot()
        {
            EnsureUnifiedCampaignLoaded();
            UpdateCalendar();
            int nextIdx = NextUnifiedLevelIndex();
            var nextLv = (Progress.Count > 0 && mainExpansionSource == 0 && mainExpansion != null && mainExpansion.levels != null && nextIdx < ExpansionCount)
                ? CampaignEntry(nextIdx)
                : null;
            int nextLevelNum = nextLv != null ? nextLv.id : 1;
            int levels = Progress.Count > 0 ? Progress.Count : Mathf.Max(1, flow != null ? flow.MainCount : 25);
            int cleared = Progress.Count > 0 ? Progress.Cleared : MainClears;
            int sceneIdx = StoryProgress.CurrentScene(levels, cleared);
            int unlocked = StoryProgress.Unlocked(levels, cleared, sceneIdx);
            int streak = PlayerPrefs.GetInt("SortStreak.WinStreak", 0);

            // Real Special Challenge state from CampaignLedger
            var sp = ledger != null ? ledger.Current.special : null;
            bool spRewardReady = sp != null && sp.phase == SpecialChallenge.Phase.RewardPending;
            string prizeText = "";
            if (spRewardReady)
            {
                var p = sp.prize;
                var parts = new List<string>();
                if (p.coins > 0) parts.Add($"+{p.coins} Coins");
                if (p.undo > 0) parts.Add($"+{p.undo} Undo");
                if (p.hint > 0) parts.Add($"+{p.hint} Hint");
                if (p.rope > 0) parts.Add($"+{p.rope} Rope");
                prizeText = string.Join(", ", parts);
            }

            // Real Rank Position matching ModernRankView
            int rankPos = 1;
            string tierName = "Bronze League";
            if (season != null)
            {
                RefreshScores(RankNow, false);
                if (rankOrder != null)
                {
                    for (int i = 0; i < rankOrder.Length; i++)
                        if (rankOrder[i] == -1) { rankPos = i + 1; break; }
                }
                int tIdx = Mathf.Clamp(season.tier - 1, 0, RankTrophies.Length - 1);
                tierName = char.ToUpperInvariant(RankTrophies[tIdx][0]) + RankTrophies[tIdx].Substring(1) + " League";
            }

            var snap = new HomeSnapshot
            {
                CurrentLevel = nextLevelNum,
                Coins = Economy.Balance,
                WinStreak = streak,
                StreakMultiplier = streak >= 2 ? 2 : 1,
                ChapterIndex = sceneIdx,
                ChapterTitle = sceneIdx >= 0 && sceneIdx < HomeEnglish.Length ? HomeEnglish[sceneIdx] : "Sunny Meadow",
                RevealedHexCount = Mathf.Clamp(unlocked, 0, 25),
                TotalHexCount = 25,
                HasDailyCheckInReady = Economy.CanClaim(DateTime.Today),
                DailyDay = Economy.Day,
                DailyVouchers = Economy.Vouchers,
                HasSpecialChallenge = spRewardReady || HasSpecial(nextLevelNum),
                SpecialProgress = sp != null ? sp.completed : 0,
                SpecialGoal = 1,
                SpecialCompleted = sp != null ? sp.completed : 0,
                SpecialCanClaimReward = spRewardReady,
                SpecialPrizeSummary = prizeText,
                RankPosition = Mathf.Max(1, rankPos),
                RankTierName = tierName,
                TotalLevels = levels,
                ClearedLevels = cleared,
                SoundEnabled = AudioService.Instance.SfxEnabled,
                MusicEnabled = AudioService.Instance.MusicEnabled,
                HapticsEnabled = HapticService.Instance.Enabled
            };

            int chapterCount = Mathf.Clamp(StoryProgress.SceneCount(levels), 1, 8);
            for (int c = 0; c < chapterCount; c++)
            {
                int totalPieces = Mathf.Max(1, StoryProgress.PiecesInScene(levels, c));
                int unlockedPieces = StoryProgress.Unlocked(levels, cleared, c);
                snap.Chapters.Add(new StoryChapterSnapshot
                {
                    Index = c,
                    Title = c < StoryTitles.Length ? StoryTitles[c] : $"Chapter {c + 1}",
                    UnlockedPieces = unlockedPieces,
                    TotalPieces = totalPieces,
                    IsUnlocked = c <= sceneIdx,
                    IsCurrent = c == sceneIdx
                });
            }

            return snap;
        }

        private BoardViewSnapshot BuildBoardSnapshot()
        {
            EnsureModernRankColorForBoard();
            string rkIcon = (InCampaign && season != null && season.item >= 0) ? RankIcon : "";
            var snap = new BoardViewSnapshot
            {
                BoardVersion = modernBoardVersion,
                LevelId = SpecialPlaying ? -(ledger != null ? Mathf.Max(1, ledger.Current.special.number) : 1) : (CurrentLevelId > 0 ? CurrentLevelId : 1),
                Difficulty = PlayingLevel != null ? PlayingLevel.difficulty : 0,
                CupsCollected = verifiedPreview.Cups,
                CupsGoal = Mathf.Max(1, verifiedPreview.Goal),
                Moves = verifiedPreview.Moves,
                Coins = Economy.Balance,
                ComboStreak = verifiedComboStreak,
                IqScore = verifiedRoundScoreIq,
                IsWon = verifiedPreview.Won,
                IsDead = !verifiedPreview.Won && verifiedPosition == VerifiedPositionStatus.NoLegalMove,
                CanUndo = verifiedPreview.CanUndo,
                CanAddRope = verifiedPreview.AddedRopes < 2,
                UndoCount = Economy.Undos,
                HintCount = Economy.Hints,
                AddRopeCount = Economy.Vouchers,
                SelectedSlot = verifiedSource,
                SelectedCut = verifiedCut,
                HintFromSlot = modernHintFrom,
                HintCut = modernHintCut,
                HintToSlot = modernHintTo,
                HeaderTitle = SpecialPlaying
                    ? $"Special Challenge #{(ledger != null ? Mathf.Max(1, ledger.Current.special.number) : 1)}"
                    : $"Level {Mathf.Max(1, CurrentLevelId)}",
                ToastMessage = Time.unscaledTime < messageUntil ? verifiedMessage : "",
                RankCollectColor = InCampaign ? rankColor : -1,
                RankCollectIcon = rkIcon,
                RankSeasonScore = season != null ? season.score : 0,
                RankRoundCollected = modernRankRoundCollected,
                RankBasePoints = rankBase
            };

            for (int i = 0; i < verifiedOrder.Count; i++)
            {
                int slotId = verifiedOrder[i];
                var rope = verifiedPreview.Get(slotId);
                if (rope == null) continue;

                int n = rope.Count;
                var flowers = new int[n];
                var covered = new bool[n];
                var ice = new bool[n];
                for (int f = 0; f < n; f++)
                {
                    flowers[f] = rope.At(f);
                    covered[f] = rope.IsCovered(f);
                    ice[f] = rope.IsIceCube(f);
                }

                snap.Columns.Add(new ColumnSnapshot
                {
                    SlotId = slotId,
                    DisplayIndex = i,
                    Capacity = rope.Capacity,
                    TargetColor = rope.Target,
                    Flowers = flowers,
                    Covered = covered,
                    Ice = ice,
                    IsLocked = rope.Condition != VerifiedBoard.LockCondition.None,
                    LockRemaining = Mathf.Max(0, rope.Threshold - verifiedPreview.Cups),
                    LockTargetColor = rope.Condition == VerifiedBoard.LockCondition.CollectType ? rope.LockValue : -1,
                    IsFrozenPot = rope.FrozenPot,
                    IsSunPot = rope.SunPot,
                    JustArrived = modernJustArrived.Contains(slotId)
                });
            }

            return snap;
        }

        private FinishSnapshot BuildFinishSnapshot()
        {
            int streak = PlayerPrefs.GetInt("SortStreak.WinStreak", 1);
            int baseCoins = Mathf.Max(10, finishCoins);
            return new FinishSnapshot
            {
                LevelId = Mathf.Max(1, CurrentLevelId),
                Difficulty = PlayingLevel != null ? PlayingLevel.difficulty : 0,
                BaseCoins = baseCoins,
                StreakBonusCoins = streak >= 2 ? baseCoins : 0,
                AdBonusCoins = 20,
                Moves = verifiedPreview != null ? verifiedPreview.Moves : 0,
                Seconds = Mathf.Max(5, Mathf.RoundToInt(Time.unscaledTime - verifiedStartedAt)),
                StreakCount = Mathf.Max(1, streak),
                IqScore = verifiedRoundScoreIq,
                CanClaimAdReward = true,
                AdRewardClaimed = modernAdClaimed,
                IsCoinBonusLevel = false,
                RankAward = rankAward,
                RankBefore = rankBefore > 0 ? rankBefore : 1,
                RankAfter = rankAfter > 0 ? rankAfter : 1,
                RankMultiplier = season != null ? Mathf.Max(1, season.multiplier) : 1,
                RankCollectIcon = season != null ? RankIcon : "elk"
            };
        }

        private RankSnapshot BuildRankSnapshot()
        {
            EnsureModernRankSeasonReady();

            if (season != null && opponents != null && rankOrder != null && rankScores != null)
            {
                int tIdx = Mathf.Clamp(season.tier - 1, 0, RankTrophies.Length - 1);
                string tierTitle = char.ToUpperInvariant(RankTrophies[tIdx][0]) + RankTrophies[tIdx].Substring(1) + " League";
                int playerRank = 1;
                for (int i = 0; i < rankOrder.Length; i++)
                    if (rankOrder[i] == -1) { playerRank = i + 1; break; }

                bool finished = season.finalPosition > 0 || RankNow >= season.end;
                var snap = new RankSnapshot
                {
                    TierName = tierTitle,
                    CollectIcon = RankIcon,
                    PlayerRank = playerRank,
                    PreviousPlayerRank = playerRank,
                    PlayerScore = season.score,
                    SeasonDaysLeft = Mathf.Max(0, (int)System.TimeSpan.FromMilliseconds(System.Math.Max(0, season.end - RankNow)).TotalDays),
                    CountdownText = finished ? "Season Finished!" : ("Ends in " + RankTime()),
                    SeasonFinished = finished,
                    CanClaimSeasonReward = !season.claimed && season.finalPosition > 0 && RankNow >= season.end
                };

                // Include ALL players in the league (50/50) so "You" is NEVER cut off at rank #31..#50!
                int rowLimit = rankOrder.Length;
                for (int i = 0; i < rowLimit; i++)
                {
                    int member = rankOrder[i];
                    bool isPlayer = member == -1;
                    string name = isPlayer ? "You" : RankName(member);
                    int score = isPlayer ? season.score : rankScores[member];
                    string likeKey = $"SortStreak.Rank.ModernLike.{season.id}.{member}";
                    bool liked = PlayerPrefs.GetInt(likeKey, 0) != 0;
                    int baseLikes = isPlayer ? 5 : Mathf.Max(1, 14 - i / 2);

                    snap.Rows.Add(new RankRowSnapshot
                    {
                        MemberId = member,
                        Rank = i + 1,
                        Name = name,
                        Score = score,
                        IsPlayer = isPlayer,
                        Likes = baseLikes + (liked ? 1 : 0),
                        LikedByPlayer = liked
                    });
                }
                return snap;
            }

            // Fallback if RankSeason unavailable
            var fallback = new RankSnapshot
            {
                TierName = "Bronze League",
                PlayerRank = 1,
                PreviousPlayerRank = 1,
                PlayerScore = PlayerPrefs.GetInt(CupsKey, 0),
                CountdownText = "48:00:00"
            };
            fallback.Rows.Add(new RankRowSnapshot { MemberId = -1, Rank = 1, Name = "You", Score = fallback.PlayerScore, IsPlayer = true, Likes = 1 });
            return fallback;
        }
    }
}
