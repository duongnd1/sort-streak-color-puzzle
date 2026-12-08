using System.Collections.Generic;
using UnityEngine;

namespace SortStreak
{
    public sealed partial class GameScreen
    {
        private VerifiedBoard verifiedPreview;
        private VerifiedComboTracker verifiedCombo;
        private float verifiedStartedAt;
        private int[] verifiedComboMilestones;
        private bool verifiedEffectsPreview, verifiedArrivalPreview;
        private int mechanicProbe = -1;
        private readonly List<int> verifiedOrder = new List<int>();
        private int verifiedSource = -1, verifiedCut = -1, verifiedHint = -1;
        private int verifiedPressed = -1, verifiedPressedCut = -1;
        private Vector2 verifiedPress;
        private float verifiedFlightEnd;
        private Vector2 verifiedFlightFrom, verifiedFlightTo;
        private float verifiedFlightStep, verifiedFlightDiameter;
        private int[] verifiedFlightFlowers;
        private int verifiedFlightTarget, verifiedFlightTargetStart;
        private readonly Stack<int[]> verifiedOrderHistory = new Stack<int[]>();
        private string verifiedMessage;
        private VerifiedPositionStatus verifiedPosition;

        [System.Serializable]
        private sealed class MainExpansionBank
        {
            public int schemaVersion;
            public VerifiedLevel[] levels;
        }

        [System.Serializable]
        private sealed class PilotBank
        {
            public int schemaVersion;
            public VerifiedLevel[] levels;
            public VerifiedBoard.AddRopeSettings addRope;
        }

        [System.Serializable]
        private sealed class VerifiedLevel
        {
            public int id, addRopeCapacity, difficulty, chapter, numberInChapter;
            public string target;
            public VerifiedBoard.BoardSnapshot board;
            public PilotGuideStep[] guide;
        }

        [System.Serializable]
        private sealed class PilotGuideStep
        {
            public int source, cut, destination, size;
            public Board.SegmentMove Move { get { return new Board.SegmentMove(source, cut, destination); } }
        }

        private bool pilotRopeJustUnlocked;
        private MainExpansionBank mainExpansion;
        private int mainExpansionIndex = -1;
        private const int MainExpansionPageSize = 10;
        private int mainExpansionPage;
        private bool mainExpansionPicker;
        private bool mainExpansionGenerated;
        private int mainExpansionSource;
        private string mainExpansionError;
        private string levelJumpInput = "8";
        private GUIStyle levelJumpStyle;
        private int verifiedArrival = -1;
        private int startingCoveredFlowers;
        private static readonly Color[] ExtraPilotColors = {
            new Color32(155, 91, 217, 255), new Color32(236, 103, 34, 255),
            new Color32(11, 164, 177, 255), new Color32(200, 74, 69, 255),
            new Color32(123, 76, 51, 255), new Color32(110, 131, 43, 255)
        };

        private Color VerifiedColor(int color)
        {
            return color < 0 ? Biscuit : color < Colors.Length ? Colors[color] :
                ExtraPilotColors[(color - Colors.Length) % ExtraPilotColors.Length];
        }

        private void VerifiedPot(Rect rect, int target)
        {
            int width = (int)Mathf.Min(rect.width, 46);
            rect = new Rect(rect.center.x - width / 2f, rect.y, width, rect.height);
            Pot(rect, target, true);
        }

        private bool TryVerifiedGuide(out Board.SegmentMove hint)
        {
            hint = default(Board.SegmentMove);
            if (pilotIndex < 0 && mechanicProbe >= 0)
            {
                var probe = (VerifiedBoard.MechanicProbe)mechanicProbe;
                if (verifiedPreview.Moves == 0 && probe == VerifiedBoard.MechanicProbe.CoveredDrag)
                {
                    hint = new Board.SegmentMove(0, 4, 1);
                    return verifiedPreview.Inspect(hint) == VerifiedMoveStatus.Applied;
                }
                if (verifiedPreview.Moves == 0 &&
                    (probe == VerifiedBoard.MechanicProbe.CoveredSource ||
                    probe == VerifiedBoard.MechanicProbe.CoveredDestination ||
                    probe == VerifiedBoard.MechanicProbe.CollectionArrivalUnlock))
                {
                    hint = new Board.SegmentMove(0, probe == VerifiedBoard.MechanicProbe.CoveredSource ? 4 : 0, 1);
                    return verifiedPreview.Inspect(hint) == VerifiedMoveStatus.Applied;
                }
                if (verifiedPreview.Moves == 1 && probe == VerifiedBoard.MechanicProbe.CoveredDestination)
                {
                    hint = new Board.SegmentMove(1, 1, 2);
                    return verifiedPreview.Inspect(hint) == VerifiedMoveStatus.Applied;
                }
                return false;
            }
            var level = mainExpansionIndex >= 0 ? mainExpansion.levels[mainExpansionIndex] :
                pilotIndex >= 0 ? pilotBank.levels[pilotIndex] : null;
            var guide = level == null ? null : level.guide;
            if (guide == null && (level != null || !verifiedEffectsPreview && !verifiedArrivalPreview)) return false;
            var expected = level != null
                ? VerifiedBoard.FromSnapshot(level.board)
                : verifiedArrivalPreview ? VerifiedBoard.CreateCoveredArrivalPreview() : VerifiedBoard.CreateEffectsPreview();
            if (pilotIndex >= 0 && verifiedPreview.AddedRopes > 0 &&
                expected.AddRope(pilotBank.addRope, pilotBank.levels[pilotIndex].addRopeCapacity,
                    PlayerPrefs.GetInt(PilotUnlockKey, 0)) != VerifiedMoveStatus.Applied)
                return false;
            int length = guide == null ? 2 : guide.Length;
            int matched = -1;
            for (int i = 0; i < length; i++)
            {
                if (expected.StateKey() == verifiedPreview.StateKey()) matched = i;
                var move = guide == null
                    ? FixtureGuideMove(i)
                    : guide[i].Move;
                if (guide != null && guide[i].size > 0 &&
                    expected.Get(move.Source).Count - move.StartIndex != guide[i].size) return false;
                if (expected.Execute(move) != VerifiedMoveStatus.Applied) return false;
            }
            if (matched < 0 || !expected.Won) return false;
            hint = guide != null ? guide[matched].Move :
                FixtureGuideMove(matched);
            return true;
        }

