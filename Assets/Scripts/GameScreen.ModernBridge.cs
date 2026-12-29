using System;
using System.Collections.Generic;
using SortStreak.Ads;
using SortStreak.Modern;
using SortStreak.Polish;
using SortStreak.Tower;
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
        private bool modernAdClaimed;
        private bool modernForceBoardIntro;
        private int modernHintFrom = -1;
        private int modernHintCut = -1;
        private int modernHintTo = -1;
        private int modernRankRoundCollected;
        private int modernRankGiftSlot = -1;
        private bool modernRankFlySequenceActive;
        private Coroutine modernRankFlyRoutine;
        private readonly HashSet<int> modernJustArrived = new HashSet<int>();
        private readonly BloomTowerStore bloomTowerStore = new BloomTowerStore();
        private bool bloomTowerWinAppliedForLevel;
        private bool bloomTowerPresentationActive;

        public bool IsModernBackendActive =>
            renderBackend == RenderBackendMode.ModernUGUI && CaptureRenderTarget == null;

        public ModernShellController ModernShell => modernShell;

        private const string VisualThemePrefKey = "SortStreak.VisualTheme";
        private const string FirstTimeEnteredKey = "SortStreak.FirstTimeLevel1Entered";
        private bool modernTutorialActive;
        private bool tutorialIntroPending;

        private void InitModernShell()
        {
            if (!IsModernBackendActive || modernShell != null) return;

            EnsureFlow();
            UiViewportMetrics.InitializeBannerSlot();
            var shellGo = new GameObject("ModernShellController");
            // Keep at world origin (0,0,0), NOT parented under the Camera GameObject at z=-10!
            shellGo.transform.position = Vector3.zero;
            modernShell = shellGo.AddComponent<ModernShellController>();
            modernShell.Initialize(GetComponent<Camera>() ?? Camera.main);

            // Always lock to Fruit theme (Flower theme hidden)
            PlayerPrefs.SetInt(VisualThemePrefKey, (int)BoardVisualTheme.FruitSwipeArt);
            modernShell.ApplyTheme(BoardVisualTheme.FruitSwipeArt);

            // Boot AdMob + Godot AdManager (AdMob-only, MAX skipped per Ads/ads.txt + GodotAds)
            var ads = GodotAdManager.Instance;
            ads.OnAoaBackdropRequested += visible => modernShell?.LoadingView?.SetFlashBackdropVisible(visible);
            RankUnlockConfig.OnRemoteTimingChanged += HandleRankUnlockTimingChanged;

            // Wire Home events
            modernShell.HomeView.OnPlayClicked += ModernPlayCampaign;
            modernShell.HomeView.OnRankClicked += ModernOpenRank;
            modernShell.HomeView.OnSpecialClicked += ModernOpenTower;
            modernShell.HomeView.OnStoryAlbumClicked += ModernOpenStoryAlbum;
            modernShell.HomeView.OnSceneGiftClicked += PreviewSceneGift;
            modernShell.PopupsView.OnClaimSceneGift += ClaimSceneGift;
            modernShell.HomeView.OnSettingsClicked += () => SetModernPopup(ModernPopupKind.Settings);
            modernShell.HomeView.OnShopClicked += () => modernShell?.ShopView?.Show("home");
            modernShell.HudView.OnShopClicked += () => modernShell?.ShopView?.Show("hud");
            if (modernShell.ShopView != null)
            {
                modernShell.ShopView.OnShopEconomyChanged += () =>
                {
                    InvalidateProgressCache();
                    SyncModernShell(true);
                };
                modernShell.ShopView.OnClosed += () =>
                {
                    InvalidateProgressCache();
                    SyncModernShell(true);
                };
            }
#if UNITY_EDITOR || SORTSTREAK_QA_TEST
            modernShell.HomeView.OnQaPickerClicked += () => modernShell.QaOverlay?.Show(Mathf.Max(1, NextUnifiedLevelIndex() + 1));
            modernShell.HudView.OnQaPickerClicked += () => modernShell.QaOverlay?.Show(Mathf.Max(1, CurrentLevelId));
            modernShell.HudView.OnQaAutoWinClicked += ModernQaAutoWin;
            if (modernShell.QaOverlay != null)
                modernShell.QaOverlay.OnJumpLevelRequested += ModernQaJumpToLevel;
#endif

            // Wire Tower Pass events (1:1 Godot BloomTower)
            modernShell.TowerView.OnCloseClicked += () =>
            {
                modernShell.TowerView.Hide();
                SyncModernShell(true);
                modernShell.PlayIconEntrance();
            };
            modernShell.TowerView.OnPlayChallengeClicked += () =>
            {
                modernShell.TowerView.Hide();
                ModernPlayCampaign();
            };
            modernShell.TowerView.OnClaimRewardRequested += ModernClaimTowerReward;
            modernShell.TowerView.OnCompleteNextLevelClicked += () =>
            {
                modernShell.TowerView.Hide();
                ModernNextLevel();
            };

            // Wire Board & HUD events
            modernShell.BoardView.GetQuotaSlotTargetWorld = modernShell.HudView.GetRankGiftSlotWorldPos;
            modernShell.BoardView.OnMoveRequested += RequestBoardMove;
            modernShell.HudView.OnTutorialAccepted += () =>
            {
                if (!modernTutorialActive || !tutorialIntroPending || !InCampaign) return;
                PlayerPrefs.SetInt(TutorialKey + ".Intro", 1);
                PlayerPrefs.Save();
                tutorialIntroPending = false;
                if (CurrentLevelId == RankUnlockConfig.DefaultLevel) modernTutorialActive = false;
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
            modernShell.BoardView.OnQuotaHarvestArrived += snap =>
            {
                modernShell.HudView.SyncQuota(snap, modernShell.BoardView.QuotaDisplayLimit);
                modernShell.HudView.PulseQuotaHarvest();
            };

            modernShell.HudView.OnHomeClicked += ModernReturnHome;
            modernShell.HudView.OnSettingsClicked += () => SetModernPopup(ModernPopupKind.Settings);
            modernShell.HudView.OnUndoClicked += ModernRequestUndo;
            modernShell.HudView.OnHintClicked += ModernRequestHint;
            modernShell.HudView.OnAddRopeClicked += ModernRequestAddRope;
            modernShell.HudView.OnRestartClicked += () => SetModernPopup(ModernPopupKind.ConfirmRestart);

            // Wire Finish events (1:1 Godot InterstitialGateStep on NEXT + finish_ad_reward rewarded video)
            modernShell.FinishView.OnFinishPresented += snap =>
            {
#if UNITY_ANDROID || UNITY_EDITOR
                if (snap == null || snap.LevelId < 5 || snap.IsPreviewMode || snap.IsCoinBonusLevel ||
                    !InCampaign || !AllowRewards || ModernPopupsView.RateUsShown ||
                    modernShell.ActivePopup != ModernPopupKind.None ||
                    Application.internetReachability == NetworkReachability.NotReachable) return;
                SetModernPopup(ModernPopupKind.RateUs);
#endif
            };
            modernShell.FinishView.OnNextClicked += () =>
            {
                int wonLv = Mathf.Max(1, CurrentLevelId);
                GodotAdManager.Instance.ShowInterstitialGameEnd(wonLv, () =>
                {
                    GodotAdManager.Instance.TryShowCollapsibleBanner(wonLv, "level_end");
                    ModernNextLevel();
                });
            };
            modernShell.FinishView.OnHomeClicked += ModernReturnHome;
            modernShell.FinishView.OnPreviewRerollClicked += ModernRerollFinishPreview;
            modernShell.FinishView.OnPreviewCloseClicked += ModernCloseFinishPreview;
            modernShell.FinishView.OnAdRewardClicked += (rewardKind, rewardCount) =>
            {
                if (modernShowingFinishPreview)
                {
                    modernShell.FinishView.MarkAdRewardClaimed(PlayerPrefs.GetInt(RewardKey, 0));
                    return;
                }
                if (modernAdClaimed) return;
                modernShell.FinishView.SetFinishAdBusy(true);
                GodotAdManager.Instance.ShowRewarded(GodotAdManager.PosFinishAdReward, earned =>
                {
                    if (modernShell == null || modernShell.FinishView == null) return;
                    modernShell.FinishView.SetFinishAdBusy(false);
                    if (!earned || modernAdClaimed) return;
                    GrantFinishAdReward(rewardKind, rewardCount);
                }, null); // Exact Godot: finish_ad_reward passes NO late-reward callback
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
            modernShell.RankView.OnSeasonExpired += () => SyncModernShell(true);
            modernShell.RankView.OnClaimSeasonClicked += () =>
            {
                int before = Economy.Balance;
                ClaimSeason();
                InvalidateProgressCache();
                if (Economy.Balance > before) AudioService.Instance.PlaySfx("rank_season_win", .65f);
                modernShell.CoinFlights.Play(Economy.Balance - before, modernShell.RankView.ClaimSource);
                SyncModernShell(true);
            };

            // Wire Popups events
            modernShell.PopupsView.OnClosePopup += () =>
            {
                bool sceneReward = lastModernPopup == ModernPopupKind.SceneComplete;
                bool rating = lastModernPopup == ModernPopupKind.RateUs;
                SetModernPopup(ModernPopupKind.None);
                if (rating) return;
                if (sceneReward)
                {
                    SyncModernShell(true);
                    return;
                }
                GodotAdManager.Instance.TryShowCollapsibleBanner(Mathf.Max(1, CurrentLevelId), "popup_close");
            };
            modernShell.PopupsView.OnConfirmRestart += () =>
            {
                SetModernPopup(ModernPopupKind.None);
                ModernRestartBoard();
            };
            modernShell.PopupsView.OnKeepStreakRestart += ModernRestartBoardKeepStreak;
            modernShell.PopupsView.OnPlaySpecialChallenge += ModernPlaySpecialChallenge;
            modernShell.PopupsView.OnClaimSpecial += () => ModernClaimSpecialReward(1);
            modernShell.PopupsView.OnClaimSpecialDouble += () =>
            {
                GodotAdManager.Instance.ShowRewarded(GodotAdManager.PosSpecialChallenge, earned =>
                {
                    if (earned) ModernClaimSpecialReward(2);
                }, null); // Exact Godot special_challenge_claim_flow.gd: x2 reward, no late callback
            };
            modernShell.PopupsView.OnClaimDailyCheckIn += ModernClaimDailyCheckIn;
            modernShell.PopupsView.OnToggleSfx += enabled => AudioService.Instance.SetSfxEnabled(enabled);
            modernShell.PopupsView.OnToggleMusic += enabled => AudioService.Instance.SetMusicEnabled(enabled);
            modernShell.PopupsView.OnToggleHaptics += enabled => HapticService.Instance.Enabled = enabled;
            modernShell.PopupsView.OnThemeChanged += ModernSetTheme;
            modernShell.PopupsView.OnLanguageChanged += _ => SyncModernShell(true);
            modernShell.PopupsView.OnFullJuiceChanged += fj =>
            {
                modernShell.BoardView.FullJuiceEnabled = fj;
                HapticService.Instance.ActiveStyle = fj ? HapticService.ShakeStyle.Style1V2 : HapticService.ShakeStyle.Base;
            };

            // Start Godot BGM playlist via AudioService (silencing legacy procedural AudioSource)
            if (music != null) music.Stop();
            AudioService.Instance.PlayMusicPlaylist("bgm1", "bgm2", "bgm3");

            startupDone = true;

            // First-time launch: enter Level 1 directly behind the Loading Screen (with interactive Tutorial!)
            if (ShouldAutoEnterFirstLevel())
            {
                ModernPlayCampaign();
                if (verifiedPreview != null && CurrentLevelId == 1)
                {
                    PlayerPrefs.SetInt(FirstTimeEnteredKey, 1);
                    PlayerPrefs.Save();
                }
            }
            else
            {
                SyncModernShell(true);
            }

            // Run Splash Loading screen (loading_bg.png + localized sleep tip) tied directly to Flash Ad (AOA) launch flow
            if (modernShell.LoadingView != null)
                modernShell.LoadingView.RunBootSequence(Mathf.Max(1, CurrentLevelId), modernShell.PlayIconEntrance);
            else
                GodotAdManager.Instance.TryShowAppOpenOnLaunch(Mathf.Max(1, CurrentLevelId));
        }

        private void GrantFinishAdReward(string rewardKind, int rewardCount)
        {
            int before = Economy.Balance;
            modernAdClaimed = true;
            int safeCount = Mathf.Max(1, rewardCount);
            if (rewardKind == "hint")
            {
                int next = Economy.Hints + safeCount;
                PlayerPrefs.SetInt(RewardEconomy.HintStock, next);
                GodotAdManager.Instance.TrackPropGetFromAd("hint", safeCount, next);
            }
            else if (rewardKind == "undo")
            {
                int next = Economy.Undos + safeCount;
                PlayerPrefs.SetInt(RewardEconomy.UndoStock, next);
                GodotAdManager.Instance.TrackPropGetFromAd("undo", safeCount, next);
            }
            else if (rewardKind == "rope")
            {
                int next = Economy.Vouchers + safeCount;
                PlayerPrefs.SetInt(RewardEconomy.Tickets, next);
                GodotAdManager.Instance.TrackPropGetFromAd("rope", safeCount, next);
            }
            else
            {
                PlayerPrefs.SetInt(RewardKey, PlayerPrefs.GetInt(RewardKey, 0) + safeCount);
            }
            PlayerPrefs.Save();
            InvalidateProgressCache();
            modernShell.CoinFlights.Play(Economy.Balance - before, modernShell.FinishView.AdCoinSource);
            modernShell.FinishView.MarkAdRewardClaimed(PlayerPrefs.GetInt(RewardKey, 0));
            if (modernShell.HudView != null && verifiedPreview != null)
                modernShell.HudView.Sync(BuildBoardSnapshot(), modernShell.BoardView.QuotaDisplayLimit);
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

            bool newRankDay = verifiedPreview == null && season != null && RankNow >= season.end &&
                !season.claimed && !season.pending;
            SyncModernShell(newRankDay);
        }

        private void SyncModernShell(bool force)
        {
            if (modernShell == null || modernShowingFinishPreview) return;
            EnsureFlow();

            ModernScreenKind desired;
            if (modernShowingRank)
            {
                desired = ModernScreenKind.Rank;
            }
            else if (verifiedPreview != null)
            {
                bool waitForBasket = lastModernScreen == ModernScreenKind.Board && modernShell.BoardView.WaitingForFinish;
                desired = verifiedPreview.Won && !waitForBasket ? ModernScreenKind.Finish : ModernScreenKind.Board;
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
            {
                modernAdClaimed = false;
                GodotAdManager.Instance.HideBanner();
                GodotAdManager.Instance.NotifyLevelWon(Mathf.Max(1, CurrentLevelId));

                // Exact 1:1 Godot GameEndFlow: RankCollectFlyStep runs BEFORE ShowFinishDialogStep!
                if (RankUnlocked && !modernRankFlySequenceActive && rankAward > 0 && season != null && season.item >= 0)
                {
                    modernRankFlySequenceActive = true;
                    // Refresh board/HUD one last time so the gift box is visible in QuotaTray
                    modernShell.SetScreen(ModernScreenKind.Board, null, BuildBoardSnapshot(), null, null, false);
                    if (modernRankFlyRoutine != null) StopCoroutine(modernRankFlyRoutine);
                    modernRankFlyRoutine = StartCoroutine(PlayGodotWinRankCollectSequence());
                    return;
                }

            }

            // Keep the finish timeline running through config and inventory refreshes.
            if (desired == ModernScreenKind.Finish && (modernRankFlySequenceActive ||
                bloomTowerPresentationActive || modernShell.FinishView.IsShowingFinish))
                return;

            switch (desired)
            {
                case ModernScreenKind.Home:
                    if (screenChanged) GodotAdManager.Instance.HideBanner();
                    modernShell.SetScreen(ModernScreenKind.Home, BuildHomeSnapshot());
                    break;
                case ModernScreenKind.Board:
                {
                    var snap = BuildBoardSnapshot();
                    bool enteringBoard = modernForceBoardIntro || screenChanged;
                    modernShell.SetScreen(ModernScreenKind.Board, null, snap, null, null, enteringBoard);
                    if (enteringBoard)
                    {
                        int maxRows = 4;
                        for (int c = 0; c < snap.Columns.Count; c++)
                            if (snap.Columns[c].Capacity > maxRows) maxRows = snap.Columns[c].Capacity;
                        GodotAdManager.Instance.SyncGamePageBanner(Mathf.Max(1, CurrentLevelId), SpecialPlaying, maxRows);
                    }
                    modernForceBoardIntro = false;
                    modernJustArrived.Clear();
                    break;
                }
                case ModernScreenKind.Finish:
                    ShowModernWin();
                    break;
                case ModernScreenKind.Rank:
                    if (screenChanged) GodotAdManager.Instance.HideBanner();
                    modernShell.SetScreen(ModernScreenKind.Rank, null, null, null, BuildRankSnapshot());
                    break;
            }
        }

        private System.Collections.IEnumerator PlayGodotWinRankCollectSequence()
        {
            // The shared finish gate already waited for the last basket to settle.
            if (modernShell == null || modernShell.HudView == null || modernShell.BoardView == null || verifiedPreview == null || !verifiedPreview.Won)
            {
                CancelWinRankCollectSequence();
                yield break;
            }

            int awarded = Mathf.Max(1, rankAward);
            int scoreBefore = season != null ? Mathf.Max(0, season.score - awarded) : 0;
            string iconName = season != null ? RankIcon : RankSeason.ParrotIcon;

            // 1. Slide RankCollectBar IN from right edge (0.30s Cubic Out)
            yield return modernShell.HudView.ShowRankBarSlideIn(iconName, scoreBefore, 0.30f);

            // 2. Fly collectibles from the rank slot in QuotaTray -> RankCollectBar icon
            bool allArrived = false;
            Vector3 fromWorld = modernShell.HudView.GetRankGiftSlotWorldPos(modernRankGiftSlot);
            modernShell.BoardView.PlayWinRankCollectFly(
                fromWorld,
                awarded,
                iconName,
                progress => modernShell.HudView.ImpactRankCollect(scoreBefore + progress),
                () => allArrived = true);

            float timeout = Time.realtimeSinceStartup + 4.0f;
            while (!allArrived && Time.realtimeSinceStartup < timeout)
                yield return null;

            modernShell.HudView.ImpactRankCollect(scoreBefore + awarded);

            // 3. Float "+N" upward (0.65s Quad Out) and slide RankCollectBar OUT to right edge (0.30s Cubic In)
            yield return modernShell.HudView.FloatDeltaAndHideRankBar(awarded);

            modernRankFlySequenceActive = false;
            modernRankFlyRoutine = null;

            if (verifiedPreview != null && verifiedPreview.Won && modernShell != null)
            {
                if (!bloomTowerPresentationActive)
                    ShowModernWin();
            }
        }

        private void CancelWinRankCollectSequence()
        {
            if (modernRankFlyRoutine != null)
            {
                StopCoroutine(modernRankFlyRoutine);
                modernRankFlyRoutine = null;
            }
            modernRankFlySequenceActive = false;
            modernShell?.HudView?.HideRankBarImmediate();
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
            modernForceBoardIntro = true;
            modernRankRoundCollected = 0;
            modernRankGiftSlot = -1;
            CancelWinRankCollectSequence();
            bloomTowerWinAppliedForLevel = false;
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
            RefreshBoardTutorial();
            modernBoardVersion++;
            SyncModernShell(true);
        }

        [ContextMenu("QA: Play Level 1 Tutorial")]
        public void ModernPlayTestLevel1()
        {
            EnsureFlow();
            EnsureUnifiedCampaignLoaded();
            EnsureModernRankSeasonReady();
            specialMode = false;
            modernShowingRank = false;
            modernForceBoardIntro = true;
            modernRankRoundCollected = 0;
            modernHintFrom = modernHintCut = modernHintTo = -1;
            bloomTowerWinAppliedForLevel = false;
            flow.OpenMode(Mode.Main);
            OpenExpansionSource(0);
            if (mainExpansion != null && mainExpansion.levels != null && ExpansionCount > 0)
                LoadMainExpansion(0);
            else
                StartVerifiedPreview(false, false);
            RefreshBoardTutorial();
            modernBoardVersion++;
            SyncModernShell(true);
        }

#if UNITY_EDITOR || SORTSTREAK_QA_TEST
        /// <summary>
        /// QA Test Mode: instantly wins the active level using the real Campaign/Special/Tower/Rank/Finish win pipeline.
        /// </summary>
        public void ModernQaAutoWin()
        {
            if (verifiedPreview == null || verifiedPreview.Won) return;

            // Fill remaining quota basket colors visually from active board columns
            int need = Mathf.Max(0, verifiedPreview.Goal - quotaColors.Count);
            for (int i = 0; i < need; i++)
            {
                int pickColor = i % 6;
                if (i < verifiedOrder.Count)
                {
                    var r = verifiedPreview.Get(verifiedOrder[i]);
                    if (r != null && r.Target >= 0) pickColor = r.Target;
                    else if (r != null && r.Count > 0) pickColor = r.At(0);
                }
                quotaColors.Add(pickColor);
            }

            int before = Economy.Balance;
            verifiedPreview.ForceWinForQa();
            if (AllowRewards && mainExpansionIndex >= 0)
            {
                string clearKey = MainExpansionClearKey(CurrentLevelId);
                if (SpecialPlaying)
                {
                    FinalizeSpecial();
                }
                else if (InCampaign)
                {
                    CommitCampaignWin(false);
                }
                else
                {
                    verifiedLastWinWasFirstClear = CampaignProgress.AwardFirstClear(clearKey, RewardKey,
                        PlayerPrefs.GetInt, PlayerPrefs.SetInt, PlayerPrefs.Save);
                    finishCoins = verifiedLastWinWasFirstClear ? 10 : 0;
                }
                InvalidateProgressCache();
            }

            modernShell.CoinFlights.HoldWin(Economy.Balance - before);
            RefreshVerifiedStateCache();
            modernHintFrom = modernHintCut = modernHintTo = -1;
            modernBoardVersion++;
            SyncModernShell(true);
        }

        /// <summary>
        /// QA Test Mode: jump directly to any level 1..999 (optionally syncing cleared progress up to targetLevel - 1
        /// so Rank / Bloom Tower / Story unlock conditions match that level accurately).
        /// </summary>
        public void ModernQaJumpToLevel(int targetLevel, bool syncProgress)
        {
            int clamped = Mathf.Clamp(targetLevel, 1, 999);
            EnsureFlow();
            EnsureUnifiedCampaignLoaded();

            if (syncProgress)
            {
                int maxAuthored = mainExpansion != null && mainExpansion.levels != null ? mainExpansion.levels.Length : 200;
                for (int id = 1; id <= maxAuthored; id++)
                {
                    string key = MainExpansionClearKey(id);
                    if (id < clamped)
                        PlayerPrefs.SetInt(key, 1);
                    else
                        PlayerPrefs.DeleteKey(key);
                }
                if (clamped > maxAuthored)
                    PlayerPrefs.SetInt(CampaignGenerator.Frontier, clamped - 1);
                else
                    PlayerPrefs.DeleteKey(CampaignGenerator.Frontier);

                if (clamped < RankUnlockConfig.Level)
                {
                    PlayerPrefs.DeleteKey("SortStreak.Rank.Unlocked");
                    PlayerPrefs.DeleteKey(SeasonKey);
                    PlayerPrefs.DeleteKey(RankEverPlayed);
                    season = null;
                    rankLoaded = false;
                }
                PlayerPrefs.Save();
                InvalidateProgressCache();
            }

            EnsureModernRankSeasonReady();
            specialMode = false;
            modernShowingRank = false;
            modernForceBoardIntro = true;
            modernAdClaimed = false;
            modernRankRoundCollected = 0;
            modernRankGiftSlot = -1;
            modernHintFrom = modernHintCut = modernHintTo = -1;
            CancelWinRankCollectSequence();
            bloomTowerWinAppliedForLevel = false;
            SetModernPopup(ModernPopupKind.None);

            flow.OpenMode(Mode.Main);
            OpenExpansionSource(0);
            LoadMainExpansion(clamped - 1);

            RefreshBoardTutorial();
            modernBoardVersion++;
            SyncModernShell(true);
        }
#endif

        private bool ShouldAutoEnterFirstLevel()
        {
            if (PlayerPrefs.GetInt(FirstTimeEnteredKey, 0) != 0) return false;
            EnsureFlow();
            EnsureUnifiedCampaignLoaded();
            int cleared = Progress.Count > 0 ? Progress.Cleared : MainClears;
            return cleared <= 0 && NextUnifiedLevelIndex() == 0;
        }

        private BoosterLesson LevelBoosterLesson => CurrentLevelId switch
        {
            RewardEconomy.HintUnlockLevel => BoosterLesson.Hint,
            RewardEconomy.RopeUnlockLevel => BoosterLesson.AddRope,
            _ => BoosterLesson.None
        };
        private BoosterLesson GuidedBooster => modernTutorialActive && InCampaign ? LevelBoosterLesson : BoosterLesson.None;
        private string TutorialKey => (LevelBoosterLesson == BoosterLesson.None
            ? "SortStreak.GuidedMechanic." : "SortStreak.GuidedBooster.") + CurrentLevelId;

        private void RequestBoardMove(int from, int cut, int to)
        {
            if (verifiedPreview == null || verifiedPreview.Won || (modernTutorialActive && tutorialIntroPending)
                || GuidedBooster != BoosterLesson.None) return;
            if (modernTutorialActive && (from != modernHintFrom || cut != modernHintCut || to != modernHintTo))
            {
                AudioService.Instance.PlaySfx("move_rejected");
                ClearVerifiedSelection();
            }
            else
            {
                modernHintFrom = modernHintCut = modernHintTo = -1;
                int before = Economy.Balance;
                AttemptVerified(from, cut, to);
                int earned = Economy.Balance - before;
                if (verifiedPreview.Won) modernShell.CoinFlights.HoldWin(earned);
                else modernShell.CoinFlights.Play(earned, modernShell.HudView.QuotaCounter);
                RefreshBoardTutorial();
            }
            modernBoardVersion++;
            SyncModernShell(true);
        }

        private void RefreshBoardTutorial()
        {
            modernTutorialActive = tutorialIntroPending = false;
            modernHintFrom = modernHintCut = modernHintTo = -1;
            if (!InCampaign || verifiedPreview.Won || verifiedPreview.AddedRopes != 0 ||
                verifiedPosition == VerifiedPositionStatus.NoLegalMove) return;

            if (CurrentLevelId == RankUnlockConfig.DefaultLevel && rankEvent != null && rankColor >= 0)
            {
                modernTutorialActive = tutorialIntroPending =
                    verifiedPreview.Moves == 0 && PlayerPrefs.GetInt(TutorialKey + ".Intro") == 0;
                return;
            }

            if (LevelBoosterLesson != BoosterLesson.None)
            {
                // Never force a purchase, an ad or a move on an interrupted board.
                if (verifiedPreview.Moves != 0 || accepted.Count != 0 || PlayerPrefs.GetInt(TutorialKey) != 0) return;
                modernTutorialActive = LevelBoosterLesson == BoosterLesson.Hint ? !HintLocked : CanAddLevelRope;
                tutorialIntroPending = modernTutorialActive && PlayerPrefs.GetInt(TutorialKey + ".Intro") == 0;
                return;
            }

            bool present = CurrentLevelId switch
            {
                1 => verifiedPreview.Cups == 0,
                6 => verifiedPreview.ContainsCoveredFlowers(),
                11 => verifiedOrder.Exists(i => verifiedPreview.Get(i)?.Condition == VerifiedBoard.LockCondition.CollectType),
                21 => verifiedOrder.Exists(i => verifiedPreview.Get(i)?.Condition == VerifiedBoard.LockCondition.CollectCount),
                26 => CountBoardIce() > 0,
                41 => sunColor >= 0 && verifiedOrder.Exists(i => verifiedPreview.Get(i)?.FrozenPot == true),
                _ => false
            };
            if (!present || PlayerPrefs.GetInt(TutorialKey) != 0) return;

            // Follow only the authored lesson prefix. Never choose a move by looking
            // at hidden fruit, or force a saved game that already took a different path.
            var guide = PlayingLevel.guide;
            int step = verifiedPreview.Moves;
            if (guide == null || step >= guide.Length || guide[step] == null || step != accepted.Count) return;
            for (int i = 0; i < step; i++)
            {
                var action = accepted[i];
                if (action.source != guide[i].source || action.cut != guide[i].cut ||
                    action.target != guide[i].destination) return;
            }
            var move = guide[step].Move;
            if (verifiedPreview.Inspect(move) != VerifiedMoveStatus.Applied) return;
            modernHintFrom = move.Source;
            modernHintCut = move.StartIndex;
            modernHintTo = move.Destination;
            modernTutorialActive = true;
            tutorialIntroPending = step == 0 && PlayerPrefs.GetInt(TutorialKey + ".Intro") == 0;
        }

        private void CheckTutorialObjective(MoveFxEvent fx)
        {
            bool triggered = CurrentLevelId switch
            {
                1 => fx.CupsCollected > 0,
                6 => fx.MysteryRevealed,
                11 or 21 => fx.LocksOpened > 0,
                26 => fx.IceShattered,
                41 => fx.SunlightTriggered,
                _ => false
            };
            if (triggered) CompleteBoardTutorial();
        }

        private void CompleteBoardTutorial()
        {
            modernTutorialActive = tutorialIntroPending = false;
            PlayerPrefs.SetInt(TutorialKey, 1);
            PlayerPrefs.Save();
        }

        private void ReleaseBoosterLesson()
        {
            // A failed hint or grant must not leave the board locked.
            modernTutorialActive = tutorialIntroPending = false;
            modernBoardVersion++;
            SyncModernShell(true);
        }

        private string BoardTutorialText()
        {
            if (!modernTutorialActive) return "";
            bool vi = GodotLocalization.IsVietnamese;
            if (GuidedBooster == BoosterLesson.Hint)
                return vi ? "Nhấn Gợi ý để xem nước đi tiếp theo." : "Tap Hint to see your next move.";
            if (GuidedBooster == BoosterLesson.AddRope)
                return vi ? "Nhấn +1 dây để có thêm chỗ xếp quả." : "Tap +1 Rope to make room for more fruit.";
            int source = verifiedOrder.IndexOf(modernHintFrom) + 1;
            int target = verifiedOrder.IndexOf(modernHintTo) + 1;
            string instruction = vi ? $"Kéo từ dây {source} sang dây {target}" : $"Drag from rope {source} to rope {target}";
            return $"<color=#28704B>{instruction}</color>\n" + TutorialGoal(vi);
        }

        private string TutorialGoal(bool vi)
        {
            switch (CurrentLevelId)
            {
                case 1:
                    return verifiedPreview.Moves == 0
                        ? (vi ? "Giữ quả sáng để kéo cả nhóm bên dưới." : "Hold the glowing fruit to move the group below it.")
                        : (vi ? "Gom đủ quả cùng loại để thu giỏ đầu tiên!" : "Match the fruit to fill your first basket!");
                case 6:
                    return vi ? "Dọn các quả dưới hộp quà để lộ quả ẩn." : "Clear the fruit below a gift to reveal what’s inside.";
                case 11:
                    return vi ? "Thu giỏ có loại quả trên ổ khóa để mở dây." : "Collect the basket matching the fruit on the lock.";
                case 21:
                    int left = verifiedPreview.RemainingCollectionsForLock(verifiedOrder.Find(i =>
                        verifiedPreview.Get(i)?.Condition == VerifiedBoard.LockCondition.CollectCount)) ?? 1;
                    return vi ? $"Thu thêm {left} giỏ để mở khóa dây." :
                        (left == 1 ? "Collect one more basket to unlock the rope." : $"Collect {left} more baskets to unlock the rope.");
                case 26:
                    var dest = verifiedPreview.Get(modernHintTo);
                    if (dest.Count == 0 || !dest.IsIceCube(dest.Count - 1))
                        return vi ? "Dọn quả bên dưới để tiếp cận khối băng." : "Move the fruit out of the way to reach the ice.";
                    return vi ? "Ghép quả cùng loại vào quả đóng băng để phá băng." : "Match a fruit with the frozen one to break the ice.";
                case 41:
                    return vi ? "Làm đầy giỏ mặt trời để tan băng trên các giỏ còn lại." : "Fill the sun basket to thaw the other baskets.";
                default: return "";
            }
        }

        public void ModernNextLevel()
        {
            if (ledger != null && !saveFault && ledger.Current.special.phase == SpecialChallenge.Phase.WinPending)
                FinalizeSpecial();
            specialMode = false;
            modernForceBoardIntro = true;
            modernAdClaimed = false;
            modernRankRoundCollected = 0;
            modernRankGiftSlot = -1;
            CancelWinRankCollectSequence();
            bloomTowerWinAppliedForLevel = false;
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
            EnsureModernRankSeasonReady();
            RefreshBoardTutorial();
            modernBoardVersion++;
            SyncModernShell(true);
        }

        public void ModernReturnHome()
        {
            if (ledger != null && !saveFault && ledger.Current.special.phase == SpecialChallenge.Phase.WinPending)
                FinalizeSpecial();
            specialMode = false;
            modernTutorialActive = false;
            modernShowingRank = false;
            modernRankGiftSlot = -1;
            CancelWinRankCollectSequence();
            SetModernPopup(ModernPopupKind.None);
            mainExpansionPicker = false;
            verifiedPreview = null;
            mainExpansionIndex = -1;
            while (flow != null && flow.CurrentPage != Page.Home) flow.Back();
            SyncModernShell(true);
            // Gentle memory trim when returning to Home after playing multiple levels
            if (++modernHomeReturnsSinceGc >= 3)
            {
                modernHomeReturnsSinceGc = 0;
                Resources.UnloadUnusedAssets();
            }
        }
        private int modernHomeReturnsSinceGc;

        public void ModernRestartBoard()
        {
            // Exact 1:1 Godot game_restart interstitial gate before resetting the board
            GodotAdManager.Instance.ShowInterstitialGameRestart(Mathf.Max(1, CurrentLevelId), () => ExecuteModernRestartBoard(false));
        }

        private bool modernKeepStreakAdBusy;

        public void ModernRestartBoardKeepStreak()
        {
            if (modernKeepStreakAdBusy) return;
            var ads = GodotAdManager.Instance;
            if (!ads.CheckRewardAvailable(GodotAdManager.PosKeepStreak, true))
            {
                AudioService.Instance.PlaySfx("move_rejected");
                modernShell?.HudView?.ShowToast(GodotLocalization.Tr("JUICE_PROP_AD_NOT_READY_TOAST", "Ad not ready yet"));
                return;
            }
            modernKeepStreakAdBusy = true;
            ads.ShowRewarded(GodotAdManager.PosKeepStreak, earned =>
            {
                modernKeepStreakAdBusy = false;
                if (!earned) return;
                SetModernPopup(ModernPopupKind.None);
                AudioService.Instance.PlaySfx("prop_reward_arrive");
                ExecuteModernRestartBoard(true);
                string keptMsg = GodotLocalization.IsVietnamese
                    ? "Đã giữ chuỗi thắng!"
                    : GodotLocalization.Tr("JUICE_KEEP_STREAK_DIALOG_KEEP", "Win Streak Kept!");
                modernShell?.HudView?.ShowToast(keptMsg);
            }, null);
        }

        private void ExecuteModernRestartBoard(bool keepStreak = false)
        {
            modernForceBoardIntro = true;
            modernHintFrom = modernHintCut = modernHintTo = -1;
            modernRankRoundCollected = 0;
            modernRankGiftSlot = -1;
            CancelWinRankCollectSequence();
            verifiedSource = -1;
            verifiedCut = -1;

            // 1:1 Godot BloomTowerResetStep: only reset tower & win/rank streak when NOT keeping streak via ad!
            BloomTowerReceipt resetReceipt = keepStreak
                ? null
                : bloomTowerStore.ApplyReset(Mathf.Max(1, CurrentLevelId), false);
            RestartCurrentVerifiedLevel(keepStreak);
            bloomTowerWinAppliedForLevel = false;
            RefreshBoardTutorial();
            modernBoardVersion++;
            SyncModernShell(true);

            if (resetReceipt != null && modernShell != null && modernShell.TowerView != null && !bloomTowerPresentationActive)
            {
                bloomTowerPresentationActive = true;
                modernShell.TowerView.PlayResetPresentation(resetReceipt, bloomTowerStore.ShouldKeepStageOnBreak, () =>
                {
                    bloomTowerPresentationActive = false;
                    SyncModernShell(true);
                });
            }
        }

        private void TryWatchAdForBooster(string position, string propKey, string displayName, int grantAmount, Action onGrantedExecute = null)
        {
            var ads = GodotAdManager.Instance;
            if (!ads.CheckRewardAvailable(position, true))
            {
                AudioService.Instance.PlaySfx("move_rejected");
                HapticService.Instance.Trigger(HapticEvent.MoveRejected);
                modernShell?.HudView?.ShowToast(GodotLocalization.Tr("JUICE_PROP_COINS_INSUFFICIENT_TOAST", "Not enough coins"));
                return;
            }

            bool granted = false; // Exact 1:1 Godot single-grant anti-double-claim guard
            void GrantOnce()
            {
                if (granted) return;
                granted = true;
                int safeGrant = Mathf.Max(1, grantAmount);
                int newStock;
                if (propKey == "undo")
                {
                    newStock = Economy.Undos + safeGrant;
                    PlayerPrefs.SetInt(RewardEconomy.UndoStock, newStock);
                }
                else if (propKey == "hint")
                {
                    newStock = Economy.Hints + safeGrant;
                    PlayerPrefs.SetInt(RewardEconomy.HintStock, newStock);
                }
                else
                {
                    newStock = Economy.Vouchers + safeGrant;
                    PlayerPrefs.SetInt(RewardEconomy.Tickets, newStock);
                }
                PlayerPrefs.Save();
                InvalidateProgressCache();
                ads.TrackPropGetFromAd(propKey, safeGrant, newStock);
                AudioService.Instance.PlaySfx("prop_reward_arrive");
                modernShell?.HudView?.ShowToast($"{displayName} +{safeGrant}");
                modernBoardVersion++;
                SyncModernShell(true);
                onGrantedExecute?.Invoke();
            }

            ads.ShowRewarded(position, earned =>
            {
                if (earned) GrantOnce();
            }, onLateReward: GrantOnce); // Exact Godot: booster props recover late SDK reward callbacks!
        }

        public void ModernRequestUndo()
        {
            if (verifiedPreview == null || verifiedPreview.Won || modernTutorialActive || UndoLocked) return;
            var view = modernShell?.BoardView;
            if (view != null && view.UndoBlockedByMotion) return;
            if (!verifiedPreview.CanUndo)
            {
                AudioService.Instance.PlaySfx("move_rejected");
                modernShell?.HudView?.ShowToast(GodotLocalization.Tr("JUICE_PROP_UNDO_EMPTY_TOAST", "No moves to undo"));
                return;
            }

            bool charge = PaidBoard && AllowRewards;
            if (charge && Economy.Undos <= 0 && Economy.Balance < RewardEconomy.UndoPrice)
            {
                int grant = GodotAdManager.Instance.Config != null ? GodotAdManager.Instance.Config.undo_ad_grant : 3;
                TryWatchAdForBooster(GodotAdManager.PosUndo, "undo", GodotLocalization.Tr("JUICE_UNLOCK_UNDO_TITLE", "UNDO"), grant);
                return;
            }

            modernHintFrom = modernHintCut = modernHintTo = -1;
            var move = verifiedPreview.LastMove;
            int movesBefore = verifiedPreview.Moves;
            int cupsBefore = verifiedPreview.Cups;
            UndoVerifiedMove();
            if (verifiedPreview.Moves == movesBefore) return;
            // Capture the old geometry before SyncModernShell restores the previous layout.
            int start = verifiedPreview.Get(move.Destination).Count;
            var origin = view?.UndoOrigin(move.Destination, start, verifiedPreview.Cups < cupsBefore);
            if (stagedBooster != null) { Persist(stagedBooster); stagedBooster = null; }
            InvalidateProgressCache();
            RefreshBoardTutorial();
            modernBoardVersion++;
            SyncModernShell(true);
            view?.PlayUndo(move, origin);
        }

        public void ModernRequestHint()
        {
            if (verifiedPreview == null || verifiedPreview.Won || HintLocked) return;
            if (modernShell?.BoardView?.IsUndoing == true) return;
            bool guided = GuidedBooster == BoosterLesson.Hint;
            if (modernTutorialActive && (tutorialIntroPending || !guided)) return;

            // 1:1 Godot: do not double-charge when a hint is already highlighted on the board!
            if (modernHintFrom >= 0 && modernHintTo >= 0)
            {
                AudioService.Instance.PlaySfx("juice_pick");
                return;
            }

            bool charge = PaidBoard && AllowRewards && !guided;
            if (charge && Economy.Hints <= 0 && Economy.Balance < RewardEconomy.HintPrice)
            {
                int grant = GodotAdManager.Instance.Config != null ? GodotAdManager.Instance.Config.hint_ad_grant : 3;
                TryWatchAdForBooster(GodotAdManager.PosHint, "hint", GodotLocalization.Tr("JUICE_UNLOCK_HINT_TITLE", "HINT"), grant);
                return;
            }

            // Search BEFORE charging (exact 1:1 Godot juice_solver.gd hint_move: A* -> solve_group -> _guess_move; failed search is always free!)
            Board.SegmentMove hint;
            bool found = TryVerifiedGuide(out hint);
            if (!found)
                found = GodotHintPlanner.FindBestHint(verifiedPreview, out hint, 55);

            if (found && verifiedPreview.Inspect(hint) == VerifiedMoveStatus.Applied)
            {
                if (charge && !StageBooster().ChargeHint())
                {
                    AudioService.Instance.PlaySfx("move_rejected");
                    return;
                }
                roundIq.usedProp = true;
                if (charge)
                {
                    TrackSkill(s => s.hints++);
                    if (stagedBooster != null) { Persist(stagedBooster); stagedBooster = null; }
                    InvalidateProgressCache();
                }

                verifiedSource = -1;
                verifiedCut = -1;
                modernHintFrom = hint.Source;
                modernHintCut = hint.StartIndex;
                modernHintTo = hint.Destination;
                if (guided) CompleteBoardTutorial();
                AudioService.Instance.PlaySfx("juice_pick");
                HapticService.Instance.Trigger(HapticEvent.PickUp);
                modernBoardVersion++;
                SyncModernShell(true);
            }
            else
            {
                if (guided) ReleaseBoosterLesson();
                AudioService.Instance.PlaySfx("move_rejected");
                modernShell?.HudView?.ShowToast(GodotLocalization.Tr("JUICE_PROP_HINT_EMPTY_TOAST", "No moves to suggest"));
            }
        }

        public void ModernRequestAddRope()
        {
            if (verifiedPreview == null || verifiedPreview.Won || RopeLocked) return;
            if (modernShell?.BoardView?.IsUndoing == true) return;
            bool guided = GuidedBooster == BoosterLesson.AddRope;
            if (modernTutorialActive && (tutorialIntroPending || !guided)) return;

            // 1:1 Godot rule (juice_board_view.gd has_rope): 1 extra neutral rope per level!
            if (!CanAddLevelRope)
            {
                if (guided) ReleaseBoosterLesson();
                AudioService.Instance.PlaySfx("move_rejected");
                HapticService.Instance.Trigger(HapticEvent.MoveRejected);
                modernShell?.HudView?.ShowToast(GodotLocalization.Tr("JUICE_PROP_ROPE_USED_TOAST", "Rope already used this level"));
                return;
            }

            bool charge = PaidBoard && AllowRewards && !guided;
            bool useVoucher = Economy.Vouchers > 0;
            if (charge && !useVoucher && Economy.Balance < RewardEconomy.RopePrice)
            {
                int grant = GodotAdManager.Instance.Config != null ? GodotAdManager.Instance.Config.rope_ad_grant : 1;
                TryWatchAdForBooster(GodotAdManager.PosRope, "rope", GodotLocalization.Tr("JUICE_UNLOCK_ROPE_TITLE", "ROPE"), grant);
                return;
            }

            bool added;
            if (guided && AllowRewards)
                added = StageBooster().GrantTutorialRope(BoosterId, TryAddLevelRope);
            else if (charge)
                added = StageBooster().Purchase(BoosterId, 0, useVoucher, TryAddLevelRope);
            else
                added = TryAddLevelRope();
            if (added)
            {
                modernHintFrom = modernHintCut = modernHintTo = -1;
                ShowVerifiedExtraRope();
                if (stagedBooster != null) { Persist(stagedBooster); stagedBooster = null; }
                InvalidateProgressCache();
                if (guided) CompleteBoardTutorial();
                modernJustArrived.Add(verifiedPreview.Count - 1);
                AudioService.Instance.PlaySfx("wood_unlock");
                HapticService.Instance.Trigger(HapticEvent.CupDone);
                modernBoardVersion++;
                SyncModernShell(true);
                modernShell?.HudView?.ShowToast(GodotLocalization.Tr("JUICE_UNLOCK_ROPE_TITLE", "ROPE") + " +1");
            }
            else
            {
                if (guided) ReleaseBoosterLesson();
                AudioService.Instance.PlaySfx("move_rejected");
                modernShell?.HudView?.ShowToast(GodotLocalization.Tr("JUICE_PROP_ROPE_USED_TOAST", "Rope already used this level"));
            }
        }

        public void ModernSetTheme(BoardVisualTheme theme)
        {
            // Flower theme hidden -> enforce FruitSwipeArt
            const BoardVisualTheme enforced = BoardVisualTheme.FruitSwipeArt;
            PlayerPrefs.SetInt(VisualThemePrefKey, (int)enforced);
            PlayerPrefs.Save();
            if (modernShell != null)
            {
                modernShell.ApplyTheme(enforced);
                modernBoardVersion++;
                SyncModernShell(true);
            }
        }

        public void ModernToggleTheme()
        {
            ModernSetTheme(BoardVisualTheme.FruitSwipeArt);
        }

        public void ModernOpenRank()
        {
            if (!RankUnlocked) return;
            EnsureModernRankSeasonReady();
            modernShowingRank = true;
            SyncModernShell(true);
        }

        public void ModernOpenTower()
        {
            if (modernShell == null || modernShell.TowerView == null) return;
            int lv = verifiedPreview != null ? Mathf.Max(1, CurrentLevelId) : Mathf.Max(1, NextUnifiedLevelIndex() + 1);
            var st = bloomTowerStore.ActivateOrRefresh(lv, false);
            if (st == null || st.IsEmpty) return;
            string pendingIntro = bloomTowerStore.GetPendingIntroPeriod(lv, false);
            bool showIntro = !string.IsNullOrEmpty(pendingIntro);
            if (showIntro) bloomTowerStore.MarkIntroShown(pendingIntro);
            modernShell.TowerView.ShowTower(st, bloomTowerStore.ShouldKeepStageOnBreak, showIntro);
        }

        private bool ModernClaimTowerReward(string activityId, string rewardId)
        {
            return bloomTowerStore.TryClaimManual(activityId, rewardId, GrantTowerTierReward, out _);
        }

        private void GrantTowerTierReward(BloomTowerTier tier)
        {
            if (tier.Coins > 0)
                PlayerPrefs.SetInt(RewardKey, PlayerPrefs.GetInt(RewardKey, 0) + tier.Coins);
            if (tier.Hint > 0)
                PlayerPrefs.SetInt(RewardEconomy.HintStock, Economy.Hints + tier.Hint);
            if (tier.Undo > 0)
                PlayerPrefs.SetInt(RewardEconomy.UndoStock, Economy.Undos + tier.Undo);
            PlayerPrefs.Save();
            InvalidateProgressCache();
        }

        private void ShowModernWin()
        {
            if (modernShell.FinishView.IsShowingFinish) return;
            BloomTowerTier reward = default;
            if (!bloomTowerWinAppliedForLevel && AllowRewards && PaidBoard)
            {
                bloomTowerWinAppliedForLevel = true;
                // ApplyWin already grants and records each tier. The banner only presents it.
                int before = Economy.Balance;
                bloomTowerStore.ApplyWin(CurrentLevelId, false, GrantTowerTierReward,
                    out _, out reward, out _);
                modernShell.CoinFlights.HoldTree(Economy.Balance - before);
                modernShell.HudView.Sync(BuildBoardSnapshot(), modernShell.BoardView.QuotaDisplayLimit);
            }
            var finish = BuildFinishSnapshot();
            if (PaidBoard && AllowRewards)
            {
                const string firstWinSoundDay = "SortStreak.Audio.FirstWinDay";
                int day = (int)(Security.SecureSaveGuard.GetMonotonicLocalDate().Ticks / TimeSpan.TicksPerDay);
                finish.FirstWinToday = day > PlayerPrefs.GetInt(firstWinSoundDay, 0);
                if (finish.FirstWinToday) PlayerPrefs.SetInt(firstWinSoundDay, day);
            }
            // Use the settled round order. Refreshing the season here can move bots a second time.
            if (finish.RankAward > 0 && InCampaign && season != null && rankEvent == season.id &&
                season.Active(RankNow) && rankOrder != null && rankScores != null && opponents != null)
                finish.Standings = BuildRankSnapshot(refreshSeason: false);
            finish.FruitTreeReward = reward;
            if (bloomTowerStore.IsEnabledForLevel(finish.LevelId))
                finish.FruitTreeProgress = bloomTowerStore.LoadState()?.Progress ?? 0;
            modernShell.SetScreen(ModernScreenKind.Finish, finish: finish);
        }
        public void ModernOpenStoryAlbum()
        {
            SetModernPopup(ModernPopupKind.StoryAlbum);
        }

        private void PreviewSceneGift(int scene)
        {
            if (ledger == null || saveFault || modernShell.ActiveScreen != ModernScreenKind.Home ||
                modernShell.ActivePopup != ModernPopupKind.None) return;
            var home = BuildHomeSnapshot();
            if (!home.SceneGiftReady || home.ChapterIndex != scene) return;
            lastModernPopup = ModernPopupKind.SceneComplete;
            modernShell.SetPopup(lastModernPopup, home);
        }

        private void ClaimSceneGift(int scene)
        {
            if (ledger == null || saveFault || modernShell.ActiveScreen != ModernScreenKind.Home ||
                modernShell.ActivePopup != ModernPopupKind.SceneComplete) return;
            var home = BuildHomeSnapshot();
            if (!home.SceneGiftReady || home.ChapterIndex != scene) return;

            // Clear the gift and grant its contents in the same recoverable transaction.
            int before = Economy.Balance;
            var tx = ledger.Begin();
            tx.Put(RewardEconomy.SceneGiftKey(scene), 0);
            tx.Put(StoryProgress.ShownPiecesKey, (scene + 1) * StoryProgress.PiecesPerScene);
            tx.Put(RewardEconomy.Wallet, Economy.Balance + RewardEconomy.WorldBonus);
            tx.Put(RewardEconomy.UndoStock, Economy.Undos + 1);
            tx.Put(RewardEconomy.HintStock, Economy.Hints + 1);
            tx.Put(RewardEconomy.Tickets, Economy.Vouchers + 1);
            Persist(tx);
            if (saveFault) return;
            AudioService.Instance.PlaySfx("outerloop_chapter_bg_claim", .8f);
            modernShell.CoinFlights.Play(Economy.Balance - before, modernShell.PopupsView.CoinSource);
            InvalidateProgressCache();
            SetModernPopup(ModernPopupKind.None);
            SyncModernShell(true);
        }

        public void ModernPlaySpecialChallenge()
        {
            bloomTowerWinAppliedForLevel = false;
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
            modernForceBoardIntro = true;
            modernRankRoundCollected = 0;
            modernBoardVersion++;
            SyncModernShell(true);
        }

        public void ModernClaimSpecialReward(int multiplier = 1)
        {
            int safeMult = Mathf.Clamp(multiplier, 1, 2);
            if (ledger != null && !saveFault && ledger.Current.special.phase == SpecialChallenge.Phase.RewardPending)
            {
                int before = Economy.Balance;
                ClaimSpecial(ledger.Current.special.instance, safeMult);
                InvalidateProgressCache();
                AudioService.Instance.PlaySfx("prop_reward_arrive");
                modernShell.CoinFlights.Play(Economy.Balance - before, modernShell.PopupsView.CoinSource);
            }
            SetModernPopup(ModernPopupKind.None);
            SyncModernShell(true);
        }

        public void ModernClaimDailyCheckIn()
        {
            UpdateCalendar();
            int before = Economy.Balance;
            if (Economy.Claim(Security.SecureSaveGuard.GetMonotonicLocalDate()))
            {
                claimReady = false;
                InvalidateProgressCache();
                AudioService.Instance.PlaySfx("daily_win_checkin_chest_open", .78f);
                modernShell.CoinFlights.Play(Economy.Balance - before, modernShell.PopupsView.CoinSource, count: 6);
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

        private void HandleRankUnlockTimingChanged()
        {
            if (!IsModernBackendActive || modernShell == null) return;
            SyncModernShell(true);
        }

        private void EnsureModernRankSeasonReady()
        {
            if (!RankUnlocked)
            {
                season = null;
                rankColor = -1;
                return;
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
                if (season.collect != RankSeason.Collect.ColumnCount || season.item != 0)
                {
                    season.collect = RankSeason.Collect.ColumnCount;
                    season.item = 0;
                    dirty = true;
                }
                if (dirty) StoreSeason();
                RefreshScores(RankNow, true);
            }
        }

        /// <summary>
        /// Invoked by AttemptVerified in GameScreen.Verified.cs so both user input and Reflection tests
        /// trigger 100% authentic Godot visual/audio/haptic polish!
        /// </summary>
        private void NotifyModernMoveFx(MoveFxEvent ev)
        {
            if (!IsModernBackendActive || modernShell == null) return;
            if (modernTutorialActive && !ev.Rejected) CheckTutorialObjective(ev);
            if (ev.CollectedRankItem)
                modernRankGiftSlot = Mathf.Max(0, verifiedPreview.Cups - 1);
            if (ev.ArrivalSlots != null)
            {
                for (int i = 0; i < ev.ArrivalSlots.Length; i++)
                    modernJustArrived.Add(ev.ArrivalSlots[i]);
            }
            modernBoardVersion++;
            ev.TotalCupsAfterMove = verifiedPreview.Cups;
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
            // Keep the oldest completed picture on Home until its gift has been opened.
            bool giftReady = false;
            for (int i = 0; i < cleared / StoryProgress.PiecesPerScene; i++)
            {
                if (PlayerPrefs.GetInt(RewardEconomy.SceneGiftKey(i), 0) != 1) continue;
                sceneIdx = i;
                giftReady = true;
                break;
            }
            int unlocked = StoryProgress.Unlocked(levels, cleared, sceneIdx);
            int streak = Mathf.Max(0, PlayerPrefs.GetInt(WinStreakKey, 0));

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

            bool rankUnlocked = RankUnlocked;
            bool towerUnlocked = bloomTowerStore.IsEnabledForLevel(nextLevelNum, false);

            // Start the three-day countdown when Fruit Tree unlocks.
            const string towerAnchorKey = "SortStreak.Tower.AnchorDay";
            int towerDay = PlayerPrefs.GetInt(towerAnchorKey, 0);
            if (towerUnlocked && towerDay == 0)
            {
                towerDay = (int)(DateTime.Today.Ticks / TimeSpan.TicksPerDay);
                PlayerPrefs.SetInt(towerAnchorKey, towerDay);
                PlayerPrefs.Save();
            }
            if (rankUnlocked)
                EnsureModernRankSeasonReady();
            else
                season = null;

            // Real Rank Position matching ModernRankView
            int rankPos = 1;
            string tierName = "Bronze League";
            if (rankUnlocked && season != null)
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
                SceneGiftReady = giftReady,
                ChapterTitle = sceneIdx >= 0 && sceneIdx < HomeEnglish.Length ? HomeEnglish[sceneIdx] : "Sunny Meadow",
                RevealedHexCount = Mathf.Clamp(unlocked, 0, 25),
                TotalHexCount = 25,
                HasDailyCheckInReady = Economy.CanClaim(Security.SecureSaveGuard.GetMonotonicLocalDate()),
                DailyDay = Economy.Day,
                DailyVouchers = Economy.Vouchers,
                HasSpecialChallenge = spRewardReady || HasSpecial(nextLevelNum),
                SpecialProgress = sp != null ? sp.completed : 0,
                SpecialGoal = 1,
                SpecialCompleted = sp != null ? sp.completed : 0,
                SpecialCanClaimReward = spRewardReady,
                SpecialPrizeSummary = prizeText,
                RankUnlocked = rankUnlocked,
                TowerUnlocked = towerUnlocked,
                RankPosition = Mathf.Max(1, rankPos),
                RankTier = season == null ? 1 : Mathf.Clamp(season.tier, 1, 7),
                RankEndsAtMs = season != null && season.guided ? season.end : 0,
                RankItem = season != null && season.item >= 0 ? RankIcon : RankSeason.ParrotIcon,
                TowerAnchorDay = towerDay,
                ProfileCountry = season?.country,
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
                    IsUnlocked = unlockedPieces >= totalPieces,
                    IsCurrent = c == sceneIdx
                });
            }

            return snap;
        }

        private int DisplayDifficulty => mainExpansionIndex >= 0 && mainExpansionSource == 0 && !SpecialPlaying
            ? LevelIntro.CampaignTier(CurrentLevelId) : 0;

        private BoardViewSnapshot BuildBoardSnapshot()
        {

            var tree = bloomTowerStore.ActivateOrRefresh(CurrentLevelId);
            bool rankActive = RankUnlocked && InCampaign && rankEvent != null && rankColor >= 0 && season != null && season.item >= 0;
            string rkIcon = rankActive ? RankIcon : "";
            var snap = new BoardViewSnapshot
            {
                BoardVersion = modernBoardVersion,
                LevelId = SpecialPlaying ? -(ledger != null ? Mathf.Max(1, ledger.Current.special.number) : 1) : (CurrentLevelId > 0 ? CurrentLevelId : 1),
                Difficulty = DisplayDifficulty,
                CupsCollected = verifiedPreview.Cups,
                CupsGoal = Mathf.Max(1, verifiedPreview.Goal),
                Moves = verifiedPreview.Moves,
                Coins = Economy.Balance,
                ShowFruitTreeStreak = tree != null && !tree.IsEmpty && !BloomTowerRules.IsCompleted(tree),
                WinStreak = tree?.Progress ?? 0,
                ComboStreak = verifiedComboStreak,
                IqScore = verifiedRoundScoreIq,
                IsWon = verifiedPreview.Won,
                IsDead = !verifiedPreview.Won && verifiedPosition == VerifiedPositionStatus.NoLegalMove,
                UndoLocked = UndoLocked,
                HintLocked = HintLocked,
                RopeLocked = RopeLocked,
                CanUndo = !UndoLocked && verifiedPreview.CanUndo,
                CanAddRope = CanAddLevelRope,
                UndoCount = Economy.Undos,
                HintCount = Economy.Hints,
                AddRopeCount = Economy.Vouchers,
                SelectedSlot = verifiedSource,
                SelectedCut = verifiedCut,
                HintFromSlot = modernTutorialActive && tutorialIntroPending ? -1 : modernHintFrom,
                HintCut = modernTutorialActive && tutorialIntroPending ? -1 : modernHintCut,
                HintToSlot = modernTutorialActive && tutorialIntroPending ? -1 : modernHintTo,
                HeaderTitle = SpecialPlaying
                    ? $"{GodotLocalization.Tr("SPECIAL_CHALLENGE_TITLE", "Special")} #{(ledger != null ? Mathf.Max(1, ledger.Current.special.number) : 1)}"
                    : GodotLocalization.TrFmt("LEVEL_NUM", Mathf.Max(1, CurrentLevelId)),
                ToastMessage = Time.unscaledTime < messageUntil ? verifiedMessage : "",
                IsTutorialLevel = modernTutorialActive,
                GuidedBooster = GuidedBooster,
                ShowTutorialIntro = modernTutorialActive && tutorialIntroPending && !verifiedPreview.Won,
                TutorialText = tutorialIntroPending ? "" : BoardTutorialText(),
                SunColor = sunColor,
                RankCollectColor = rankActive ? rankColor : -1,
                RankCollectIcon = rkIcon,
                RankGiftSlotIndex = rankActive ? modernRankGiftSlot : -1,
                RankSeasonScore = rankActive ? season.score : 0,
                RankRoundCollected = rankActive ? modernRankRoundCollected : 0,
                RankBasePoints = rankActive ? rankBase : 0,
                HarvestedBasketColors = quotaColors.Count > 0 ? quotaColors.ToArray() : null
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
                    LockRemaining = verifiedPreview.RemainingCollectionsForLock(slotId) ?? Mathf.Max(0, rope.Threshold - verifiedPreview.Cups),
                    LockTargetColor = rope.Condition == VerifiedBoard.LockCondition.CollectType ? rope.LockValue : -1,
                    IsFrozenPot = rope.FrozenPot,
                    IsSunPot = rope.SunPot,
                    JustArrived = modernJustArrived.Contains(slotId)
                });
            }

            return snap;
        }

        private bool modernShowingFinishPreview;
        private int modernFinishPreviewIndex;

        [ContextMenu("QA: Preview Finish Screen")]
        public void ModernOpenFinishPreview()
        {
            modernShowingFinishPreview = true;
            ModernRerollFinishPreview();
        }

        private void ModernRerollFinishPreview()
        {
            if (modernShell == null || modernShell.FinishView == null) return;
            modernShowingFinishPreview = true;
            modernFinishPreviewIndex++;
            var snap = BuildFinishPreviewSnapshot(modernFinishPreviewIndex);
            modernShell.FinishView.Show(snap);
        }

        private void ModernCloseFinishPreview()
        {
            modernShowingFinishPreview = false;
            if (modernShell != null && modernShell.FinishView != null)
                modernShell.FinishView.Hide();
            SyncModernShell(true);
        }

        private FinishSnapshot BuildFinishPreviewSnapshot(int caseIndex)
        {
            int idx = ((caseIndex - 1) % 6 + 6) % 6;
            int totalCoins = PlayerPrefs.GetInt(RewardKey, 0);
            int rndSec = UnityEngine.Random.Range(0, 12);
            int rndMoves = UnityEngine.Random.Range(0, 6);

            switch (idx)
            {
                case 0:
                    return new FinishSnapshot
                    {
                        LevelId = 10 + caseIndex,
                        Difficulty = 0, // Normal (Blue)
                        TargetBaskets = 8,
                        TotalCoins = totalCoins,
                        BaseCoins = 30,
                        StreakBonusCoins = 30,
                        Moves = 24 + rndMoves,
                        Seconds = 38 + rndSec,
                        StreakCount = 5,
                        IqScore = 158 + UnityEngine.Random.Range(0, 22), // Triggers IQ GENIUS!
                        ClearProgressCurrent = 4,
                        ClearProgressMax = 9,
                        CanClaimAdReward = true,
                        IsPreviewMode = true,
                        ForceRiseBadge = false,
                        PreviewLabel = "QA 1/6: Normal (Blue) + IQ Genius"
                    };
                case 1:
                    return new FinishSnapshot
                    {
                        LevelId = 20 + caseIndex,
                        Difficulty = 1, // Hard (Red)
                        TargetBaskets = 10,
                        TotalCoins = totalCoins,
                        BaseCoins = 50,
                        StreakBonusCoins = 50,
                        Moves = 34 + rndMoves,
                        Seconds = 74 + rndSec,
                        StreakCount = 12,
                        IqScore = 98, // Skips IQ Genius -> shows MOVES card!
                        ClearProgressCurrent = 7,
                        ClearProgressMax = 9,
                        CanClaimAdReward = true,
                        IsPreviewMode = true,
                        ForceRiseBadge = true, // Tests animated golden Rise badge!
                        PreviewLabel = "QA 2/6: Hard (Red) + Moves + Rise"
                    };
                case 2:
                    return new FinishSnapshot
                    {
                        LevelId = 30 + caseIndex,
                        Difficulty = 2, // SuperHard (Purple)
                        TargetBaskets = 12,
                        TotalCoins = totalCoins,
                        BaseCoins = 80,
                        StreakBonusCoins = 80,
                        Moves = 46 + rndMoves,
                        Seconds = 95 + rndSec,
                        StreakCount = 18,
                        IqScore = 172, // Triggers IQ GENIUS!
                        ClearProgressCurrent = 9, // Tests 9/9 Gift Unlock!
                        ClearProgressMax = 9,
                        CanClaimAdReward = true,
                        IsPreviewMode = true,
                        ForceRiseBadge = true,
                        PreviewLabel = "QA 3/6: SuperHard + IQ + 9/9 Gift"
                    };
                case 3:
                    return new FinishSnapshot
                    {
                        LevelId = 45 + caseIndex,
                        Difficulty = 0, // Normal
                        TargetBaskets = 9,
                        TotalCoins = totalCoins,
                        BaseCoins = 40,
                        StreakBonusCoins = 40,
                        Moves = 28 + rndMoves,
                        Seconds = 52 + rndSec,
                        StreakCount = 65 + UnityEngine.Random.Range(0, 34), // 99% Streak!
                        IqScore = 105, // Shows MOVES card
                        ClearProgressCurrent = 2,
                        ClearProgressMax = 9,
                        CanClaimAdReward = true,
                        RankAward = 6,
                        RankBefore = 42,
                        RankAfter = 35,
                        RankMultiplier = 2,
                        RankCollectIcon = season != null ? RankIcon : RankSeason.ParrotIcon,
                        IsPreviewMode = true,
                        ForceRiseBadge = true,
                        PreviewLabel = "QA 4/6: High Streak + Rank Award"
                    };
                case 4:
                    return new FinishSnapshot
                    {
                        LevelId = 60 + caseIndex,
                        Difficulty = 1, // Hard
                        TargetBaskets = 8,
                        TotalCoins = totalCoins,
                        BaseCoins = 40,
                        StreakBonusCoins = 0,
                        Moves = 19 + rndMoves,
                        Seconds = 22 + rndSec, // Speedrun S on Time!
                        StreakCount = 1,
                        IqScore = 108, // Shows MOVES card
                        ClearProgressCurrent = 5,
                        ClearProgressMax = 9,
                        CanClaimAdReward = true,
                        IsPreviewMode = true,
                        ForceRiseBadge = false,
                        PreviewLabel = "QA 5/6: Hard Speedrun (Time S)"
                    };
                default:
                    return new FinishSnapshot
                    {
                        LevelId = 80 + caseIndex,
                        Difficulty = 2, // SuperHard
                        TargetBaskets = 10,
                        TotalCoins = totalCoins,
                        BaseCoins = 120,
                        StreakBonusCoins = 60,
                        Moves = 31 + rndMoves,
                        Seconds = 61 + rndSec,
                        StreakCount = 9,
                        IqScore = 146, // IQ Genius
                        ClearProgressCurrent = 8,
                        ClearProgressMax = 9,
                        CanClaimAdReward = true,
                        IsCoinBonusLevel = true,
                        IsPreviewMode = true,
                        ForceRiseBadge = false,
                        PreviewLabel = "QA 6/6: Coin Bonus + SuperHard"
                    };
            }
        }

        private FinishSnapshot BuildFinishSnapshot()
        {
            int streak = Mathf.Max(0, PlayerPrefs.GetInt(WinStreakKey, 0));
            int baseCoins = Mathf.Max(10, finishCoins);
            int levelId = Mathf.Max(1, CurrentLevelId);
            int targetBaskets = verifiedPreview != null && verifiedPreview.Goal > 0 ? verifiedPreview.Goal : 8;
            return new FinishSnapshot
            {
                LevelId = levelId,
                Difficulty = DisplayDifficulty,
                TargetBaskets = targetBaskets,
                TotalCoins = PlayerPrefs.GetInt(RewardKey, 0),
                BaseCoins = baseCoins,
                StreakBonusCoins = streak >= 2 ? baseCoins : 0,
                AdBonusCoins = 20,
                Moves = verifiedPreview != null ? verifiedPreview.Moves : 0,
                Seconds = verifiedPreview != null ? RoundSeconds : 5,
                InitialItemCount = iqItemCount,
                StreakCount = Mathf.Max(1, streak),
                IqScore = verifiedRoundScoreIq,
                ClearProgressCurrent = ((levelId - 1) % 9) + 1,
                ClearProgressMax = 9,
                CanClaimAdReward = true,
                AdRewardClaimed = modernAdClaimed,
                IsCoinBonusLevel = false,
                RankAward = (RankUnlocked && season != null) ? rankAward : 0,
                RankBefore = (RankUnlocked && season != null && rankBefore > 0) ? rankBefore : 1,
                RankAfter = (RankUnlocked && season != null && rankAfter > 0) ? rankAfter : 1,
                RankMultiplier = (RankUnlocked && season != null) ? Mathf.Max(1, season.multiplier) : 1,
                RankCollectIcon = (RankUnlocked && season != null) ? RankIcon : RankSeason.ParrotIcon
            };
        }

        private RankSnapshot BuildRankSnapshot(bool refreshSeason = true)
        {
            if (refreshSeason) EnsureModernRankSeasonReady();

            if (season != null && opponents != null && rankOrder != null && rankScores != null)
            {
                int tIdx = Mathf.Clamp(season.tier - 1, 0, RankTrophies.Length - 1);
                LegacyNames legacy = null;
                if (season.profileCodes == null || season.profileCodes.Length == 0)
                {
                    var data = Resources.Load<TextAsset>("Rank/Country/legacy");
                    if (data) legacy = JsonUtility.FromJson<LegacyNames>(data.text);
                }
                int playerRank = 1;
                for (int i = 0; i < rankOrder.Length; i++)
                    if (rankOrder[i] == -1) { playerRank = i + 1; break; }

                bool finished = season.finalPosition > 0 || RankNow >= season.end;
                var snap = new RankSnapshot
                {
                    Tier = tIdx + 1,
                    EndsAtMs = season.end,
                    CollectIcon = RankIcon,
                    PlayerRank = playerRank,
                    PreviousPlayerRank = playerRank,
                    PlayerScore = season.score,
                    SeasonDaysLeft = Mathf.Max(0, (int)System.TimeSpan.FromMilliseconds(System.Math.Max(0, season.end - RankNow)).TotalDays),
                    CountdownText = RankTime(),
                    SeasonFinished = finished,
                    CanClaimSeasonReward = !season.claimed && season.finalPosition > 0 && RankNow >= season.end
                };

                // Include ALL players in the league (50/50) so "You" is NEVER cut off at rank #31..#50!
                int rowLimit = rankOrder.Length;
                for (int i = 0; i < rowLimit; i++)
                {
                    int member = rankOrder[i];
                    bool isPlayer = member == -1;
                    string name = isPlayer ? ModernHomeView.ProfileName : RankName(member);
                    string country = isPlayer ? ModernHomeView.ProfileCountry(season.country) :
                        member < (season.profileCodes?.Length ?? 0) ? season.profileCodes[member] : "";
                    if (!isPlayer && string.IsNullOrEmpty(country) && legacy != null)
                    {
                        int at = System.Array.IndexOf(legacy.names, name);
                        if (at >= 0 && at < legacy.codes.Length) country = legacy.codes[at];
                    }
                    int score = isPlayer ? season.score : rankScores[member];
                    string likeKey = $"SortStreak.Rank.ModernLike.{season.id}.{member}";
                    bool liked = PlayerPrefs.GetInt(likeKey, 0) != 0;
                    int baseLikes = isPlayer ? 5 : Mathf.Max(1, 14 - i / 2);

                    snap.Rows.Add(new RankRowSnapshot
                    {
                        MemberId = member,
                        Portrait = isPlayer ? ModernHomeView.Portrait(ModernHomeView.SelectedIndex) : RankPortrait(member),
                        CountryCode = country,
                        Online = isPlayer || rankMinutes[member] < 30,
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
                Tier = 1,
                PlayerRank = 1,
                PreviousPlayerRank = 1,
                PlayerScore = PlayerPrefs.GetInt(CupsKey, 0),
                CountdownText = "48:00:00"
            };
            fallback.Rows.Add(new RankRowSnapshot { MemberId = -1, Portrait = ModernHomeView.Portrait(ModernHomeView.SelectedIndex), Rank = 1, Name = ModernHomeView.ProfileName, CountryCode = ModernHomeView.ProfileCountry(null), Score = fallback.PlayerScore, IsPlayer = true, Likes = 1 });
            return fallback;
        }
    }
}
