using System.Collections.Generic;
using UnityEngine;

namespace SortStreak
{
    public sealed partial class GameScreen
    {
        private VerifiedBoard verifiedPreview;
#if UNITY_EDITOR
        public bool PreviewWithoutRewards;
        private bool AllowRewards => !TestingLevel && !PreviewWithoutRewards;
#else
        private bool AllowRewards => !TestingLevel;
#endif
        private VerifiedComboTracker verifiedCombo;
        private float verifiedStartedAt;
        private bool verifiedEffectsPreview, verifiedArrivalPreview;
        private int mechanicProbe = -1;
        private readonly List<int> verifiedOrder = new List<int>();
        private int verifiedSource = -1, verifiedCut = -1, verifiedHint = -1;
        private int verifiedPressed = -1, verifiedPressedCut = -1;
        private Vector2 verifiedPress;
        private bool verifiedDragStarted;
        private float verifiedFlightStart;
        private float verifiedFlightDuration = 0.20f;
        private float verifiedFlightEnd;
        private bool verifiedFlightLandingPending;
        private float verifiedFlightDirSign;
        private Vector2 verifiedFlightFrom, verifiedFlightTo;
        private float verifiedFlightStep, verifiedFlightDiameter;
        private int[] verifiedFlightFlowers;
        private int verifiedFlightTarget, verifiedFlightTargetStart;
        private float verifiedHarvestAnimEnd;
        private int verifiedEventColor = -1;
        private int verifiedEventKind;
        private int verifiedComboStreak;
        private IqRound.Progress roundIq = new IqRound.Progress();
        private int verifiedRoundScoreIq => Mathf.Max(roundIq.Score, guaranteedIq);
        private int guaranteedIq, iqItemCount;
        private int RoundElapsedMs => Mathf.Max(0, Mathf.RoundToInt((Time.unscaledTime - verifiedStartedAt) * 1000f));
        private int RoundSeconds => Mathf.Max(5, Mathf.RoundToInt((verifiedPreview.Won ? roundIq.elapsedMs : RoundElapsedMs) / 1000f));
        private readonly RopeSpringSystem ropeSprings = new RopeSpringSystem();
        private readonly VfxSystem vfx = new VfxSystem();
        private readonly Stack<int[]> verifiedOrderHistory = new Stack<int[]>();
        private string verifiedMessage;
        private VerifiedPositionStatus verifiedPosition;
        private bool cachedDeadLoop;
        private string cachedQuotaText = "0/1";
        private string cachedLevelHeaderTitle = "Preview";
        private readonly Dictionary<string, Board.SegmentMove> guideSteps = new Dictionary<string, Board.SegmentMove>();
        private VerifiedLevel cachedGuideLevel;
        private readonly MainExpansionBank[] cachedExpansionBanks = new MainExpansionBank[4];

        [System.Serializable]
        public sealed class MainExpansionBank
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
        public sealed class VerifiedLevel
        {
            public int id, addRopeCapacity, difficulty, chapter, numberInChapter;
            public string target;
            public VerifiedBoard.BoardSnapshot board;
            public PilotGuideStep[] guide;
        }

        [System.Serializable]
        public sealed class PilotGuideStep
        {
            public int source, cut, destination, size;
            public Board.SegmentMove Move { get { return new Board.SegmentMove(source, cut, destination); } }
        }

        private bool pilotRopeJustUnlocked;
        private MainExpansionBank mainExpansion;
        private int mainExpansionIndex = -1;
        private const int MainExpansionPageSize = 20;
        private int mainExpansionPage;
        private bool mainExpansionPicker;
        private int mainExpansionSource;
        private string mainExpansionError;
        private string levelJumpInput = "1";
        private GUIStyle levelJumpStyle;
        private bool verifiedLastWinWasFirstClear;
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
            var level = mainExpansionIndex >= 0 ? PlayingLevel :
                pilotIndex >= 0 ? pilotBank.levels[pilotIndex] : null;
            if (mainExpansionIndex >= 0)
            {
                // Never use a precomputed path to choose between hidden colors.
                if (verifiedPreview.ContainsCoveredFlowers() || verifiedPreview.Won) return false;
                if (cachedGuideLevel != level)
                {
                    cachedGuideLevel = level;
                    if (CampaignCatalog.Replay(level, guideSteps) != "PASS") guideSteps.Clear();
                }
                string stateKey=verifiedPreview.StateKey();
                if(guideSteps.TryGetValue(stateKey,out hint) && verifiedPreview.Inspect(hint)==VerifiedMoveStatus.Applied)
                    return true;
                if(!fillHintsLoaded && !string.IsNullOrEmpty(variantUid) && accepted.Exists(a=>a.source<=-2))
                {
                    fillHintsLoaded=true;
                    if(!ReadFillHints(variantUid,level.board,afterFillHints)) afterFillHints.Clear();
                }
                return afterFillHints.TryGetValue(stateKey, out hint) &&
                    verifiedPreview.Inspect(hint) == VerifiedMoveStatus.Applied;
            }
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
        private bool pilotPicker;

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
            return Progress.Complete && Progress.Count==CampaignGenerator.LastAuthored
                ? Mathf.Max(Progress.Count,PlayerPrefs.GetInt(CampaignGenerator.Frontier,Progress.Count))
                : Progress.NextIndex;
        }

        CampaignGenerator generator;
        readonly VerifiedLevel[] generatedHeaders=new VerifiedLevel[MainExpansionPageSize];
        int ExpansionCount => mainExpansionSource==0 && Progress.Complete
            ? NextUnifiedLevelIndex()+1 : mainExpansion.levels.Length;

        VerifiedLevel CampaignEntry(int index,bool play=false)
        {
            if(index<mainExpansion.levels.Length) return mainExpansion.levels[index];
            if(play) return (generator??(generator=new CampaignGenerator())).Generate(index+1);
            int slot=index%generatedHeaders.Length;
            if(generatedHeaders[slot]==null || generatedHeaders[slot].id!=index+1)
                generatedHeaders[slot]=CampaignGenerator.Describe(index+1);
            return generatedHeaders[slot];
        }

        void InitGenerated(bool restore)
        {
            activeUid="gen-v1-"+activeLevel.id;
            ApplyVariant(new SkillBoardCatalog.Item{level=activeLevel.id,uid=activeUid,
                board=activeLevel.board,guide=activeLevel.guide},restore);
            // AfterFill stores hints for authored variants only.
            variantUid=null;
        }

        private MainExpansionBank LoadCachedExpansionBank(int source)
        {
            if (source < 0 || source >= ExpansionResourcePaths.Length) return null;
            if (cachedExpansionBanks[source] != null)
                return cachedExpansionBanks[source];
            var asset = Resources.Load<TextAsset>(ExpansionResourcePaths[source]);
            if (asset == null) return null;
            MainExpansionBank bank;
            try { bank = JsonUtility.FromJson<MainExpansionBank>(asset.text); }
            catch (System.ArgumentException error) { Debug.LogError(error.Message); return null; }
            if (source == 0 && !CampaignCatalog.Valid(bank)) return null;
            if (bank != null && bank.schemaVersion == 1 && bank.levels != null && bank.levels.Length > 0)
            {
                cachedExpansionBanks[source] = bank;
                if (source == 0) campaignProgress = null;
                return bank;
            }
            return null;
        }

        private void EnsureUnifiedCampaignLoaded()
        {
            if (mainExpansion != null && mainExpansionSource == 0) return;
            var bank = LoadCachedExpansionBank(0);
            if (bank != null)
            {
                mainExpansion = bank;
                mainExpansionSource = 0;
            }
        }

        private void OpenExpansionBank(bool generated)
        {
            OpenExpansionSource(generated ? 1 : 0);
        }

        private void OpenExpansionSource(int source)
        {
            testPicker=false;
            testBoard=false;
            var bank = (mainExpansion != null && source == mainExpansionSource)
                ? mainExpansion
                : LoadCachedExpansionBank(source);
            if (bank == null)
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
            mainExpansionIndex = -1;
            mainExpansionPicker = true;
            verifiedPreview = null;
        }

        private void LoadMainExpansion(int index) => LoadCampaignBoard(index,false);

        private void LoadCampaignBoard(int index,bool restart)
        {
            var level = CampaignEntry(index,true);
            ResetVerifiedNavigation();
            mainExpansionIndex = index;
            bool track=AllowRewards && mainExpansionSource==0 && ledger!=null && !saveFault && index==NextUnifiedLevelIndex();
            var pending=track ? ledger.Begin() : null;
            bool restore=track && !restart && pending.round.id==level.id;
            activeLevel=level;
            coinRound=default;
            if(track)
            {
                pending.skill.Enter(level.id);
                if(restart)
                {
                    AccountTime(pending.skill);
                    pending.skill.dirty=true;
                    pending.skill.restarts++;
                }
                if(index>=mainExpansion.levels.Length)
                {
                    PrepareProps(pending,restore?pending.round:null);
                    InitGenerated(restore);
                }
                else
                {
                    activeLevel=ChooseSkillBoard(level,pending.skill,restart,restore);
                    PrepareMechanics(pending,restore);
                }
                coinRound=PreviewCoins(level.id,activeLevel.target);
                if(level.id>=13 && (parsedCoinRule.every>0 || lastCoinRule=="default"))
                    Experiments.Expose("coin_bonus_level_rule");
                pending.bonus.Enter(coinRound);
            }
            else if(index>=mainExpansion.levels.Length) InitGenerated(true);
            else activeUid=null;
            verifiedPreview = VerifiedBoard.FromSnapshot(activeLevel.board);
            EnterSkillRound();
            if(restart) resumeRound=null;
            ResetVerifiedView();
            if(track && !restore && !saveFault)
            {
                pending.round=CaptureRound();
                Persist(pending);
            }
        }

        private string MainExpansionClearKey(int id)
        {
            return mainExpansionSource == 0 ? CampaignProgress.ClearKey(id) :
                "SortStreak.Preview." + mainExpansionSource + ".Clear." + id;
        }