        private Board.SegmentMove FixtureGuideMove(int step)
        {
            if (verifiedArrivalPreview) return new Board.SegmentMove(step * 2, 0, step * 2 + 1);
            return step == 0 ? new Board.SegmentMove(0, 1, 1) : new Board.SegmentMove(1, 0, 2);
        }

        private const string PilotAddRopeUnlockKey = "SortStreak.VerifiedPilot.AddRopeClearedLevel";
        private PilotBank pilotBank;
        private int pilotVersion;
        private string PilotUnlockKey { get { return pilotVersion == 2 ? PilotAddRopeUnlockKey + ".DnaV2" :
            pilotVersion == 1 ? PilotAddRopeUnlockKey + ".Dna" : PilotAddRopeUnlockKey; } }
        private int pilotIndex = -1;
        private bool pilotPicker, pilotDebug;

        private void OpenMainExpansion()
        {
            OpenExpansionBank(false);
        }

        private void OpenGeneratedChapters()
        {
            OpenExpansionBank(true);
        }

        private static readonly string[] ExpansionResourcePaths = {
            "Levels/UnifiedCampaign",
            "Levels/GeneratedChapters",
            "Levels/ApkFrozenLevels",
            "Levels/ApkSpecialChallengeLevels"
        };

        private static readonly string[] ExpansionLabels = {
            "Campaign", "Generated", "APK Frozen", "APK Challenge"
        };

        private int NextUnifiedLevelIndex()
        {
            if (mainExpansion == null || mainExpansion.levels == null || mainExpansion.levels.Length == 0)
                return 0;
            for (int i = 0; i < mainExpansion.levels.Length; i++)
                if (PlayerPrefs.GetInt(MainExpansionClearKey(mainExpansion.levels[i].id), 0) == 0)
                    return i;
            return mainExpansion.levels.Length - 1;
        }

        private void EnsureUnifiedCampaignLoaded()
        {
            if (mainExpansion != null && mainExpansionSource == 0) return;
            var asset = Resources.Load<TextAsset>(ExpansionResourcePaths[0]);
            if (asset == null) return;
            var bank = JsonUtility.FromJson<MainExpansionBank>(asset.text);
            if (bank != null && bank.schemaVersion == 1 && bank.levels != null && bank.levels.Length > 0)
            {
                mainExpansion = bank;
                mainExpansionSource = 0;
                mainExpansionGenerated = true;
            }
        }

        private void OpenExpansionBank(bool generated)
        {
            OpenExpansionSource(generated ? 1 : 0);
        }

        private void OpenExpansionSource(int source)
        {
            var bank = mainExpansion;
            if (bank == null || source != mainExpansionSource)
            {
                var asset = Resources.Load<TextAsset>(ExpansionResourcePaths[source]);
                bank = asset == null ? null : JsonUtility.FromJson<MainExpansionBank>(asset.text);
            }
            if (bank == null || bank.schemaVersion != 1 || bank.levels == null || bank.levels.Length == 0)
            {
                mainExpansionError = ExpansionLabels[source] + " unavailable.";
                return;
            }
            mainExpansionError = null;
            if (source != mainExpansionSource)
                mainExpansionPage = 0;
            else if (mainExpansionIndex >= 0)
                mainExpansionPage = mainExpansionIndex / MainExpansionPageSize;
            mainExpansion = bank;
            mainExpansionSource = source;
            mainExpansionGenerated = source == 1;
            mainExpansionIndex = -1;
            mainExpansionPicker = true;
            verifiedPreview = null;
        }

        private void LoadMainExpansion(int index)
        {
            var level = mainExpansion.levels[index];
            ResetVerifiedNavigation();
            mainExpansionIndex = index;
            verifiedPreview = VerifiedBoard.FromSnapshot(level.board);
            ResetVerifiedView();
        }

        private static string MainExpansionClearKey(int id)
        {
            return "SortStreak.MainExpansion.Clear." + id;
        }

