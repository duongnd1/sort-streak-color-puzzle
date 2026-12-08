using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace SortStreak
{
    public sealed partial class GameScreen : MonoBehaviour
    {
        private const float Width = ScreenLayout.Width;
        private const float Height = ScreenLayout.Height;
        private static readonly Color Background = new Color32(240, 230, 215, 255);
        private static readonly Color Panel = new Color32(246, 238, 217, 255);
        private static readonly Color Ink = new Color32(34, 44, 67, 255);
        private static readonly Color Muted = new Color32(77, 91, 114, 255);
        private static readonly Color Mint = new Color32(13, 108, 127, 255);
        private static readonly Color[] Colors = {
            new Color32(66, 116, 239, 255), new Color32(255, 181, 37, 255),
            new Color32(53, 177, 108, 255), new Color32(239, 99, 148, 255)
        };
        private static readonly string[] Symbols = { "A", "B", "C", "D" };

        private const int LevelsPerPage = 4;
        private static LevelBank levelBank;
        private PlayFlow flow;
        private int levelPage;
        private readonly ConditionalWeakTable<Board, IqRound> iqRounds = new ConditionalWeakTable<Board, IqRound>();
        private bool ShowsIq { get { return flow.CurrentMode == Mode.Main && flow.Index + 1 >= IqRound.FirstLevel; } }
        private IqRound CurrentIq { get { return iqRounds.GetValue(board, key => new IqRound(key.Goal)); } }
        private Board board { get { return flow.Board; } }
        private int selected = -1;
        private int pressed = -1;
        private int hintTarget = -1;
        private readonly List<int> refilledColumns = new List<int>();
        private const float RefillAnimationSeconds = 0.42f;
        private float refillTime;
        private readonly ConditionalWeakTable<Board, RopeOrder> ropeOrders = new ConditionalWeakTable<Board, RopeOrder>();
        private RopeOrder CurrentRopes { get { return ropeOrders.GetValue(board, key => new RopeOrder(key)); } }
        private bool RopesAnimating { get { return CurrentRopes.IsChanging && Time.unscaledTime - refillTime < RefillAnimationSeconds; } }
        private Vector2 pressPoint;
        private string message = "";
        private Texture2D rounded;
        private GUIStyle label;
        private float canvasHeight = Height;
        private int nativeBannerHeight;
        [SerializeField] private bool reserveGameplayBanner = true;
        [SerializeField] private bool previewBannerInEditor = true;

        // Screen pixels with a bottom-left origin, inside the platform safe area.
        public Rect BannerPixelRect { get; private set; }
        private float BoardOffset { get { return ScreenLayout.BoardTop(canvasHeight) - 278; } }
        private float FooterOffset { get { return ScreenLayout.ExtraHeight(canvasHeight); } }

        public void SetBannerHeightPixels(int height)
        {
            nativeBannerHeight = Mathf.Max(0, height);
        }

        private void OnEnable()
        {
            EnsureFlow();
        }

        private void EnsureFlow()
        {
            if (flow != null)
                return;

            // A script reload can recreate managed state while Play Mode is still running.
            if (levelBank == null)
            {
                TextAsset data = Resources.Load<TextAsset>("Levels/LevelBank");
                if (data == null)
                    throw new InvalidOperationException("Missing Resources/Levels/LevelBank.txt");
                levelBank = LevelBank.Parse(data.text);
            }
            flow = new PlayFlow(() => DateTime.Today, levelBank);
            overlay = Overlay.None;
            startupDone = false;
            startupAt = Time.realtimeSinceStartup;
            ClearBoardInput();
        }

        private void OpenBoard(int index)
        {
            flow.OpenBoard(index);
            if (flow.CurrentMode == Mode.Timed)
                StartTimed();
            ClearBoardInput();
            if (flow.CurrentMode != Mode.Main && !flow.HasSession(index))
                overlay = Overlay.Rules;
            else
                StartEntryNotices();
        }

        private void ClearBoardInput()
        {
            message = "";
            ClearSelection();
        }

        private void Back()
        {
            bool fromBoard = flow.CurrentPage == Page.Board;
            flow.Back();
            if (fromBoard && flow.CurrentPage == Page.Mode)
                levelPage = flow.Index / LevelsPerPage;
            ClearBoardInput();
        }

        private static string ModeName(Mode mode)
        {
            if (mode == Mode.Main) return "Main Level";
            return mode == Mode.Timed ? "Timed Endless" : mode.ToString();
        }

        private static string ModeDescription(Mode mode)
        {
            switch (mode)
            {
                case Mode.Main: return "Work through the campaign in order.";
                case Mode.Daily: return "Play a puzzle selected for today's date.";
                case Mode.Advanced: return "Special challenges with tighter boards.";
                case Mode.Timed: return "Collect as many cups as you can in 60 seconds.";
                default: return "Collect extra cups from incoming columns.";
            }
        }

        private string CompletionKey(int index)
        {
            return "SortStreak.Completed." + flow.Key(index);
        }

        private bool IsComplete(int index)
        {
            return PlayerPrefs.GetInt(CompletionKey(index), 0) != 0 ||
                (flow.CurrentMode == Mode.Main && index < PlayerPrefs.GetInt("SortStreak.Stage", 0));
        }

        private bool CanOpen(int index)
        {
            return flow.CurrentMode != Mode.Main || index == 0 || IsComplete(index - 1);
        }

        private void ClearSelection()
        {
            selected = pressed = hintTarget = -1;
            if (flow.Board != null)
                CurrentRopes.FinishTransition();
            refilledColumns.Clear();
        }

        private void OnGUI()
        {
            EnsureFlow();
            if (rounded == null || label == null)
                CreateStyles();

            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture,
                ScaleMode.StretchToFill, true, 0, Background, 0, 0);
            bool reserveBanner = reserveGameplayBanner && startupDone &&
                flow.CurrentPage == Page.Board;
            bool showBanner = reserveBanner && overlay == Overlay.None;
            Rect safe = Screen.safeArea;
            if (safe.width <= 0 || safe.height <= 0)
                safe = new Rect(0, 0, Screen.width, Screen.height);

            ScreenLayout layout = ScreenLayout.Calculate(safe, reserveBanner, nativeBannerHeight);
            BannerPixelRect = showBanner ? layout.BannerPixels : new Rect();
            canvasHeight = layout.CanvasHeight;
            if (layout.Scale <= 0)
                return;

            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3(layout.Canvas.x, Screen.height - layout.Canvas.yMax, 0),
                Quaternion.identity, new Vector3(layout.Scale, layout.Scale, 1));
            DrawPaper();
            DrawCurrentScreen(Event.current);
            GUI.matrix = previous;

#if UNITY_EDITOR
            if (BannerPixelRect.height > 0 && previewBannerInEditor)
            {
                Rect slot = new Rect(BannerPixelRect.x, Screen.height - BannerPixelRect.yMax,
                    BannerPixelRect.width, BannerPixelRect.height);
                Fill(slot, Background, 0);
                Text(slot, "Banner area", Mathf.Max(10, Mathf.RoundToInt(14 * layout.Scale)), Muted,
                    false, TextAnchor.MiddleCenter);
            }
#endif
        }

        private void DrawHome()
        {
            if (DrawApkAvatarButton(new Rect(20, 20, 58, 58)))
            {
                overlay = Overlay.Profile;
                return;
            }
            if (DrawApkSettingsButton(new Rect(244, 22, 52, 52)))
            {
                ShowSettings();
                return;
            }
            DrawCoins(new Rect(304, 22, 96, 52));

            DrawWordmark(88);
            DrawStoryCard(235 + FooterOffset * 0.55f);

            EnsureUnifiedCampaignLoaded();
            int nextIdx = NextUnifiedLevelIndex();
            var nextLv = (mainExpansion != null && mainExpansion.levels != null && nextIdx < mainExpansion.levels.Length)
                ? mainExpansion.levels[nextIdx] : null;
            int nextLevelNum = nextLv != null ? nextLv.id : 1;
            string tag = nextLv != null ? nextLv.target : "";
            bool isHard = tag == "Hard" || tag == "Boss" || tag == "Challenge";
            string sub = isHard ? tag : (tag == "Frozen" ? "Frozen" : "");

            if (DrawApkPlayButton(new Rect(42, 558 + FooterOffset, 336, 72), "Level " + nextLevelNum, sub, isHard))
            {
                flow.OpenMode(Mode.Main);
                OpenExpansionSource(0);
                if (nextLv != null)
                    LoadMainExpansion(nextIdx);
                return;
            }
            if (DrawApkSecondaryButton(new Rect(110, 642 + FooterOffset, 200, 44), "Chapters"))
            {
                flow.OpenMode(Mode.Main);
                OpenExpansionSource(0);
                mainExpansionPage = nextIdx / MainExpansionPageSize;
                return;
            }
        }

        private void DrawPlay()
        {
            if (verifiedPreview != null)
            {
                DrawVerifiedPreview();
                return;
            }
            if (DrawBack("Home"))
                return;
            Text(new Rect(25, 83, 370, 58), "Play", 42, Ink, true);
            for (int i = 0; i <= (int)Mode.Timed; i++)
            {
                Mode mode = (Mode)i;
                Rect row = new Rect(24, 151 + i * 103, 372, 91);
                if (MenuRow(row, ModeName(mode), ModeDescription(mode), Colors[i % Colors.Length], true))
                {
                    flow.OpenMode(mode);
                    if (mode == Mode.Main)
                    {
                        OpenExpansionSource(0);
                        return;
                    }
                    levelPage = 0;
                    return;
                }
            }
            if (Button(new Rect(24, 668, 372, 50), "Verified Gameplay Preview", true))
                StartVerifiedPreview();
        }

        private void DrawMode()
        {
            if (mainExpansionPicker)
            {
                DrawMainExpansionPicker();
                return;
            }
            if (mainExpansionIndex >= 0 && verifiedPreview != null)
            {
                DrawVerifiedPreview();
                return;
            }
            if (DrawBack("Play"))
                return;
            if (flow.CurrentMode == Mode.Main &&
                Button(new Rect(232, 24, 164, 48), "More Main Levels", true))
            {
                OpenMainExpansion();
                return;
            }
            Text(new Rect(25, 80, 370, 58), ModeName(flow.CurrentMode), 39, Ink, true);
            Text(new Rect(26, 140, 368, 32),
                flow.CurrentMode == Mode.Main && mainExpansionError != null ? mainExpansionError :
                flow.CurrentMode == Mode.Daily ? flow.DateLabel : ModeDescription(flow.CurrentMode), 16, Muted);

            if (flow.CurrentMode == Mode.Timed)
            {
                if (MenuRow(new Rect(24, 198, 372, 90), "Timed Endless", "Start run", Mint, true))
                    OpenBoard(0);
                return;
            }

            int totalPages = (flow.Count + LevelsPerPage - 1) / LevelsPerPage;
            levelPage = Mathf.Clamp(levelPage, 0, totalPages - 1);
            int first = levelPage * LevelsPerPage;
            int end = Mathf.Min(first + LevelsPerPage, flow.Count);
            for (int i = first; i < end; i++)
            {
                bool unlocked = CanOpen(i);
                string action = unlocked ? "Play" : "Locked";
                if (flow.HasSession(i))
                    action = "Continue";
                else if (IsComplete(i))
                    action = "Replay · Complete";
                string name = flow.GetLevel(i).Name;
                string title = flow.CurrentMode == Mode.Daily || name == flow.CurrentMode + " " + (i + 1)
                    ? name : (i + 1) + "  " + name;
                Rect row = new Rect(24, 188 + 99 * (i - first), 372, 87);
                if (MenuRow(row, title, action, Colors[(int)flow.CurrentMode % Colors.Length], unlocked))
                {
                    OpenBoard(i);
                    return;
                }
            }
            if (totalPages > 1)
            {
                float footer = 620 + FooterOffset;
                if (Button(new Rect(24, footer, 102, 54), "‹  Prev", levelPage > 0))
                    levelPage--;
                Text(new Rect(132, footer, 156, 54), (levelPage + 1) + " / " + totalPages, 17,
                    Ink, true, TextAnchor.MiddleCenter);
                if (Button(new Rect(294, footer, 102, 54), "Next  ›", levelPage + 1 < totalPages))
                    levelPage++;
            }
        }

        private bool MenuRow(Rect rect, string title, string detail, Color accent, bool enabled)
        {
            Surface(rect, Biscuit, Cream, 16);
            Fill(new Rect(rect.x + 12, rect.y + 16, 7, rect.height - 32), enabled ? accent : Biscuit, 4);
            Text(new Rect(rect.x + 31, rect.y + 12, rect.width - 72, 34), title, 23, Ink, true);
            Text(new Rect(rect.x + 32, rect.y + 47, rect.width - 62, 26), detail, 15, Muted);
            if (enabled)
                Text(new Rect(rect.xMax - 40, rect.y, 28, rect.height), "›", 27, Cocoa, true, TextAnchor.MiddleCenter);
            return enabled && GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private bool DrawBack(string destination)
        {
            if (!Button(new Rect(24, 24, 142, 48), "‹  " + destination, true))
                return false;
            Back();
            return true;
        }

        private void DrawGame(Event input)
        {
            if (flow.CurrentMode == Mode.Timed && RemainingSeconds <= 0)
            {
                FinishTimed();
                return;
            }
            if (RoundAction(new Rect(24, 24, 54, 54), "‹", Cream))
            {
                Back();
                return;
            }
            if (RoundAction(new Rect(86, 24, 52, 52), "⚙", Cream))
            {
                ShowSettings();
                return;
            }
            HandleBoardInput(input);
            if (overlay != Overlay.None)
                return;
            DrawGameBody();
        }

        private void DrawGameBody()
        {
            DrawHeader();
            DrawBoard();
            DrawControls();
        }

        private void DrawCoins(Rect rect)
        {
            EnsureApkArt();
            if (apkCoinPill != null)
                DrawNineSlicePill(rect, apkCoinPill);
            else
                Surface(rect, Biscuit, Cream, 16);
            if (apkCoinIcon != null)
                GUI.DrawTexture(new Rect(rect.x + 8, rect.center.y - 13, 26, 26), apkCoinIcon, ScaleMode.ScaleToFit, true);
            else
                Fill(new Rect(rect.x + 9, rect.center.y - 9, 18, 18), Honey, 9);
            Text(new Rect(rect.x + 34, rect.y, rect.width - 40, rect.height),
                PlayerPrefs.GetInt(RewardKey, 0).ToString(), 19, Ink, true, TextAnchor.MiddleCenter);
        }

        private void DrawHeader()
        {
            string status = flow.CurrentMode == Mode.Timed ? RemainingSeconds + " s"
                : flow.CurrentMode == Mode.Daily ? "Daily" : "Level " + (flow.Index + 1);
            Text(new Rect(145, 24, 143, 54), status, 22, Ink, true, TextAnchor.MiddleCenter);
            DrawCoins(new Rect(307, 24, 89, 54));
            if (IsHardLevel && flow.CurrentMode != Mode.Timed)
                Text(new Rect(25, 79, 52, 15), "Khó", 12, new Color32(174, 44, 67, 255), true);

            if (ShowsIq)
                DrawIq();
            else
                Text(new Rect(25, 87, 370, 35), flow.Level.Name, 23, Ink, true, TextAnchor.MiddleCenter);

            float rackTop = ShowsIq ? 145 : 128;
            float rackWidth = Mathf.Clamp(board.Goal * 31 + 22, 208, 390);
            var rack = new Rect((Width - rackWidth) / 2, rackTop, rackWidth, 65);
            Surface(rack, new Color32(233, 202, 149, 255), Cream, 15);
            float spacing = Mathf.Min(32, (rackWidth - 12) / board.Goal);
            for (int i = 0; i < board.Goal; i++)
            {
                float x = 210 - board.Goal * spacing / 2 + i * spacing;
                Pot(new Rect(x + 2, rack.y + 22, spacing - 4, 26), i < board.Cups ? 1 : -1, false);
            }
            Fill(new Rect(rack.x + 3, rack.yMax - 12, rack.width - 6, 8), Honey, 4);
            var count = new Rect(167, rack.yMax - 6, 86, 26);
            Surface(count, Cream, new Color32(255, 231, 183, 255), 10);
            Text(count, board.Cups + "/" + board.Goal, 18, Ink, true, TextAnchor.MiddleCenter);
        }

        private static readonly int[] IqMarkers = { 40, 90, 140, 180 };

        private void DrawIq()
        {
            const float x = 105;
            const float width = 210;
            int score = CurrentIq.Score;
            var bar = new Rect(x, 116, width, 18);
            Surface(bar, Cream, new Color32(188, 110, 48, 255), 9);
            Fill(new Rect(x + 3, 119, (width - 6) * score / IqRound.Maximum, 12), Honey, 6);
            for (int i = 0; i < IqMarkers.Length; i++)
            {
                int mark = IqMarkers[i];
                float point = x + width * mark / IqRound.Maximum;
                Fill(new Rect(point - 1, 118, 2, 14), new Color32(94, 57, 38, 120), 1);
                Text(new Rect(point - 17, 91, 34, 24), mark.ToString(), 13, Ink,
                    true, TextAnchor.MiddleCenter);
            }
            var badge = new Rect(44, 91, 78, 24);
            Fill(badge, Cream, 9);
            Text(badge, "IQ " + score, 15, Ink, true, TextAnchor.MiddleCenter);
        }

        private Rect ColumnRect(int index, int slotCount = 0)
        {
            const float gap = 3;
            int count = slotCount > 0 ? slotCount : board.Count;
            float width = Mathf.Min(85, (392 - (count - 1) * gap) / count);
            float left = (Width - (width * count + gap * (count - 1))) / 2;
            return new Rect(left + index * (width + gap), ScreenLayout.BoardTop(canvasHeight), width, ScreenLayout.BoardHeight(canvasHeight));
        }

        private Rect AnimatedColumnRect(int position, int column, RopeOrder ropes, float progress)
        {
            Rect destination = ColumnRect(position);
            if (progress >= 1)
                return destination;

            int previous = refilledColumns.Contains(column) ? -1 : ropes.PreviousPositionOf(column);
            int oldCount = board.HasExtraRope && refilledColumns.Contains(board.Count - 1)
                ? board.Count - 1 : board.Count;
            float source = previous >= 0 ? ColumnRect(previous, oldCount).x : Width + 22 + position * 12;
            destination.x = Mathf.Lerp(source, destination.x, progress);
            return destination;
        }

        private void DrawBoard()
        {
            float top = 238 + BoardOffset;
            Text(new Rect(36, top, 190, 30), "Incoming  " + board.Incoming, 15, Muted);
            string counter = flow.CurrentMode == Mode.Timed ? "Cups " + (timedCups + board.Cups)
                : "Moves " + board.Moves;
            Text(new Rect(226, top, 158, 30), counter, 15, Muted, false, TextAnchor.MiddleRight);

            Surface(new Rect(12, top + 76, 396, 13), new Color32(216, 154, 65, 255), Honey, 6);

            Rect first = ColumnRect(0);
            float diameter = ScreenLayout.FlowerDiameter(first.width, first.height, flow.Level.MaxCapacity);
            float refillElapsed = Time.unscaledTime - refillTime;
            RopeOrder ropes = CurrentRopes;
            float progress = ropes.IsChanging ? Mathf.Clamp01(refillElapsed / RefillAnimationSeconds) : 1;
            progress = 1 - Mathf.Pow(1 - progress, 3);
            GUI.BeginGroup(new Rect(0, 0, Width, canvasHeight));
            for (int position = 0; position < ropes.Count; position++)
            {
                int i = ropes.At(position);
                Rect bounds = AnimatedColumnRect(position, i, ropes, progress);
                Column column = board.Get(i);

                float center = bounds.center.x;
                float ropeTop = bounds.y + 49;
                float ropeBottom = bounds.yMax - 6;
                if (refillElapsed < 1.15f && refilledColumns.Contains(i))
                {
                    float fade = Mathf.Clamp01((1.15f - refillElapsed) / 0.45f);
                    Fill(new Rect(bounds.x + 2, bounds.y - 3, bounds.width - 4, bounds.height + 4),
                        new Color(1f, 0.81f, 0.32f, 0.34f * fade), 16);
                    Text(new Rect(bounds.x, bounds.yMax + 2, bounds.width, 20), (board.HasExtraRope && i == board.Count - 1 ? "New rope" : "New pot"), 12,
                        Ink, true, TextAnchor.MiddleCenter);
                }
                if (i == selected || i == hintTarget)
                {
                    Color glow = i == selected ? new Color32(228, 248, 255, 230) : new Color32(220, 252, 213, 235);
                    Surface(new Rect(bounds.x + 1, ropeTop, bounds.width - 2, ropeBottom - ropeTop + 7),
                        Color.white, glow, 18);
                }

                Pot(new Rect(center - 24, bounds.y + 2, 48, 39), column.Target, true);
                Color rope = column.Target < 0 ? (Color)new Color32(182, 158, 122, 255) : Colors[column.Target];
                Fill(new Rect(center - 3, ropeTop, 6, ropeBottom - ropeTop), rope, 3);
                Fill(new Rect(center - 2, ropeTop, 2, ropeBottom - ropeTop), Color.Lerp(rope, Color.white, 0.53f), 1);
                Surface(new Rect(center - 5, ropeTop - 4, 10, 10), new Color32(194, 142, 89, 255), Cream, 5);
                Surface(new Rect(center - 4, ropeBottom - 2, 8, 8), new Color32(194, 142, 89, 255), Honey, 4);

                float step = Mathf.Min(53, (ropeBottom - ropeTop - 24) / column.Capacity);

                for (int slot = 0; slot < column.Capacity; slot++)
                {
                    float y = ropeTop + 14 + slot * step + (step - diameter) / 2;
                    if (slot >= column.Count)
                    {
                        Fill(new Rect(center - 3, y + diameter / 2, 6, 6), Cream, 3);
                        continue;
                    }

                    int color = column.At(slot);
                    Flower(new Rect(center - diameter / 2, y, diameter, diameter), color);
                }
            }
            GUI.EndGroup();
        }

        private void DrawControls()
        {
            bool deadEnd = !board.Won && !board.HasMove();
            bool ropeUnlocked = IsMainComplete(RopeUnlockLevel - 1);
            bool canAddRope = ropeUnlocked && !board.HasExtraRope && !board.Won && !RopesAnimating;
            string recovery = ropeUnlocked && !board.HasExtraRope
                ? (board.Moves > 0 ? "Add a rope, undo a move, or restart." : "Add a rope or restart.")
                : (board.Moves > 0 ? "Undo a move to keep playing, or restart." : "Restart to try again.");
            if (deadEnd)
            {
                var warning = new Rect(30, 546 + FooterOffset, 360, 74);
                var red = new Color32(185, 65, 65, 255);
                Surface(warning, red, new Color32(255, 245, 242, 255), 16);
                Text(new Rect(38, warning.y + 4, 344, 30), "No moves left", 21, red, true, TextAnchor.MiddleCenter);
                Text(new Rect(38, warning.y + 33, 344, 33),
                    recovery,
                    14, Ink, true, TextAnchor.MiddleCenter);
            }
            else
            {
                string status = board.Won ? "Stage complete!" : message;
                Text(new Rect(24, 546 + FooterOffset, 372, 40), status, 20, board.Won ? Mint : Ink,
                    true, TextAnchor.MiddleCenter);
                string instructions = flow.CurrentMode == Mode.Main && flow.Index == 0
                    ? "Drag or tap. Match the flower on the pot."
                    : "Move the end group onto a match or an empty rope.";
                Text(new Rect(24, 589 + FooterOffset, 372, 34), instructions, 13, Muted,
                    false, TextAnchor.MiddleCenter);
            }

            if (ToolButton(new Rect(22, ScreenLayout.ToolbarTop(canvasHeight), 88, 64), "↶", "Undo", board.Moves > 0 && !RopesAnimating, deadEnd && board.Moves > 0 && !RopesAnimating))
            {
                UndoBoardMove();
            }
            if (ToolButton(new Rect(118, ScreenLayout.ToolbarTop(canvasHeight), 88, 64), "?", "Hint", !board.Won && !deadEnd && !RopesAnimating))
            {
                if (board.FindHint(out selected, out hintTarget))
                    message = "Move " + (CurrentRopes.PositionOf(selected) + 1) + " to " + (CurrentRopes.PositionOf(hintTarget) + 1) + ".";
                else
                    message = "No solution found. Try undo.";
            }
            string ropeLabel = !ropeUnlocked ? "After Lv. 5" : board.HasExtraRope ? "Rope used" : "Add rope";
            if (ToolButton(new Rect(214, ScreenLayout.ToolbarTop(canvasHeight), 88, 64), "+", ropeLabel, canAddRope,
                deadEnd && canAddRope))
                AddRope();
            if (ToolButton(new Rect(310, ScreenLayout.ToolbarTop(canvasHeight), 88, 64), "↻", "Restart", true, true))
                ShowRestart();
        }

        private const int RopeUnlockLevel = 5;

        private void AddRope()
        {
            RopeOrder order = CurrentRopes;
            int column;
            if (!IsMainComplete(RopeUnlockLevel - 1) || !board.TryAddRope(out column))
                return;

            ClearSelection();
            refilledColumns.Add(column);
            order.RecordMove(board, refilledColumns);
            refillTime = Time.unscaledTime;
            message = "Empty rope added";
        }

        private void HandleBoardInput(Event input)
        {
            if (board.Won || RopesAnimating || input.button != 0 ||
                (input.type != EventType.MouseDown && input.type != EventType.MouseUp))
                return;

            Vector2 pointer = input.mousePosition;
            int hit = HitColumn(pointer);
            if (input.type == EventType.MouseDown)
            {
                pressed = hit;
                pressPoint = pointer;
                if (hit >= 0)
                    input.Use();
                return;
            }

            if (pressed < 0)
                return;
            int origin = pressed;
            pressed = -1;
            input.Use();

            if (Vector2.Distance(pressPoint, pointer) > 8)
            {
                if (hit >= 0 && hit != origin && board.Get(origin).Count > 0)
                    Attempt(origin, hit);
                return;
            }

            if (hit < 0)
                return;
            if (selected >= 0 && selected != hit)
                Attempt(selected, hit);
            else
            {
                selected = selected == hit || board.Get(hit).Count == 0 ? -1 : hit;
                hintTarget = -1;
                message = "";
            }
        }

        private int HitColumn(Vector2 point)
        {
            RopeOrder ropes = CurrentRopes;
            for (int position = 0; position < ropes.Count; position++)
                if (ColumnRect(position).Contains(point))
                    return ropes.At(position);
            return -1;
        }

        private bool UndoBoardMove()
        {
            RopeOrder ropes = CurrentRopes;
            if (!board.Undo())
                return false;

            ropes.RestoreAfterUndo();
            ClearBoardInput();
            return true;
        }

        private void Attempt(int from, int to)
        {
            RopeOrder ropes = CurrentRopes;
            int before = board.Cups;
            refilledColumns.Clear();
            if (board.TryMove(from, to, refilledColumns))
            {
                selected = pressed = hintTarget = -1;
                ropes.RecordMove(board, refilledColumns);
                if (flow.CurrentMode != Mode.Timed)
                    CurrentStats.Moves++;
                refillTime = Time.unscaledTime;
                int collected = board.Cups - before;
                if (ShowsIq)
                    CurrentIq.RecordMove(before, board.Cups, Time.realtimeSinceStartup);
                PlayMoveFeedback(collected > 0);
                if (board.Won)
                {
                    FinishBoard();
                    return;
                }
                message = collected > 0 ? "+" + collected + (collected == 1 ? " cup" : " cups") : "";
                if (refilledColumns.Count > 0)
                    message += refilledColumns.Count == 1 ? " · New pot from the right" : " · New pots from the right";
            }
            else
            {
                hintTarget = -1;
                message = "That group cannot move there.";
            }
        }

        private void Card(Rect rect, Color color)
        {
            Fill(rect, color, 9);
        }

        private void Text(Rect rect, string text, int size, Color color, bool bold = false,
            TextAnchor align = TextAnchor.MiddleLeft)
        {
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.normal.textColor = color;
            label.alignment = align;
            GUI.Label(rect, text, label);
        }

        private bool Button(Rect rect, string text, bool enabled, bool primary = false)
        {
            EnsureApkArt();
            Texture2D tex = primary ? apkBtnPrimary : (enabled ? apkBtnSecondary : null);
            if (tex != null)
            {
                DrawNineSlicePill(rect, tex);
                ShadowText(rect, text, 17, Color.white);
                return enabled && GUI.Button(rect, GUIContent.none, GUIStyle.none);
            }
            Surface(rect, Color.white, primary ? PlayBlue : Cream, 16);
            Text(rect, text, 17, primary ? Cream : enabled ? Ink : Muted,
                true, TextAnchor.MiddleCenter);
            return enabled && GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private void CreateStyles()
        {
            rounded = Texture2D.whiteTexture;
            flowers = Resources.Load<Texture2D>("Art/ClayFlowers");
            label = new GUIStyle(GUI.skin.label) { wordWrap = true };
        }
    }
}