        private void DrawMainExpansionPicker()
        {
            EnsureApkArt();
            if(testPicker) { DrawTestPicker(); return; }
            if (DrawApkBackButton(new Rect(14f, 16f, 48f, 48f)))
            {
                mainExpansionPicker = false;
                while (flow.CurrentPage != Page.Home)
                    flow.Back();
                return;
            }
            if (DrawApkSettingsButton(new Rect(68f, 18f, 44f, 44f)))
            {
                ShowSettings();
                return;
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD || SORTSTREAK_QA
            if (levelJumpStyle == null)
            {
                levelJumpStyle = new GUIStyle(GUI.skin.textField)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 19,
                    fontStyle = FontStyle.Bold
                };
                if (botanicalFont != null) levelJumpStyle.font = botanicalFont;
            }

            float jumpGroupLeft = canvasWidth - 196f;
            Rect jumpBg = new Rect(jumpGroupLeft, 20f, 98f, 40f);
            if (apkCardCream != null)
                DrawNineSlicePill(jumpBg, apkCardCream);
            else
                Surface(jumpBg, Biscuit, Cream, 14f);
            levelJumpStyle.normal.textColor = BarkInk;
            levelJumpStyle.focused.textColor = BarkInk;
            levelJumpInput = GUI.TextField(jumpBg, levelJumpInput, 6, levelJumpStyle);
            bool enterPressed = Event.current.type == EventType.KeyDown &&
                (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter);
            if ((Button(new Rect(jumpGroupLeft + 104f, 18f, 76f, 44f), "Go", true, true) || enterPressed) &&
                int.TryParse(levelJumpInput.Trim(), out int targetLevelId) &&
                mainExpansion != null && mainExpansion.levels != null && mainExpansion.levels.Length > 0)
            {
                int foundIdx = -1;
                for (int k = 0; k < mainExpansion.levels.Length; k++)
                {
                    if (mainExpansion.levels[k].id == targetLevelId) { foundIdx = k; break; }
                }
                if (foundIdx < 0)
                    foundIdx = Mathf.Clamp(targetLevelId - 1, 0, ExpansionCount - 1);
                LoadMainExpansion(foundIdx);
                return;
            }

#endif
            if (mainExpansionError != null)
                Text(new Rect(20f, 78f, canvasWidth - 40f, 30f), mainExpansionError, 16, BarkInk, true, TextAnchor.MiddleCenter);

            int totalLevels = ExpansionCount;
            int pageCount = (totalLevels + MainExpansionPageSize - 1) / MainExpansionPageSize;
            mainExpansionPage = Mathf.Clamp(mainExpansionPage, 0, pageCount - 1);
            int first = mainExpansionPage * MainExpansionPageSize;
            int end = Mathf.Min(first + MainExpansionPageSize, totalLevels);
            int frontierIdx = mainExpansionSource == 0 ? NextUnifiedLevelIndex() : -1;

            // Floral Chapter Banner -> Fruit Swipe Saga World Header!
            float plaqueW = Mathf.Min(256f, canvasWidth - 52f);
            Rect chapPlaque = new Rect((canvasWidth - plaqueW) * 0.5f, 74f, plaqueW, 56f);
            if (fsPopupHeaderRibbon != null)
                GUI.DrawTexture(chapPlaque, fsPopupHeaderRibbon, ScaleMode.StretchToFill, true);
            else if (apkLevelPlaque != null)
                GUI.DrawTexture(chapPlaque, apkLevelPlaque, ScaleMode.StretchToFill, true);
            else
                Surface(chapPlaque, GoldEdge, Cream, 24f);
            if (mainExpansionError == null && first < totalLevels)
            {
                OutlinedText(new Rect(chapPlaque.x + 24f, chapPlaque.y + 4f, chapPlaque.width - 48f, chapPlaque.height * 0.70f),
                    (first>=200 ? UiText.Pick("Chapter ","Chương ")+CampaignEntry(first).chapter : UiText.ChapterTitle(CampaignEntry(first).chapter)) +
                    (mainExpansionSource == 0 && CampaignEntry(end - 1).chapter != CampaignEntry(first).chapter
                        ? "–" + CampaignEntry(end - 1).chapter : ""), 21, Color.white, new Color32(146, 40, 20, 235));
            }

            // Responsive 4x5 Fruit Swipe 3D Level Pedestals Grid anchored cleanly between Header and Footer
            float footerY = canvasHeight - 76f;
            float gridTop = 142f;
            float gridBottom = footerY - 14f;
            float gridW = Mathf.Min(460f, canvasWidth - 32f);
            float gridLeft = (canvasWidth - gridW) * 0.5f;
            const int cols = 4;
            const int rows = 5;
            const float gapX = 10f;
            float cellW = (gridW - gapX * (cols - 1)) / cols;
            float availGridH = Mathf.Max(290f, gridBottom - gridTop);
            float rowPitch = availGridH / rows;
            float cellH = Mathf.Min(82f, rowPitch - 6f);

            for (int i = first; i < end; i++)
            {
                var level = CampaignEntry(i);
                int slot = i - first;
                int c = slot % cols;
                int r = slot / cols;
                Rect cell = new Rect(gridLeft + c * (cellW + gapX), gridTop + r * rowPitch, cellW, cellH);
                Rect cv = PressVisualRect(cell);

                bool cleared = mainExpansionSource == 0 ? (i>=mainExpansion.levels.Length ? i<frontierIdx : Progress.IsCleared(level.id)) :
                    PlayerPrefs.GetInt(MainExpansionClearKey(level.id), 0) != 0;
                bool isCurrent = i == frontierIdx;
                bool isHard = mainExpansionSource == 0 ? LevelIntro.CampaignTier(level.id) > 0 :
                    level.target == "Hard" || level.target == "Boss" || level.target == "Challenge";

                // Draw 3D Saga Cylindrical Pedestal!
                Texture2D pedTex = isCurrent ? fsPedestalPink
                    : isHard ? fsPedestalHard
                    : cleared ? fsPedestalBlue
                    : null;

                if (pedTex != null)
                {
                    Rect pedRect = new Rect(cv.x + 2f, cv.y + cv.height * 0.24f, cv.width - 4f, cv.height * 0.72f);
                    GUI.DrawTexture(pedRect, pedTex, ScaleMode.ScaleToFit, true);
                    Color strokeCol = isCurrent ? new Color32(158, 24, 96, 235)
                        : isHard ? new Color32(142, 64, 12, 235)
                        : new Color32(16, 72, 152, 235);
                    OutlinedText(new Rect(cv.x, cv.y + 4f, cv.width, cv.height * 0.58f),
                        level.id.ToString(), 23, Color.white, strokeCol);
                }
                else
                {
                    if (fsPedestalBlue != null)
                    {
                        Color prev = GUI.color;
                        GUI.color = new Color(0.76f, 0.78f, 0.84f, 0.92f);
                        Rect pedRect = new Rect(cv.x + 2f, cv.y + cv.height * 0.24f, cv.width - 4f, cv.height * 0.72f);
                        GUI.DrawTexture(pedRect, fsPedestalBlue, ScaleMode.ScaleToFit, true);
                        GUI.color = prev;
                    }
                    else if (apkCardCream != null)
                    {
                        DrawNineSliceBox(cv, apkCardCream, 16f);
                    }
                    OutlinedText(new Rect(cv.x, cv.y + 6f, cv.width, cv.height * 0.56f),
                        level.id.ToString(), 22, Color.white, new Color32(62, 68, 84, 225));
                }

                if (ClickButton(cell))
                {
                    LoadMainExpansion(i);
                    return;
                }
            }

            // Responsive Bottom Pagination Bar
            float navW = Mathf.Min(396f, canvasWidth - 32f);
            float navLeft = (canvasWidth - navW) * 0.5f;
            if (Button(new Rect(navLeft, footerY, 106f, 50f), "‹  Prev", mainExpansionPage > 0))
                mainExpansionPage--;
            OutlinedText(new Rect(navLeft + 110f, footerY, navW - 220f, 50f),
                (mainExpansionPage + 1) + " / " + pageCount, 18, Color.white, new Color32(28, 44, 22, 220));
            if (Button(new Rect(navLeft + navW - 106f, footerY, 106f, 50f), "Next  ›", mainExpansionPage + 1 < pageCount))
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
            testBoard=testPicker=false;
            ResetMechanics();
            specialMode=false;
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

        private void RefreshVerifiedStateCache()
        {
            if (verifiedPreview == null) return;
            dropSource = -1;
            verifiedPosition = verifiedPreview.GetPositionStatus();
            // Compute 64-state BFS dead-loop detection ONCE per move/state transition instead of every OnGUI frame
            cachedDeadLoop = verifiedPosition == VerifiedPositionStatus.Playable && verifiedPreview.IsClosedDeadLoop();
            bool dead=verifiedPosition==VerifiedPositionStatus.NoLegalMove || cachedDeadLoop;
            if(dead && !wasDead)
            {
                wasDead=true;
                TrackSkill(s=>{s.dirty=true;s.deaths++;});
            }
            else wasDead=dead;
            int goal = Mathf.Max(1, verifiedPreview.Goal);
            cachedQuotaText = shownCups + "/" + goal;
            if (mainExpansionIndex >= 0 && mainExpansion != null)
                cachedLevelHeaderTitle = SpecialPlaying ? UiText.Pick("Special","Đặc biệt") : UiText.LevelTitle(CurrentLevelId);
            else if (pilotIndex >= 0 && pilotBank != null && pilotIndex < pilotBank.levels.Length)
                cachedLevelHeaderTitle = "Pilot " + pilotBank.levels[pilotIndex].id;
            else
                cachedLevelHeaderTitle = "Preview";
        }

        private int GetMaxBoardCapacity()
        {
            if (verifiedPreview == null) return 6;
            int maxCap = 4;
            for (int i = 0; i < verifiedOrder.Count; i++)
            {
                var r = verifiedPreview.Get(verifiedOrder[i]);
                if (r != null && r.Capacity > maxCap) maxCap = r.Capacity;
            }
            return maxCap;
        }

        private ScreenLayout.PlayfieldMetrics CurrentPlayfield()
        {
            return ScreenLayout.ComputePlayfield(canvasWidth, canvasHeight,
                Mathf.Max(1, verifiedOrder.Count), GetMaxBoardCapacity());
        }

        private void RestartCurrentVerifiedLevel(bool keepStreak = false)
        {
            if(saveFault) return;
            if(TestingLevel) { LoadTestLevel(CurrentLevelId);return; }
            if(!keepStreak) BreakRankStreak();
            if(SpecialPlaying) LoadSpecial(true);
            else if (mainExpansionIndex >= 0) LoadCampaignBoard(mainExpansionIndex,true);
            else if (pilotIndex >= 0) LoadPilot(pilotIndex);
            else if (mechanicProbe >= 0) OpenMechanicProbe(mechanicProbe);
            else StartVerifiedPreview(verifiedEffectsPreview, verifiedArrivalPreview);
        }

        private void ResetVerifiedView()
        {
            verifiedOrder.Clear();
            for (int i = 0; i < verifiedPreview.Count; i++)
                verifiedOrder.Add(i);
            verifiedOrderHistory.Clear();
            verifiedStartedAt = Time.unscaledTime;
            int difficulty = mainExpansionIndex < 0 ? 0 : PlayingLevel.difficulty;
            int rows = 1;
            iqItemCount = 0;
            var initial = verifiedPreview.ExportSnapshot();
            foreach (var group in new[] { initial.Ropes, initial.Queue })
                if (group != null)
                    foreach (var rope in group)
                        if (rope != null)
                        {
                            rows = Mathf.Max(rows, rope.Capacity);
                            iqItemCount += rope.Flowers?.Length ?? 0;
                        }
            verifiedCombo = new VerifiedComboTracker(rows, difficulty, 0, verifiedPreview.Cups);
            ClearVerifiedSelection();
            verifiedFlightEnd = 0;
            verifiedFlightLandingPending = false;
            verifiedHarvestAnimEnd = 0;

            verifiedArrival = -1;
            verifiedLastWinWasFirstClear = false;
            chapterCompleted = false;
            worldPrizePending = false;
            finishCoins = 0;
            verifiedComboStreak = 0;
            guaranteedIq = 0;
            ResetMotion(true);

            // Select 1 Event Gift Box Collectible target color on Campaign Levels >= 5 (purely visual skin mapping matching rank_collectible!)
            verifiedEventColor = -1;
            int lvId = mainExpansionIndex >= 0 && mainExpansion != null ? CurrentLevelId
                : (pilotIndex >= 0 && pilotBank != null ? pilotBank.levels[pilotIndex].id : 0);
            bool bonus = InCampaign && coinRound.level == lvId && coinRound.doubleCoins;
            roundIq = new IqRound.Progress
            {
                goal = lvId >= IqRound.FirstLevel && !SpecialPlaying && !bonus ? verifiedPreview.Goal : 0,
                highWater = verifiedPreview.Cups
            };
            if (!SpecialPlaying && lvId >= 5 && verifiedPreview != null)
            {
                verifiedEventKind = (lvId - 5) % 5;
                // Pick the last non-negative target color on the initial shelf so column 4/5 becomes an Event Gift Box column like Art goc!
                for (int i = verifiedPreview.Count - 1; i >= 0; i--)
                {
                    var rp = verifiedPreview.Get(i);
                    if (rp != null && rp.Target >= 0 && !rp.SunPot)
                    {
                        verifiedEventColor = rp.Target;
                        break;
                    }
                }
            }

            BeginRankRound();
            startingCoveredFlowers = 0;
            for (int i = 0; i < verifiedPreview.Count; i++)
                if (verifiedPreview.Get(i) != null) startingCoveredFlowers += verifiedPreview.Get(i).CoveredCount;
            pilotRopeJustUnlocked = false;
            verifiedMessage = "";
            ResumeVerifiedBoard();
            // A purchased or tutorial rope belongs to the level until it is won.
            // A resumed move log may already have restored it.
            if (PaidBoard && Economy.Purchased(BoosterId) > 0 && TryAddLevelRope())
                RecordExtraRope();
            RefreshVerifiedStateCache();
            ropeSprings.ResetAll(verifiedOrder.Count, true);
        }

        private void ClearVerifiedSelection()
        {
            verifiedSource = verifiedCut = verifiedHint = verifiedPressed = verifiedPressedCut = -1;
            verifiedDragStarted = false;
            ropeSprings.ReleaseAllPulls();
        }

        private Rect VerifiedColumn(int position, ScreenLayout.PlayfieldMetrics pf)
        {
            return new Rect(pf.PlayLeft + position * pf.ColumnWidth, pf.PotTopY,
                pf.ColumnWidth, pf.PlayBottomY - pf.PotTopY);
        }

        private static Rect VerifiedFlower(Rect col, int index, ScreenLayout.PlayfieldMetrics pf)
        {
            float d = pf.FlowerDiameter;
            float y = pf.RopeTopY + 18f + index * pf.SlotStep;
            return new Rect(col.center.x - d * 0.5f, y, d, d);
        }

        private static float EaseOutCubic(float x)
        {
            float inv = 1f - Mathf.Clamp01(x);
            return 1f - inv * inv * inv;
        }

        private static Vector2 EvalQuadraticBezier(Vector2 a, Vector2 control, Vector2 b, float t)
        {
            float u = 1f - t;
            return u * u * a + 2f * u * t * control + t * t * b;
        }

        private void CompletePendingFlightImpulse()
        {
            if (!verifiedFlightLandingPending) return;
            verifiedFlightLandingPending = false;
            if (verifiedFlightTarget >= 0)
            {
                int dstPos = verifiedOrder.IndexOf(verifiedFlightTarget);
                if (dstPos >= 0)
                    ropeSprings.TriggerDrop(dstPos, verifiedFlightDirSign,
                        verifiedFlightFlowers != null ? verifiedFlightFlowers.Length : 1);
            }
        }

        private int FindBestDropColumn(Vector2 pointer, int sourceId, int cutIndex,
            ScreenLayout.PlayfieldMetrics pf, out int bestPos, out bool isLegalTarget)
        {
            bestPos = -1;
            isLegalTarget = false;
            int count = verifiedOrder.Count;
            if (count == 0 || pointer.y < pf.PotTopY - 35f || pointer.y > pf.ToolbarArea.y - 4f)
                return -1;

            float colWidth = pf.ColumnWidth;
            float maxSnapDist = colWidth * 0.82f;
            int nearestId = -1;
            int nearestPos = -1;
            float nearestDist = float.MaxValue;

            int bestLegalId = -1;
            int bestLegalPos = -1;
            float bestLegalDist = float.MaxValue;

            for (int pos = 0; pos < count; pos++)
            {
                Rect area = VerifiedColumn(pos, pf);
                float dist = Mathf.Abs(pointer.x - area.center.x);
                if (dist > maxSnapDist) continue;
                int id = verifiedOrder[pos];

                if (dist < nearestDist)
                {
                    nearestDist = dist;
                    nearestId = id;
                    nearestPos = pos;
                }

                if (sourceId >= 0 && cutIndex >= 0 && id != sourceId &&
                    dist <= colWidth * 0.72f &&
                    CanDrop(sourceId, cutIndex, id))
                {
                    if (dist < bestLegalDist)
                    {
                        bestLegalDist = dist;
                        bestLegalId = id;
                        bestLegalPos = pos;
                    }
                }
            }

            if (nearestId == sourceId && nearestDist <= colWidth * 0.34f)
            {
                bestPos = nearestPos;
                isLegalTarget = false;
                return sourceId;
            }

            if (bestLegalId >= 0)
            {
                bestPos = bestLegalPos;
                isLegalTarget = true;
                return bestLegalId;
            }

            bestPos = nearestPos;
            isLegalTarget = false;
            return nearestId;
        }

        private void DrawVerifiedPreview()
        {
            if (InCampaign && radarStart>=0)
            {
                Fill(new Rect(0,0,canvasWidth,canvasHeight),new Color32(69,40,136,255),0);
                DrawRadar(true);
                return;
            }
            if (InCampaign && rankEvent == null && EnsureSeason() && RankSessionPending)
            {
                DrawSeasonPage(true);
                return;
            }
            guideHighlights.Clear();
            bool guide=mechanicGuide!=null && InCampaign && overlay==Overlay.None;
            bool enabled=GUI.enabled;
            if(guide) GUI.enabled=false;
            try { DrawVerifiedContent(); }
            finally { GUI.enabled=enabled; }
            if(guide && mechanicGuide!=null) DrawMechanicGuide(Time.realtimeSinceStartup);
        }

        private void DrawVerifiedContent()
        {
            EnsureApkArt();
            bool isExpansion = mainExpansionIndex >= 0;
            if (!isExpansion && pilotPicker)
            {
                DrawPilotPicker();
                return;
            }

            float now = Time.unscaledTime;
            bool animating = now < verifiedFlightEnd;
            bool idle = !animating;

            ScreenLayout.PlayfieldMetrics pf = CurrentPlayfield();

            // Zone 1: Responsive Header Bar (Back + Settings/Pause + Floral Level Plaque + Frosted Coin Pill)
            if (DrawApkBackButton(pf.BackButton))
            {
                if(TestingLevel) { OpenTestPicker();return; }
                BreakRankStreak();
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
            if (DrawApkSettingsButton(pf.SettingsButton))
            {
                ShowSettings();
                return;
            }

            var expLevel = isExpansion ? PlayingLevel : null;
            string diffTag = expLevel != null ? expLevel.target : "";
            if(isExpansion && !SpecialPlaying && mainExpansionSource==0 && CurrentLevelId>200)
            {
                if(sunColor>=0) diffTag="Sunlight";
                else if(CampaignGenerator.Kind(CurrentLevelId)==2) diffTag="Frozen";
            }
            else if(TestingLevel && variantUid!=null) diffTag=sunColor>=0?"Sunlight":"Frozen";
            bool campaign = isExpansion && !SpecialPlaying && mainExpansionSource == 0;
            if (campaign && diffTag != "Sunlight" && diffTag != "Frozen")
                diffTag = UiText.DifficultyLabel(DisplayDifficulty);
            bool hasHardBadge = campaign ? DisplayDifficulty > 0 :
                diffTag == "Hard" || diffTag == "Boss" || diffTag == "Challenge";

            if (apkLevelPlaque != null)
                GUI.DrawTexture(pf.LevelPlaque, apkLevelPlaque, ScaleMode.StretchToFill, true);
            else
                Surface(pf.LevelPlaque, GoldEdge, Cream, 24f);

            float titleYOffset = !string.IsNullOrEmpty(diffTag) && diffTag != "Normal" && diffTag != "Easy" ? 3f : 8f;
            OutlinedText(new Rect(pf.LevelPlaque.x + 8f, pf.LevelPlaque.y + titleYOffset, pf.LevelPlaque.width - 16f, 32f),
                TestingLevel ? "Test "+CurrentLevelId : cachedLevelHeaderTitle, 21, BarkInk, new Color(1f, 0.98f, 0.90f, 0.85f));

            if (hasHardBadge)
            {
                if (apkFireIcon != null)
                    GUI.DrawTexture(new Rect(pf.LevelPlaque.center.x - 32f, pf.LevelPlaque.y + 33f, 13f, 14f),
                        apkFireIcon, ScaleMode.ScaleToFit, true);
                Text(new Rect(pf.LevelPlaque.center.x - 16f, pf.LevelPlaque.y + 30f, 64f, 18f),
                    campaign ? UiText.DifficultyLabel(DisplayDifficulty) :
                    UiText.Pick(diffTag, diffTag == "Hard" ? "Khó" : diffTag == "Boss" ? "Trùm" : "Thử thách"), 11, new Color32(204, 52, 32, 255), true, TextAnchor.MiddleLeft);
            }
            else if (diffTag == "Frozen" || diffTag=="Sunlight")
            {
                Text(new Rect(pf.LevelPlaque.x, pf.LevelPlaque.y + 30f, pf.LevelPlaque.width, 18f),
                    diffTag=="Sunlight" ? UiText.Pick("Sunlight","Mặt trời") : UiText.Pick("Frozen", "Đóng băng"), 11, new Color32(24, 118, 186, 255), true, TextAnchor.MiddleCenter);
            }

            DrawCoins(pf.CoinPill);

            // Zone 2: IQ Genius Gauge (above Quota Shelf) + Reference Top-Arch Quota Shelf (0/N + harvested Full Baskets & Event Gift Boxes!)
            if (apkQuotaBarBg != null)
                GUI.DrawTexture(pf.QuotaShelf, apkQuotaBarBg, ScaleMode.StretchToFill, true);
            else
                Surface(pf.QuotaShelf, Biscuit, Cream, 18f);

            // Compact IQ Genius Gauge badge along top-left of Quota Shelf (centered inside wooden bezel)
            if (roundIq.goal > 0 && fsIqBarFull != null && fsIqBarEmpty != null)
            {
                Rect iqBar = new Rect(pf.QuotaShelf.x + 14f, pf.QuotaShelf.y + 10f, 96f, 20f);
                GUI.DrawTexture(iqBar, fsIqBarEmpty, ScaleMode.StretchToFill, true);
                float iqRatio = IqRound.Fill(verifiedRoundScoreIq);
                if (iqRatio > 0.02f)
                {
                    GUI.BeginGroup(new Rect(iqBar.x, iqBar.y, iqBar.width * iqRatio, iqBar.height));
                    GUI.DrawTexture(new Rect(0f, 0f, iqBar.width, iqBar.height), fsIqBarFull, ScaleMode.StretchToFill, true);
                    GUI.EndGroup();
                }
                OutlinedText(iqBar, "IQ " + verifiedRoundScoreIq, 11, Color.white, new Color32(42, 22, 8, 235));
            }

            OutlinedText(pf.QuotaCounter, cachedQuotaText, 15, BarkInk, new Color(1f, 0.98f, 0.90f, 0.85f));

            // Event Gift Box progress pill on top-right of Quota Shelf when active!
            if (verifiedEventColor >= 0 && fsGiftBoxClosed != null && fsGiftBoxClosed.Length > 0)
            {
                int evProgress = PlayerPrefs.GetInt("SortStreak.EventGifts", 0);
                int evTarget = evProgress < 3 ? 3 : (evProgress < 6 ? 6 : 12);
                Rect evBadge = new Rect(pf.QuotaShelf.xMax - 84f, pf.QuotaShelf.y + 6f, 70f, 20f);
                Fill(evBadge, new Color32(255, 236, 198, 235), 10f);
                Texture2D gTex = fsGiftBoxClosed[verifiedEventKind % fsGiftBoxClosed.Length];
                if (gTex != null)
                    GUI.DrawTexture(new Rect(evBadge.x + 3f, evBadge.y - 2f, 22f, 22f), gTex, ScaleMode.ScaleToFit, true);
                Text(new Rect(evBadge.x + 24f, evBadge.y, 44f, evBadge.height),
                    evProgress + "/" + evTarget, 11, PillInk, true, TextAnchor.MiddleCenter);
            }

            int goal = Mathf.Max(1, verifiedPreview.Goal);
            int cups = shownCups;
            int shownSlots = Mathf.Min(goal, 12);
            float innerShelfW = pf.QuotaShelf.width - 42f;
            float qStep = innerShelfW / Mathf.Max(1, shownSlots);
            float miniW = Mathf.Min(26f, qStep - 2f);
            float miniSeatY = pf.QuotaShelf.yMax - 12f;
            for (int s = 0; s < shownSlots; s++)
            {
                float sx = pf.QuotaShelf.x + 21f + s * qStep + (qStep - miniW) * 0.5f;
                Rect slotR = new Rect(sx, miniSeatY - miniW, miniW, miniW);
                if (s < cups)
                {
                    int historyIndex = s + Mathf.Max(0, cups - shownSlots);
                    int colHist = historyIndex < quotaColors.Count ? quotaColors[historyIndex] : 0;
                    if (historyIndex == cups - 1)
                    {
                        float pop = Mathf.Sin(Mathf.PI * Mathf.Clamp01((now - lastQuotaHit) / 0.18f));
                        float grow = pop * miniW * 0.09f;
                        slotR = new Rect(slotR.x - grow, slotR.y - 2 * grow, miniW + 2 * grow, miniW + 2 * grow);
                    }
                    if (sunColor>=0 && colHist==sunColor && sunBasket)
                        GUI.DrawTexture(slotR,sunBasket,ScaleMode.ScaleToFit,true);
                    else if (rankColor >= 0 && colHist == rankColor)
                        RankImage(slotR,"gift_"+RankIcon);
                    else if (colHist == verifiedEventColor && verifiedEventColor >= 0 && fsGiftBoxClosed != null && fsGiftBoxClosed.Length > 0)
                    {
                        Texture2D gTex = fsGiftBoxClosed[verifiedEventKind % fsGiftBoxClosed.Length];
                        if (gTex != null)
                            GUI.DrawTexture(FitBottomAnchoredAspect(slotR, gTex), gTex, ScaleMode.StretchToFill, true);
                        else
                            Pot(slotR, colHist, false, true);
                    }
                    else
                    {
                        // Show Overflowing Full Fruit Basket on the Quota Shelf (exact native aspect!)
                        Pot(slotR, colHist, false, true);
                    }
                }
                else if (apkQuotaSlotEmpty != null)
                    GUI.DrawTexture(FitBottomAnchoredAspect(slotR, apkQuotaSlotEmpty), apkQuotaSlotEmpty, ScaleMode.StretchToFill, true);
                else
                    Fill(slotR, Biscuit, 4f);
            }

            Event input = Event.current;
            bool dragging = verifiedPressed >= 0 && verifiedPressedCut >= 0 &&
                (verifiedDragStarted || input.type == EventType.MouseDrag && Vector2.Distance(input.mousePosition, verifiedPress) > DragThreshold);
            if (dragging && !verifiedDragStarted)
            {
                verifiedDragStarted = true;
                PlaySfx(pickTone != null ? pickTone : moveTone, 0.65f);
                HapticFeedback.LightTick();
            }

            int hoverColPos = -1;
            bool hoverIsLegal = false;
            if (dragging)
            {
                int srcPos = verifiedOrder.IndexOf(verifiedPressed);
                var srcRope = verifiedPreview.Get(verifiedPressed);
                if (srcPos >= 0 && srcRope != null)
                {
                    float cutDepth01 = Mathf.Clamp01((verifiedPressedCut + 0.5f) / Mathf.Max(1, srcRope.Capacity));
                    ropeSprings.SetPull(srcPos, input.mousePosition - verifiedPress, cutDepth01);
                }
                FindBestDropColumn(input.mousePosition, verifiedPressed, verifiedPressedCut,
                    pf, out hoverColPos, out hoverIsLegal);
            }

            // Zone 3: Authentic 3-Layer Z-Order Playfield matching Art goc & Fruit Swipe Blueprint!
            // Layer 1 (Back): Column Hover Capsules + Empty Picnic Baskets / Open Event Gift Box sitting ON TOP of Shelf Plank
            bool filling=animating && fillingBoard!=null && now-fillStart<.42f;
            var displayBoard=filling?fillingBoard:verifiedPreview;
            var displayOrder=filling?fillingOrder:verifiedOrder;
            for (int position = 0; position < displayOrder.Count; position++)
            {
                int id = displayOrder[position];
                var rope = displayBoard.Get(id);
                if (rope == null) continue;
                Rect area = VerifiedColumn(position, pf);
                if (animating && id == verifiedArrival)
                {
                    float slideT = Mathf.Clamp01((verifiedFlightEnd - now) / Mathf.Max(0.05f, verifiedFlightDuration));
                    area.x += area.width * slideT * slideT;
                }

                float ropeSpan = Mathf.Min(area.height - 44f, 24f + Mathf.Max(3, rope.Capacity) * pf.SlotStep);
                Rect capsuleRect = new Rect(area.x + 2f, pf.RopeTopY - 4f, area.width - 4f, ropeSpan + 16f);

                if (id == verifiedHint && !dragging)
                {
                    if (apkColHighlightGreen != null)
                        GUI.DrawTexture(capsuleRect, apkColHighlightGreen, ScaleMode.StretchToFill, true);
                    else
                        Fill(capsuleRect, new Color32(132, 244, 156, 95), capsuleRect.width * 0.5f);
                }
                else if (dragging && position == hoverColPos && id != verifiedPressed)
                {
                    Texture2D capTex = hoverIsLegal ? apkColHighlightGreen : apkColHighlightRed;
                    if (capTex != null)
                        GUI.DrawTexture(capsuleRect, capTex, ScaleMode.StretchToFill, true);
                    else
                        Fill(capsuleRect, hoverIsLegal
                            ? (Color)new Color32(132, 244, 156, 95)
                            : (Color)new Color32(252, 118, 118, 80), capsuleRect.width * 0.5f);
                }

                float potScale = ropeSprings.GetPotScale(position);
                // Match container body width 1:1 with visual fruit width (fruit sprite has ~8% edge padding -> 0.88 * FlowerDiameter)
                // and lock 100% to each container texture's exact native aspect ratio with clean headroom below QuotaShelf!
                float basePotW = Mathf.Min(area.width - 3f, pf.FlowerDiameter * 0.88f) * potScale;
                float plankSeatY = pf.CanopyBar.y + 7f;
                float maxPotH = Mathf.Max(34f, (plankSeatY - pf.QuotaShelf.yMax - 8f) * potScale);
                Rect potSeat = new Rect(
                    area.center.x - basePotW * 0.5f,
                    plankSeatY - basePotW,
                    basePotW,
                    basePotW);

                bool isEventCol = verifiedEventColor >= 0 && rope.Target == verifiedEventColor;
                bool hasIceInCol = rope.CutContainsIce(0);
                if(rope.FrozenPot && sunIce) DrawPotIce(potSeat);
                else if(rope.SunPot && sunBasket)
                {
                    Rect sunRect=FitBottomAnchoredAspect(potSeat,sunBasket,maxPotH);
                    if(sunGlow) GUI.DrawTexture(new Rect(sunRect.center.x-sunRect.width*.8f,sunRect.center.y-sunRect.width*.8f,
                        sunRect.width*1.6f,sunRect.width*1.6f),sunGlow,ScaleMode.ScaleToFit,true);
                    guideHighlights.Add(sunRect);
                    GUI.DrawTexture(sunRect,sunBasket,ScaleMode.ScaleToFit,true);
                }
                else if (rankColor >= 0 && rope.Target == rankColor && rankEvent != null && RankIcon == RankSeason.ParrotIcon)
                {
                    RankImage(potSeat, "gift_" + RankIcon);
                }
                else if (isEventCol && fsGiftBoxOpen != null)
                {
                    Rect giftRect = FitBottomAnchoredAspect(potSeat, fsGiftBoxOpen, maxPotH);
                    GUI.DrawTexture(giftRect, fsGiftBoxOpen, ScaleMode.StretchToFill, true);
                    // Draw translucent preview of target Event Sweet inside open gift box cavity!
                    if (fsEventSweets != null && fsEventSweets.Length > 0)
                    {
                        Texture2D sw = fsEventSweets[verifiedEventKind % fsEventSweets.Length];
                        if (sw != null)
                        {
                            Color prev = GUI.color;
                            GUI.color = new Color(1f, 1f, 1f, 0.82f);
                            float swSz = giftRect.width * 0.44f;
                            GUI.DrawTexture(new Rect(giftRect.center.x - swSz * 0.5f, giftRect.y + giftRect.height * 0.50f, swSz, swSz),
                                sw, ScaleMode.ScaleToFit, true);
                            GUI.color = prev;
                        }
                    }
                }
                else if (hasIceInCol && fsBasketFrozen != null && rope.Target < 0)
                {
                    Rect frozRect = FitBottomAnchoredAspect(potSeat, fsBasketFrozen, maxPotH);
                    GUI.DrawTexture(frozRect, fsBasketFrozen, ScaleMode.StretchToFill, true);
                }
                else
                {
                    Pot(potSeat, rope.Target, true, false, maxPotH);
                }
            }

            // Layer 2 (Middle): Full-width Honey-Wood 3D Shelf Plank cradling basket bottoms + Peeking White Bunny on right!
            Rect shelfPlank = new Rect(6f, pf.CanopyBar.y + 3f, canvasWidth - 12f, 23f);
            if (apkShelfBoard != null)
                GUI.DrawTexture(shelfPlank, apkShelfBoard, ScaleMode.StretchToFill, true);
            else
                Surface(shelfPlank, new Color32(152, 96, 38, 255), new Color32(238, 186, 116, 255), 8f);

            // Cute Peeking White Bunny resting paws on right corner of shelf (reacts surprised when Out of Moves!)
            bool noMovePreview = verifiedPosition == VerifiedPositionStatus.NoLegalMove || cachedDeadLoop;
            Texture2D bunnyTex = noMovePreview && fsShelfBunnySurprised != null ? fsShelfBunnySurprised : fsShelfBunnyHappy;
            // Keep the rightmost basket and its fruit badge readable on dense boards.
            float lastSeat = pf.PlayLeft + pf.PlayWidth - pf.ColumnWidth * 0.5f;
            float freeEdge = shelfPlank.xMax - lastSeat - pf.FlowerDiameter * 0.5f - 4f;
            if (bunnyTex != null && freeEdge >= 24f)
            {
                float bW = Mathf.Min(46f, freeEdge);
                float bH = bW * ((float)bunnyTex.height / Mathf.Max(1, bunnyTex.width));
                GUI.DrawTexture(new Rect(shelfPlank.xMax - bW - 2f, shelfPlank.y - bH + 10f, bW, bH),
                    bunnyTex, ScaleMode.ScaleToFit, true);
            }

            // Layer 3 (Front): Peg-Hooked Swallowtail Satin Ribbons / Candy Cords + 3D Capacity Flower Knots + Fruits + Ice + Crate Locks!
            for (int position = 0; position < displayOrder.Count; position++)
            {
                int id = displayOrder[position];
                var rope = displayBoard.Get(id);
                if (rope == null) continue;
                Rect area = VerifiedColumn(position, pf);
                if (animating && id == verifiedArrival)
                {
                    float slideT = Mathf.Clamp01((verifiedFlightEnd - now) / Mathf.Max(0.05f, verifiedFlightDuration));
                    area.x += area.width * slideT * slideT;
                }

                float ropeSpan = Mathf.Min(area.height - 44f, 24f + Mathf.Max(3, rope.Capacity) * pf.SlotStep);
                bool isEventCol = verifiedEventColor >= 0 && rope.Target == verifiedEventColor;

                // Mount ribbon_top peg-hook ON THE FRONT FACE of shelfPlank (y = shelfPlank.y + 2f)!
                float vineW = Mathf.Clamp(pf.FlowerDiameter * 0.44f, 15f, 23f);
                float hookTopY = shelfPlank.y + 2f;
                float totalRibbonH = (pf.RopeTopY + ropeSpan) - hookTopY;
                DrawCurvedApkRope(new Rect(area.center.x - vineW * 0.5f, hookTopY, vineW, totalRibbonH),
                    rope.Target, position, isEventCol);

                // 3D 5-Petal Capacity Knots at every empty slot along the swaying ribbon (exact centerline match!)
                Texture2D knotTex = rope.Target < 0 ? fsKnotPark
                    : (fsKnots != null ? fsKnots[rope.Target % fsKnots.Length] : fsKnotPark);
                for (int emptyIdx = rope.Count; emptyIdx < rope.Capacity; emptyIdx++)
                {
                    Rect emptySlot = VerifiedFlower(area, emptyIdx, pf);
                    float sx = SampleRibbonSwayX(position, emptySlot.center.y, hookTopY, totalRibbonH, vineW);
                    float d01 = Mathf.Clamp01((emptySlot.center.y - hookTopY) / Mathf.Max(36f, totalRibbonH));
                    float sy = ropeSprings.GetVerticalOffset(position, d01);
                    if (knotTex != null)
                    {
                        float kSz = Mathf.Clamp(pf.FlowerDiameter * 0.44f, 13f, 20f);
                        GUI.DrawTexture(new Rect(emptySlot.center.x - kSz * 0.5f + sx, emptySlot.center.y - kSz * 0.5f + sy, kSz, kSz),
                            knotTex, ScaleMode.ScaleToFit, true);
                    }
                    else
                    {
                        Fill(new Rect(emptySlot.center.x - 3.5f + sx, emptySlot.center.y - 3.5f + sy, 7f, 7f),
                            new Color(1f, 1f, 0.92f, 0.85f), 3.5f);
                    }
                }

                Vector2 landSquash = ropeSprings.GetLandingSquash(position);
                for (int i = 0; i < rope.Count; i++)
                {
                    if (dragging && id == verifiedPressed && i >= verifiedPressedCut)
                        continue;
                    if (animating && id == verifiedFlightTarget && i >= verifiedFlightTargetStart)
                        continue;

                    if(filling && fillingSources.Contains(id*1024+i)) continue;
                    Rect baseFlower = VerifiedFlower(area, i, pf);
                    float sx = SampleRibbonSwayX(position, baseFlower.center.y, hookTopY, totalRibbonH, vineW);
                    float d01 = Mathf.Clamp01((baseFlower.center.y - hookTopY) / Mathf.Max(36f, totalRibbonH));
                    float sy = ropeSprings.GetVerticalOffset(position, d01);

                    float fw = baseFlower.width * landSquash.x;
                    float fh = baseFlower.height * landSquash.y;
                    Rect flower = new Rect(
                        baseFlower.center.x - fw * 0.5f + sx,
                        baseFlower.center.y - fh * 0.5f + sy,
                        fw, fh);

                    if (id == verifiedSource && i >= verifiedCut)
                    {
                        float lift = EaseOutCubic(Mathf.Clamp01((now - pickupAt) / PickupSeconds));
                        float grow = flower.width * 0.045f * lift;
                        flower = new Rect(flower.x - grow, flower.y - grow - 5f * lift,
                            flower.width + grow * 2f, flower.height + grow * 2f);
                        if (apkFlowerAura != null)
                        {
                            float aw = flower.width * 1.38f;
                            GUI.DrawTexture(new Rect(flower.center.x - aw * 0.5f, flower.center.y - aw * 0.5f, aw, aw),
                                apkFlowerAura, ScaleMode.ScaleToFit, true);
                        }
                        else
                            Fill(new Rect(flower.x - 3, flower.y - 3, flower.width + 6, flower.height + 6), Cream, 8);
                    }

                    if (id == verifiedSource && i >= verifiedCut && !dragging)
                    {
                        float pad = i == verifiedCut ? 3.5f : 2f;
                        Fill(new Rect(flower.x - pad, flower.y - pad, flower.width + pad * 2,
                            flower.height + pad * 2), new Color32(255, 184, 29, 245), flower.width);
                        Fill(flower, Cream, flower.width * 0.5f);
                    }
                    DrawVerifiedFlower(flower, rope.At(i));
                    if (rope.IsIceCube(i))
                    {
                        if (apkIceCube != null)
                        {
                            guideHighlights.Add(flower);
                            Color prevIce = GUI.color;
                            GUI.color = new Color(1f, 1f, 1f, 0.74f);
                            GUI.DrawTexture(new Rect(flower.x - 3f, flower.y - 3f, flower.width + 6f, flower.height + 6f),
                                apkIceCube, ScaleMode.ScaleToFit, true);
                            GUI.color = prevIce;
                        }
                        else
                            Fill(new Rect(flower.x, flower.y, flower.width, flower.height), new Color(0.75f, 0.94f, 1f, 0.55f), 8f);
                    }
                }

                bool hintedDestination = !dragging && id == verifiedHint;
                if ((hintedDestination || (dragging && position == hoverColPos && id != verifiedPressed)) &&
                    rope.Condition == VerifiedBoard.LockCondition.None)
                {
                    int badgeSlot = Mathf.Min(rope.Count, Mathf.Max(0, rope.Capacity - 1));
                    Rect markBase = VerifiedFlower(area, badgeSlot, pf);
                    float md01 = Mathf.Clamp01((markBase.center.y - pf.RopeTopY) / Mathf.Max(36f, ropeSpan));
                    float msx = ropeSprings.GetHorizontalOffset(position, md01);
                    Rect markR = new Rect(markBase.center.x - 11f + msx, markBase.center.y - 11f, 22f, 22f);
                    Texture2D markTex = (hintedDestination || hoverIsLegal) ? apkColMarkTick : apkColMarkCross;
                    if (markTex != null)
                        GUI.DrawTexture(markR, markTex, ScaleMode.ScaleToFit, true);
                }

                int? lockCount = pilotIndex >= 0 ? rope.Threshold : verifiedPreview.RemainingCollectionsForLock(id);
                if (rope.Condition != VerifiedBoard.LockCondition.None)
                {
                    Rect doorRect = new Rect(area.x + 2f, pf.RopeTopY - 2f, area.width - 4f, ropeSpan + 2f);
                    if (apkWoodLockFrame != null)
                        DrawNineSliceBox(doorRect, apkWoodLockFrame, 16f);
                    else
                        Surface(doorRect, new Color32(138, 82, 32, 255), new Color32(214, 152, 78, 235), 10f);

                    // Unstretched 3D Golden Padlock centered neatly on the wooden crate shutter!
                    if (apkWoodLockClasp != null)
                    {
                        float lockW = Mathf.Min(28f, doorRect.width * 0.62f);
                        float lockH = lockW * 1.22f;
                        GUI.DrawTexture(new Rect(doorRect.center.x - lockW * 0.5f, doorRect.center.y - lockH * 0.45f, lockW, lockH),
                            apkWoodLockClasp, ScaleMode.ScaleToFit, true);
                    }

                    Rect badge = new Rect(area.x - 1f, pf.PotTopY - 19f, area.width + 2f, 20f);
                    Surface(badge, new Color32(236, 174, 68, 255), new Color32(92, 54, 22, 240), 8f);
                    if (rope.Condition == VerifiedBoard.LockCondition.CollectType)
                    {
                        Text(new Rect(badge.x + 2f, badge.y, badge.width - 17f, badge.height),
                            "x" + lockCount, 11, Color.white, true, TextAnchor.MiddleCenter);
                        DrawVerifiedFlower(new Rect(badge.xMax - 17f, badge.y + 2f, 15f, 15f), rope.LockValue);
                    }
                    else
                    {
                        string condition = rope.Condition == VerifiedBoard.LockCondition.CollectCount
                            ? "x" + lockCount : "Locked";
                        Text(badge, condition, 11, Color.white, true, TextAnchor.MiddleCenter);
                    }
                }
            }

            // Animated White Cartoon Glove Tutorial Pointer on Level 1 (Moves == 0)
            if (isExpansion && expLevel != null && expLevel.id == 1 && verifiedPreview.Moves == 0 &&
                !dragging && !animating && overlay == Overlay.None && apkGuideGlove != null)
            {
                Board.SegmentMove tutMove;
                if (TryVerifiedGuide(out tutMove) || CampaignCatalog.VisibleHint(verifiedPreview, out tutMove))
                {
                    int sPos = verifiedOrder.IndexOf(tutMove.Source);
                    int dPos = verifiedOrder.IndexOf(tutMove.Destination);
                    if (sPos >= 0 && dPos >= 0)
                    {
                        Rect sFl = VerifiedFlower(VerifiedColumn(sPos, pf), tutMove.StartIndex, pf);
                        var dRope = verifiedPreview.Get(tutMove.Destination);
                        Rect dFl = VerifiedFlower(VerifiedColumn(dPos, pf), dRope != null ? dRope.Count : 0, pf);
                        float cycle = (now * 0.72f) % 1f;
                        float ease = EaseOutCubic(Mathf.Clamp01(cycle * 1.25f));
                        Vector2 handPos = Vector2.Lerp(sFl.center, dFl.center, ease);
                        if (apkFlowerAura != null && cycle < 0.28f)
                        {
                            float aw = sFl.width * 1.42f;
                            GUI.DrawTexture(new Rect(sFl.center.x - aw * 0.5f, sFl.center.y - aw * 0.5f, aw, aw),
                                apkFlowerAura, ScaleMode.ScaleToFit, true);
                        }
                        GUI.DrawTexture(new Rect(handPos.x - 8f, handPos.y - 4f, 48f, 48f),
                            apkGuideGlove, ScaleMode.ScaleToFit, true);
                        AdaptiveFrameRate.Wake(0.5f);
                    }
                }
            }

            // Dragged fruit/sweet stack with Sparkling Selection Ring, 1.12x pickup lift & SOFT RADIAL ALPHA SHADOW (0% black circle!)
            if (dragging)
            {
                var rope = verifiedPreview.Get(verifiedPressed);
                Rect first = VerifiedFlower(VerifiedColumn(verifiedOrder.IndexOf(verifiedPressed), pf), verifiedPressedCut, pf);
                Vector2 offset = input.mousePosition - verifiedPress;
                const float liftScale = 1.12f;
                const float thumbClearanceY = -16f;
                float lw = first.width * liftScale;
                float lh = first.height * liftScale;
                float baseX = first.center.x + offset.x - lw * 0.5f;
                float baseY = first.center.y + offset.y + thumbClearanceY - lh * 0.5f;
                for (int i = verifiedPressedCut; i < rope.Count; i++)
                {
                    float fy = baseY + pf.SlotStep * (i - verifiedPressedCut);
                    DrawSoftDropShadow(new Rect(baseX - 4f, fy + 4f, lw + 12f, lh + 12f), 0.44f);
                    if (i == verifiedPressedCut && apkFlowerAura != null)
                    {
                        float aw = lw * 1.34f;
                        GUI.DrawTexture(new Rect(baseX + lw * 0.5f - aw * 0.5f, fy + lh * 0.5f - aw * 0.5f, aw, aw),
                            apkFlowerAura, ScaleMode.ScaleToFit, true);
                    }
                    DrawVerifiedFlower(new Rect(baseX, fy, lw, lh), rope.At(i));
                }
            }

            // Parabolic Quadratic Bezier Flight Arc
            DrawFillFlights(now);
            DrawThaw(now);
            if (animating && verifiedFlightFlowers != null && verifiedFlightFlowers.Length > 0)
            {
                float rawT = Mathf.Clamp01((now - verifiedFlightStart) / Mathf.Max(0.05f, verifiedFlightDuration));
                float easedT = EaseOutCubic(rawT);
                float arcLift = Mathf.Clamp(24f + Mathf.Abs(verifiedFlightTo.x - verifiedFlightFrom.x) * 0.16f, 22f, 56f);
                Vector2 midControl = (verifiedFlightFrom + verifiedFlightTo) * 0.5f + new Vector2(0f, -arcLift);
                Vector2 position = returning
                    ? Vector2.Lerp(verifiedFlightFrom, verifiedFlightTo, easedT)
                    : EvalQuadraticBezier(verifiedFlightFrom, midControl, verifiedFlightTo, easedT);
                float flightPop = Mathf.Lerp(flightScale, 1f, easedT) + 0.06f * Mathf.Sin(rawT * Mathf.PI);
                float d = verifiedFlightDiameter * flightPop;
                float shift = (d - verifiedFlightDiameter) * 0.5f;
                for (int i = 0; i < verifiedFlightFlowers.Length; i++)
                    DrawVerifiedFlower(new Rect(position.x - shift, position.y - shift + i * verifiedFlightStep,
                        d, d), verifiedFlightFlowers[i]);
            }

            // Collected Full Basket / Closed Event Gift Box Harvest Fly-Up Celebration to Quota Shelf!
            foreach (var delivery in deliveries)
            {
                if (now < delivery.Start) continue;
                float ht = Mathf.Clamp01((now - delivery.Start) / (delivery.End - delivery.Start));
                var verifiedHarvestFrom = delivery.From;
                var verifiedHarvestTo = QuotaTarget(pf, goal, delivery.Index);
                int verifiedHarvestColor = delivery.Color;
                bool verifiedHarvestIsGift = verifiedEventColor >= 0 && delivery.Color == verifiedEventColor;
                // Hold & pop on shelf for first 28% so player sees Overflowing Full Basket / Closed Gift Box, then fly up Bezier arc!
                float flyT = ht < 0.28f ? 0f : (ht - 0.28f) / 0.72f;
                float he = EaseOutCubic(flyT);
                Vector2 hCtrl = (verifiedHarvestFrom + verifiedHarvestTo) * 0.5f + new Vector2(0f, -38f);
                Vector2 hp = EvalQuadraticBezier(verifiedHarvestFrom, hCtrl, verifiedHarvestTo, he);
                float popScale = ht < 0.28f
                    ? (1.0f + 0.22f * Mathf.Sin((ht / 0.28f) * Mathf.PI))
                    : Mathf.Lerp(1f, miniW / (pf.FlowerDiameter * 0.96f), he);
                float hw = pf.FlowerDiameter * 0.96f * popScale;
                float hh = hw;
                if (fsStarburstRing != null || apkFlowerAura != null)
                {
                    Texture2D ring = fsStarburstRing != null ? fsStarburstRing : apkFlowerAura;
                    Color prev = GUI.color;
                    GUI.color = new Color(1f, 1f, 1f, 1f - flyT * 0.85f);
                    GUI.DrawTexture(new Rect(hp.x - hw * 0.85f, hp.y - hh * 0.85f, hw * 1.7f, hh * 1.7f),
                        ring, ScaleMode.ScaleToFit, true);
                    GUI.color = prev;
                }
                Rect hRect = new Rect(hp.x - hw * 0.5f, hp.y - hh * 0.5f, hw, hh);
                if (sunColor>=0 && delivery.Color==sunColor && sunBasket)
                    GUI.DrawTexture(hRect,sunBasket,ScaleMode.ScaleToFit,true);
                else if (rankColor >= 0 && delivery.Color == rankColor)
                    RankImage(hRect,"gift_"+RankIcon);
                else if (verifiedHarvestIsGift && fsGiftBoxClosed != null && fsGiftBoxClosed.Length > 0)
                {
                    Texture2D gTex = fsGiftBoxClosed[verifiedEventKind % fsGiftBoxClosed.Length];
                    if (gTex != null)
                    {
                        float gh = hw * ((float)gTex.height / Mathf.Max(1, gTex.width));
                        GUI.DrawTexture(new Rect(hp.x - hw * 0.5f, hp.y - gh * 0.5f, hw, gh), gTex, ScaleMode.StretchToFill, true);
                    }
                    else Pot(hRect, verifiedHarvestColor, false, true);
                }
                else
                {
                    Pot(hRect, verifiedHarvestColor, false, true);
                }
            }

            // Render 3D Combo Praise Banners & Full-Screen Confetti Shower!
            bool victoryReady = idle && verifiedPreview.Won && deliveries.Count == 0 && !victoryPending;
            if (!victoryReady)
            {
                bool hidePraise = dragging || verifiedSource >= 0 || verifiedPressed >= 0 ||
                    (!string.IsNullOrEmpty(verifiedMessage) && now < messageUntil) || cachedDeadLoop ||
                    verifiedPosition == VerifiedPositionStatus.NoLegalMove;
                vfx.Draw(fsConfettiParticles, hidePraise ? null : fsPraiseBanners,
                    fsStarburstRing != null ? fsStarburstRing : apkFlowerAura);
            }

            // Zero-GC cached dead-loop check
            bool noMove = verifiedPosition == VerifiedPositionStatus.NoLegalMove || cachedDeadLoop;
            bool canAddExtraVine = CanAddLevelRope;

            // Zone 4: Contextual Non-Cluttering Toast / Out-of-Moves Recovery Card
            if (!animating && !verifiedPreview.Won)
            {
                if (noMove)
                {
                    float cardW = Mathf.Min(380f, canvasWidth - 28f);
                    Rect recCard = new Rect((canvasWidth - cardW) * 0.5f, pf.ToolbarArea.y - 68f, cardW, 58f);
                    Surface(recCard, new Color32(228, 92, 68, 255), new Color32(255, 246, 236, 245), 16f);
                    Text(new Rect(recCard.x + 12f, recCard.y + 4f, recCard.width - 24f, 24f),
                        UiText.OutOfMovesTitle(cachedDeadLoop), 16, new Color32(196, 48, 34, 255), true, TextAnchor.MiddleCenter);
                    bool fillReady=(replacedProp=="undo" || replacedProp=="hint") && CurrentLevelId>=UnlockProp(replacedProp);
                    string advice=fillReady?UiText.Pick("Try Fill Pot to complete a basket.","Dùng Đầy giỏ để hoàn thành một giỏ."):UiText.OutOfMovesHint(canAddExtraVine);
                    Text(new Rect(recCard.x + 12f, recCard.y + 27f, recCard.width - 24f, 24f),
                        now<messageUntil && !string.IsNullOrEmpty(verifiedMessage)?verifiedMessage:advice, 12, BarkInk, true, TextAnchor.MiddleCenter);
                }
                else if (!string.IsNullOrEmpty(verifiedMessage) && now < messageUntil)
                {
                    float pillW = Mathf.Min(346f, canvasWidth - 40f);
                    Rect toastR = new Rect((canvasWidth - pillW) * 0.5f, pf.ToolbarArea.y - 44f, pillW, 32f);
                    Fill(toastR, new Color32(24, 38, 22, 182), 16f);
                    Text(toastR, verifiedMessage, 13, Color.white, true, TextAnchor.MiddleCenter);
                }
            }

            // Zone 5: Responsive Bottom-Anchored Booster Dock (Undo, Hint, +1 Vine with exact count, Restart with confirm)
            int remainingVines = PaidBoard && canAddExtraVine
                ? (Economy.Vouchers > 0 ? -4 : -3)
                : (canAddExtraVine ? 1 : 0);
            bool undoLocked = UndoLocked;
            int undoBadge=!PaidBoard || !AllowRewards ? -2 : undoLocked ? -1 : Economy.Undos>0 ? Economy.Undos : -5;
            if(replacedProp=="undo") DrawFillButton(ScreenLayout.BoosterSlot(pf.ToolbarArea,0),animating);
            else if (ToolButton(ScreenLayout.BoosterSlot(pf.ToolbarArea, 0), "↶", UiText.Undo,
                !undoLocked && verifiedPreview.CanUndo && !verifiedPreview.Won && !animating, false, undoBadge))
            {
                UndoVerifiedMove();
            }
            bool hintLocked = HintLocked;
            int hintBadge = !PaidBoard || !AllowRewards ? -2 : hintLocked ? -1 : Economy.Hints>0 ? Economy.Hints : -5;
            if(replacedProp=="hint") DrawFillButton(ScreenLayout.BoosterSlot(pf.ToolbarArea,1),animating);
            else if (ToolButton(ScreenLayout.BoosterSlot(pf.ToolbarArea, 1), "?", UiText.Hint,
                !hintLocked && verifiedPosition == VerifiedPositionStatus.Playable && !noMove && !verifiedPreview.Won && !animating,
                false, hintBadge))
            {
                TriggerVerifiedHint();
            }
            if (ToolButton(ScreenLayout.BoosterSlot(pf.ToolbarArea, 2), "+", UiText.AddVine,
                canAddExtraVine && !animating, noMove && canAddExtraVine, remainingVines))
            {
                if (PaidBoard)
                {
                    OpenRibbonOffer();
                }
                else
                {
                    bool applied = false;
                    if (pilotIndex >= 0 && pilotBank != null)
                    {
                        int cleared = PlayerPrefs.GetInt(PilotUnlockKey, 0);
                        applied = verifiedPreview.AddRope(pilotBank.addRope,
                            pilotBank.levels[pilotIndex].addRopeCapacity, cleared) == VerifiedMoveStatus.Applied;
                    }
                    if (!applied)
                        applied = verifiedPreview.ApplyDeadlockRopeGrant(GetMaxBoardCapacity()) == VerifiedMoveStatus.Applied;
                    if (!applied)
                    {
                        // Legacy previews only. Never bypass the campaign purchase dialog.
                        applied = TryGrantCampaignExtraVine(GetMaxBoardCapacity());
                    }
                    if (applied) ShowVerifiedExtraRope();
                }
            }
            if (ToolButton(ScreenLayout.BoosterSlot(pf.ToolbarArea, 3), "↻", UiText.Restart, !animating, false, -1))
            {
                if (verifiedPreview.Moves > 0 && !noMove && !verifiedPreview.Won)
                    ShowRestart();
                else
                    RestartCurrentVerifiedLevel();
            }

            // Celebratory Fruit Swipe "COMPLETED!" Victory Modal with 3-Tier Picnic Cart & Mascots!
            if (victoryReady)
            {
                if(TestingLevel) { DrawTestVictory();return; }
                if(SpecialPlaying) { DrawSpecialPrize(); return; }
                if(DrawCoinWin(pf.CoinPill,now-coinWinStart)) return;
                if (rankAward > 0 && DrawRankFlight(pf,now)) return;
                if (rankAward > 0 && DrawRoundStanding()) return;
                if (worldPrizePending && overlay == Overlay.None)
                {
                    worldPrizePending = false;
                    prizeStart = Time.unscaledTime;
                    overlay = Overlay.WorldPrize;
                    return;
                }
                DrawVerifiedVictoryModal(isExpansion);
                return;
            }

            bool inputReady = mechanicGuide==null && !pendingAction && overlay == Overlay.None && now >= verifiedFlightEnd - 0.065f;
            if (inputReady && !verifiedPreview.Won && !noMove && verifiedPosition != VerifiedPositionStatus.InvalidConfig)
                HandleVerifiedInput(input, pf);
            if (animating || dragging || ropeSprings.IsAnimating || vfx.IsAnimating || now < verifiedHarvestAnimEnd)
                GUI.changed = true;
        }

        private bool TryGrantCampaignExtraVine(int capacity)
        {
            if (PaidBoard || verifiedPreview == null || verifiedPreview.AddedRopes > 0 || verifiedPreview.Won)
                return false;
            // Legacy previews only. Campaign grants go through the wallet.
            var settings = new VerifiedBoard.AddRopeSettings { UnlockLevel = 1, UsageLimit = 1, Cost = 0 };
            return verifiedPreview.AddRope(settings, Mathf.Max(4, capacity), settings.UnlockLevel)
                == VerifiedMoveStatus.Applied;
        }

        private void TriggerVerifiedHint()
        {
            messageUntil = Time.unscaledTime + 2.2f;
            bool charge = PaidBoard && AllowRewards;
            if (HintLocked || (charge && (replacedProp=="hint" || verifiedPreview.Won))) return;
            if (charge && Economy.Hints==0 && Economy.Balance<RewardEconomy.HintPrice)
            {
                verifiedMessage=UiText.Pick("Hint costs ","Cần ")+Coins(RewardEconomy.HintPrice)+UiText.Pick(""," để dùng gợi ý");
                PlaySfx(rejectTone,.7f);
                return;
            }
            Board.SegmentMove hint;
            bool hasHint = TryVerifiedGuide(out hint);
            bool protectedInformation = verifiedPreview.ContainsCoveredFlowers();
            var status = VerifiedSearchStatus.Unsupported;
            bool visibleOnly = !hasHint && protectedInformation && CampaignCatalog.VisibleHint(verifiedPreview, out hint);
            hasHint |= visibleOnly;
            if (!hasHint && !protectedInformation)
            {
                List<Board.SegmentMove> solution;
                status = verifiedPreview.Solve(4000, 40, out solution, out _);
                hasHint = status == VerifiedSearchStatus.Solved && solution.Count > 0;
                if (hasHint) hint = solution[0];
            }
            if (hasHint && verifiedPreview.Inspect(hint) == VerifiedMoveStatus.Applied)
            {
                if (charge && !StageBooster().ChargeHint()) return;
                roundIq.usedProp = true;
                if (charge) TrackSkill(s=>s.hints++);
                pickupAt = Time.unscaledTime;
                verifiedSource = hint.Source;
                verifiedCut = hint.StartIndex;
                verifiedHint = hint.Destination;
                verifiedMessage = UiText.Pick(
                    "Move the outlined fruit to the check mark",
                    "Chuyển trái viền vàng đến dấu tích");
                PlaySfx(pickTone != null ? pickTone : moveTone, 0.7f);
                HapticFeedback.LightTick();
            }
            else
            {
                verifiedMessage = replacedProp=="undo" ?
                    UiText.Pick("No safe hint found. Try Fill Pot.","Chưa có gợi ý an toàn. Thử Đầy giỏ.") : protectedInformation
                    ? UiText.Pick("Reveal hidden fruit or try Undo", "Hãy mở trái ẩn hoặc thử hoàn tác")
                    : UiText.Pick("No safe hint found. Try Undo.", "Chưa tìm được gợi ý an toàn. Hãy thử hoàn tác.");
            }
        }

        private void DrawVerifiedVictoryModal(bool isExpansion)
        {
            Rect dimRect = fullScreenLogical.width > 0f ? fullScreenLogical : new Rect(0, 0, canvasWidth, canvasHeight);
            Fill(dimRect, new Color32(18, 28, 42, 178), 0f);

            float cardW = Mathf.Min(376f, canvasWidth - 32f);
            float cardH = 474f;
            Rect card = new Rect((canvasWidth - cardW) * 0.5f, (canvasHeight - cardH) * 0.5f + 16f, cardW, cardH);

            // 3D Golden Victory Stars crowning the popup!
            if (fsVictoryStars != null)
            {
                GUI.DrawTexture(new Rect(card.center.x - 98f, card.y - 84f, 196f, 78f),
                    fsVictoryStars, ScaleMode.ScaleToFit, true);
            }

            Rect unusedClose;
            DrawFruitSwipePopup(card, UiText.VictoryTitle, out unusedClose, false);

            // Centerpiece: 3-Tier Wooden Picnic Fruit Cart + Cheering Blonde Girl & White Bunny (cleanly below ribbon!)
            float showY = card.y + 62f;
            if (fsVictoryCart != null)
            {
                GUI.DrawTexture(new Rect(card.x + 18f, showY, 174f, 178f), fsVictoryCart, ScaleMode.ScaleToFit, true);
            }
            if (fsGirlBunnyVictory != null)
            {
                GUI.DrawTexture(new Rect(card.xMax - 168f, showY + 10f, 150f, 168f), fsGirlBunnyVictory, ScaleMode.ScaleToFit, true);
            }
            else
            {
                Pot(new Rect(card.center.x - 36f, showY + 30f, 72f, 72f), 0, false, true);
            }

            Text(new Rect(card.x + 18f, card.y + 244f, card.width - 36f, 24f),
                chapterCompleted ? UiText.Pick("Chapter complete! +30 coins", "Xong chương! +30 xu") : UiText.VictorySubtitle, 15, BarkInk, true, TextAnchor.MiddleCenter);

            // IQ Genius + Coins + Saga World Mosaic Progress Tray
            Rect statBox = new Rect(card.x + 22f, card.y + 271f, card.width - 44f, 43f);
            if (apkCardCream != null)
                DrawNineSlicePill(statBox, apkCardCream);
            else
                Surface(statBox, Biscuit, Cream, 14f);

            bool campaign = isExpansion && mainExpansionSource == 0;
            int levels = campaign ? Progress.Count : flow.MainCount;
            int cleared = campaign ? Progress.Cleared : MainClears;
            int activeScene = StoryProgress.CurrentScene(levels, cleared);
            int unlockedPieces = StoryProgress.Unlocked(levels, cleared, activeScene);
            int totalPieces = StoryProgress.PiecesInScene(levels, activeScene);
            string rewardLine = (roundIq.goal > 0 ? "IQ " + verifiedRoundScoreIq + "   ·   " : "")
                + (verifiedLastWinWasFirstClear ? "+" + finishCoins + UiText.Pick(" Coins   ·   ", " xu   ·   ") : "")
                + (campaign && CurrentLevelId>200 ? UiText.Pick("Chapter ","Chương ")+PlayingLevel.chapter : UiText.SceneTitle(activeScene + 1) + " (" + unlockedPieces + "/" + totalPieces + ")");
            Text(statBox, rewardLine, 13, BarkInk, true, TextAnchor.MiddleCenter);

            // Sweet Gift Box Event Bar (3 -> 6 -> 12 Gifts)
            int evCount = PlayerPrefs.GetInt("SortStreak.EventGifts", 0);
            int evMilestone = evCount < 3 ? 3 : (evCount < 6 ? 6 : 12);
            Rect evBox = new Rect(card.x + 22f, card.y + 314f, card.width - 44f, 38f);
            Surface(evBox, new Color32(236, 162, 62, 255), new Color32(255, 246, 218, 255), 14f);
            if (fsGiftBoxClosed != null && fsGiftBoxClosed.Length > 0 && fsGiftBoxClosed[0] != null)
                GUI.DrawTexture(new Rect(evBox.x + 8f, evBox.y + 3f, 32f, 32f), fsGiftBoxClosed[0], ScaleMode.ScaleToFit, true);
            float fillRatio = Mathf.Clamp01(evCount / (float)evMilestone);
            Rect barTrack = new Rect(evBox.x + 46f, evBox.y + 11f, evBox.width - 118f, 16f);
            Fill(barTrack, new Color32(224, 198, 156, 255), 8f);
            if (fillRatio > 0.01f)
                Fill(new Rect(barTrack.x, barTrack.y, Mathf.Max(14f, barTrack.width * fillRatio), barTrack.height),
                    new Color32(116, 208, 42, 255), 8f);
            Text(new Rect(evBox.xMax - 68f, evBox.y, 62f, evBox.height),
                evCount + "/" + evMilestone, 13, PillInk, true, TextAnchor.MiddleCenter);
            if (rankAward > 0) DrawRankWin(evBox);

            int nextIndex = isExpansion && mainExpansionSource == 0 ? NextUnifiedLevelIndex() : mainExpansionIndex + 1;
            bool hasNext = (isExpansion && nextIndex < ExpansionCount) ||
                           (!isExpansion && pilotIndex >= 0 && pilotIndex + 1 < pilotBank.levels.Length);
            Rect nextBtn = new Rect(card.x + 30f, card.y + 362f, card.width - 60f, 54f);
            if (hasNext)
            {
                if (DrawApkPlayButton(nextBtn, UiText.NextLevel, "", false))
                {
                    if (isExpansion) PlayNext(nextIndex);
                    else LoadPilot(pilotIndex + 1);
                    return;
                }
            }

            Rect homeBtn = new Rect(card.center.x - 86f, card.y + 420f, 172f, 38f);
            if (DrawApkSecondaryButton(homeBtn, UiText.Home))
            {
                mainExpansionPicker = false;
                verifiedPreview = null;
                mainExpansionIndex = -1;
                while (flow.CurrentPage != Page.Home) flow.Back();
            }

            // Keep confetti sparkling while victory modal is open!
            vfx.Draw(fsConfettiParticles, null, null);
        }

        private void UndoVerifiedMove()
        {
            bool charge=PaidBoard && AllowRewards;
            if(saveFault || !verifiedPreview.CanUndo || verifiedPreview.Won) return;
            if (UndoLocked || (charge && replacedProp=="undo")) return;
            if(charge && Economy.Undos==0 && Economy.Balance<RewardEconomy.UndoPrice)
            {
                messageUntil=Time.unscaledTime+2.2f;
                verifiedMessage=UiText.Undo+" · "+Coins(RewardEconomy.UndoPrice);
                PlaySfx(rejectTone,.7f);
                return;
            }
            if (!verifiedPreview.Undo()) return;
            roundIq.usedProp = true;
            if(charge) StageBooster().ChargeUndo();
            if (RecordsBoard)
            {
                // Negative sources are booster commands that must survive a saved round replay.
                int lastMove = accepted.FindLastIndex(step => step.source >= 0);
                if (lastMove >= 0) accepted.RemoveAt(lastMove);
            }
            TrackSkill(s=>s.undos++);
            ResetMotion(false);
            pilotRopeJustUnlocked = false;
            verifiedCombo.SyncProgress(roundIq.steps, verifiedPreview.Cups);
            verifiedOrder.Clear();
            verifiedOrder.AddRange(verifiedOrderHistory.Pop());
            // The restored order may predate one or more extra ropes.
            for (int slot = verifiedPreview.Count - verifiedPreview.AddedRopes; slot < verifiedPreview.Count; slot++)
                if (verifiedPreview.Get(slot) != null && !verifiedOrder.Contains(slot))
                    verifiedOrder.Add(slot);
            ClearVerifiedSelection();
            verifiedMessage = "";
            RefreshVerifiedStateCache();
            PlaySfx(pickTone != null ? pickTone : moveTone, 0.65f);
            HapticFeedback.LightTick();
        }

        private void RecordExtraRope()
        {
            roundIq.usedProp = true;
            if(RecordsBoard) accepted.Add(new CampaignRound.Action{source=-1,cut=verifiedPreview.Get(verifiedPreview.Count-1).Capacity});
            verifiedOrder.Add(verifiedPreview.Count - 1);
        }

        private void ShowVerifiedExtraRope()
        {
            RecordExtraRope();
            TrackSkill(s=>{s.dirty=true;s.ropes++;});
            CancelPointer();
            verifiedArrival = verifiedPreview.Count - 1;
            ClearVerifiedSelection();
            verifiedFlightFlowers = System.Array.Empty<int>();
            verifiedFlightTarget = -1;
            verifiedFlightStart = Time.unscaledTime;
            verifiedFlightDuration = 0.22f;
            verifiedFlightEnd = verifiedFlightStart + verifiedFlightDuration;
            messageUntil = Time.unscaledTime + 1.15f;
            verifiedMessage = UiText.Pick("Extra ribbon added", "Đã thêm dây");
            RefreshVerifiedStateCache();
            ropeSprings.TriggerDrop(verifiedOrder.Count - 1, -1f, 1f);
            PlaySfx(unlockTone != null ? unlockTone : moveTone, 0.8f);
            HapticFeedback.MediumTick();
        }

        private Material ribbonStripMat;

        private Material GetRibbonStripMaterial()
        {
            if (ribbonStripMat == null)
            {
                Shader sh = Shader.Find("Sprites/Default");
                if (sh == null) sh = Shader.Find("UI/Default");
                if (sh == null) sh = Shader.Find("Unlit/Transparent");
                if (sh != null)
                {
                    ribbonStripMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
                }
            }
            return ribbonStripMat;
        }

        private float SampleRibbonSwayX(int colPos, float y, float hookTopY, float totalSpan, float vineW)
        {
            float pinY = hookTopY + vineW * 0.48f;
            if (y <= pinY) return 0f;
            float d01 = Mathf.Clamp01((y - pinY) / Mathf.Max(28f, totalSpan - (pinY - hookTopY)));
            float ease = Mathf.Clamp01(d01 / 0.12f);
            ease = ease * ease * (3f - 2f * ease);
            return ropeSprings.GetHorizontalOffset(colPos, d01) * ease;
        }

        private void DrawShearedRibbonSection(Material mat, Texture2D tex, float baseCenterX, float halfW,
            float yStart, float yEnd, int slices, int colPos, float hookTopY, float totalSpan, float vineW)
        {
            if (tex == null || mat == null || yEnd <= yStart + 0.5f) return;
            tex.wrapMode = TextureWrapMode.Clamp;

            float scrW = OverrideViewport.width > 0f ? OverrideViewport.width : Screen.width;
            float scrH = OverrideViewport.height > 0f ? OverrideViewport.height : Screen.height;
            Matrix4x4 guiMat = GUI.matrix;

            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, scrW, scrH, 0f);

            mat.mainTexture = tex;
            mat.color = GUI.color;
            mat.SetPass(0);

            GL.Begin(GL.QUADS);
            GL.Color(GUI.color);
            float inv = 1f / slices;
            float prevY = yStart;
            float prevCx = baseCenterX + SampleRibbonSwayX(colPos, yStart, hookTopY, totalSpan, vineW);
            Vector3 pTL = guiMat.MultiplyPoint3x4(new Vector3(prevCx - halfW, prevY, 0f));
            Vector3 pTR = guiMat.MultiplyPoint3x4(new Vector3(prevCx + halfW, prevY, 0f));

            for (int s = 1; s <= slices; s++)
            {
                float frac = s * inv;
                float curY = Mathf.Lerp(yStart, yEnd, frac);
                float curCx = baseCenterX + SampleRibbonSwayX(colPos, curY, hookTopY, totalSpan, vineW);
                Vector3 pBL = guiMat.MultiplyPoint3x4(new Vector3(curCx - halfW, curY, 0f));
                Vector3 pBR = guiMat.MultiplyPoint3x4(new Vector3(curCx + halfW, curY, 0f));
                float uvTop = 1f - (s - 1) * inv;
                float uvBot = 1f - frac;

                GL.TexCoord2(0f, uvTop);
                GL.Vertex3(pTL.x, pTL.y, 0f);

                GL.TexCoord2(1f, uvTop);
                GL.Vertex3(pTR.x, pTR.y, 0f);

                GL.TexCoord2(1f, uvBot);
                GL.Vertex3(pBR.x, pBR.y, 0f);

                GL.TexCoord2(0f, uvBot);
                GL.Vertex3(pBL.x, pBL.y, 0f);

                pTL = pBL;
                pTR = pBR;
            }
            GL.End();
            GL.PopMatrix();
        }

        private void DrawCurvedApkRope(Rect rect, int target, int colPos, bool isEventCol = false)
        {
            if (Event.current != null && Event.current.type != EventType.Repaint)
                return;

            EnsureApkArt();
            int skinMode = ActiveRopeSkinMode;
            Texture2D top, mid, bot;
            if (isEventCol && skinMode != 2 && fsEventRibbonTop != null && fsEventRibbonMid != null && fsEventRibbonBot != null)
            {
                top = fsEventRibbonTop;
                mid = fsEventRibbonMid;
                bot = fsEventRibbonBot;
            }
            else if (skinMode == 1 && fsCordTop != null && fsCordMid != null && fsCordBot != null)
            {
                // Skin 1: Twisted Candy Cord + Bottom Tassel
                top = target < 0 ? fsCordParkTop : fsCordTop[target % fsCordTop.Length];
                mid = target < 0 ? fsCordParkMid : fsCordMid[target % fsCordMid.Length];
                bot = target < 0 ? fsCordParkBot : fsCordBot[target % fsCordBot.Length];
            }
            else if (skinMode == 2)
            {
                // Skin 2: Minimal Cream Satin Ribbon across all columns (matching APK white_rope A/B option)
                top = apkRopeParkTop;
                mid = apkRopeParkMid;
                bot = apkRopeParkBot;
            }
            else
            {
                // Skin 0 (Default): 11-Color Swallowtail Satin Ribbon + Peg Hook on front of shelf!
                top = target < 0 ? apkRopeParkTop : (apkRopeTop != null ? apkRopeTop[target % apkRopeTop.Length] : null);
                mid = target < 0 ? apkRopeParkMid : (apkRopeMid != null ? apkRopeMid[target % apkRopeMid.Length] : null);
                bot = target < 0 ? apkRopeParkBot : (apkRopeBot != null ? apkRopeBot[target % apkRopeBot.Length] : null);
            }

            if (top != null && mid != null && bot != null)
            {
                // Unified pixel-to-logical scale across top, mid, and bottom so neck seams match 1:1 to <0.2px!
                float refBasePx = (skinMode == 1 && !isEventCol) ? 76f : Mathf.Max(1f, (float)mid.width);
                float pxScale = rect.width / refBasePx;
                float topW = top.width * pxScale;
                float topH = top.height * pxScale;
                float midW = mid.width * pxScale;
                float botW = bot.width * pxScale;
                float botH = bot.height * pxScale;

                float stretchEnd = ropeSprings.GetVerticalOffset(colPos, 1f);
                float totalH = Mathf.Max(topH + botH + 10f, rect.height + stretchEnd);
                float yTop0 = rect.y;
                float yMid0 = yTop0 + topH;
                float yBot0 = yTop0 + totalH - botH;
                float yBot1 = yTop0 + totalH;
                float baseCx = rect.center.x;

                Material mat = GetRibbonStripMaterial();
                if (mat != null)
                {
                    // Continuous shared-vertex GL.QUADS mesh from peg loop -> satin strip -> swallowtail V-tip (0% stair-stepping!)
                    DrawShearedRibbonSection(mat, top, baseCx, topW * 0.5f, yTop0, yMid0 + 0.4f, 4, colPos, yTop0, totalH, rect.width);
                    DrawShearedRibbonSection(mat, mid, baseCx, midW * 0.5f, yMid0, yBot0 + 0.4f, 16, colPos, yTop0, totalH, rect.width);
                    DrawShearedRibbonSection(mat, bot, baseCx, botW * 0.5f, yBot0, yBot1, 4, colPos, yTop0, totalH, rect.width);
                    return;
                }
            }
            Fill(new Rect(rect.center.x - 2 + ropeSprings.GetHorizontalOffset(colPos, 0.5f), rect.y, 4, rect.height), Honey, 2);
        }

        private void DrawVerifiedFlower(Rect rect, int color)
        {
            if(color>=0 && color==sunColor && sunFruit) { GUI.DrawTexture(rect,sunFruit,ScaleMode.ScaleToFit,true);return; }
            if (rankColor >= 0 && color == rankColor && rankEvent != null)
            {
                RankImage(rect,RankIcon);
                return;
            }
            if (color >= 0)
            {
                EnsureApkArt();
                if (verifiedEventColor >= 0 && color == verifiedEventColor &&
                    fsEventSweets != null && fsEventSweets.Length > 0)
                {
                    Texture2D sw = fsEventSweets[verifiedEventKind % fsEventSweets.Length];
                    if (sw != null)
                    {
                        GUI.DrawTexture(rect, sw, ScaleMode.ScaleToFit, true);
                        return;
                    }
                }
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

        private void HandleVerifiedInput(Event input, ScreenLayout.PlayfieldMetrics pf)
        {
            if (input.button != 0 || (input.type != EventType.MouseDown && input.type != EventType.MouseUp))
                return;

            Vector2 pointer = input.mousePosition;

            if (input.type == EventType.MouseDown)
            {
                if (verifiedPressed >= 0 || Input.touchCount > 1) return;

                int hit = -1, cut = -1;
                for (int position = 0; position < verifiedOrder.Count; position++)
                {
                    Rect area = VerifiedColumn(position, pf);
                    Rect hitArea = new Rect(area.x, area.y - 10f, area.width, area.height + 16f);
                    if (!hitArea.Contains(pointer))
                        continue;
                    hit = verifiedOrder[position];
                    var rope = verifiedPreview.Get(hit);
                    if (rope != null && rope.Count > 0 && rope.Condition == VerifiedBoard.LockCondition.None)
                    {
                        float ropeSpan = Mathf.Min(area.height - 44f, 24f + Mathf.Max(3, rope.Capacity) * pf.SlotStep);
                        float bestDistY = pf.SlotStep * 0.68f;
                        for (int i = 0; i < rope.Count; i++)
                        {
                            if (rope.CutContainsIce(i)) continue;
                            Rect f = VerifiedFlower(area, i, pf);
                            float d01 = Mathf.Clamp01((f.center.y - pf.RopeTopY) / Mathf.Max(36f, ropeSpan));
                            f.x += ropeSprings.GetHorizontalOffset(position, d01);
                            float dy = Mathf.Abs(pointer.y - f.center.y);
                            if (f.Contains(pointer) || dy < bestDistY)
                            {
                                bestDistY = dy;
                                cut = i;
                            }
                        }
                        if (cut < 0 && pointer.y > VerifiedFlower(area, rope.Count - 1, pf).y &&
                            !rope.CutContainsIce(rope.Count - 1))
                        {
                            cut = rope.Count - 1;
                        }
                    }
                    break;
                }

                verifiedPressed = hit;
                verifiedPressedCut = cut;
                verifiedPress = pointer;
                verifiedDragStarted = false;
                if (hit >= 0)
                    input.Use();
                return;
            }

            if (verifiedPressed < 0)
                return;

            int from = verifiedPressed, start = verifiedPressedCut;
            int fromPos = verifiedOrder.IndexOf(from);
            verifiedPressed = verifiedPressedCut = -1;
            bool wasDragged = verifiedDragStarted || Vector2.Distance(pointer, verifiedPress) > DragThreshold;
            verifiedDragStarted = false;
            if (fromPos >= 0)
                ropeSprings.ReleasePull(fromPos);

            input.Use();

            if (wasDragged)
            {
                if (start < 0) return;
                int dropPos;
                bool dropLegal;
                int dropId = FindBestDropColumn(pointer, from, start, pf, out dropPos, out dropLegal);
                if (dropId >= 0 && dropId != from)
                {
                    Vector2 origin = VerifiedFlower(VerifiedColumn(fromPos, pf), start, pf).position +
                        pointer - verifiedPress + Vector2.down * 16f;
                    RequestMove(from, start, dropId, origin);
                }
                else ClearVerifiedSelection();
                return;
            }

            int tapPos;
            bool tapLegal;
            int tapHit = FindBestDropColumn(pointer, verifiedSource, verifiedCut, pf, out tapPos, out tapLegal);
            if (tapHit < 0)
                return;

            if (verifiedSource >= 0 && verifiedSource != tapHit)
            {
                RequestMove(verifiedSource, verifiedCut, tapHit, null);
            }
            else
            {
                pickupAt = Time.unscaledTime;
                verifiedSource = start < 0 ? -1 : from;
                verifiedCut = start;
                verifiedHint = -1;
                if (verifiedSource >= 0)
                {
                    PlaySfx(pickTone != null ? pickTone : moveTone, 0.6f);
                    HapticFeedback.LightTick();
                }
            }
        }

        private int CountBoardIce()
        {
            if (verifiedPreview == null) return 0;
            int total = 0;
            for (int i = 0; i < verifiedPreview.Count; i++)
            {
                var r = verifiedPreview.Get(i);
                if (r == null) continue;
                for (int j = 0; j < r.Count; j++)
                    if (r.IsIceCube(j)) total++;
            }
            return total;
        }

        private void RecordIqMove(int from, int cut, int to, VerifiedBoard.MoveEffects effects)
        {
            int now = RoundElapsedMs;
            roundIq.elapsedMs = now;
            int gap = now - roundIq.lastMoveMs;
            roundIq.lastMoveMs = now;
            int[] combos = verifiedCombo.OnMove(++roundIq.steps, verifiedPreview.Cups, now);
            if (effects.CupsCollected > 0)
            {
                roundIq.streak = verifiedComboStreak = combos.Length == 0 ? 1 : combos[combos.Length - 1];
                roundIq.lastCupMs = now;
                roundIq.lastCupStep = roundIq.steps;
            }
            if (roundIq.goal <= 0) return;

            roundIq.AddCups(verifiedPreview.Cups, combos);

            var source = verifiedPreview.Get(from);
            if (cut == 0 && source != null && source.Count == 0 && roundIq.emptyRopes.Count < 3)
            {
                string key = verifiedPreview.PreviousPositionKey() + "/" + from + "/" + to;
                if (!roundIq.emptyRopes.Contains(key)) roundIq.emptyRopes.Add(key);
            }
            if (effects.FlowersRevealed == 0 || verifiedPreview.Won || modernTutorialActive ||
                wasDead || gap <= 3000 || source == null || cut <= 0 || source.Count != cut) return;
            string cell = from + ":" + (cut - 1);
            if (!roundIq.luckyCells.Contains(cell) && verifiedPreview.IsLuckyReveal(from, cut - 1) &&
                Polish.GodotHintPlanner.FindBestHint(verifiedPreview, out _, 6, allowGuess: false))
                roundIq.luckyCells.Add(cell);
        }

        private void AttemptVerified(int from, int cut, int to)
        {
            ScreenLayout.PlayfieldMetrics pf = CurrentPlayfield();
            int fromPos = verifiedOrder.IndexOf(from);
            int toPosBefore = verifiedOrder.IndexOf(to);
            var source = verifiedPreview.Get(from);
            var target = verifiedPreview.Get(to);
            Rect sourceCol = VerifiedColumn(Mathf.Max(0, fromPos), pf);
            Rect targetCol = VerifiedColumn(Mathf.Max(0, toPosBefore), pf);
            Rect sourceFlower = VerifiedFlower(sourceCol, cut, pf);
            Rect targetFlower = VerifiedFlower(targetCol, target.Count, pf);
            int targetColorBefore = target.Target;
            returning = false;
            int iceBefore = CountBoardIce();
            var unlockPoint = new Vector2(canvasWidth * 0.5f, pf.RopeTopY + 80f);
            int lockedCount = 0;
            foreach (int id in verifiedOrder)
            {
                var rope = verifiedPreview.Get(id);
                if (rope != null && rope.Condition != VerifiedBoard.LockCondition.None)
                    lockedSlots[lockedCount++] = id;
            }
            int[] flowers = new int[source.Count - cut];
            bool[] movedCovered = new bool[flowers.Length];
            for (int i = 0; i < flowers.Length; i++)
            {
                flowers[i] = source.At(cut + i);
                movedCovered[i] = source.IsCovered(cut + i);
            }
            int targetCountBefore = target.Count;

            VerifiedBoard.MoveEffects effects;
            var result = verifiedPreview.ExecuteTracked(new Board.SegmentMove(from, cut, to), out effects);
            if (result != VerifiedMoveStatus.Applied)
            {
                if (releaseOrigin.HasValue)
                {
                    returning = true;
                    flightScale = 1.12f;
                    verifiedFlightFlowers = flowers;
                    verifiedFlightTarget = from;
                    verifiedFlightTargetStart = cut;
                    verifiedFlightFrom = releaseOrigin.Value;
                    verifiedFlightTo = sourceFlower.position;
                    verifiedFlightStep = pf.SlotStep;
                    verifiedFlightDiameter = pf.FlowerDiameter;
                    verifiedFlightStart = Time.unscaledTime;
                    verifiedFlightDuration = 0.135f;
                    verifiedFlightEnd = verifiedFlightStart + verifiedFlightDuration;
                    verifiedFlightLandingPending = false;
                    verifiedArrival = -1;
                    ClearVerifiedSelection();
                }
                messageUntil = Time.unscaledTime + 1.25f;
                verifiedMessage = result == VerifiedMoveStatus.InvalidConfig
                    ? "Invalid level configuration."
                    : UiText.Tr("JUICE_ERROR_CONNECT_SAME_COLOR", "Connect same color.");
                if (toPosBefore >= 0) ropeSprings.TriggerReject(toPosBefore);
                if (fromPos >= 0) ropeSprings.TriggerReject(fromPos);
                if (!IsModernBackendActive) PlaySfx(rejectTone, 0.85f);
                HapticFeedback.RejectTick();
                NotifyModernMoveFx(new SortStreak.Modern.MoveFxEvent
                {
                    Rejected = true,
                    FromSlot = from,
                    CutIndex = cut,
                    ToSlot = to,
                    MovedColors = flowers,
                    MovedCovered = movedCovered
                });
                return;
            }

            RecordIqMove(from, cut, to, effects);
            if (pilotIndex >= 0 && verifiedPreview.Won && pilotBank.levels[pilotIndex].id == pilotBank.addRope.UnlockLevel)
            {
                pilotRopeJustUnlocked = PlayerPrefs.GetInt(PilotUnlockKey, 0) != pilotBank.addRope.UnlockLevel;
                PlayerPrefs.SetInt(PilotUnlockKey, pilotBank.addRope.UnlockLevel);
                PlayerPrefs.Save();
            }
            if (AllowRewards && mainExpansionIndex >= 0 && verifiedPreview.Won)
            {
                string clearKey = MainExpansionClearKey(CurrentLevelId);
                if (SpecialPlaying) WinSpecial(from,cut,to);
                else if (InCampaign)
                {
                    int finalColor=targetColorBefore>=0 ? targetColorBefore : (flowers.Length>0 ? flowers[0] : 0);
                    CommitCampaignWin(effects.CupsCollected>0 && verifiedEventColor>=0 && finalColor==verifiedEventColor);
                }
                else
                {
                    verifiedLastWinWasFirstClear = CampaignProgress.AwardFirstClear(clearKey, RewardKey,
                        PlayerPrefs.GetInt, PlayerPrefs.SetInt, PlayerPrefs.Save);
                    finishCoins = verifiedLastWinWasFirstClear ? 10 : 0;
                }
                InvalidateProgressCache();
            }

            for (int k = 0; k < lockedCount; k++)
            {
                int id = lockedSlots[k];
                var rope = verifiedPreview.Get(id);
                if (rope != null && rope.Condition == VerifiedBoard.LockCondition.None)
                {
                    unlockPoint.x = VerifiedColumn(verifiedOrder.IndexOf(id), pf).center.x;
                    break;
                }
            }
            float colDist = Mathf.Abs(toPosBefore - fromPos);
            verifiedFlightDuration = Mathf.Clamp(0.165f + colDist * 0.014f, 0.17f, 0.23f);
            verifiedFlightStart = Time.unscaledTime;
            verifiedFlightEnd = verifiedFlightStart + verifiedFlightDuration;
            StartThaw(effects,verifiedFlightEnd,pf);
            ScheduleCollections(effects, pf, verifiedFlightEnd);
            verifiedOrderHistory.Push(verifiedOrder.ToArray());
            // Keep refilled pots IN-PLACE at their original column index (matching Godot juice_refill_inplace_motion.gd)
            // instead of shifting every column to the right and teleporting the new pot to the far end!
            verifiedOrder.RemoveAll(id => verifiedPreview.Get(id) == null);
            for (int ai = 0; ai < effects.ArrivalSlots.Length; ai++)
            {
                int arrId = effects.ArrivalSlots[ai];
                if (verifiedPreview.Get(arrId) != null && !verifiedOrder.Contains(arrId))
                    verifiedOrder.Add(arrId);
            }

            verifiedArrival = effects.ArrivalSlot;
            verifiedFlightFlowers = flowers;
            bool targetCollected = System.Array.Exists(effects.Collections, step => step.Slot == to);
            verifiedFlightTarget = targetCollected ? -1 : to;
            verifiedFlightTargetStart = target.Count;
            flightScale = 1f;
            verifiedFlightFrom = sourceFlower.position;
            if (verifiedSource == from) verifiedFlightFrom.y -= 5f;
            verifiedFlightTo = targetFlower.position;
            verifiedFlightDiameter = pf.FlowerDiameter;
            verifiedFlightStep = pf.SlotStep;
            verifiedFlightDirSign = Mathf.Sign(targetCol.center.x - sourceCol.center.x);
            verifiedFlightLandingPending = !targetCollected;

            if (fromPos >= 0 && fromPos < verifiedOrder.Count)
                ropeSprings.TriggerDrop(fromPos, -verifiedFlightDirSign * 0.5f, 0.55f);

            if (effects.CupsCollected > 0)
            {
                int newPos = verifiedOrder.IndexOf(to);
                if (newPos >= 0) ropeSprings.TriggerPotPop(newPos);
                // Keep the existing one-event-per-move reward rule independent of visual deliveries.
                int harvestedColor = targetColorBefore >= 0 ? targetColorBefore : (flowers.Length > 0 ? flowers[0] : 0);
                bool verifiedHarvestIsGift = verifiedEventColor >= 0 && harvestedColor == verifiedEventColor;

                // Increment Sweet Gift Box Event Counter & award Milestone Bonus Coins (3 -> 6 -> 12)!
                if (AllowRewards && verifiedHarvestIsGift && !(InCampaign && verifiedPreview.Won) && !TracksSkill)
                {
                    int prevGifts = PlayerPrefs.GetInt("SortStreak.EventGifts", 0);
                    int nextGifts = prevGifts + 1;
                    if (nextGifts == 3 || nextGifts == 6 || nextGifts >= 12)
                    {
                        int bonusCoins = nextGifts == 3 ? 30 : (nextGifts == 6 ? 60 : 120);
                        PlayerPrefs.SetInt(RewardKey, PlayerPrefs.GetInt(RewardKey, 0) + bonusCoins);
                        if (nextGifts >= 12) nextGifts = 0;
                        InvalidateProgressCache();
                    }
                    PlayerPrefs.SetInt("SortStreak.EventGifts", nextGifts);
                    PlayerPrefs.Save();
                }


                vfx.SpawnLocalBurst(deliveries[deliveries.Count - effects.Collections.Length].From, 12, Color.white, true);
                if (verifiedComboStreak >= 2 || effects.CupsCollected >= 2)
                {
                    int praiseIdx = Mathf.Clamp(verifiedComboStreak - 2, 0, 6); // 0=Nice .. 6=Unstoppable!
                    vfx.TriggerPraiseBanner(praiseIdx, new Vector2(canvasWidth * 0.5f, pf.ToolbarArea.y - 54f), canvasWidth, true);
                }
                else
                {
                    // First basket collected -> celebratory mini burst (Perfect Match!)
                    vfx.TriggerPraiseBanner(8, new Vector2(canvasWidth * 0.5f, pf.ToolbarArea.y - 54f), canvasWidth, false);
                }
            }
            else
            {
                // Long chain move (>= 3 items) triggers "SMART MOVE!" praise banner!
                if (flowers.Length >= 3)
                {
                    vfx.TriggerPraiseBanner(7, new Vector2(canvasWidth * 0.5f, pf.ToolbarArea.y - 54f), canvasWidth, false);
                }
            }

            bool thawed = CountBoardIce() < iceBefore;
            victoryPending = verifiedPreview.Won;
            if (victoryPending) vfx.Clear();
            landingStrength = victoryPending ? 0 : effects.CupsCollected > 0 ? 2 : 1;
            landingTone = effects.CupsCollected > 0 ? collectTone :
                effects.LocksOpened > 0 && unlockTone != null ? unlockTone :
                thawed && iceTone != null ? iceTone : moveTone;
            if (effects.LocksOpened > 0)
            {
                vfx.SpawnLocalBurst(unlockPoint, 16, new Color(1f, 0.85f, 0.35f, 1f), true);
            }
            if (thawed)
            {
                vfx.SpawnLocalBurst(new Vector2(targetCol.center.x, targetFlower.center.y), 16, new Color(0.65f, 0.94f, 1f, 1f), false);
            }
            if (effects.FlowerRevealed)
            {
                vfx.SpawnLocalBurst(new Vector2(sourceCol.center.x, sourceFlower.center.y), 14, new Color(0.88f, 0.65f, 1f, 1f), true);
            }

            if(RecordsBoard)
            {
                accepted.Add(new CampaignRound.Action{source=from,cut=cut,target=to});
                if(effects.CupsCollected>0 && verifiedEventColor>=0 &&
                    (targetColorBefore>=0 ? targetColorBefore : (flowers.Length>0 ? flowers[0] : 0))==verifiedEventColor)
                {
                    stagedBooster=ledger.Begin();
                    AwardEventGift(stagedBooster);
                    InvalidateProgressCache();
                }
                TrackSkill(null);
            }
            ClearVerifiedSelection();
            RefreshVerifiedStateCache();
            verifiedMessage = "";
            messageUntil = 0f;

            var srcAfter = verifiedPreview.Get(from);
            bool collectedRankColor = rankColor >= 0 && effects.Collections != null &&
                System.Array.Exists(effects.Collections, c => c.Color == rankColor);
            NotifyModernMoveFx(new SortStreak.Modern.MoveFxEvent
            {
                Rejected = false,
                FromSlot = from,
                CutIndex = cut,
                ToSlot = to,
                DestinationStartIndex = targetCountBefore,
                MovedColors = flowers,
                MovedCovered = movedCovered,
                CupsCollected = effects.CupsCollected,
                ComboStreak = verifiedComboStreak,
                LocksOpened = effects.LocksOpened,
                IceShattered = thawed,
                MysteryRevealed = effects.FlowerRevealed,
                SunlightTriggered = sunColor >= 0 && System.Array.Exists(effects.Collections, c => c.Color == sunColor),
                LastPotCompleted = effects.CupsCollected > 0 && verifiedPreview.Cups >= verifiedPreview.Goal,
                CreatedEmptyRope = srcAfter != null && srcAfter.Count == 0,
                WonLevel = verifiedPreview.Won,
                CollectedRankItem = collectedRankColor,
                RankItemsBurstCount = collectedRankColor ? Mathf.Max(4, target != null ? target.Capacity : 4) : 0,
                RankItemIcon = season != null ? RankIcon : RankSeason.ParrotIcon,
                ArrivalSlots = effects.ArrivalSlots
            });
        }
    }
}