        private void DrawMainExpansionPicker()
        {
            if (Button(new Rect(24, 24, 142, 48), "‹  Home", true))
            {
                mainExpansionPicker = false;
                while (flow.CurrentPage != Page.Home)
                    flow.Back();
                return;
            }
            if (levelJumpStyle == null)
            {
                levelJumpStyle = new GUIStyle(GUI.skin.textField)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 20,
                    fontStyle = FontStyle.Bold
                };
            }
            levelJumpInput = GUI.TextField(new Rect(186, 28, 118, 40), levelJumpInput, 4, levelJumpStyle);
            bool enterPressed = Event.current.type == EventType.KeyDown &&
                (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter);
            if ((Button(new Rect(312, 24, 84, 48), "Go", true, true) || enterPressed) &&
                int.TryParse(levelJumpInput.Trim(), out int targetLevelId) &&
                mainExpansion != null && mainExpansion.levels != null && mainExpansion.levels.Length > 0)
            {
                int foundIdx = -1;
                for (int k = 0; k < mainExpansion.levels.Length; k++)
                {
                    if (mainExpansion.levels[k].id == targetLevelId) { foundIdx = k; break; }
                }
                if (foundIdx < 0)
                    foundIdx = Mathf.Clamp(targetLevelId - 1, 0, mainExpansion.levels.Length - 1);
                LoadMainExpansion(foundIdx);
                return;
            }
            if (mainExpansionError != null)
                Text(new Rect(24, 92, 372, 32), mainExpansionError, 16, Ink, true);
            int pageCount = (mainExpansion.levels.Length + MainExpansionPageSize - 1) / MainExpansionPageSize;
            mainExpansionPage = Mathf.Clamp(mainExpansionPage, 0, pageCount - 1);
            int first = mainExpansionPage * MainExpansionPageSize;
            int end = Mathf.Min(first + MainExpansionPageSize, mainExpansion.levels.Length);
            if (mainExpansionError == null)
                Text(new Rect(24, 92, 372, 44), "Chapter " + mainExpansion.levels[first].chapter, 30, Ink, true);
            for (int i = first; i < end; i++)
            {
                var level = mainExpansion.levels[i];
                int position = i - first;
                var rect = new Rect(24 + position % 2 * 188, 150 + position / 2 * 90, 180, 84);
                string title = "Level " + level.id;
                string progress = PlayerPrefs.GetInt(MainExpansionClearKey(level.id), 0) != 0
                    ? "Complete" : !string.IsNullOrEmpty(level.target) ? level.target : level.board.Goal + " cups";
                if (!MenuRow(rect, title, progress, Mint, true)) continue;
                LoadMainExpansion(i);
                return;
            }
            if (Button(new Rect(24, 620, 102, 54), "‹  Prev", mainExpansionPage > 0))
                mainExpansionPage--;
            Text(new Rect(132, 620, 156, 54), (mainExpansionPage + 1) + " / " + pageCount, 17,
                Ink, true, TextAnchor.MiddleCenter);
            if (Button(new Rect(294, 620, 102, 54), "Next  ›", mainExpansionPage + 1 < pageCount))
                mainExpansionPage++;
        }

        private PilotBank ReadPilotBank(int version)
        {
            string resource = version == 2 ? "Levels/PilotMainLevelBankDnaV2" :
                version == 1 ? "Levels/PilotMainLevelBankDna" : "Levels/PilotMainLevelBank";
            var asset = Resources.Load<TextAsset>(resource);
            var bank = asset == null ? null : JsonUtility.FromJson<PilotBank>(asset.text);
            return bank != null && bank.schemaVersion == 1 && bank.levels != null &&
                bank.levels.Length == 25 && bank.addRope != null ? bank : null;
        }

        private void OpenPilotPicker()
        {
            if (pilotBank == null) pilotBank = ReadPilotBank(pilotVersion);
            if (pilotBank == null)
            {
                verifiedMessage = "Pilot LevelBank unavailable.";
                return;
            }
            ClearVerifiedSelection();
            pilotPicker = true;
        }

        private void ChangePilotBank(int version)
        {
            var bank = ReadPilotBank(version);
            if (bank == null)
            {
                verifiedMessage = "Pilot version unavailable.";
                return;
            }
            pilotBank = bank;
            pilotVersion = version;
            if (pilotIndex >= 0) LoadPilot(pilotIndex);
        }

        private void LoadPilot(int index)
        {
            verifiedPreview = VerifiedBoard.FromSnapshot(pilotBank.levels[index].board);
            pilotIndex = index;
            pilotPicker = false;
            ResetVerifiedView();
        }

        private void DrawPilotPicker()
        {
            Text(new Rect(24, 88, 372, 42), "Pilot Main Levels", 28, Ink, true);
            if (Button(new Rect(24, 135, 113, 40), "Current Pilot", true, pilotVersion == 0))
            {
                ChangePilotBank(0);
                if (!pilotPicker) return;
            }
            if (Button(new Rect(151, 135, 113, 40), "DNA V1", true, pilotVersion == 1))
            {
                ChangePilotBank(1);
                if (!pilotPicker) return;
            }
            if (Button(new Rect(278, 135, 114, 40), "DNA V2", true, pilotVersion == 2))
            {
                ChangePilotBank(2);
                if (!pilotPicker) return;
            }
            for (int i = 0; i < pilotBank.levels.Length; i++)
            {
                var level = pilotBank.levels[i];
                if (Button(new Rect(24 + i % 5 * 75, 190 + i / 5 * 66, 67, 56), level.id.ToString(), true))
                {
                    LoadPilot(i);
                    return;
                }
            }
            if (Button(new Rect(24, 570, 372, 50), "Back to board", true)) pilotPicker = false;
        }

        private static readonly string[] MechanicProbeLabels = {
            "IN-02: move the last visible flower to the matching pot.",
            "IN-03: move both visible flowers to the covered pot.",
            "Multiple covers: move the visible suffix to expose the next flower.",
            "Main 35: drag the covered flower and the blue flower below it to the empty neutral rope.",
            "Count lock: collect pots to reach the displayed threshold.",
            "Same-color locks: complete the marked pot to open both.",
            "Queued lock: try completing the blue pot. Arrival unverified.",
            "POT-01: complete blue to open a lock and bring in a covered column.",
            "Main 25 recovery: apply the observed empty-rope grant.",
            "Final mystery: complete the visible pot to uncover the remaining flowers."
        };

        private void OpenMechanicProbe(int index)
        {
            StartVerifiedPreview();
            mechanicProbe = index;
            verifiedPreview = VerifiedBoard.CreateMechanicProbe((VerifiedBoard.MechanicProbe)index);
            ResetVerifiedView();
        }

        private void ResetVerifiedNavigation()
        {
            mainExpansionIndex = -1;
            mainExpansionPicker = false;
            mechanicProbe = -1;
            pilotIndex = -1;
            pilotPicker = false;
            verifiedEffectsPreview = false;
            verifiedArrivalPreview = false;
        }

