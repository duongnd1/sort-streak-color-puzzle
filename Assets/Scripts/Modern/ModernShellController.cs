using System;
using SortStreak.Polish;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SortStreak.Modern
{
    /// <summary>
    /// Root coordinator for the Modern uGUI + SpriteRenderer + Shader + Spine 4.2 presentation layer.
    /// Attached dynamically by GameScreen.ModernBridge when RenderBackendMode.ModernUGUI is active.
    /// </summary>
    public sealed class ModernShellController : MonoBehaviour
    {
        public Canvas uiCanvas;
        public Transform worldFxRoot;
        private CanvasScaler _canvasScaler;
        private UiDropShadowEnhancer _shadowEnhancer;
        private int _lastScreenW;
        private int _lastScreenH;

        public ModernBoardView BoardView { get; private set; }
        public ModernHudView HudView { get; private set; }
        public ModernFinishView FinishView { get; private set; }
        public ModernHomeView HomeView { get; private set; }
        public ModernRankView RankView { get; private set; }
        public ModernTowerView TowerView { get; private set; }
        public ModernPopupsView PopupsView { get; private set; }
        public ModernShopView ShopView { get; private set; }
        public ModernLoadingView LoadingView { get; private set; }
        internal ModernCoinFlights CoinFlights { get; private set; }
#if UNITY_EDITOR || SORTSTREAK_QA_TEST
        public ModernQaOverlay QaOverlay { get; private set; }
#endif

        public ModernScreenKind ActiveScreen { get; private set; } = ModernScreenKind.Home;
        public ModernPopupKind ActivePopup { get; private set; } = ModernPopupKind.None;

        public void Initialize(Camera mainCam)
        {
            if (uiCanvas != null) return;

            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("ModernEventSystem");
                es.transform.SetParent(transform, false);
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }

            // World FX root for board, fireworks, confetti, petals
            var fxGo = new GameObject("ModernWorldFxRoot");
            fxGo.transform.SetParent(transform, false);
            worldFxRoot = fxGo.transform;

            // Main uGUI Canvas (1080x1920 portrait reference + Spine shader channels)
            // Use ScreenSpaceCamera so uGUI + World SpriteRenderer + 17-pt GPU Rope + ParticleSystems
            // composite cleanly in both runtime and RenderTexture captures!
            var canvasGo = new GameObject("ModernUiCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            uiCanvas = canvasGo.GetComponent<Canvas>();
            if (mainCam != null)
            {
                if (mainCam.transform.position.z > -5f)
                    mainCam.transform.position = new Vector3(0f, 0f, -10f);
                uiCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                uiCanvas.worldCamera = mainCam;
                uiCanvas.planeDistance = 5f;
            }
            else
            {
                uiCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
            uiCanvas.sortingOrder = 100;
            GodotSpineHelper.EnsureCanvasSpineChannels(uiCanvas);

            _canvasScaler = canvasGo.GetComponent<CanvasScaler>();
            UiViewportMetrics.ApplyExpandScaler(_canvasScaler);
            _lastScreenW = Screen.width;
            _lastScreenH = Screen.height;

            // 1. World Board View (SpriteRenderer + 17-pt GPU Rope + Spine)
            var boardGo = new GameObject("ModernBoardView");
            boardGo.transform.SetParent(transform, false);
            BoardView = boardGo.AddComponent<ModernBoardView>();
            BoardView.boardCamera = mainCam;
            BoardView.HudCanvas = uiCanvas;
            BoardView.EnsureSetup();

            // 2. uGUI Views (in exact z-order: Home -> HUD -> Rank -> Finish -> Popups)
            HomeView = gameObject.AddComponent<ModernHomeView>();
            HomeView.Build(uiCanvas.transform, worldFxRoot);
            HomeView.CanFlipScene = () => ActiveScreen == ModernScreenKind.Home &&
                !LoadingView.IsVisible && !PopupsView.IsVisible && !ShopView.IsOpen && !TowerView.IsVisible;

            HudView = gameObject.AddComponent<ModernHudView>();
            HudView.Build(uiCanvas.transform);
            BoardView.GetRankCollectTargetWorld = HudView.GetRankCollectWorldTarget;

            RankView = gameObject.AddComponent<ModernRankView>();
            RankView.Build(uiCanvas.transform);

            TowerView = gameObject.AddComponent<ModernTowerView>();
            TowerView.Build(uiCanvas.transform, worldFxRoot);

            FinishView = gameObject.AddComponent<ModernFinishView>();
            FinishView.Build(uiCanvas.transform, worldFxRoot);

            PopupsView = gameObject.AddComponent<ModernPopupsView>();
            PopupsView.Build(uiCanvas.transform);

            ShopView = gameObject.AddComponent<ModernShopView>();
            ShopView.Build(uiCanvas.transform);

#if UNITY_EDITOR || SORTSTREAK_QA_TEST
            QaOverlay = gameObject.AddComponent<ModernQaOverlay>();
            QaOverlay.Build(uiCanvas.transform);
#endif

            CoinFlights = gameObject.AddComponent<ModernCoinFlights>();
            CoinFlights.Build(this);

            // Always last sibling: full-screen Splash Loading & Flash Ad (AOA) Backdrop
            LoadingView = gameObject.AddComponent<ModernLoadingView>();
            LoadingView.Build(uiCanvas.transform);

            // Auto drop shadow for all layered UI buttons, icons, badges, cards & pills
            _shadowEnhancer = uiCanvas.gameObject.AddComponent<UiDropShadowEnhancer>();
            _shadowEnhancer.ApplyNow();
        }

        private void Update()
        {
            // The first board is created behind the splash and app-open ad.
            HudView?.TickFirstLesson(ActiveScreen == ModernScreenKind.Board &&
                LoadingView != null && !LoadingView.IsVisible && !PopupsView.IsVisible);
            if (_canvasScaler != null && (Screen.width != _lastScreenW || Screen.height != _lastScreenH))
            {
                _lastScreenW = Screen.width;
                _lastScreenH = Screen.height;
                UiViewportMetrics.ApplyExpandScaler(_canvasScaler);
            }
        }

        public void PlayIconEntrance()
        {
            foreach (var icon in uiCanvas.GetComponentsInChildren<IconEntrance>())
                icon.PlayEntrance();
        }

        public void SetScreen(ModernScreenKind screen, HomeSnapshot home = null, BoardViewSnapshot board = null, FinishSnapshot finish = null, RankSnapshot rank = null, bool forceBoardIntro = false)
        {
            bool replayHud = forceBoardIntro && (ActiveScreen == ModernScreenKind.Board || ActiveScreen == ModernScreenKind.Finish);
            ActiveScreen = screen;

            bool showHome = screen == ModernScreenKind.Home;
            bool showBoard = screen == ModernScreenKind.Board;
            bool showFinish = screen == ModernScreenKind.Finish;
            bool showRank = screen == ModernScreenKind.Rank;
            if (!showFinish && !(showBoard && board != null && board.IsWon)) CoinFlights.ClearHeld();

            HomeView.SetVisible(showHome);
            if (showHome && home != null) HomeView.Sync(home);

            // Godot FinishDialog overlays directly over the dimmed gameplay Board & HUD!
            BoardView.SetVisible(showBoard || showFinish);
            HudView.SetVisible(showBoard || showFinish);
            if (showBoard && board != null)
            {
                BoardView.SyncSnapshot(board, forceBoardIntro);
                HudView.Sync(board, BoardView.QuotaDisplayLimit);
                if (replayHud) HudView.PlayIconEntrance();
            }

            if (showFinish && finish != null) FinishView.Show(finish);
            else FinishView.Hide();

            if (showRank && rank != null) RankView.Show(rank);
            else RankView.Hide();
        }

        public void ApplyTheme(BoardVisualTheme theme)
        {
            GodotThemeCatalog.PrewarmTheme(theme);
            GodotLocalization.SetTheme(theme);
            if (BoardView != null) BoardView.ActiveTheme = theme;
            if (HomeView != null) HomeView.ApplyTheme(theme);
            if (HudView != null) HudView.ApplyTheme(theme);
            if (FinishView != null) FinishView.ApplyTheme(theme);
            if (RankView != null) RankView.ApplyTheme(theme);
            if (TowerView != null) TowerView.ApplyTheme(theme);
            if (PopupsView != null) PopupsView.ApplyTheme(theme);
        }

        public void SetPopup(ModernPopupKind popup, HomeSnapshot home = null, BoardViewSnapshot board = null)
        {
            if (ActivePopup == popup && popup == ModernPopupKind.None) return;
            ActivePopup = popup;
            if (popup == ModernPopupKind.None)
                PopupsView.Hide();
            else
                PopupsView.Show(popup, home, board, BoardView.ActiveTheme, BoardView.FullJuiceEnabled);
        }
    }
}