        private void StartVerifiedPreview(bool effects = false, bool coveredArrival = false)
        {
            ResetVerifiedNavigation();
            verifiedEffectsPreview = effects;
            verifiedArrivalPreview = coveredArrival;
            verifiedPreview = coveredArrival ? VerifiedBoard.CreateCoveredArrivalPreview() :
                effects ? VerifiedBoard.CreateEffectsPreview() : VerifiedBoard.CreatePreview();
            ResetVerifiedView();
        }

        private void ResetVerifiedView()
        {
            verifiedOrder.Clear();
            for (int i = 0; i < verifiedPreview.Count; i++)
                verifiedOrder.Add(i);
            verifiedOrderHistory.Clear();
            verifiedPosition = verifiedPreview.GetPositionStatus();
            verifiedStartedAt = Time.unscaledTime;
            int difficulty = mainExpansionIndex < 0 ? 0 : mainExpansion.levels[mainExpansionIndex].difficulty;
            verifiedCombo = pilotIndex < 0 ? new VerifiedComboTracker(1, difficulty, 0, verifiedPreview.Cups) : null;
            verifiedComboMilestones = System.Array.Empty<int>();
            ClearVerifiedSelection();
            verifiedFlightEnd = 0;
            verifiedArrival = -1;
            startingCoveredFlowers = 0;
            for (int i = 0; i < verifiedPreview.Count; i++)
                if (verifiedPreview.Get(i) != null) startingCoveredFlowers += verifiedPreview.Get(i).CoveredCount;
            pilotRopeJustUnlocked = false;
            verifiedMessage = "";
        }

        private void ClearVerifiedSelection()
        {
            verifiedSource = verifiedCut = verifiedHint = verifiedPressed = verifiedPressedCut = -1;
        }

        private Rect VerifiedColumn(int position)
        {
            float width = 384f / verifiedOrder.Count;
            return new Rect(18 + position * width, 220, width, 350);
        }

        private static Rect VerifiedFlower(Rect rope, int index)
        {
            float diameter = Mathf.Min(45, rope.width - 8);
            return new Rect(rope.center.x - diameter / 2, rope.y + 51 + index * 46, diameter, diameter);
        }

        private void DrawVerifiedPreview()
        {
            EnsureApkArt();
            bool isExpansion = mainExpansionIndex >= 0;
            bool idle = Time.unscaledTime >= verifiedFlightEnd;
            if (DrawApkBackButton(new Rect(20, 20, 52, 52)))
            {
                if (isExpansion)
                {
                    mainExpansionPicker = false;
                    verifiedPreview = null;
                    mainExpansionIndex = -1;
                    while (flow.CurrentPage != Page.Home) flow.Back();
                }
                else verifiedPreview = null;
                return;
            }
            if (!isExpansion && pilotPicker)
            {
                DrawPilotPicker();
                return;
            }

            var expLevel = isExpansion ? mainExpansion.levels[mainExpansionIndex] : null;
            string levelTitle = expLevel != null ? "Level " + expLevel.id
                : (pilotIndex >= 0 ? "Pilot " + pilotBank.levels[pilotIndex].id : "Preview");
            Text(new Rect(100, 18, 210, 32), levelTitle, 24, Ink, true, TextAnchor.MiddleCenter);
            string diffTag = expLevel != null ? expLevel.target : "";
            if (diffTag == "Hard" || diffTag == "Boss" || diffTag == "Challenge")
            {
                if (apkFireIcon != null)
                    GUI.DrawTexture(new Rect(176, 51, 14, 15), apkFireIcon, ScaleMode.ScaleToFit, true);
                Text(new Rect(192, 48, 80, 22), diffTag, 14, new Color32(215, 75, 55, 255), true, TextAnchor.MiddleLeft);
            }
            else if (!string.IsNullOrEmpty(diffTag))
            {
                Text(new Rect(100, 48, 210, 22), diffTag, 14, Muted, true, TextAnchor.MiddleCenter);
            }
            DrawCoins(new Rect(304, 20, 96, 50));

            // Quota shelf (cups progress)
            Rect quotaRect = new Rect(18, 102, 384, 72);
            if (apkQuotaBarBg != null)
                DrawNineSliceBox(quotaRect, apkQuotaBarBg, 18f);
            else
                Surface(quotaRect, Biscuit, Cream, 14);
            int goal = Mathf.Max(1, verifiedPreview.Goal);
            int cups = verifiedPreview.Cups;
            int shownSlots = Mathf.Min(goal, 10);
            float slotStep = 340f / Mathf.Max(1, shownSlots);
            for (int s = 0; s < shownSlots; s++)
            {
                Rect slotR = new Rect(40 + s * slotStep + (slotStep - 24f) * 0.5f, 118, 24, 26);
                if (s < cups && apkPotPark != null)
                    Pot(slotR, s % ApkColorNames.Length, false);
                else if (apkQuotaSlotEmpty != null)
                    GUI.DrawTexture(slotR, apkQuotaSlotEmpty, ScaleMode.ScaleToFit, true);
                else
                    Fill(slotR, Biscuit, 4);
            }
            Rect tabR = new Rect(166, 156, 88, 24);
            if (apkQuotaCountTab != null)
                GUI.DrawTexture(tabR, apkQuotaCountTab, ScaleMode.StretchToFill, true);
            else
                Fill(tabR, Honey, 6);
            Text(tabR, cups + "/" + goal, 14, Ink, true, TextAnchor.MiddleCenter);

            if (isExpansion && idle && verifiedPreview.Won && mainExpansionIndex + 1 < mainExpansion.levels.Length)
            {
                if (DrawApkPlayButton(new Rect(110, 586, 200, 52), "Next Level", "", false))
                {
                    LoadMainExpansion(mainExpansionIndex + 1);
                    return;
                }
            }

            bool animating = Time.unscaledTime < verifiedFlightEnd;
            Event input = Event.current;
            bool dragging = verifiedPressed >= 0 && verifiedPressedCut >= 0 &&
                Vector2.Distance(input.mousePosition, verifiedPress) > 8;

            // Wooden shelf bar under pots
            if (apkShelfBoard != null)
                GUI.DrawTexture(new Rect(10, 224, 400, 28), apkShelfBoard, ScaleMode.StretchToFill, true);
            else
                Fill(new Rect(12, 226, 396, 12), new Color32(215, 165, 100, 255), 5);

            for (int position = 0; position < verifiedOrder.Count; position++)
            {
                int id = verifiedOrder[position];
                var rope = verifiedPreview.Get(id);
                Rect area = VerifiedColumn(position);
                if (animating && id == verifiedArrival)
                    area.x += area.width * Mathf.Clamp01((verifiedFlightEnd - Time.unscaledTime) / 0.24f);
                if (id == verifiedHint)
                    Fill(area, new Color32(219, 239, 215, 120), 10);

                // Scale rope height to match column Capacity so cap=5 vs cap=6 is visually clear
                float ropeH = Mathf.Min(378f, 66f + Mathf.Max(4, rope.Capacity) * 46f);
                DrawApkRope(new Rect(area.center.x - 10, area.y + 34, 20, ropeH - 34), rope.Target);
                VerifiedPot(new Rect(area.x + 2, area.y - 6, area.width - 4, 42), rope.Target);

                for (int i = 0; i < rope.Count; i++)
                {
                    Rect flower = VerifiedFlower(area, i);
                    if (dragging && id == verifiedPressed && i >= verifiedPressedCut)
                        continue;
                    if (animating && id == verifiedFlightTarget && i >= verifiedFlightTargetStart)
                        continue;
                    if (id == verifiedSource && i >= verifiedCut)
                        Fill(new Rect(flower.x - 3, flower.y - 3, flower.width + 6, flower.height + 6), Cream, 8);
                    DrawVerifiedFlower(flower, rope.At(i));
                    if (rope.IsIceCube(i))
                    {
                        if (apkIceCube != null)
                            GUI.DrawTexture(new Rect(flower.x - 3, flower.y - 3, flower.width + 6, flower.height + 6),
                                apkIceCube, ScaleMode.ScaleToFit, true);
                        else
                        {
                            var frost = new Rect(flower.xMax - 19, flower.y, 19, 18);
                            Fill(frost, new Color32(207, 239, 255, 255), 4);
                            Text(frost, "ICE", 9, new Color32(35, 99, 143, 255), true, TextAnchor.MiddleCenter);
                        }
                    }
                }

                int? lockCount = pilotIndex >= 0 ? rope.Threshold : verifiedPreview.RemainingCollectionsForLock(id);
                if (rope.Condition != VerifiedBoard.LockCondition.None)
                {
                    Rect doorRect = new Rect(area.x + 1, area.y + 36, area.width - 2, ropeH - 34);
                    if (apkWoodLockLeft != null && apkWoodLockRight != null)
                    {
                        GUI.DrawTexture(new Rect(doorRect.x, doorRect.y, doorRect.width * 0.52f, doorRect.height),
                            apkWoodLockLeft, ScaleMode.StretchToFill, true);
                        GUI.DrawTexture(new Rect(doorRect.x + doorRect.width * 0.48f, doorRect.y, doorRect.width * 0.52f, doorRect.height),
                            apkWoodLockRight, ScaleMode.StretchToFill, true);
                    }
                    if (apkWoodLockFrame != null)
                        GUI.DrawTexture(doorRect, apkWoodLockFrame, ScaleMode.StretchToFill, true);
                    if (apkWoodLockClasp != null)
                        GUI.DrawTexture(new Rect(doorRect.center.x - 16, doorRect.center.y - 16, 32, 32),
                            apkWoodLockClasp, ScaleMode.ScaleToFit, true);

                    Rect badge = new Rect(area.x - 2, area.y - 24, area.width + 4, 20);
                    Fill(badge, new Color32(95, 62, 34, 220), 6);
                    if (rope.Condition == VerifiedBoard.LockCondition.CollectType)
                    {
                        Text(new Rect(badge.x, badge.y, badge.width - 16, badge.height),
                            "x" + lockCount, 12, Color.white, true, TextAnchor.MiddleCenter);
                        DrawVerifiedFlower(new Rect(badge.xMax - 18, badge.y + 2, 16, 16), rope.LockValue);
                    }
                    else
                    {
                        string condition = rope.Condition == VerifiedBoard.LockCondition.CollectCount
                            ? "x" + lockCount : "Locked";
                        Text(badge, condition, 11, Color.white, true, TextAnchor.MiddleCenter);
                    }
                }
            }
            if (dragging)
            {
                var rope = verifiedPreview.Get(verifiedPressed);
                Rect first = VerifiedFlower(VerifiedColumn(verifiedOrder.IndexOf(verifiedPressed)), verifiedPressedCut);
                Vector2 offset = input.mousePosition - verifiedPress;
                for (int i = verifiedPressedCut; i < rope.Count; i++)
                    DrawVerifiedFlower(new Rect(first.x + offset.x, first.y + offset.y + 46 * (i - verifiedPressedCut),
                        first.width, first.height), rope.At(i));
            }
            if (animating)
            {
                float t = Mathf.Clamp01(1 - (verifiedFlightEnd - Time.unscaledTime) / 0.24f);
                Vector2 position = Vector2.Lerp(verifiedFlightFrom, verifiedFlightTo, t);
                for (int i = 0; i < verifiedFlightFlowers.Length; i++)
                    DrawVerifiedFlower(new Rect(position.x, position.y + i * verifiedFlightStep,
                        verifiedFlightDiameter, verifiedFlightDiameter), verifiedFlightFlowers[i]);
            }
            string statusLabel = pilotRopeJustUnlocked ? "Level cleared! Add Rope unlocked." :
                verifiedPreview.Won ? "Level cleared!" : verifiedMessage;
            if (string.IsNullOrEmpty(statusLabel) && mechanicProbe >= 0) statusLabel = MechanicProbeLabels[mechanicProbe];
            if (string.IsNullOrEmpty(statusLabel) && verifiedEffectsPreview && verifiedPreview.Cups == 0)
                statusLabel = "Move the visible group to reveal the root.";
            if (string.IsNullOrEmpty(statusLabel) && pilotIndex >= 0 && startingCoveredFlowers > 0 &&
                verifiedPreview.Moves == verifiedPreview.AddedRopes)
                statusLabel = "Move visible flowers to uncover those below.";
            if (string.IsNullOrEmpty(statusLabel) && verifiedArrivalPreview && verifiedPreview.Cups == 0)
                statusLabel = "Collect a pot to bring in a column with a covered flower.";
            bool noMove = verifiedPosition == VerifiedPositionStatus.NoLegalMove ||
                (verifiedPosition == VerifiedPositionStatus.Playable && verifiedPreview.IsClosedDeadLoop());
            bool showGrant = mechanicProbe == (int)VerifiedBoard.MechanicProbe.DeadlockRopeGrant;
            if (!animating && noMove)
            {
                statusLabel = verifiedPosition == VerifiedPositionStatus.NoLegalMove
                    ? "No moves left. Undo, add a rope or restart."
                    : "Dead loop! No useful moves left. Undo, add a rope or restart.";
                if (pilotIndex >= 0 && verifiedPreview.InspectAddRope(pilotBank.addRope,
                    pilotBank.levels[pilotIndex].addRopeCapacity, PlayerPrefs.GetInt(PilotUnlockKey, 0)) ==
                    VerifiedMoveStatus.Applied)
                    statusLabel = "No moves left. Undo, add a rope or restart.";
                else if (showGrant && verifiedPreview.AddedRopes == 0)
                    statusLabel = "No moves left. Apply the rope grant or restart.";
            }
            else if (!animating && verifiedPosition == VerifiedPositionStatus.InvalidConfig)
                statusLabel = "Invalid level configuration.";
            else if (!animating && verifiedPosition == VerifiedPositionStatus.Unknown && string.IsNullOrEmpty(statusLabel))
                statusLabel = "No supported move found in this state.";
            Text(new Rect(24, 579, 372, 36), statusLabel, 16, Ink, true);
            string help = "Drag a flower, or tap a flower then a rope.";
            if (pilotIndex >= 0 && pilotDebug)
            {
                int unknown;
                int choices = verifiedPreview.CountOpenings(out unknown);
                int runs = 0, hidden = 0, locked = 0;
                var destinations = new HashSet<int>();
                foreach (var move in verifiedPreview.MovesAvailable()) destinations.Add(move.Destination);
                int reachableFree = 0;
                foreach (int id in destinations)
                    reachableFree += verifiedPreview.Get(id).Capacity - verifiedPreview.Get(id).Count;
                for (int i = 0; i < verifiedPreview.Count; i++)
                {
                    var rope = verifiedPreview.Get(i);
                    if (rope == null) continue;
                    if (rope.Condition != VerifiedBoard.LockCondition.None) locked++;
                    for (int j = 0; j < rope.Count; j++)
                    {
                        if (rope.IsCovered(j)) hidden++;
                        else if (j == 0 || rope.At(j - 1) != rope.At(j)) runs++;
                    }
                }
                var snapshot = verifiedPreview.ExportSnapshot();
                int queuedCovered = 0;
                for (int i = snapshot.QueueCursor; i < snapshot.Queue.Length; i++)
                    if (snapshot.Queue[i] != null) queuedCovered += snapshot.Queue[i].Covered.Length;
                help = "Legal " + choices + "/?" + unknown + "  Free " + reachableFree + "  Runs " + runs +
                    "\nCover " + hidden + "/" + startingCoveredFlowers + "  Queue " + queuedCovered + "  Locks " + locked;
            }
            if (pilotIndex >= 0)
            {
                int cleared = PlayerPrefs.GetInt(PilotUnlockKey, 0);
                int capacity = pilotBank.levels[pilotIndex].addRopeCapacity;
                var settings = pilotBank.addRope;
                bool eligible = verifiedPreview.InspectAddRope(settings, capacity, cleared) == VerifiedMoveStatus.Applied;
                string addLabel = !settings.IsUnlocked(cleared) ? "Clear Lv." + settings.UnlockLevel :
                    verifiedPreview.AddedRopes >= settings.UsageLimit ? "Rope used" : "+ Rope (Free)";
                if (verifiedPreview.Won && pilotIndex < pilotBank.levels.Length - 1)
                {
                    if (Button(new Rect(252, 621, 143, 36), "Next level", !animating))
                    {
                        LoadPilot(pilotIndex + 1);
                        return;
                    }
                }
                else if (Button(new Rect(252, 621, 143, 36), addLabel, eligible && !animating))
                {
                    int[] previousOrder = verifiedOrder.ToArray();
                    if (verifiedPreview.AddRope(settings, capacity, cleared) == VerifiedMoveStatus.Applied)
                    {
                        verifiedOrderHistory.Push(previousOrder);
                        ShowVerifiedExtraRope();
                    }
                }
                Text(new Rect(24, 618, 220, 39), pilotDebug ? help : "Drag or tap to move.", 14, Muted);
            }
            else if (showGrant)
            {
                Text(new Rect(24, 618, 209, 30), "Recovery test", 14, Muted);
                if (Button(new Rect(231, 620, 164, 36), "Apply rope grant",
                    noMove && verifiedPreview.AddedRopes == 0 && !animating) &&
                    verifiedPreview.ApplyDeadlockRopeGrant(6) == VerifiedMoveStatus.Applied)
                    ShowVerifiedExtraRope();
            }
            else
                Text(new Rect(24, 618, 372, 30), help, 14, Muted);
            if (ToolButton(new Rect(24, 646, 76, 76), "↶", "Undo", verifiedPreview.CanUndo && !verifiedPreview.Won && !animating))
                UndoVerifiedMove();
            if (ToolButton(new Rect(122, 646, 76, 76), "?", "Hint", verifiedPosition == VerifiedPositionStatus.Playable && !animating))
            {
                Board.SegmentMove hint;
                bool hasHint = TryVerifiedGuide(out hint);
                bool protectedInformation = verifiedPreview.ContainsCoveredFlowers();
                var status = VerifiedSearchStatus.Unsupported;
                bool visibleOnly = !hasHint && protectedInformation && verifiedPreview.TryGetVisibleMove(out hint);
                hasHint |= visibleOnly;
                if (!hasHint && !protectedInformation)
                {
                    List<Board.SegmentMove> solution;
                    status = verifiedPreview.Solve(4000, out solution);
                    hasHint = status == VerifiedSearchStatus.Solved && solution.Count > 0;
                    if (hasHint) hint = solution[0];
                }
                if (hasHint)
                {
                    verifiedSource = hint.Source;
                    verifiedCut = hint.StartIndex;
                    verifiedHint = hint.Destination;
                    verifiedMessage = (visibleOnly ? "Legal move: cut at " : "Cut at flower ") +
                        (verifiedCut + 1) + ", then move to green.";
                }
                else
                    verifiedMessage = protectedInformation ? "No visible-only hint here. Try Undo." : "Hint: " + status;
            }
            if (ToolButton(new Rect(220, 646, 76, 76), "+", "Add rope", !verifiedPreview.Won && !animating && verifiedPreview.AddedRopes == 0))
            {
                int[] previousOrder = verifiedOrder.ToArray();
                if (verifiedPreview.ApplyDeadlockRopeGrant(6) == VerifiedMoveStatus.Applied)
                {
                    verifiedOrderHistory.Push(previousOrder);
                    ShowVerifiedExtraRope();
                }
            }
            if (ToolButton(new Rect(318, 646, 76, 76), "↻", "Restart", !animating))
            {
                if (isExpansion) LoadMainExpansion(mainExpansionIndex);
                else if (pilotIndex >= 0) LoadPilot(pilotIndex);
                else if (mechanicProbe >= 0) OpenMechanicProbe(mechanicProbe);
                else StartVerifiedPreview(verifiedEffectsPreview, verifiedArrivalPreview);
            }
            if (!animating && !verifiedPreview.Won && !noMove && verifiedPosition != VerifiedPositionStatus.InvalidConfig)
                HandleVerifiedInput(input);
            if (animating || dragging)
                GUI.changed = true;
        }

        private void UndoVerifiedMove()
        {
            if (!verifiedPreview.Undo()) return;
            pilotRopeJustUnlocked = false;
            if (verifiedCombo != null) verifiedCombo.SyncProgress(verifiedPreview.Moves, verifiedPreview.Cups);
            verifiedComboMilestones = System.Array.Empty<int>();
            verifiedPosition = verifiedPreview.GetPositionStatus();
            verifiedOrder.Clear();
            verifiedOrder.AddRange(verifiedOrderHistory.Pop());
            if (mechanicProbe == (int)VerifiedBoard.MechanicProbe.DeadlockRopeGrant &&
                verifiedPreview.AddedRopes > 0 && !verifiedOrder.Contains(verifiedPreview.Count - 1))
                verifiedOrder.Add(verifiedPreview.Count - 1);
            ClearVerifiedSelection();
            verifiedMessage = "";
        }

        private void ShowVerifiedExtraRope()
        {
            verifiedArrival = verifiedPreview.Count - 1;
            verifiedOrder.Add(verifiedArrival);
            verifiedPosition = verifiedPreview.GetPositionStatus();
            ClearVerifiedSelection();
            verifiedFlightFlowers = new int[0];
            verifiedFlightTarget = -1;
            verifiedFlightEnd = Time.unscaledTime + 0.24f;
            verifiedMessage = "Empty rope added on the right";
        }

        private void DrawApkRope(Rect rect, int target)
        {
            EnsureApkArt();
            Texture2D top = target < 0 ? apkRopeParkTop : (apkRopeTop != null ? apkRopeTop[target % apkRopeTop.Length] : null);
            Texture2D mid = target < 0 ? apkRopeParkMid : (apkRopeMid != null ? apkRopeMid[target % apkRopeMid.Length] : null);
            Texture2D bot = target < 0 ? apkRopeParkBot : (apkRopeBot != null ? apkRopeBot[target % apkRopeBot.Length] : null);
            if (top != null && mid != null && bot != null)
            {
                top.wrapMode = TextureWrapMode.Clamp;
                mid.wrapMode = TextureWrapMode.Clamp;
                bot.wrapMode = TextureWrapMode.Clamp;
                float topH = 22f;
                float botH = 22f;
                // Crop transparent bottom padding out of top & mid so rope segments join seamlessly
                GUI.DrawTextureWithTexCoords(new Rect(rect.x, rect.y, rect.width, topH),
                    top, new Rect(0f, 0.12f, 1f, 0.88f), true);
                float midY = rect.y + topH - 4f;
                float midH = Mathf.Max(8f, rect.height - topH - botH + 10f);
                GUI.DrawTextureWithTexCoords(new Rect(rect.x, midY, rect.width, midH),
                    mid, new Rect(0f, 0.16f, 1f, 0.82f), true);
                GUI.DrawTexture(new Rect(rect.x, rect.yMax - botH, rect.width, botH),
                    bot, ScaleMode.StretchToFill, true);
                return;
            }
            Fill(new Rect(rect.center.x - 2, rect.y, 4, rect.height), Honey, 2);
        }

        private void DrawVerifiedFlower(Rect rect, int color)
        {
            if (color >= 0)
            {
                Flower(rect, color);
                return;
            }
            EnsureApkArt();
            if (apkMysteryFlower != null)
            {
                GUI.DrawTexture(rect, apkMysteryFlower, ScaleMode.ScaleToFit, true);
                return;
            }
            Fill(rect, Muted, 10);
            Text(rect, "?", 18, Cream, true, TextAnchor.MiddleCenter);
        }

        private void HandleVerifiedInput(Event input)
        {
            if (input.button != 0 || (input.type != EventType.MouseDown && input.type != EventType.MouseUp))
                return;
            int hit = -1, cut = -1;
            for (int position = 0; position < verifiedOrder.Count; position++)
            {
                Rect area = VerifiedColumn(position);
                if (!area.Contains(input.mousePosition))
                    continue;
                hit = verifiedOrder[position];
                for (int i = 0; i < verifiedPreview.Get(hit).Count; i++)
                    if (VerifiedFlower(area, i).Contains(input.mousePosition) && !verifiedPreview.Get(hit).CutContainsIce(i))
                        cut = i;
                break;
            }
            if (input.type == EventType.MouseDown)
            {
                verifiedPressed = hit;
                verifiedPressedCut = cut;
                verifiedPress = input.mousePosition;
                if (hit >= 0)
                    input.Use();
                return;
            }
            if (verifiedPressed < 0)
                return;
            int from = verifiedPressed, start = verifiedPressedCut;
            verifiedPressed = verifiedPressedCut = -1;
            Vector2 pointer = input.mousePosition;
            input.Use();
            if (hit < 0)
                return;
            if (Vector2.Distance(pointer, verifiedPress) > 8)
            {
                if (start >= 0)
                    AttemptVerified(from, start, hit);
            }
            else if (verifiedSource >= 0 && verifiedSource != hit)
                AttemptVerified(verifiedSource, verifiedCut, hit);
            else
            {
                verifiedSource = cut < 0 ? -1 : hit;
                verifiedCut = cut;
                verifiedHint = -1;
            }
        }

        private void AttemptVerified(int from, int cut, int to)
        {
            var source = verifiedPreview.Get(from);
            var target = verifiedPreview.Get(to);
            Rect sourceFlower = VerifiedFlower(VerifiedColumn(verifiedOrder.IndexOf(from)), cut);
            Rect targetFlower = VerifiedFlower(VerifiedColumn(verifiedOrder.IndexOf(to)), target.Count);
            int[] flowers = new int[source.Count - cut];
            for (int i = 0; i < flowers.Length; i++)
                flowers[i] = source.At(cut + i);
            VerifiedBoard.MoveEffects effects;
            var result = verifiedPreview.ExecuteTracked(new Board.SegmentMove(from, cut, to), out effects);
            if (result != VerifiedMoveStatus.Applied)
            {
                verifiedMessage = result == VerifiedMoveStatus.InvalidConfig ? "Invalid level configuration." :
                    result == VerifiedMoveStatus.Unsupported ? "Unsupported in this profile." : "That segment cannot move there.";
                return;
            }
            if (pilotIndex >= 0 && verifiedPreview.Won && pilotBank.levels[pilotIndex].id == pilotBank.addRope.UnlockLevel)
            {
                pilotRopeJustUnlocked = PlayerPrefs.GetInt(PilotUnlockKey, 0) != pilotBank.addRope.UnlockLevel;
                PlayerPrefs.SetInt(PilotUnlockKey, pilotBank.addRope.UnlockLevel);
                PlayerPrefs.Save();
            }
            if (mainExpansionIndex >= 0 && verifiedPreview.Won)
            {
                PlayerPrefs.SetInt(MainExpansionClearKey(mainExpansion.levels[mainExpansionIndex].id), 1);
                PlayerPrefs.Save();
            }
            verifiedOrderHistory.Push(verifiedOrder.ToArray());
            if (verifiedCombo != null)
                verifiedComboMilestones = verifiedCombo.OnMove(verifiedPreview.Moves, verifiedPreview.Cups,
                    Mathf.RoundToInt((Time.unscaledTime - verifiedStartedAt) * 1000));
            verifiedOrder.RemoveAll(id => verifiedPreview.Get(id) == null ||
                System.Array.IndexOf(effects.ArrivalSlots, id) >= 0);
            verifiedOrder.AddRange(effects.ArrivalSlots);
            verifiedPosition = verifiedPreview.GetPositionStatus();
            verifiedArrival = effects.ArrivalSlot;
            verifiedFlightFlowers = flowers;
            verifiedFlightTarget = System.Array.Exists(effects.Collections, step => step.Slot == to) ? -1 : to;
            verifiedFlightTargetStart = target.Count;
            verifiedFlightFrom = sourceFlower.position;
            verifiedFlightTo = targetFlower.position;
            verifiedFlightDiameter = sourceFlower.width;
            verifiedFlightStep = 46;
            verifiedFlightEnd = Time.unscaledTime + 0.24f;
            ClearVerifiedSelection();
            verifiedMessage = effects.CupsCollected > 1 ? "Pots collected: " + effects.CupsCollected :
                effects.ArrivalSlot >= 0 ? "New pot from the right" : "";
            if (effects.LocksOpened > 0)
                verifiedMessage += (verifiedMessage.Length > 0 ? " · " : "") + "Unlocked: " + effects.LocksOpened;
            if (effects.FlowerRevealed)
                verifiedMessage += (verifiedMessage.Length > 0 ? " · " : "") + "Flower revealed";
        }
    }
}
