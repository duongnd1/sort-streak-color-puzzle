using System;
using System.Collections;
using System.Collections.Generic;
using SortStreak.Polish;
using Spine.Unity;
using TMPro;
using UnityEngine;

namespace SortStreak.Modern
{
    /// <summary>
    /// Full GPU SpriteRenderer + 17-point GPU Rope + Shaders + Spine 4.2 Gameplay Board View.
    /// Ports 100% of Godot gameplay board mechanics & polish:
    /// - Full-screen themed Garden / Picnic Background + Wooden Hanging Shelf Canopy behind pots
    /// - Seamless 3-part 17-pt GPU Rope (Top hook + RopeDeformAA Mid + Swaying Bottom knot)
    /// - All 5 GodotIntroMotion styles (Fan, Tap, Curtain, Latch, Fold)
    /// - GodotRefillInplaceMotion on column arrivals
    /// - FlowerGroupHalo, FlowerHintOutline, IceShatter, MysteryReveal, WoodDoorLock, SunlightRays + SunlightIceMelt
    /// - StartPetals, LastPotColumnStream, EmptyRopeSpiral, Combo 1-8 + Fullscreen + SmartMove + LongLink Spine
    /// - True Sort-Streak tail-segment drag-and-drop & tap-to-move (grab any non-iced flower i to drag i..Count-1)
    ///   with legal drop-target circle hints and smart column snapping!
    /// </summary>
    public sealed class ModernBoardView : MonoBehaviour
    {
        private sealed class FlowerVisual
        {
            public GameObject Root;
            public SpriteRenderer MainSr;
            public SpriteRenderer HaloSr;
            public SpriteRenderer IceSr;
            public SpriteRenderer MysterySr;
            public int ColorIndex = -1;
            public float BaseScale = 1f;
            public float ComputedScale = 1f;
            public float LandBounceTimer;
            public float LandBounceDelay;
            public float RevealFlipTimer;
        }

        private sealed class ColumnRig
        {
            public int SlotId;
            public GameObject Root;
            public GodotRopeMeshView RopeView;
            public SpriteRenderer RopeTopSr;
            public SpriteRenderer RopeBottomSr;
            public Transform RopeBottomTransform;
            public SpriteRenderer DropHintSr;
            public Transform DropHintTransform;
            public Transform PotTransform;
            public SpriteRenderer PotSr;
            public SpriteRenderer PotIceSr;
            public Material PotMeltMat;
            public GameObject WoodLockRoot;
            public SpriteRenderer WoodLockSr;
            public TMP_Text WoodLockLabel;
            public GameObject SunBadgeRoot;
            public GameObject RankBadgeRoot;
            public SpriteRenderer RankBadgeSr;
            public readonly List<FlowerVisual> Flowers = new List<FlowerVisual>();
            public Vector3 BaseLocalPos;
            public float RopeLengthPx;
            public float SlotStepPx;
            public float RopeWidthPx;
            public float PotBaseScale = 1f;
            public float PotPopTimer;
            public float RejectShakeTimer;
            public GodotRefillInplaceMotion RefillMotion;
            public float RefillHoldTimer;
            public bool PendingRefill;
            public bool PendingRefillLocked;
            public float[] PendingRefillDepths;
            public int LastTargetColor = -99;
            public bool LastIsRankPot;
        }

        private sealed class FlightVisual
        {
            public GameObject Root;
            public Vector3 FromWorld;
            public Vector3 ToWorld;
            public float Elapsed;
            public float Duration;
            public float ArcHeight;
            public float StartScale = 1f;
            public float EndScale = 1f;
            public bool ShrinkAtEnd;
            public int HideSlot = -1;
            public int HideStartIndex;
            public int HideCount;
            public Action OnComplete;
        }

        private sealed class RankCollectFlight
        {
            public GameObject Root;
            public Transform MainHead;
            public readonly Transform[] TrailDots = new Transform[5];
            public Vector3 FromWorld;
            public Vector3 CtrlWorld;
            public Vector3 ToWorld;
            public float Delay;
            public float Elapsed;
            public float Duration;
        }

        private sealed class CompletionShowVisual
        {
            public GameObject Root;
            public Transform PotTransform;
            public SpriteRenderer PotSr;
            public SpriteRenderer FlashHaloSr;
            public Transform OldRopeTransform;
            public SpriteRenderer OldRopeSr;
            public float OldRopeHeightWorld;
            public readonly List<Transform> Flowers = new List<Transform>();
            public readonly List<Vector3> FlowerStarts = new List<Vector3>();
            public readonly List<Vector3> FlowerScatter = new List<Vector3>();
            public readonly List<float> FlowerScales = new List<float>();
            public float PotBaseScale;
            public Vector3 PotLocalPos;
            public float Elapsed;
            public float ZipDuration;
            public bool BurstFired;
            public Action OnPotBurst;
        }

        public event Action<int, int, int> OnMoveRequested;
        public event Action<int, int> OnSelectChanged;
        public event Action<int> OnRankCollectArrived;
        public event Action OnQuotaHarvestArrived;

        private static readonly string[] GodotComboSkins =
        {
            "Nice!", "Great!", "Excellent!", "Amazing!", "Incredible!", "Unstoppable!", "Legendary!"
        };
        private static readonly string[] GodotFirstLinkSkins =
        {
            "perfectmatch", "nicelink", "smartmove", "fullbloom"
        };

        public Camera boardCamera;
        public Transform boardRoot;
        public BoardVisualTheme ActiveTheme { get; set; } = BoardVisualTheme.GodotFlower;
        public bool FullJuiceEnabled { get; set; } = true;

        private MicroCameraShake _cameraShake;
        private readonly List<ColumnRig> _rigs = new List<ColumnRig>();
        private readonly Dictionary<int, ColumnRig> _rigBySlot = new Dictionary<int, ColumnRig>();
        private readonly List<FlightVisual> _flights = new List<FlightVisual>();
        private readonly List<RankCollectFlight> _rankFlights = new List<RankCollectFlight>();
        private readonly List<CompletionShowVisual> _completionShows = new List<CompletionShowVisual>();
        private readonly List<GameObject> _transientVfx = new List<GameObject>();

        // Board backdrop & hanging wooden shelf
        private SpriteRenderer _bgSr;
        private SpriteRenderer _shelfSr;
        private float _lastCameraAspect = -1f;

        private BoardViewSnapshot _lastSnapshot;
        private BoardVisualTheme _appliedTheme = (BoardVisualTheme)(-1);
        private GodotIntroMotion _introMotion;
        private int _lastBoardLevelId = -1;
        private int _introStyleCounter;
        private float _ppu = 100f;
        private float _colPitchPx = 148f;
        private float _slotStepPx = 88f;
        private float _flowerTargetWorld = 0.86f;
        private float _ropeTopWorldY = 2.55f;
        private float _boardSpanWidthWorld = 6.3f;

        // Sunlight overlay state
        private GameObject _sunlightQuad;
        private Material _sunlightMat;
        private float _sunlightClock = -1f;

        // Interactive Drag / Tap state
        private int _dragSourceSlot = -1;
        private int _dragCutIndex = -1;
        private int _dragTargetPreview = -1;
        private bool _dragTargetLegal;
        private bool _isDragging;
        private Vector3 _dragStartWorld;
        private Vector3 _dragGrabOffset;
        private bool _hasDragReleasePos;
        private Vector3 _lastDragReleaseWorld;
        private GameObject _dragGhostRoot;
        private int _selectedSlot = -1;
        private int _selectedCut = -1;
        private bool _firstLinkPlayed;

        private Material _defaultSpriteMat;
        private Material _sharedHintMat;
        private Material _sharedHaloMat;

        private void Awake()
        {
            EnsureSetup();
        }

        public void EnsureSetup()
        {
            if (boardCamera == null)
                boardCamera = Camera.main;
            if (boardCamera != null)
            {
                boardCamera.orthographic = true;
                boardCamera.orthographicSize = 6.4f;
                boardCamera.clearFlags = CameraClearFlags.SolidColor;
                boardCamera.backgroundColor = new Color(0.93f, 0.90f, 0.83f, 1f);
                if (boardCamera.transform.position.z > -5f)
                    boardCamera.transform.position = new Vector3(0f, 0f, -10f);
                _cameraShake = boardCamera.GetComponent<MicroCameraShake>() ?? boardCamera.gameObject.AddComponent<MicroCameraShake>();
            }
            if (boardRoot == null)
            {
                var go = new GameObject("ModernBoardRoot");
                go.transform.SetParent(transform, false);
                go.transform.position = Vector3.zero;
                boardRoot = go.transform;
            }
            if (_defaultSpriteMat == null)
            {
                var defSh = Shader.Find("Sprites/Default");
                if (defSh != null) _defaultSpriteMat = new Material(defSh);
            }
            if (_sharedHintMat == null)
            {
                var reg = PolishMaterialRegistry.Instance;
                var sh = reg != null ? reg.GetShader("SortStreak/FlowerHintOutline") : Shader.Find("SortStreak/FlowerHintOutline");
                if (sh != null) _sharedHintMat = new Material(sh);
            }
            if (_sharedHaloMat == null)
            {
                var reg = PolishMaterialRegistry.Instance;
                var sh = reg != null ? reg.GetShader("SortStreak/FlowerGroupHalo") : Shader.Find("SortStreak/FlowerGroupHalo");
                if (sh != null)
                {
                    _sharedHaloMat = new Material(sh);
                    _sharedHaloMat.SetFloat("_HaloStrength", 0.95f);
                }
            }
            EnsureBoardDecor();
        }

        private void EnsureBoardDecor()
        {
            if (boardRoot == null) return;
            if (_bgSr == null)
            {
                var bgGo = new GameObject("BoardBackground");
                bgGo.transform.SetParent(boardRoot, false);
                bgGo.transform.localPosition = new Vector3(0f, 0f, 0.5f);
                _bgSr = bgGo.AddComponent<SpriteRenderer>();
                _bgSr.sortingOrder = -50;
            }
            if (_shelfSr == null)
            {
                var shelfGo = new GameObject("BoardWoodenShelf");
                shelfGo.transform.SetParent(boardRoot, false);
                shelfGo.transform.localPosition = new Vector3(0f, _ropeTopWorldY + 0.44f, 0.1f);
                _shelfSr = shelfGo.AddComponent<SpriteRenderer>();
                _shelfSr.sortingOrder = 10;
            }
            RefreshBoardDecorSprites();
        }

        private void RefreshBoardDecorSprites()
        {
            if (_bgSr != null)
            {
                var bgSp = GodotThemeCatalog.GetBoardBackgroundSprite(ActiveTheme);
                _bgSr.sprite = bgSp;
                _bgSr.color = bgSp != null
                    ? (ActiveTheme == BoardVisualTheme.GodotFlower ? new Color(1f, 0.99f, 0.96f, 1f) : Color.white)
                    : new Color(0.94f, 0.90f, 0.84f, 1f);
                FitBackgroundToCamera();
            }

            if (_shelfSr != null)
            {
                var shelfSp = GodotThemeCatalog.GetBoardShelfSprite(ActiveTheme);
                _shelfSr.sprite = shelfSp;
                _shelfSr.enabled = shelfSp != null;
                if (shelfSp != null)
                {
                    float targetW = Mathf.Max(6.8f, _boardSpanWidthWorld + 0.95f);
                    float targetH = 1.18f;
                    var b = shelfSp.bounds.size;
                    _shelfSr.transform.localPosition = new Vector3(0f, _ropeTopWorldY + 0.34f, 0.1f);
                    _shelfSr.transform.localScale = new Vector3(
                        targetW / Mathf.Max(0.1f, b.x),
                        targetH / Mathf.Max(0.1f, b.y),
                        1f);
                }
            }
        }

        private void FitBackgroundToCamera()
        {
            if (_bgSr == null || _bgSr.sprite == null || boardCamera == null) return;
            float camH = boardCamera.orthographicSize * 2f;
            float camW = camH * Mathf.Max(0.35f, boardCamera.aspect);
            _lastCameraAspect = boardCamera.aspect;
            var b = _bgSr.sprite.bounds.size;
            if (b.x <= 0.01f || b.y <= 0.01f) return;
            float scale = Mathf.Max(camW / b.x, camH / b.y) * 1.04f;
            _bgSr.transform.localScale = new Vector3(scale, scale, 1f);
        }

        public void SetVisible(bool visible)
        {
            EnsureSetup();
            if (boardRoot != null)
                boardRoot.gameObject.SetActive(visible);
            if (!visible)
                CancelDrag();
        }

        public void SyncSnapshot(BoardViewSnapshot snap, bool forceIntro = false)
        {
            EnsureSetup();
            _lastSnapshot = snap;
            if (snap == null)
            {
                SetVisible(false);
                return;
            }
            SetVisible(true);

            bool themeChanged = _appliedTheme != ActiveTheme;
            bool isActualNewLevel = forceIntro || snap.LevelId != _lastBoardLevelId || _rigs.Count == 0;
            if (isActualNewLevel || themeChanged)
            {
                bool themeChangedOnly = themeChanged && !isActualNewLevel;
                _appliedTheme = ActiveTheme;
                _lastBoardLevelId = snap.LevelId;
                if (!themeChangedOnly) _firstLinkPlayed = false;
                RebuildColumns(snap, !themeChangedOnly);
            }
            else if (_rigs.Count != snap.Columns.Count || ColumnOrderChanged(snap))
            {
                // Mid-level column count/order change (completed rope with empty queue, or +Rope booster):
                // Reconcile rigs by SlotId WITHOUT replaying level intro or destroying active completion bursts/flights!
                ReconcileColumnsInPlace(snap);
            }
            else
            {
                UpdateColumnsInPlace(snap);
            }
        }

        private bool ColumnOrderChanged(BoardViewSnapshot snap)
        {
            if (snap == null || snap.Columns.Count != _rigs.Count) return true;
            for (int i = 0; i < _rigs.Count; i++)
                if (_rigs[i].SlotId != snap.Columns[i].SlotId)
                    return true;
            return false;
        }

        /// <summary>
        /// Smoothly reconciles column rigs mid-level when a rope finishes with no refill or when +Rope adds a column,
        /// preserving all existing rigs, active flights, and completion bursts without reloading the board!
        /// </summary>
        private void ReconcileColumnsInPlace(BoardViewSnapshot snap)
        {
            CancelDrag();
            int count = Mathf.Max(1, snap.Columns.Count);
            float maxBoardWidthWorld = 6.3f;
            float pitchWorld = Mathf.Min(1.36f, maxBoardWidthWorld / Mathf.Max(count, 1));
            _colPitchPx = pitchWorld * _ppu;
            _boardSpanWidthWorld = count * pitchWorld;
            float startX = -((count - 1) * 0.5f) * pitchWorld;

            int maxCap = 4;
            foreach (var col in snap.Columns)
                if (col.Capacity > maxCap) maxCap = col.Capacity;

            float availableRopeWorld = 5.85f;
            float slotStepWorld = Mathf.Min(0.92f, availableRopeWorld / Mathf.Max(maxCap + 0.65f, 4f));
            _slotStepPx = slotStepWorld * _ppu;
            float ropeLengthPx = (maxCap + 0.72f) * _slotStepPx;
            _flowerTargetWorld = Mathf.Min(pitchWorld * 0.84f, slotStepWorld * 0.94f);
            float potTargetWorld = pitchWorld * 0.90f;

            RefreshBoardDecorSprites();

            var oldBySlot = new Dictionary<int, ColumnRig>(_rigs.Count);
            for (int i = 0; i < _rigs.Count; i++)
                oldBySlot[_rigs[i].SlotId] = _rigs[i];

            var nextRigs = new List<ColumnRig>(count);
            var keptSlots = new HashSet<int>();
            for (int i = 0; i < snap.Columns.Count; i++)
            {
                var colSnap = snap.Columns[i];
                Vector3 targetPos = new Vector3(startX + i * pitchWorld, _ropeTopWorldY, 0f);
                if (oldBySlot.TryGetValue(colSnap.SlotId, out var existing))
                {
                    existing.BaseLocalPos = targetPos;
                    nextRigs.Add(existing);
                    keptSlots.Add(colSnap.SlotId);
                }
                else
                {
                    var created = CreateColumnRig(colSnap, targetPos, ropeLengthPx, _slotStepPx, potTargetWorld, _flowerTargetWorld);
                    if (FullJuiceEnabled)
                    {
                        var depths = new float[colSnap.Flowers.Length];
                        for (int f = 0; f < depths.Length; f++) depths[f] = 95f + f * created.SlotStepPx;
                        created.RefillMotion = new GodotRefillInplaceMotion(_colPitchPx, depths, colSnap.IsLocked, new Vector2(70f, created.RopeLengthPx));
                    }
                    nextRigs.Add(created);
                    keptSlots.Add(colSnap.SlotId);
                }
            }

            // Destroy ONLY the columns that were actually removed (leaving _completionShows & _flights completely untouched!)
            for (int i = 0; i < _rigs.Count; i++)
            {
                var old = _rigs[i];
                if (!keptSlots.Contains(old.SlotId))
                {
                    if (old.PotMeltMat != null) Destroy(old.PotMeltMat);
                    if (old.Root != null)
                    {
                        old.Root.SetActive(false);
                        Destroy(old.Root);
                    }
                }
            }

            _rigs.Clear();
            _rigs.AddRange(nextRigs);
            UpdateColumnsInPlace(snap);
        }

        private void RebuildColumns(BoardViewSnapshot snap, bool playIntro)
        {
            CancelDrag();
            _selectedSlot = -1;
            _selectedCut = -1;
            ClearRigs();
            GodotThemeCatalog.PrewarmTheme(ActiveTheme);

            int count = Mathf.Max(1, snap.Columns.Count);
            float maxBoardWidthWorld = 6.3f;
            float pitchWorld = Mathf.Min(1.36f, maxBoardWidthWorld / Mathf.Max(count, 1));
            _colPitchPx = pitchWorld * _ppu;
            _boardSpanWidthWorld = count * pitchWorld;
            float startX = -((count - 1) * 0.5f) * pitchWorld;

            int maxCap = 4;
            foreach (var col in snap.Columns)
                if (col.Capacity > maxCap) maxCap = col.Capacity;

            float availableRopeWorld = 5.85f;
            float slotStepWorld = Mathf.Min(0.92f, availableRopeWorld / Mathf.Max(maxCap + 0.65f, 4f));
            _slotStepPx = slotStepWorld * _ppu;
            float ropeLengthPx = (maxCap + 0.72f) * _slotStepPx;
            _flowerTargetWorld = Mathf.Min(pitchWorld * 0.84f, slotStepWorld * 0.94f);
            float potTargetWorld = pitchWorld * 0.90f;

            RefreshBoardDecorSprites();

            // Choose Godot Intro Choreography style (Normal: Fan/Tap/Latch; Hard/SuperHard: Curtain/Fold)
            GodotIntroMotion intro = null;
            if (playIntro)
            {
                IntroChoreographyStyle style;
                if (snap.Difficulty >= 1)
                {
                    style = (_introStyleCounter++ % 2 == 0) ? IntroChoreographyStyle.Curtain : IntroChoreographyStyle.Fold;
                }
                else
                {
                    IntroChoreographyStyle[] normalStyles = { IntroChoreographyStyle.Fan, IntroChoreographyStyle.Tap, IntroChoreographyStyle.Latch };
                    style = normalStyles[_introStyleCounter++ % normalStyles.Length];
                }
                intro = new GodotIntroMotion(style, _colPitchPx);
            }

            float[] centers = new float[count];
            for (int i = 0; i < count; i++) centers[i] = (i + 0.5f) * _colPitchPx;
            var latchLanes = intro != null ? intro.ComputeLatchLanes(centers, count * _colPitchPx) : null;
            var colorDict = new Dictionary<int, int[]>();

            for (int i = 0; i < count; i++)
            {
                var colSnap = snap.Columns[i];
                var rig = CreateColumnRig(colSnap, new Vector3(startX + i * pitchWorld, _ropeTopWorldY, 0f),
                    ropeLengthPx, _slotStepPx, potTargetWorld, _flowerTargetWorld);
                _rigs.Add(rig);
                _rigBySlot[colSnap.SlotId] = rig;

                if (intro != null)
                {
                    var depths = new float[colSnap.Flowers.Length];
                    for (int f = 0; f < depths.Length; f++)
                        depths[f] = 95f + f * _slotStepPx;
                    intro.AddColumn(i, i, count, depths, colSnap.IsLocked, new Vector2(70f, ropeLengthPx), latchLanes[i], ropeLengthPx);
                    colorDict[i] = colSnap.Flowers;
                }
            }

            if (intro != null)
            {
                if (intro.Style == IntroChoreographyStyle.Fold)
                    intro.PlanColorBloom(colorDict);
                intro.Seal();
                _introMotion = intro;

                if (FullJuiceEnabled)
                {
                    GodotVfxLibrary.SpawnStartPetals(boardRoot, new Vector3(-2.6f, 4.2f, 0f), 6.8f, 34, 85);
                    if (snap.Difficulty >= 1)
                        StartCoroutine(PlayDifficultyBannerRoutine(snap.Difficulty, snap.LevelId));
                    AudioService.Instance.PlaySfx(snap.Difficulty >= 1 ? "hard_theme_intro" : "juice_whoosh");
                    HapticService.Instance.Trigger(HapticEvent.GameEnter);
                }
            }

            UpdateColumnsInPlace(snap);
        }

        private ColumnRig CreateColumnRig(ColumnSnapshot col, Vector3 baseLocalPos, float ropeLengthPx, float slotStepPx, float potTargetWorld, float flowerTargetWorld)
        {
            var colGo = new GameObject($"BoardCol_Slot{col.SlotId}");
            colGo.transform.SetParent(boardRoot, false);
            colGo.transform.localPosition = baseLocalPos;

            float ropeW = ActiveTheme == BoardVisualTheme.FruitSwipeArt ? 30f : 26f;

            var rig = new ColumnRig
            {
                SlotId = col.SlotId,
                Root = colGo,
                BaseLocalPos = baseLocalPos,
                RopeLengthPx = ropeLengthPx,
                SlotStepPx = slotStepPx,
                RopeWidthPx = ropeW
            };

            // 1. 17-point GPU Rope Mid (uses festive Rank ribbon when this column is the Rank Collect target!)
            bool isRankPot = _lastSnapshot != null && _lastSnapshot.RankCollectColor >= 0 &&
                col.TargetColor == _lastSnapshot.RankCollectColor && !string.IsNullOrEmpty(_lastSnapshot.RankCollectIcon);
            rig.LastIsRankPot = isRankPot;

            var ropeGo = new GameObject("Rope");
            ropeGo.transform.SetParent(colGo.transform, false);
            rig.RopeView = ropeGo.AddComponent<GodotRopeMeshView>();
            rig.RopeView.Feedback.Settings.SetEnhancedResponseEnabled(FullJuiceEnabled);
            rig.LastTargetColor = col.TargetColor;

            // 1b. Rope Top Cap (hook knot below pot)
            var topCapGo = new GameObject("RopeTopCap");
            topCapGo.transform.SetParent(colGo.transform, false);
            topCapGo.transform.localPosition = new Vector3(0f, -0.06f, 0f);
            rig.RopeTopSr = topCapGo.AddComponent<SpriteRenderer>();
            rig.RopeTopSr.sortingOrder = 17;

            // 1c. Rope Bottom Cap (tassel / knot that sways with the bottom bone)
            var botCapGo = new GameObject("RopeBottomCap");
            botCapGo.transform.SetParent(colGo.transform, false);
            botCapGo.transform.localPosition = new Vector3(0f, -ropeLengthPx / _ppu, 0f);
            rig.RopeBottomTransform = botCapGo.transform;
            rig.RopeBottomSr = botCapGo.AddComponent<SpriteRenderer>();
            rig.RopeBottomSr.sortingOrder = 16;

            // 1d. Subtle Drop Target Circle Hint (Godot drop_hint/subtle/circle.png)
            var hintGo = new GameObject("DropHint");
            hintGo.transform.SetParent(colGo.transform, false);
            rig.DropHintTransform = hintGo.transform;
            rig.DropHintSr = hintGo.AddComponent<SpriteRenderer>();
            rig.DropHintSr.sortingOrder = 20;
            rig.DropHintSr.sprite = GodotThemeCatalog.GetDropHintCircleSprite();
            rig.DropHintSr.color = new Color(1f, 0.96f, 0.62f, 0.78f);
            hintGo.SetActive(false);

            // 2. Flower Pot / Basket / Special Rank Gift Box
            var potGo = new GameObject("Pot");
            potGo.transform.SetParent(colGo.transform, false);
            potGo.transform.localPosition = new Vector3(0f, 0.36f, 0f);
            rig.PotTransform = potGo.transform;
            rig.PotSr = potGo.AddComponent<SpriteRenderer>();
            rig.PotSr.sortingOrder = 32;

            // Apply caps & pot now that all SpriteRenderers exist
            ApplyColumnRopeAndPotVisuals(rig, col.TargetColor, col.IsLocked, isRankPot, potTargetWorld);

            // 3. Frozen Pot Ice Layer (SunlightIceMelt shader)
            var potIceGo = new GameObject("PotIce");
            potIceGo.transform.SetParent(potGo.transform, false);
            potIceGo.transform.localPosition = Vector3.zero;
            rig.PotIceSr = potIceGo.AddComponent<SpriteRenderer>();
            rig.PotIceSr.sortingOrder = 35;
            rig.PotIceSr.sprite = GodotThemeCatalog.GetIceOverlaySprite(ActiveTheme);
            var reg = PolishMaterialRegistry.Instance;
            var meltSh = reg != null ? reg.GetShader("SortStreak/SunlightIceMelt") : Shader.Find("SortStreak/SunlightIceMelt");
            if (meltSh != null)
            {
                rig.PotMeltMat = new Material(meltSh);
                rig.PotIceSr.sharedMaterial = rig.PotMeltMat;
            }
            potIceGo.SetActive(col.IsFrozenPot);

            // 4. Wood Door Lock Overlay - covers the FULL rope length from right under the pot down past the bottom tip!
            float ropeLenWorld = ropeLengthPx / _ppu;
            float fullLockH = ropeLenWorld + 0.22f;
            float lockCenterY = -fullLockH * 0.5f + 0.04f;
            var lockGo = new GameObject("WoodLock");
            lockGo.transform.SetParent(colGo.transform, false);
            lockGo.transform.localPosition = new Vector3(0f, lockCenterY, 0f);
            rig.WoodLockRoot = lockGo;
            rig.WoodLockSr = lockGo.AddComponent<SpriteRenderer>();
            rig.WoodLockSr.sortingOrder = 37;
            rig.WoodLockSr.sprite = GodotThemeCatalog.GetWoodLockSprite(ActiveTheme);
            rig.WoodLockSr.color = new Color(0.96f, 0.88f, 0.76f, 0.96f);
            if (rig.WoodLockSr.sprite != null)
            {
                var b = rig.WoodLockSr.sprite.bounds.size;
                float sx = (potTargetWorld * 1.04f) / Mathf.Max(0.2f, b.x);
                float sy = fullLockH / Mathf.Max(0.2f, b.y);
                lockGo.transform.localScale = new Vector3(sx, sy, 1f);
            }

            var lockTxtGo = new GameObject("LockCount");
            lockTxtGo.transform.SetParent(colGo.transform, false);
            lockTxtGo.transform.localPosition = new Vector3(0f, lockCenterY, -0.05f);
            var tmp = lockTxtGo.AddComponent<TextMeshPro>();
            if (reg != null && reg.primaryFont != null) tmp.font = reg.primaryFont;
            tmp.fontSize = 5.4f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.outlineWidth = 0.22f;
            tmp.outlineColor = new Color32(82, 42, 12, 255);
            tmp.sortingOrder = 39;
            rig.WoodLockLabel = tmp;
            lockGo.SetActive(col.IsLocked);
            lockTxtGo.SetActive(col.IsLocked);

            // 5. Sunlight Badge
            var sunGo = new GameObject("SunBadge");
            sunGo.transform.SetParent(potGo.transform, false);
            sunGo.transform.localPosition = new Vector3(0.32f, 0.25f, 0f);
            var sunSr = sunGo.AddComponent<SpriteRenderer>();
            sunSr.sortingOrder = 38;
            sunSr.sprite = reg != null ? (reg.GetSprite("sunlight_collector_body") ?? reg.GetSprite("et_shine_701")) : null;
            sunGo.transform.localScale = Vector3.one * 0.28f;
            rig.SunBadgeRoot = sunGo;
            sunGo.SetActive(col.IsSunPot);

            // 5b. Centered preview silhouette inside the empty Rank Gift Box window (so players immediately see which item belongs in this gift box)
            var rkGo = new GameObject("RankGiftPreview");
            rkGo.transform.SetParent(potGo.transform, false);
            rkGo.transform.localPosition = new Vector3(0f, -0.06f, 0f);
            var rkSr = rkGo.AddComponent<SpriteRenderer>();
            rkSr.sortingOrder = 33;
            rkSr.color = new Color(1f, 1f, 1f, 0.55f);
            rig.RankBadgeRoot = rkGo;
            rig.RankBadgeSr = rkSr;
            rkGo.SetActive(false);

            // 6. Pooled Flower Slots (Capacity)
            int poolCount = Mathf.Max(col.Capacity, col.Flowers.Length);
            for (int f = 0; f < poolCount; f++)
            {
                var fv = CreateFlowerVisual(colGo.transform, f, slotStepPx, flowerTargetWorld);
                rig.Flowers.Add(fv);
            }

            return rig;
        }

        private void ApplyColumnRopeAndPotVisuals(ColumnRig rig, int targetColor, bool isLocked, bool isRankPot, float potTargetWorld)
        {
            if (rig == null) return;
            Texture2D midTex = isRankPot
                ? (GodotThemeCatalog.GetRankRibbonMidTexture() ?? GodotThemeCatalog.GetRopeMidTexture(targetColor, ActiveTheme))
                : GodotThemeCatalog.GetRopeMidTexture(targetColor, ActiveTheme);
            // Rank/ribbon_mid.png has opaque red band in X=[20..47]/60 (0.33..0.78), so crop U tightly to match ribbon width!
            Vector4 uvBounds = isRankPot
                ? new Vector4(0.32f, 0.02f, 0.78f, 0.98f)
                : GodotThemeCatalog.GetRopeSampleUvBounds(ActiveTheme);

            if (rig.RopeView != null)
            {
                rig.RopeView.BuildRope(
                    midTex,
                    rig.RopeWidthPx,
                    rig.RopeLengthPx,
                    32f,
                    82f,
                    _ppu,
                    15,
                    uvBounds);
            }

            if (rig.RopeTopSr != null)
            {
                Sprite topSp = isRankPot
                    ? (GodotThemeCatalog.GetRankRibbonTopSprite() ?? GodotThemeCatalog.GetRopeTopSprite(targetColor, ActiveTheme))
                    : GodotThemeCatalog.GetRopeTopSprite(targetColor, ActiveTheme);
                ApplyRopeCapSprite(rig.RopeTopSr, topSp, rig.RopeWidthPx * 1.15f / _ppu);
            }

            if (rig.RopeBottomSr != null)
            {
                Sprite botSp = isRankPot
                    ? (GodotThemeCatalog.GetRankRibbonBottomSprite() ?? GodotThemeCatalog.GetRopeBottomSprite(targetColor, ActiveTheme))
                    : GodotThemeCatalog.GetRopeBottomSprite(targetColor, ActiveTheme);
                ApplyRopeCapSprite(rig.RopeBottomSr, botSp, rig.RopeWidthPx * 1.20f / _ppu);
            }

            if (rig.PotSr != null)
            {
                // Godot 1:1: Rank Collect column uses the special green gift box container (gift_empty.png)!
                Sprite potSp = isRankPot
                    ? (GodotThemeCatalog.GetRankEmptyPotSprite() ?? GodotThemeCatalog.GetPotSprite(targetColor, isLocked, ActiveTheme))
                    : GodotThemeCatalog.GetPotSprite(targetColor, isLocked, ActiveTheme);
                rig.PotSr.sprite = potSp;
                if (potSp != null)
                {
                    // gift_empty.png is square (540x540, 86% fill) whereas FruitSwipe baskets are tall (190x220, 99% fill)
                    float widthMult = isRankPot
                        ? (ActiveTheme == BoardVisualTheme.FruitSwipeArt ? 1.24f : 1.15f)
                        : 1.0f;
                    rig.PotBaseScale = (potTargetWorld * widthMult) / Mathf.Max(0.2f, potSp.bounds.size.x);
                    rig.PotTransform.localScale = Vector3.one * rig.PotBaseScale;
                }
            }
        }

        private static void ApplyRopeCapSprite(SpriteRenderer sr, Sprite sp, float targetWorldWidth)
        {
            if (sr == null) return;
            sr.sprite = sp;
            sr.enabled = sp != null;
            if (sp != null)
            {
                float s = targetWorldWidth / Mathf.Max(0.08f, sp.bounds.size.x);
                sr.transform.localScale = Vector3.one * s;
            }
        }

        private FlowerVisual CreateFlowerVisual(Transform parent, int index, float slotStepPx, float targetWorldSize)
        {
            var root = new GameObject($"Flower_{index}");
            root.transform.SetParent(parent, false);
            float hPx = 95f + index * slotStepPx;
            root.transform.localPosition = new Vector3(0f, -hPx / _ppu, 0f);

            var mainSr = root.AddComponent<SpriteRenderer>();
            mainSr.sortingOrder = 30 - index;

            var haloGo = new GameObject("Halo");
            haloGo.transform.SetParent(root.transform, false);
            var haloSr = haloGo.AddComponent<SpriteRenderer>();
            haloSr.sortingOrder = 22 - index;
            if (_sharedHaloMat != null) haloSr.sharedMaterial = _sharedHaloMat;
            haloGo.SetActive(false);

            var iceGo = new GameObject("Ice");
            iceGo.transform.SetParent(root.transform, false);
            var iceSr = iceGo.AddComponent<SpriteRenderer>();
            iceSr.sortingOrder = 33 - index;
            iceSr.sprite = GodotThemeCatalog.GetIceOverlaySprite(ActiveTheme);
            iceSr.color = new Color(0.84f, 0.96f, 1f, 0.88f);
            iceGo.SetActive(false);

            var mysGo = new GameObject("Mystery");
            mysGo.transform.SetParent(root.transform, false);
            var mysSr = mysGo.AddComponent<SpriteRenderer>();
            mysSr.sortingOrder = 34 - index;
            mysSr.sprite = GodotThemeCatalog.GetMysterySprite(ActiveTheme);
            mysGo.SetActive(false);

            return new FlowerVisual
            {
                Root = root,
                MainSr = mainSr,
                HaloSr = haloSr,
                IceSr = iceSr,
                MysterySr = mysSr,
                BaseScale = targetWorldSize
            };
        }

        private void UpdateColumnsInPlace(BoardViewSnapshot snap)
        {
            _rigBySlot.Clear();
            int activeSrcSlot = _isDragging ? _dragSourceSlot : _selectedSlot;
            int activeSrcCut = _isDragging ? _dragCutIndex : _selectedCut;
            ColumnSnapshot activeSrcCol = activeSrcSlot >= 0 ? FindColumnSnapshot(snap, activeSrcSlot) : null;

            for (int i = 0; i < snap.Columns.Count && i < _rigs.Count; i++)
            {
                var col = snap.Columns[i];
                var rig = _rigs[i];
                rig.SlotId = col.SlotId;
                _rigBySlot[col.SlotId] = rig;

                bool isRankPot = snap.RankCollectColor >= 0 && col.TargetColor == snap.RankCollectColor && !string.IsNullOrEmpty(snap.RankCollectIcon);
                if (rig.LastTargetColor != col.TargetColor || rig.LastIsRankPot != isRankPot)
                {
                    rig.LastTargetColor = col.TargetColor;
                    rig.LastIsRankPot = isRankPot;
                    ApplyColumnRopeAndPotVisuals(rig, col.TargetColor, col.IsLocked, isRankPot, _colPitchPx / _ppu * 0.90f);
                }

                rig.PotIceSr.gameObject.SetActive(col.IsFrozenPot);
                rig.WoodLockRoot.SetActive(col.IsLocked);
                if (rig.WoodLockLabel != null)
                {
                    rig.WoodLockLabel.gameObject.SetActive(col.IsLocked);
                    if (col.IsLocked)
                        rig.WoodLockLabel.text = col.LockRemaining > 0 ? col.LockRemaining.ToString() : "X";
                }
                rig.SunBadgeRoot.SetActive(col.IsSunPot);

                // Subtle centered item preview inside the empty Rank Gift Box window
                if (rig.RankBadgeRoot != null)
                {
                    rig.RankBadgeRoot.SetActive(isRankPot);
                    if (isRankPot && rig.RankBadgeSr != null)
                    {
                        var itemSp = GodotThemeCatalog.GetRankCollectSprite(snap.RankCollectIcon);
                        rig.RankBadgeSr.sprite = itemSp;
                        if (itemSp != null)
                        {
                            float targetW = (_colPitchPx / _ppu) * 0.44f;
                            float s = targetW / Mathf.Max(0.15f, itemSp.bounds.size.x);
                            rig.RankBadgeRoot.transform.localScale = Vector3.one * (s / Mathf.Max(0.15f, rig.PotBaseScale));
                        }
                    }
                }

                // Drop-target visual hint when dragging or tap-selected
                bool showDropHint = activeSrcCol != null && col.SlotId != activeSrcSlot && CanDropSegment(activeSrcCol, activeSrcCut, col);
                if (rig.DropHintSr != null)
                {
                    rig.DropHintSr.gameObject.SetActive(showDropHint);
                    if (showDropHint)
                    {
                        float hPx = 95f + col.Flowers.Length * rig.SlotStepPx;
                        rig.DropHintTransform.localPosition = new Vector3(0f, -hPx / _ppu, 0f);
                        bool isHovered = _isDragging && _dragTargetPreview == col.SlotId && _dragTargetLegal;
                        float baseW = _flowerTargetWorld * (isHovered ? 1.12f : 0.88f);
                        if (rig.DropHintSr.sprite != null)
                            rig.DropHintTransform.localScale = Vector3.one * (baseW / Mathf.Max(0.1f, rig.DropHintSr.sprite.bounds.size.x));
                        rig.DropHintSr.color = isHovered
                            ? new Color(0.42f, 1f, 0.56f, 0.95f)
                            : new Color(1f, 0.95f, 0.58f, 0.68f);
                    }
                }

                // Ensure enough pooled flower slots
                while (rig.Flowers.Count < col.Flowers.Length)
                    rig.Flowers.Add(CreateFlowerVisual(rig.Root.transform, rig.Flowers.Count, rig.SlotStepPx, _flowerTargetWorld));

                bool isHintSource = snap.HintFromSlot == col.SlotId;
                bool isHintTarget = snap.HintToSlot == col.SlotId;
                bool isSelectedCol = (_selectedSlot == col.SlotId) || (snap.SelectedSlot == col.SlotId);
                int selCut = _selectedSlot == col.SlotId ? _selectedCut : (snap.SelectedSlot == col.SlotId ? snap.SelectedCut : -1);

                for (int f = 0; f < rig.Flowers.Count; f++)
                {
                    var fv = rig.Flowers[f];
                    bool active = f < col.Flowers.Length;
                    fv.Root.SetActive(active);
                    if (!active) continue;

                    int colorIdx = col.Flowers[f];
                    bool covered = f < col.Covered.Length && col.Covered[f];
                    bool iced = f < col.Ice.Length && col.Ice[f];
                    bool lifted = isSelectedCol && selCut >= 0 && f >= selCut;

                    fv.ColorIndex = colorIdx;
                    fv.MysterySr.gameObject.SetActive(covered);
                    fv.IceSr.gameObject.SetActive(iced && !covered);
                    fv.MainSr.enabled = !covered;

                    if (!covered)
                    {
                        var sp = GetBoardItemSprite(colorIdx);
                        fv.MainSr.sprite = sp;
                        if (sp != null)
                        {
                            float scale = (fv.BaseScale * GetBoardItemScaleMult(colorIdx)) / Mathf.Max(0.2f, sp.bounds.size.x);
                            fv.ComputedScale = scale * (lifted ? 1.12f : 1f);
                            fv.Root.transform.localScale = Vector3.one * fv.ComputedScale;
                        }

                        // Hint outline shader on hint source or selected flowers
                        bool useHintOutline = lifted || (isHintSource && f >= snap.HintCut) || (isHintTarget && f == col.Flowers.Length - 1);
                        fv.MainSr.sharedMaterial = (useHintOutline && _sharedHintMat != null)
                            ? _sharedHintMat
                            : _defaultSpriteMat;

                        // Same-color adjacent group halo
                        bool sameAdj = (f > 0 && !col.Covered[f - 1] && col.Flowers[f - 1] == colorIdx) ||
                                       (f + 1 < col.Flowers.Length && !col.Covered[f + 1] && col.Flowers[f + 1] == colorIdx);
                        fv.HaloSr.gameObject.SetActive(sameAdj && FullJuiceEnabled);
                        if (sameAdj && FullJuiceEnabled)
                        {
                            fv.HaloSr.sprite = GodotThemeCatalog.GetGroupHaloSprite(colorIdx, ActiveTheme);
                            fv.HaloSr.color = GodotThemeCatalog.ColorForIndex(colorIdx);
                        }
                    }
                    else
                    {
                        fv.HaloSr.gameObject.SetActive(false);
                        if (fv.MysterySr.sprite != null)
                        {
                            float s = fv.BaseScale / Mathf.Max(0.2f, fv.MysterySr.sprite.bounds.size.x);
                            fv.ComputedScale = s * (lifted ? 1.10f : 1f);
                            fv.Root.transform.localScale = Vector3.one * fv.ComputedScale;
                        }
                    }

                    // Hide flowers currently lifted in drag ghost OR currently flying in mid-air (eliminates double-fruit pop!)
                    if ((_isDragging && _dragSourceSlot == col.SlotId && f >= _dragCutIndex) ||
                        IsSlotHiddenByFlight(col.SlotId, f))
                        fv.Root.SetActive(false);
                }

                // Trigger RefillInplaceMotion ONCE for newly arrived columns (consume JustArrived so dragging/hovering never re-triggers it!)
                if (col.JustArrived && FullJuiceEnabled)
                {
                    col.JustArrived = false;
                    var depths = new float[col.Flowers.Length];
                    for (int f = 0; f < depths.Length; f++) depths[f] = 95f + f * rig.SlotStepPx;
                    if (rig.RefillHoldTimer > 0f)
                    {
                        rig.PendingRefill = true;
                        rig.PendingRefillLocked = col.IsLocked;
                        rig.PendingRefillDepths = depths;
                    }
                    else
                    {
                        rig.RefillMotion = new GodotRefillInplaceMotion(_colPitchPx, depths, col.IsLocked, new Vector2(70f, rig.RopeLengthPx));
                    }
                }
            }
        }

        /// <summary>
        /// Triggers exact Godot 1:1 audio, haptics, shaders, Spine rigs, and particles for a board move outcome.
        /// </summary>
        public void PlayMoveEffects(MoveFxEvent ev)
        {
            EnsureSetup();
            bool fromDragRelease = _hasDragReleasePos;
            Vector3 releaseWorld = _lastDragReleaseWorld;
            _hasDragReleasePos = false;

            if (ev.Rejected)
            {
                AudioService.Instance.PlaySfx("move_rejected");
                HapticService.Instance.Trigger(HapticEvent.MoveRejected);
                if (_rigBySlot.TryGetValue(ev.ToSlot, out var rejRig))
                {
                    rejRig.RejectShakeTimer = 0.32f; // Godot REJECT_DURATION = 0.32s
                    rejRig.RopeView.Feedback.TriggerDrop(240f, 1f, 20f, 0.24f);
                }
                if (_rigBySlot.TryGetValue(ev.FromSlot, out var srcRejRig))
                {
                    srcRejRig.RopeView.Feedback.ReleasePull();
                    // Smooth snap-back flight from release spot back to source column instead of harsh teleport!
                    if (fromDragRelease && ev.MovedColors != null && ev.MovedColors.Length > 0)
                    {
                        Vector3 homeSlot = srcRejRig.Root.transform.position + new Vector3(0f, -(95f + ev.CutIndex * srcRejRig.SlotStepPx) / _ppu, 0f);
                        SpawnFlightVisual(ev.MovedColors, ev.MovedCovered, releaseWorld, homeSlot, 0.13f, 0.10f, 1.10f, 1.0f, false,
                            ev.FromSlot, ev.CutIndex, ev.MovedColors.Length, () =>
                            {
                                TriggerLandingBounce(srcRejRig, ev.CutIndex, ev.MovedColors.Length);
                            });
                        if (_lastSnapshot != null) UpdateColumnsInPlace(_lastSnapshot);
                    }
                    else
                    {
                        srcRejRig.RejectShakeTimer = 0.28f;
                    }
                }
                return;
            }

            Vector3 fromWorld = Vector3.zero;
            Vector3 toWorld = Vector3.zero;
            float dirSign = 1f;
            float landHeightPx = 95f + Mathf.Max(0, ev.DestinationStartIndex) * _slotStepPx;

            if (_rigBySlot.TryGetValue(ev.FromSlot, out var fromRig))
            {
                fromRig.RopeView.Feedback.ReleasePull();
                fromRig.RopeView.Feedback.TriggerDrop(95f + ev.CutIndex * fromRig.SlotStepPx, -1f, 12f, 0.26f);
                fromWorld = fromRig.Root.transform.position + new Vector3(0f, -(95f + ev.CutIndex * fromRig.SlotStepPx) / _ppu, 0f);
            }
            if (_rigBySlot.TryGetValue(ev.ToSlot, out var toRig))
            {
                landHeightPx = 95f + Mathf.Max(0, ev.DestinationStartIndex) * toRig.SlotStepPx;
                toWorld = toRig.Root.transform.position + new Vector3(0f, -landHeightPx / _ppu, 0f);
                dirSign = Mathf.Sign(toWorld.x - (fromDragRelease ? releaseWorld.x : fromWorld.x));
                if (Mathf.Approximately(dirSign, 0f)) dirSign = 1f;
            }

            Vector3 flightOrigin = fromDragRelease ? releaseWorld : fromWorld;
            float dist = Vector3.Distance(flightOrigin, toWorld);
            float flightDur = fromDragRelease
                ? Mathf.Clamp(0.085f + dist * 0.030f, 0.095f, 0.165f)
                : Mathf.Clamp(0.14f + dist * 0.025f, 0.15f, 0.22f);
            float arcH = fromDragRelease ? Mathf.Min(0.26f, dist * 0.12f) : Mathf.Clamp(0.28f + dist * 0.09f, 0.28f, 0.58f);
            float startScale = fromDragRelease ? 1.10f : 1.04f;
            int movedLen = ev.MovedColors != null ? ev.MovedColors.Length : 0;
            Color leadColor = movedLen > 0 ? GodotThemeCatalog.ColorForIndex(ev.MovedColors[0]) : Color.white;

            // Snapshot the completing column BEFORE SyncModernShell replaces slot ev.ToSlot with the new incoming pot!
            int preCompleteCount = 0;
            int preCompleteColor = movedLen > 0 ? ev.MovedColors[0] : 0;
            bool preCompleteWasRankPot = false;
            Vector3 colRootPos = toRig != null ? toRig.Root.transform.position : toWorld;
            float colStepPx = toRig != null ? toRig.SlotStepPx : _slotStepPx;
            float colPotScale = toRig != null ? toRig.PotBaseScale : 1f;
            Sprite preCompletePotSprite = toRig != null && toRig.PotSr != null ? toRig.PotSr.sprite : null;
            if (ev.CupsCollected > 0 && toRig != null)
            {
                var preCol = FindColumnSnapshot(_lastSnapshot, ev.ToSlot);
                preCompleteCount = preCol != null ? preCol.Flowers.Length : 0;
                preCompleteWasRankPot = toRig.LastIsRankPot;
                // Hold the brand-new incoming pot hidden until: flight snaps in + flowers zip up + pot bursts!
                toRig.RefillHoldTimer = flightDur + 0.34f;
                toRig.PendingRefill = true;
                // Keep a temporary visual of the old pot + retracting rope + existing flowers while the final fruit flies in
                SpawnCompletingHoldShow(colRootPos, preCompletePotSprite, colPotScale, preCompleteColor, preCompleteCount, colStepPx,
                    toRig.RopeLengthPx, toRig.RopeWidthPx, flightDur, ev, preCompleteWasRankPot);
            }

            // Capture landing effects to trigger right on exact touchdown (no premature rope swing or double fruit!)
            Action onTouchdown = () =>
            {
                if (ev.CupsCollected == 0)
                {
                    if (_rigBySlot.TryGetValue(ev.ToSlot, out var landRig))
                    {
                        float amp = Mathf.Clamp(16f + movedLen * 3.5f, 16f, 28f);
                        landRig.RopeView.Feedback.TriggerDrop(landHeightPx, dirSign, amp, 0.30f);
                        TriggerLandingBounce(landRig, ev.DestinationStartIndex, movedLen);
                    }

                    // Godot landing sparkle ring right at the join point
                    if (FullJuiceEnabled)
                        GodotVfxLibrary.SpawnLandingSparkles(boardRoot, toWorld, leadColor, 76);

                    // Base move SFX + Haptic on touchdown
                    AudioService.Instance.PlaySfx(movedLen >= 2 ? "juice_merge_set1" : "juice_move");
                    HapticService.Instance.Trigger(movedLen >= 2 ? HapticEvent.FlowerMerge : HapticEvent.MoveOk);
                }

                // First-Link audio & Spine banner (Godot FirstLinkFeedbackPlayer: effect_combo_flower_clear + combo_play + skin)
                if (!_firstLinkPlayed && FullJuiceEnabled && movedLen >= 2)
                {
                    _firstLinkPlayed = true;
                    string[] firstLinks = { "first_link_perfect_match", "first_link_nice_link", "first_link_smart_move", "first_link_full_bloom" };
                    int pickIdx = UnityEngine.Random.Range(0, firstLinks.Length);
                    AudioService.Instance.PlaySfx(firstLinks[pickIdx]);
                    SpawnTransientSpine("effect_combo_flower_clear", new Vector3(0f, 1.55f, 0f), 0.44f, 1.35f, 92,
                        "combo_play", false, GodotFirstLinkSkins[pickIdx]);
                }

                // Long Link (>= 4 flowers moved) -> Godot LongLinkFeedback (appear/enter -> disappear/exit at 1.5x speed!)
                if (FullJuiceEnabled && movedLen >= 4)
                {
                    string[] linkSpines = { "Horn_Flag", "Rainbow", "Seed" };
                    string[] linkEnters = { "appear", "enter", "appear" };
                    string[] linkExits = { "disappear", "exit", "disappear" };
                    string[] linkSfxs = { "long_link_horn", "long_link_rainbow", "long_link_seed" };
                    int pick = UnityEngine.Random.Range(0, 3);
                    SpawnTransientSpine(linkSpines[pick], toWorld + new Vector3(0.25f, 0.72f, 0f), 0.82f, 1.55f, 92,
                        linkEnters[pick], false, null, linkExits[pick], false, 1.5f, 0.08f);
                    AudioService.Instance.PlaySfx(linkSfxs[pick]);
                }
                else if (FullJuiceEnabled && movedLen == 3 && ev.CupsCollected == 0)
                {
                    SpawnTransientSpine("effect_smart_move", new Vector3(0f, 1.35f, 0f), 0.46f, 1.35f, 90,
                        "Animation", false, "Smart Move!");
                    AudioService.Instance.PlaySfx("smart_move");
                }

                // Mechanics on touchdown - spawn IceShatter at exact thawed flower position!
                if (ev.IceShattered)
                {
                    Vector3 icePos = toWorld;
                    if (_rigBySlot.TryGetValue(ev.FromSlot, out var iceSrcRig) && ev.CutIndex > 0)
                        icePos = iceSrcRig.Root.transform.position + new Vector3(0f, -(95f + (ev.CutIndex - 1) * iceSrcRig.SlotStepPx) / _ppu, 0f);
                    GodotVfxLibrary.SpawnIceShatter(boardRoot, icePos, 86);
                }
                if (ev.LocksOpened > 0)
                    GodotVfxLibrary.SpawnWoodDoorBreak(boardRoot, new Vector3(0f, _ropeTopWorldY + 0.3f, 0f), 86);
                if (ev.SunlightTriggered)
                    TriggerSunlightMeltSequence();
            };

            // Source-side instant FX (mystery reveal on exact newly exposed slot + unwrap flip; empty rope spiral + empty_col_feedback Spine!)
            if (ev.MysteryRevealed)
            {
                Vector3 revealPos = fromWorld;
                if (fromRig != null && ev.CutIndex > 0)
                {
                    int revIdx = ev.CutIndex - 1;
                    revealPos = fromRig.Root.transform.position + new Vector3(0f, -(95f + revIdx * fromRig.SlotStepPx) / _ppu, 0f);
                    if (revIdx >= 0 && revIdx < fromRig.Flowers.Count)
                        fromRig.Flowers[revIdx].RevealFlipTimer = 0.30f;
                }
                GodotVfxLibrary.SpawnMysteryReveal(boardRoot, revealPos, 86);
            }
            if (ev.CreatedEmptyRope && FullJuiceEnabled && fromRig != null)
            {
                Vector3 colMid = new Vector3(fromRig.BaseLocalPos.x, _ropeTopWorldY - (fromRig.RopeLengthPx * 0.45f) / _ppu, 0f);
                StartCoroutine(GodotVfxLibrary.PlayColumnStreamSweep(
                    boardRoot, new Vector3(fromRig.BaseLocalPos.x, 0.1f, 0f), 0.85f, 5.4f, new Color(1f, 0.96f, 0.62f, 0.85f), 0.62f, 84));
                SpawnTransientSpine("empty_col_feedback", colMid, 0.24f, 1.35f, 88, "quickShow", false);
                AudioService.Instance.PlaySfx("empty_rope_light");
            }

            if (movedLen > 0)
            {
                int hideSlot = ev.CupsCollected == 0 ? ev.ToSlot : -1;
                SpawnFlightVisual(ev.MovedColors, ev.MovedCovered, flightOrigin, toWorld, flightDur, arcH, startScale, 1.0f, false,
                    hideSlot, ev.DestinationStartIndex, movedLen, onTouchdown);
                if (_lastSnapshot != null) UpdateColumnsInPlace(_lastSnapshot);
            }
            else
            {
                onTouchdown();
            }
        }

        public void TriggerSunlightMeltSequence()
        {
            if (_sunlightQuad == null)
            {
                var reg = PolishMaterialRegistry.Instance;
                var sh = reg != null ? reg.GetShader("SortStreak/SunlightRays") : Shader.Find("SortStreak/SunlightRays");
                if (sh == null) return;
                _sunlightQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                _sunlightQuad.name = "BoardSunlightRays";
                Destroy(_sunlightQuad.GetComponent<Collider>());
                _sunlightQuad.transform.SetParent(boardRoot, false);
                _sunlightQuad.transform.localPosition = new Vector3(0f, 0.2f, 0f);
                _sunlightQuad.transform.localScale = new Vector3(7.2f, 12.8f, 1f);
                _sunlightMat = new Material(sh);
                var bTex = reg.GetTexture("sunlight_collected_halo_back");
                var mTex = reg.GetTexture("sunlight_collected_halo_main");
                var uTex = reg.GetTexture("sunlight_collected_halo_upper");
                var rTex = reg.GetTexture("sunlight_collected_halo_radial_user");
                if (bTex != null) _sunlightMat.SetTexture("_HaloBackTex", bTex);
                if (mTex != null) _sunlightMat.SetTexture("_HaloMainTex", mTex);
                if (uTex != null) _sunlightMat.SetTexture("_HaloUpperTex", uTex);
                if (rTex != null) _sunlightMat.SetTexture("_HaloRadialTex", rTex);
                var mr = _sunlightQuad.GetComponent<MeshRenderer>();
                mr.sharedMaterial = _sunlightMat;
                mr.sortingOrder = 96;
            }
            _sunlightQuad.SetActive(true);
            _sunlightClock = 0f;
            AudioService.Instance.PlaySfx("ice_shatter");
        }

        private bool IsSlotHiddenByFlight(int slotId, int flowerIndex)
        {
            for (int i = 0; i < _flights.Count; i++)
            {
                var fl = _flights[i];
                if (fl.HideSlot == slotId && flowerIndex >= fl.HideStartIndex && flowerIndex < fl.HideStartIndex + fl.HideCount)
                    return true;
            }
            return false;
        }

        private static void TriggerLandingBounce(ColumnRig rig, int startIndex, int count)
        {
            if (rig == null || count <= 0) return;
            for (int k = 0; k < count; k++)
            {
                int idx = startIndex + k;
                if (idx >= 0 && idx < rig.Flowers.Count)
                {
                    rig.Flowers[idx].LandBounceDelay = k * 0.028f;
                    rig.Flowers[idx].LandBounceTimer = 0.24f;
                }
            }
        }

        private void SpawnFlightVisual(int[] colors, bool[] covered, Vector3 fromWorld, Vector3 toWorld, float duration, float arcHeight,
            float startScale, float endScale, bool shrinkAtEnd, int hideSlot = -1, int hideStartIndex = 0, int hideCount = 0, Action onComplete = null)
        {
            var go = new GameObject("FlightRun");
            go.transform.SetParent(boardRoot, false);
            go.transform.position = fromWorld;
            go.transform.localScale = Vector3.one * startScale;
            float stepWorld = _slotStepPx / _ppu;
            for (int i = 0; i < colors.Length; i++)
            {
                bool isCov = covered != null && i < covered.Length && covered[i];
                var fGo = new GameObject("Fl_" + i);
                fGo.transform.SetParent(go.transform, false);
                fGo.transform.localPosition = new Vector3(0f, -i * stepWorld, 0f);
                var sr = fGo.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 94 - i;
                Sprite sp = isCov ? GodotThemeCatalog.GetMysterySprite(ActiveTheme) : GetBoardItemSprite(colors[i]);
                sr.sprite = sp;
                if (sp != null)
                {
                    float mult = isCov ? 1f : GetBoardItemScaleMult(colors[i]);
                    fGo.transform.localScale = Vector3.one * ((_flowerTargetWorld * mult) / Mathf.Max(0.2f, sp.bounds.size.x));
                }
            }
            _flights.Add(new FlightVisual
            {
                Root = go,
                FromWorld = fromWorld,
                ToWorld = toWorld,
                Elapsed = 0f,
                Duration = Mathf.Max(0.04f, duration),
                ArcHeight = arcHeight,
                StartScale = startScale,
                EndScale = endScale,
                ShrinkAtEnd = shrinkAtEnd,
                HideSlot = hideSlot,
                HideStartIndex = hideStartIndex,
                HideCount = hideCount,
                OnComplete = onComplete
            });
        }

        private void SpawnHarvestQuotaFlight(int colorIdx, Vector3 fromWorld, Vector3 toWorld, string rankGiftIcon = null)
        {
            var go = new GameObject("HarvestQuotaFlight");
            go.transform.SetParent(boardRoot, false);
            go.transform.position = fromWorld;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 92;
            sr.sprite = !string.IsNullOrEmpty(rankGiftIcon)
                ? GodotThemeCatalog.GetRankGiftSprite(rankGiftIcon)
                : (GodotThemeCatalog.GetPotSprite(colorIdx, false, ActiveTheme) ?? GodotThemeCatalog.GetFlowerSprite(colorIdx, ActiveTheme));
            if (sr.sprite != null)
                go.transform.localScale = Vector3.one * (0.98f / Mathf.Max(0.2f, sr.sprite.bounds.size.x));

            _flights.Add(new FlightVisual
            {
                Root = go,
                FromWorld = fromWorld,
                ToWorld = toWorld,
                Elapsed = 0f,
                Duration = 0.42f,
                ArcHeight = 0.85f,
                ShrinkAtEnd = true,
                OnComplete = () => OnQuotaHarvestArrived?.Invoke()
            });
        }

        private float GetBoardItemScaleMult(int colorIdx)
        {
            if (_lastSnapshot != null && _lastSnapshot.RankCollectColor >= 0 &&
                colorIdx == _lastSnapshot.RankCollectColor && !string.IsNullOrEmpty(_lastSnapshot.RankCollectIcon))
                return ActiveTheme == BoardVisualTheme.FruitSwipeArt ? 1.22f : 1.14f;
            return 1.0f;
        }

        private Sprite GetBoardItemSprite(int colorIdx)
        {
            if (_lastSnapshot != null && _lastSnapshot.RankCollectColor >= 0 &&
                colorIdx == _lastSnapshot.RankCollectColor && !string.IsNullOrEmpty(_lastSnapshot.RankCollectIcon))
            {
                var rk = GodotThemeCatalog.GetRankCollectSprite(_lastSnapshot.RankCollectIcon);
                if (rk != null) return rk;
            }
            return GodotThemeCatalog.GetFlowerSprite(colorIdx, ActiveTheme);
        }

        private void SpawnRankCollectFlights(Vector3 fromWorld, int count, string iconName)
        {
            var headSp = GodotThemeCatalog.GetRankCollectSprite(iconName);
            var dotSp = GodotThemeCatalog.GetRankCollectSprite("collect_dot");
            int n = Mathf.Clamp(count, 3, 6);
            Vector3 toWorld = new Vector3(2.35f, 4.92f, 0f);

            for (int i = 0; i < n; i++)
            {
                var root = new GameObject($"RankCollectFly_{i}");
                root.transform.SetParent(boardRoot, false);
                root.transform.position = fromWorld;

                var headGo = new GameObject("Head");
                headGo.transform.SetParent(root.transform, false);
                var headSr = headGo.AddComponent<SpriteRenderer>();
                headSr.sortingOrder = 104;
                headSr.sprite = headSp;
                if (headSp != null)
                    headGo.transform.localScale = Vector3.one * (0.64f / Mathf.Max(0.15f, headSp.bounds.size.x));
                headGo.SetActive(false);

                var rf = new RankCollectFlight
                {
                    Root = root,
                    MainHead = headGo.transform,
                    FromWorld = fromWorld,
                    ToWorld = toWorld,
                    CtrlWorld = (fromWorld + toWorld) * 0.5f + new Vector3(((i % 3) - 1) * 0.95f, 0.75f + (i % 4) * 0.28f, 0f),
                    Delay = i * 0.075f,
                    Elapsed = 0f,
                    Duration = 0.58f
                };

                for (int k = 0; k < 5; k++)
                {
                    var dGo = new GameObject($"Dot_{k}");
                    dGo.transform.SetParent(root.transform, false);
                    var dSr = dGo.AddComponent<SpriteRenderer>();
                    dSr.sortingOrder = 103 - k;
                    dSr.sprite = dotSp != null ? dotSp : headSp;
                    dSr.color = new Color(1f, 0.94f, 0.58f, 0.92f - k * 0.14f);
                    float targetW = Mathf.Max(0.12f, 0.34f - k * 0.048f);
                    if (dSr.sprite != null)
                        dGo.transform.localScale = Vector3.one * (targetW / Mathf.Max(0.1f, dSr.sprite.bounds.size.x));
                    dGo.SetActive(false);
                    rf.TrailDots[k] = dGo.transform;
                }

                _rankFlights.Add(rf);
            }
        }

        /// <summary>
        /// 1:1 port of Godot game_start_banner.gd: plays banner_hard / banner_super_hard Spine ("appear" -> "idle")
        /// with localized Title on the top ribbon band and highlighted challenge % Subtitle on the lower white band.
        /// </summary>
        private IEnumerator PlayDifficultyBannerRoutine(int difficulty, int levelId)
        {
            bool superHard = difficulty >= 2;
            string spineKey = superHard ? "banner_super_hard" : "banner_hard";
            Vector3 bannerCenter = new Vector3(0f, 1.40f, 0f);

            var rootGo = new GameObject("DifficultyBannerOverlay");
            rootGo.transform.SetParent(boardRoot, false);
            rootGo.transform.localPosition = bannerCenter;
            _transientVfx.Add(rootGo);

            var sa = GodotSpineHelper.SpawnWorld(spineKey, rootGo.transform, Vector3.zero, 0.44f, "appear", false, 95, null, "idle", true);

            // Exact Godot game_start_banner.gd randomized challenge percentage copy
            int chapterIdx = Mathf.Max(1, (levelId - 1) / 25 + 1);
            int bodyIdx = UnityEngine.Random.Range(0, 4);
            float minPct = chapterIdx <= 2 ? 40f : ((bodyIdx == 0 || bodyIdx == 3) ? 15f : 60f);
            float maxPct = chapterIdx <= 2 ? 60f : ((bodyIdx == 0 || bodyIdx == 3) ? 40f : 85f);
            string pctStr = $"{UnityEngine.Random.Range(minPct, maxPct):0.0}%";

            string titleStr = superHard
                ? UiText.Pick("SUPER HARD!", "SIÊU KHÓ!")
                : UiText.Pick("HARD LEVEL", "MÀN KHÓ");

            string subStr;
            switch (bodyIdx)
            {
                case 0:
                    subStr = UiText.IsVi
                        ? $"Chỉ <color=#EF6400>{pctStr}</color> người chơi vượt qua thử thách này!"
                        : $"Only <color=#EF6400>{pctStr}</color> of players pass this challenge!";
                    break;
                case 1:
                    subStr = UiText.IsVi
                        ? $"<color=#EF6400>{pctStr}</color> người chơi thất bại ở lần thử đầu!"
                        : $"<color=#EF6400>{pctStr}</color> of players fail on their first try!";
                    break;
                case 2:
                    subStr = UiText.IsVi
                        ? $"Chỉ <color=#EF6400>{pctStr}</color> cao thủ chinh phục được màn này!"
                        : $"Only <color=#EF6400>{pctStr}</color> of legends conquer this board!";
                    break;
                default:
                    subStr = UiText.IsVi
                        ? $"Bạn có nằm trong <color=#EF6400>{pctStr}</color> người hoàn thành không?"
                        : $"Can you join the <color=#EF6400>{pctStr}</color> who finish it?";
                    break;
            }

            var reg = PolishMaterialRegistry.Instance;

            // Top crimson/purple band title (center y = +0.40 relative to bannerCenter)
            var titleGo = new GameObject("BannerTitle");
            titleGo.transform.SetParent(rootGo.transform, false);
            titleGo.transform.localPosition = new Vector3(0f, 0.38f, -0.06f);
            var titleTmp = titleGo.AddComponent<TextMeshPro>();
            if (reg != null && reg.primaryFont != null) titleTmp.font = reg.primaryFont;
            titleTmp.text = titleStr;
            titleTmp.fontSize = 4.6f;
            titleTmp.fontStyle = FontStyles.Bold;
            titleTmp.alignment = TextAlignmentOptions.Center;
            titleTmp.enableAutoSizing = true;
            titleTmp.fontSizeMin = 2.6f;
            titleTmp.fontSizeMax = 4.8f;
            titleTmp.rectTransform.sizeDelta = new Vector2(4.6f, 0.72f);
            titleTmp.color = superHard ? new Color(1f, 0.94f, 0.56f, 0f) : new Color(1f, 1f, 1f, 0f);
            titleTmp.sortingOrder = 98;
            if (titleTmp.font != null && titleTmp.font.material != null)
            {
                var mat = new Material(titleTmp.font.material);
                mat.EnableKeyword("OUTLINE_ON");
                mat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.24f);
                mat.SetColor(ShaderUtilities.ID_OutlineColor, superHard ? new Color32(82, 16, 108, 255) : new Color32(124, 16, 36, 255));
                titleTmp.fontMaterial = mat;
            }

            // Bottom white band subtitle (center y = -0.44 relative to bannerCenter)
            var subGo = new GameObject("BannerSubtitle");
            subGo.transform.SetParent(rootGo.transform, false);
            subGo.transform.localPosition = new Vector3(0f, -0.44f, -0.06f);
            var subTmp = subGo.AddComponent<TextMeshPro>();
            if (reg != null && reg.primaryFont != null) subTmp.font = reg.primaryFont;
            subTmp.text = subStr;
            subTmp.fontSize = 2.65f;
            subTmp.fontStyle = FontStyles.Bold;
            subTmp.alignment = TextAlignmentOptions.Center;
            subTmp.enableWordWrapping = true;
            subTmp.enableAutoSizing = true;
            subTmp.fontSizeMin = 1.8f;
            subTmp.fontSizeMax = 2.75f;
            subTmp.rectTransform.sizeDelta = new Vector2(4.9f, 0.96f);
            subTmp.color = new Color(0.28f, 0.16f, 0.10f, 0f);
            subTmp.sortingOrder = 98;

            // Phase 1: Wait for Spine appear unfold (~0.32s)
            float waitSec = 0.32f;
            float t = 0f;
            while (t < waitSec && rootGo != null)
            {
                t += Time.deltaTime;
                yield return null;
            }

            // Phase 2: Fade text in over 0.25s (Godot TEXT_FADE_IN_DURATION)
            t = 0f;
            while (t < 0.25f && rootGo != null)
            {
                t += Time.deltaTime;
                float a = Mathf.Clamp01(t / 0.25f);
                var tc = titleTmp.color; tc.a = a; titleTmp.color = tc;
                var sc = subTmp.color; sc.a = a; subTmp.color = sc;
                yield return null;
            }

            // Phase 3: Hold 1.80s (Godot HOLD_DURATION)
            t = 0f;
            while (t < 1.80f && rootGo != null)
            {
                t += Time.deltaTime;
                yield return null;
            }

            // Phase 4: Smooth fade-out 0.28s (Godot OUT_DURATION)
            t = 0f;
            while (t < 0.28f && rootGo != null)
            {
                t += Time.deltaTime;
                float a = 1f - Mathf.Clamp01(t / 0.28f);
                var tc = titleTmp.color; tc.a = a; titleTmp.color = tc;
                var sc = subTmp.color; sc.a = a; subTmp.color = sc;
                if (sa != null && sa.Skeleton != null) sa.Skeleton.A = a;
                yield return null;
            }

            if (rootGo != null) Destroy(rootGo);
        }

        private void SpawnTransientSpine(
            string key,
            Vector3 pos,
            float scale,
            float lifeSec,
            int sortingOrder,
            string animationName = null,
            bool loop = false,
            string skinName = null,
            string queuedAnim = null,
            bool queuedLoop = true,
            float timeScale = 1f,
            float mixDuration = 0f)
        {
            var sa = GodotSpineHelper.SpawnWorld(key, boardRoot, pos, scale, animationName, loop, sortingOrder,
                skinName, queuedAnim, queuedLoop, timeScale, mixDuration);
            if (sa != null)
            {
                _transientVfx.Add(sa.gameObject);
                Destroy(sa.gameObject, lifeSec);
            }
        }

        private void Update()
        {
            if (boardRoot == null || !boardRoot.gameObject.activeInHierarchy) return;
            if (boardCamera != null && !Mathf.Approximately(boardCamera.aspect, _lastCameraAspect))
                FitBackgroundToCamera();

            float dt = Time.deltaTime;
            // Handle pointer input FIRST so releasing a drag spawns its flight on the exact same frame (zero 1-frame blink!)
            HandlePointerInput();
            StepFlights(dt);
            StepCompletionShows(dt);
            StepRankFlights(dt);
            StepBoardAnimations(dt);
            StepSunlight(dt);
        }

        private void StepBoardAnimations(float dt)
        {
            if (_introMotion != null)
            {
                _introMotion.Time += dt;
                if (_introMotion.IsFinished)
                    _introMotion = null;
            }

            float pulse = 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 6f);

            for (int i = 0; i < _rigs.Count; i++)
            {
                var rig = _rigs[i];
                // Smoothly glide remaining columns to their new centered horizontal positions if column count changed mid-level
                if (rig.Root != null && (rig.Root.transform.localPosition - rig.BaseLocalPos).sqrMagnitude > 0.00001f)
                {
                    rig.Root.transform.localPosition = Vector3.Lerp(
                        rig.Root.transform.localPosition, rig.BaseLocalPos, 1f - Mathf.Exp(-12f * dt));
                }
                Func<float, float> baseDx = null;

                // While a completed column is still playing its zip-up & burst show, keep the brand-new incoming pot/rope/flowers hidden!
                if (rig.RefillHoldTimer > 0f)
                {
                    rig.RefillHoldTimer = Mathf.Max(0f, rig.RefillHoldTimer - dt);
                    SetRigVisualVisibility(rig, false);
                    if (rig.RefillHoldTimer <= 0f)
                    {
                        SetRigVisualVisibility(rig, true);
                        if (rig.PendingRefill)
                        {
                            rig.PendingRefill = false;
                            var depths = rig.PendingRefillDepths ?? Array.Empty<float>();
                            rig.RefillMotion = new GodotRefillInplaceMotion(_colPitchPx, depths, rig.PendingRefillLocked, new Vector2(70f, rig.RopeLengthPx));
                        }
                    }
                    else
                    {
                        continue;
                    }
                }

                var refill = rig.RefillMotion;
                float ropeLenNorm = 1f;
                float ropeAlpha = 1f;
                float ropeShiftX = 0f;

                if (_introMotion != null)
                {
                    Vector4 rp = _introMotion.RopePose(i, rig.RopeLengthPx);
                    ropeLenNorm = Mathf.Clamp01(rp.y);
                    ropeAlpha = Mathf.Clamp01(rp.w);
                    ropeShiftX = rp.x;
                    float safeLen = Mathf.Max(ropeLenNorm, 0.001f);
                    baseDx = h => rp.x + GodotIntroMotion.RopeTipBend(rp.z, h / Mathf.Max(rig.RopeLengthPx, 1f), safeLen);

                    Vector4 pp = _introMotion.PotPose(i);
                    rig.PotTransform.localPosition = new Vector3(pp.x / _ppu, 0.36f - pp.y / _ppu, 0f);
                    rig.PotTransform.localRotation = Quaternion.Euler(0f, 0f, -_introMotion.PotRotationRad(i) * Mathf.Rad2Deg);
                    rig.PotTransform.localScale = new Vector3(rig.PotBaseScale, rig.PotBaseScale * pp.z, 1f);
                    SetPotAlpha(rig, pp.w);
                }
                else if (refill != null)
                {
                    refill.Time += dt;
                    Vector4 rp = refill.RopePose();
                    ropeLenNorm = Mathf.Clamp01(rp.y);
                    ropeAlpha = Mathf.Clamp01(rp.w);
                    float safeLen = Mathf.Max(ropeLenNorm, 0.001f);
                    baseDx = h => refill.RopeBend(rp.z, h / Mathf.Max(rig.RopeLengthPx, 1f), safeLen);

                    Vector4 pp = refill.PotPose();
                    Vector2 pScale = refill.PotScale();
                    rig.PotTransform.localPosition = new Vector3(pp.x / _ppu, 0.36f - pp.y / _ppu, 0f);
                    rig.PotTransform.localRotation = Quaternion.identity;
                    rig.PotTransform.localScale = new Vector3(rig.PotBaseScale * pScale.x, rig.PotBaseScale * pScale.y, 1f);
                    SetPotAlpha(rig, pp.w);
                }
                else
                {
                    float rejectShakeX = 0f;
                    float rejectTint = 0f;
                    if (rig.RejectShakeTimer > 0f)
                    {
                        rig.RejectShakeTimer = Mathf.Max(0f, rig.RejectShakeTimer - dt);
                        float u = 1f - rig.RejectShakeTimer / 0.32f;
                        rejectShakeX = Mathf.Sin(u * Mathf.PI * 4f) * (1f - u) * 0.11f;
                        rejectTint = Mathf.Sin(u * Mathf.PI) * 0.45f;
                    }
                    rig.PotTransform.localPosition = new Vector3(rejectShakeX, 0.36f, 0f);
                    rig.PotTransform.localRotation = Quaternion.identity;
                    float popMult = 1f;
                    if (rig.PotPopTimer > 0f)
                    {
                        rig.PotPopTimer = Mathf.Max(0f, rig.PotPopTimer - dt);
                        float u = 1f - rig.PotPopTimer / 0.26f;
                        popMult = 1f + 0.16f * Mathf.Sin(u * Mathf.PI);
                    }
                    rig.PotTransform.localScale = Vector3.one * (rig.PotBaseScale * popMult);
                    SetPotAlpha(rig, 1f);
                    if (rejectTint > 0.001f && rig.PotSr != null)
                        rig.PotSr.color = Color.Lerp(Color.white, new Color(1f, 0.52f, 0.48f, 1f), rejectTint);
                }

                // Crisp 1:1 Godot rope unroll via RopeDeformAA._UnrollProgress (zero vertical texture stretch!)
                rig.RopeView.transform.localScale = Vector3.one;
                rig.RopeView.SetUnrollProgress(ropeLenNorm);
                rig.RopeView.SetTint(new Color(1f, 1f, 1f, ropeAlpha));
                if (rig.RopeTopSr != null)
                {
                    rig.RopeTopSr.color = new Color(1f, 1f, 1f, ropeAlpha);
                    var tPos = rig.RopeTopSr.transform.localPosition;
                    rig.RopeTopSr.transform.localPosition = new Vector3(ropeShiftX / _ppu, tPos.y, tPos.z);
                }
                if (rig.RopeBottomSr != null) rig.RopeBottomSr.color = new Color(1f, 1f, 1f, ropeAlpha);

                rig.RopeView.StepAndUpload(dt, baseDx);

                // Keep bottom rope cap riding the unrolling & swaying rope tip!
                if (rig.RopeBottomTransform != null)
                {
                    float activeRopePx = rig.RopeLengthPx * ropeLenNorm;
                    float tipDx = ((baseDx != null ? baseDx(activeRopePx) : 0f) + rig.RopeView.Feedback.SampleDx(activeRopePx)) / _ppu;
                    rig.RopeBottomTransform.localPosition = new Vector3(tipDx, -activeRopePx / _ppu, 0f);
                }

                // Pulse drop-hint circle gently
                if (rig.DropHintSr != null && rig.DropHintSr.gameObject.activeSelf && rig.DropHintSr.sprite != null)
                {
                    bool isHovered = _isDragging && _dragTargetPreview == rig.SlotId && _dragTargetLegal;
                    float baseW = _flowerTargetWorld * (isHovered ? 1.15f : 0.86f) * pulse;
                    rig.DropHintTransform.localScale = Vector3.one * (baseW / Mathf.Max(0.1f, rig.DropHintSr.sprite.bounds.size.x));
                }

                bool isSelCol = _selectedSlot == rig.SlotId;
                // Position & scale flowers along deformed 17-point rope
                for (int f = 0; f < rig.Flowers.Count; f++)
                {
                    var fv = rig.Flowers[f];
                    if (!fv.Root.activeSelf) continue;
                    float hPx = 95f + f * rig.SlotStepPx;
                    float dxWorld = ((baseDx != null ? baseDx(hPx) : 0f) + rig.RopeView.Feedback.SampleDx(hPx)) / _ppu;
                    float extraY = (isSelCol && _selectedCut >= 0 && f >= _selectedCut && !_isDragging) ? 0.12f : 0f;

                    if (_introMotion != null)
                    {
                        Vector4 fp = _introMotion.FlowerPose(i, f);
                        fv.Root.transform.localRotation = Quaternion.Euler(0f, 0f, -fp.z * Mathf.Rad2Deg);
                        fv.Root.transform.localScale = new Vector3(fv.ComputedScale * Mathf.Max(0.01f, fp.x), fv.ComputedScale * Mathf.Max(0.01f, fp.y), 1f);
                        SetFlowerAlpha(fv, fp.w);
                    }
                    else if (refill != null)
                    {
                        Vector4 fp = refill.FlowerPose(f);
                        extraY += -fp.z / _ppu;
                        fv.Root.transform.localRotation = Quaternion.identity;
                        fv.Root.transform.localScale = new Vector3(fv.ComputedScale * Mathf.Max(0.01f, fp.x), fv.ComputedScale * Mathf.Max(0.01f, fp.y), 1f);
                        SetFlowerAlpha(fv, fp.w);
                    }
                    else
                    {
                        fv.Root.transform.localRotation = Quaternion.identity;
                        SetFlowerAlpha(fv, 1f);
                        if (fv.LandBounceTimer <= 0f && fv.RevealFlipTimer <= 0f)
                            fv.Root.transform.localScale = Vector3.one * fv.ComputedScale;
                    }

                    fv.Root.transform.localPosition = new Vector3(dxWorld, -hPx / _ppu + extraY, 0f);

                    // Godot mystery-reveal unwrap flip & bloom pop on newly exposed flower!
                    if (fv.RevealFlipTimer > 0f)
                    {
                        fv.RevealFlipTimer = Mathf.Max(0f, fv.RevealFlipTimer - dt);
                        float u = 1f - fv.RevealFlipTimer / 0.30f;
                        float flipX = Mathf.Max(0.12f, Mathf.Abs(Mathf.Cos((1f - u) * Mathf.PI * 0.5f)));
                        float pop = 1f + 0.22f * Mathf.Sin(u * Mathf.PI);
                        fv.Root.transform.localScale = new Vector3(fv.ComputedScale * flipX * pop, fv.ComputedScale * pop, 1f);
                        if (fv.RevealFlipTimer <= 0f)
                            fv.Root.transform.localScale = Vector3.one * fv.ComputedScale;
                    }

                    // Juicy Godot-style squash & stretch settle bounce on landing
                    if (fv.LandBounceTimer > 0f)
                    {
                        if (fv.LandBounceDelay > 0f)
                        {
                            fv.LandBounceDelay = Mathf.Max(0f, fv.LandBounceDelay - dt);
                        }
                        else
                        {
                            fv.LandBounceTimer = Mathf.Max(0f, fv.LandBounceTimer - dt);
                            float u = 1f - fv.LandBounceTimer / 0.24f;
                            float wave = Mathf.Sin(u * Mathf.PI * 1.5f) * (1f - u);
                            float sx = fv.ComputedScale * (1f + 0.16f * wave);
                            float sy = fv.ComputedScale * (1f - 0.13f * wave);
                            fv.Root.transform.localScale = new Vector3(sx, sy, 1f);
                            if (fv.LandBounceTimer <= 0f)
                                fv.Root.transform.localScale = Vector3.one * fv.ComputedScale;
                        }
                    }
                }

                if (refill != null && refill.IsFinished)
                {
                    rig.RefillMotion = null;
                    rig.RopeView.transform.localScale = Vector3.one;
                    rig.RopeView.SetUnrollProgress(1f);
                    rig.RopeView.SetTint(Color.white);
                    if (rig.RopeTopSr != null) rig.RopeTopSr.color = Color.white;
                    if (rig.RopeBottomSr != null) rig.RopeBottomSr.color = Color.white;
                    SetPotAlpha(rig, 1f);
                    for (int f = 0; f < rig.Flowers.Count; f++)
                    {
                        SetFlowerAlpha(rig.Flowers[f], 1f);
                        rig.Flowers[f].Root.transform.localScale = Vector3.one * rig.Flowers[f].ComputedScale;
                    }
                }
            }
        }

        private void StepFlights(float dt)
        {
            bool anyLanded = false;
            for (int i = _flights.Count - 1; i >= 0; i--)
            {
                var fl = _flights[i];
                fl.Elapsed += dt;
                float t = Mathf.Clamp01(fl.Elapsed / Mathf.Max(0.01f, fl.Duration));
                // Silky EaseOutCubic (matches Godot drop snap feel)
                float inv = 1f - t;
                float u = 1f - inv * inv * inv;
                Vector3 pos = Vector3.Lerp(fl.FromWorld, fl.ToWorld, u);
                pos.y += Mathf.Sin(t * Mathf.PI) * fl.ArcHeight;
                if (fl.Root != null)
                {
                    fl.Root.transform.position = pos;
                    if (fl.ShrinkAtEnd)
                        fl.Root.transform.localScale = Vector3.one * Mathf.Lerp(1.05f, 0.45f, u);
                    else
                        fl.Root.transform.localScale = Vector3.one * Mathf.Lerp(fl.StartScale, fl.EndScale, u);
                }
                if (t >= 1f)
                {
                    if (fl.Root != null) Destroy(fl.Root);
                    var cb = fl.OnComplete;
                    _flights.RemoveAt(i);
                    anyLanded = true;
                    cb?.Invoke();
                }
            }
            if (anyLanded && _lastSnapshot != null)
                UpdateColumnsInPlace(_lastSnapshot);
        }

        private static Vector3 EvalQuadBezier(Vector3 a, Vector3 b, Vector3 c, float t)
        {
            float inv = 1f - t;
            return inv * inv * a + 2f * inv * t * b + t * t * c;
        }

        private static void SetRigVisualVisibility(ColumnRig rig, bool visible)
        {
            if (rig == null || rig.Root == null) return;
            if (rig.Root.activeSelf != visible) rig.Root.SetActive(visible);
        }

        private static void SetPotAlpha(ColumnRig rig, float alpha)
        {
            if (rig == null) return;
            float a = Mathf.Clamp01(alpha);
            if (rig.PotSr != null) rig.PotSr.color = new Color(1f, 1f, 1f, a);
            if (rig.RankBadgeSr != null) rig.RankBadgeSr.color = new Color(1f, 1f, 1f, 0.55f * a);
        }

        private static void SetFlowerAlpha(FlowerVisual fv, float alpha)
        {
            if (fv == null) return;
            float a = Mathf.Clamp01(alpha);
            if (fv.MainSr != null) fv.MainSr.color = new Color(1f, 1f, 1f, a);
            if (fv.MysterySr != null) fv.MysterySr.color = new Color(1f, 1f, 1f, a);
            if (fv.IceSr != null) fv.IceSr.color = new Color(0.84f, 0.96f, 1f, 0.88f * a);
            if (fv.HaloSr != null)
            {
                Color hc = fv.HaloSr.color;
                fv.HaloSr.color = new Color(hc.r, hc.g, hc.b, a);
            }
        }

        /// <summary>
        /// Spawns a clean temporary completing-column show matching Godot's CompleteColumnFlowerFx + JuiceComboClearFx:
        /// 1. Holds the old pot, rope, & existing flowers while the final fruit finishes flying in.
        /// 2. Retracts the old rope smoothly & zips all completed flowers upward into the pot with an expanding glow flash.
        /// 3. Bursts the pot with 3-layer SpawnComboClearBurst + launches Quota/Rank flights + Combo_title03 / Combo_confetti5!
        /// </summary>
        private void SpawnCompletingHoldShow(Vector3 colWorldPos, Sprite potSprite, float potScale, int colorIdx,
            int existingCount, float stepPx, float ropeLengthPx, float ropeWidthPx, float startDelay, MoveFxEvent ev, bool wasRankPot)
        {
            var root = new GameObject("CompletingColumnShow");
            root.transform.SetParent(boardRoot, false);
            root.transform.position = colWorldPos;

            Vector3 potLocal = new Vector3(0f, 0.36f, 0f);

            // Smoothly retracting old rope visual so the rope never disappears abruptly during zip-up!
            float ropeHWorld = Mathf.Max(0.8f, ropeLengthPx / _ppu);
            var oldRopeGo = new GameObject("OldRope");
            oldRopeGo.transform.SetParent(root.transform, false);
            var oldRopeSr = oldRopeGo.AddComponent<SpriteRenderer>();
            oldRopeSr.sortingOrder = 30;
            var ropeTex = wasRankPot
                ? GodotThemeCatalog.GetRankRibbonMidTexture()
                : GodotThemeCatalog.GetRopeMidTexture(colorIdx, ActiveTheme);
            if (ropeTex != null)
            {
                oldRopeSr.sprite = Sprite.Create(ropeTex, new Rect(0, 0, ropeTex.width, ropeTex.height), new Vector2(0.5f, 1f), _ppu, 0, SpriteMeshType.FullRect);
                float rw = (ropeWidthPx / _ppu) / Mathf.Max(0.05f, oldRopeSr.sprite.bounds.size.x);
                float rh = ropeHWorld / Mathf.Max(0.05f, oldRopeSr.sprite.bounds.size.y);
                oldRopeGo.transform.localPosition = Vector3.zero;
                oldRopeGo.transform.localScale = new Vector3(rw, rh, 1f);
            }

            var potGo = new GameObject("OldPot");
            potGo.transform.SetParent(root.transform, false);
            potGo.transform.localPosition = potLocal;
            potGo.transform.localScale = Vector3.one * potScale;
            var potSr = potGo.AddComponent<SpriteRenderer>();
            potSr.sortingOrder = 45;
            potSr.sprite = potSprite;

            var flashGo = new GameObject("PotFlashHalo");
            flashGo.transform.SetParent(root.transform, false);
            flashGo.transform.localPosition = potLocal;
            var flashSr = flashGo.AddComponent<SpriteRenderer>();
            flashSr.sortingOrder = 44;
            flashSr.sprite = GodotThemeCatalog.GetGodotSprite("et_glow_601", "et_shine_701");
            Color tint = GodotThemeCatalog.ColorForIndex(colorIdx);
            flashSr.color = new Color(tint.r, tint.g, tint.b, 0f);

            int movedLen = ev.MovedColors != null ? ev.MovedColors.Length : 0;
            int totalFl = Mathf.Max(1, existingCount + movedLen);
            Sprite itemSp = GetBoardItemSprite(colorIdx);
            float itemScale = itemSp != null ? ((_flowerTargetWorld * GetBoardItemScaleMult(colorIdx)) / Mathf.Max(0.2f, itemSp.bounds.size.x)) : 1f;

            var show = new CompletionShowVisual
            {
                Root = root,
                PotTransform = potGo.transform,
                PotSr = potSr,
                FlashHaloSr = flashSr,
                OldRopeTransform = oldRopeGo.transform,
                OldRopeSr = oldRopeSr,
                OldRopeHeightWorld = oldRopeGo.transform.localScale.y,
                PotBaseScale = potScale,
                PotLocalPos = potLocal,
                Elapsed = -startDelay,
                ZipDuration = 0.22f,
                BurstFired = false
            };

            for (int f = 0; f < totalFl; f++)
            {
                var fGo = new GameObject("CompleteFl_" + f);
                fGo.transform.SetParent(root.transform, false);
                float hPx = 95f + f * stepPx;
                Vector3 startPos = new Vector3(0f, -hPx / _ppu, 0f);
                fGo.transform.localPosition = startPos;
                fGo.transform.localScale = Vector3.one * itemScale;
                var fsr = fGo.AddComponent<SpriteRenderer>();
                fsr.sortingOrder = 42 - f;
                fsr.sprite = itemSp;
                // Newly arriving fruits appear right when the flight touches down (Elapsed >= 0)
                if (f >= existingCount) fGo.SetActive(false);

                float dir = (f % 2 == 0) ? -1f : 1f;
                float hRatio = 1f - (float)f / Mathf.Max(1, totalFl - 1);
                Vector3 scatter = new Vector3(dir * _flowerTargetWorld * Mathf.Lerp(0.22f, 0.45f, hRatio), -0.14f, 0f);
                show.Flowers.Add(fGo.transform);
                show.FlowerStarts.Add(startPos);
                show.FlowerScatter.Add(scatter);
                show.FlowerScales.Add(itemScale);
            }

            Vector3 potWorldOrigin = colWorldPos + potLocal;
            show.OnPotBurst = () =>
            {
                Color c = GodotThemeCatalog.ColorForIndex(colorIdx);
                GodotVfxLibrary.SpawnComboClearBurst(boardRoot, potWorldOrigin, c, 84);
                SpawnHarvestQuotaFlight(colorIdx, potWorldOrigin, new Vector3(0f, 4.95f, 0f), (ev.CollectedRankItem || wasRankPot) ? ev.RankItemIcon : null);

                if (ev.CollectedRankItem && ev.RankItemsBurstCount > 0)
                    SpawnRankCollectFlights(potWorldOrigin, ev.RankItemsBurstCount, ev.RankItemIcon);

                AudioService.Instance.PlaySfx("juice_burst_set1");
                HapticService.Instance.Trigger(HapticEvent.CupDone);
                _cameraShake?.Shake(0.08f + Mathf.Min(ev.ComboStreak, 8) * 0.012f, 0.22f);

                if (ev.ComboStreak >= 2)
                {
                    AudioService.Instance.PlayComboSfx(ev.ComboStreak);
                    HapticService.Instance.TriggerCombo(ev.ComboStreak);
                    string comboSkin = GodotComboSkins[Mathf.Clamp(ev.ComboStreak - 2, 0, GodotComboSkins.Length - 1)];
                    SpawnTransientSpine("Combo_title03", new Vector3(0f, 1.65f, 0f), 0.52f, 1.40f, 94, "Animation", false, comboSkin);
                    if (FullJuiceEnabled && ev.ComboStreak >= 3)
                        SpawnTransientSpine("Combo_confetti5", Vector3.zero, 0.50f, 1.45f, 90, null, false);
                }
                else if (!_firstLinkPlayed && FullJuiceEnabled)
                {
                    _firstLinkPlayed = true;
                    SpawnTransientSpine("effect_combo_flower_clear", new Vector3(0f, 1.55f, 0f), 0.44f, 1.35f, 92,
                        "combo_play", false, "fullbloom");
                    AudioService.Instance.PlaySfx("first_link_full_bloom");
                }

                if (ev.LastPotCompleted && FullJuiceEnabled)
                {
                    StartCoroutine(GodotVfxLibrary.PlayColumnStreamSweep(
                        boardRoot, new Vector3(colWorldPos.x, 0.2f, 0f), 1.3f, 6.2f, c, 0.78f, 88));
                    AudioService.Instance.PlaySfx("juice_quota");
                }
            };

            _completionShows.Add(show);
        }

        private void StepCompletionShows(float dt)
        {
            for (int i = _completionShows.Count - 1; i >= 0; i--)
            {
                var sh = _completionShows[i];
                sh.Elapsed += dt;
                if (sh.Elapsed < 0f) continue; // Waiting for final fruit flight to touch down

                // Reveal all flowers in the completed column right on touchdown
                for (int f = 0; f < sh.Flowers.Count; f++)
                {
                    if (sh.Flowers[f] != null && !sh.Flowers[f].gameObject.activeSelf)
                        sh.Flowers[f].gameObject.SetActive(true);
                }

                float t = Mathf.Clamp01(sh.Elapsed / Mathf.Max(0.05f, sh.ZipDuration));
                // Phase A (0..1): Flowers fan out slightly then zip smoothly UP into the pot
                for (int f = 0; f < sh.Flowers.Count; f++)
                {
                    var ft = sh.Flowers[f];
                    if (ft == null) continue;
                    // Bottom flowers start zipping slightly earlier so the whole column collapses like a zipper
                    float stagger = Mathf.Clamp01((sh.Elapsed - f * 0.012f) / Mathf.Max(0.06f, sh.ZipDuration - 0.04f));
                    float u = stagger * stagger; // accelerating suck into pot
                    Vector3 ctrl = sh.FlowerStarts[f] + sh.FlowerScatter[f];
                    ft.localPosition = EvalQuadBezier(sh.FlowerStarts[f], ctrl, sh.PotLocalPos, u);
                    float sc = sh.FlowerScales[f] * Mathf.Lerp(1.08f, 0.32f, u);
                    ft.localScale = Vector3.one * sc;
                    if (stagger >= 0.98f) ft.gameObject.SetActive(false);
                }

                // Retract old rope smoothly upward into pot while flowers zip up
                if (sh.OldRopeTransform != null)
                {
                    float ropeRetract = 1f - t * t;
                    var ls = sh.OldRopeTransform.localScale;
                    sh.OldRopeTransform.localScale = new Vector3(ls.x, Mathf.Max(0.001f, sh.OldRopeHeightWorld * ropeRetract), 1f);
                    if (sh.OldRopeSr != null)
                        sh.OldRopeSr.color = new Color(1f, 1f, 1f, 1f - t);
                }

                // Swell pot & brighten flash halo as flowers pour in
                if (sh.PotTransform != null)
                {
                    float swell = 1f + 0.24f * Mathf.Sin(t * Mathf.PI);
                    sh.PotTransform.localScale = Vector3.one * (sh.PotBaseScale * swell);
                }
                if (sh.FlashHaloSr != null)
                {
                    float haloScale = Mathf.Lerp(0.6f, 2.1f, t);
                    sh.FlashHaloSr.transform.localScale = Vector3.one * haloScale;
                    Color c = sh.FlashHaloSr.color;
                    sh.FlashHaloSr.color = new Color(c.r, c.g, c.b, Mathf.Sin(t * Mathf.PI) * 0.85f);
                }

                if (t >= 1f && !sh.BurstFired)
                {
                    sh.BurstFired = true;
                    sh.OnPotBurst?.Invoke();
                    if (sh.Root != null) Destroy(sh.Root);
                    _completionShows.RemoveAt(i);
                }
            }
        }

        private void StepRankFlights(float dt)
        {
            for (int i = _rankFlights.Count - 1; i >= 0; i--)
            {
                var rf = _rankFlights[i];
                rf.Elapsed += dt;
                if (rf.Elapsed < rf.Delay) continue;

                float u = Mathf.Clamp01((rf.Elapsed - rf.Delay) / Mathf.Max(0.05f, rf.Duration));
                if (rf.MainHead != null)
                {
                    if (!rf.MainHead.gameObject.activeSelf) rf.MainHead.gameObject.SetActive(true);
                    rf.MainHead.position = EvalQuadBezier(rf.FromWorld, rf.CtrlWorld, rf.ToWorld, u * u);
                    rf.MainHead.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(u * Mathf.PI * 2f) * 14f);
                }
                for (int k = 0; k < rf.TrailDots.Length; k++)
                {
                    var d = rf.TrailDots[k];
                    if (d == null) continue;
                    float p = Mathf.Max(0f, u - 0.032f * (k + 1));
                    bool show = p > 0.005f;
                    if (d.gameObject.activeSelf != show) d.gameObject.SetActive(show);
                    if (show)
                        d.position = EvalQuadBezier(rf.FromWorld, rf.CtrlWorld, rf.ToWorld, p * p);
                }

                if (u >= 1f)
                {
                    AudioService.Instance.PlaySfx("rank_collect");
                    HapticService.Instance.Trigger(HapticEvent.CoinFly);
                    GodotVfxLibrary.SpawnComboClearBurst(boardRoot, rf.ToWorld, new Color(1f, 0.72f, 0.86f, 1f), 105);
                    OnRankCollectArrived?.Invoke(1);
                    if (rf.Root != null) Destroy(rf.Root);
                    _rankFlights.RemoveAt(i);
                }
            }
        }

        private void StepSunlight(float dt)
        {
            if (_sunlightClock < 0f || _sunlightMat == null) return;
            _sunlightClock += dt;
            _sunlightMat.SetFloat("_Clock", _sunlightClock);
            // Godot sunlight_fx.gd smoothstep envelope: fade-in 0.35s, hold until 2.52s, fade-out until 3.40s
            float fadeIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_sunlightClock / 0.35f));
            float fadeOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_sunlightClock - 2.52f) / 0.88f));
            _sunlightMat.SetFloat("_Envelope", fadeIn * fadeOut);
            float meltP = Mathf.Clamp01((_sunlightClock - 0.35f) / 2.0f);
            foreach (var rig in _rigs)
            {
                if (rig.PotMeltMat != null)
                    rig.PotMeltMat.SetFloat("_MeltProgress", meltP);
            }
            if (_sunlightClock >= 3.45f)
            {
                _sunlightClock = -1f;
                if (_sunlightQuad != null) _sunlightQuad.SetActive(false);
            }
        }

        private void HandlePointerInput()
        {
            if (_lastSnapshot == null || _lastSnapshot.IsWon || _introMotion != null || boardCamera == null)
                return;
            // Ignore clicks over uGUI buttons/HUD
            if (!_isDragging && _dragSourceSlot < 0 &&
                UnityEngine.EventSystems.EventSystem.current != null &&
                UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
                return;

            if (Input.GetMouseButtonDown(0))
            {
                Vector3 worldPt = boardCamera.ScreenToWorldPoint(Input.mousePosition);
                worldPt.z = 0f;
                int hitColIdx = FindColumnAtWorld(worldPt, out int hitCut);
                if (hitColIdx >= 0 && hitColIdx < _lastSnapshot.Columns.Count)
                {
                    var col = _lastSnapshot.Columns[hitColIdx];
                    if (col.IsLocked)
                    {
                        AudioService.Instance.PlaySfx("frozen_drag_blocked");
                        HapticService.Instance.Trigger(HapticEvent.MoveRejected);
                        return;
                    }

                    // If another column was already tap-selected, attempt move into this column!
                    if (_selectedSlot >= 0 && _selectedSlot != col.SlotId)
                    {
                        int src = _selectedSlot;
                        int cut = _selectedCut;
                        _selectedSlot = -1;
                        _selectedCut = -1;
                        OnSelectChanged?.Invoke(-1, -1);
                        OnMoveRequested?.Invoke(src, cut, col.SlotId);
                        return;
                    }

                    if (col.Flowers.Length > 0 && hitCut >= 0)
                    {
                        // True Sort Streak rule (matches VerifiedBoard.cs & GameScreen.Verified.cs):
                        // Grab ANY flower at index hitCut to lift the ENTIRE hanging tail segment hitCut .. Count-1,
                        // provided no flower in hitCut .. Count-1 is frozen in Ice!
                        if (CutContainsIce(col, hitCut))
                        {
                            AudioService.Instance.PlaySfx("frozen_drag_blocked");
                            HapticService.Instance.Trigger(HapticEvent.MoveRejected);
                            return;
                        }

                        _dragSourceSlot = col.SlotId;
                        _dragCutIndex = hitCut;
                        _dragStartWorld = worldPt;
                        _isDragging = false;

                        if (_rigBySlot.TryGetValue(col.SlotId, out var rig) && hitCut < rig.Flowers.Count)
                            _dragGrabOffset = rig.Flowers[hitCut].Root.transform.position - worldPt;
                        else
                            _dragGrabOffset = Vector3.zero;

                        AudioService.Instance.PlaySfx("juice_pick");
                        HapticService.Instance.Trigger(HapticEvent.PickUp);
                    }
                    else if (_selectedSlot >= 0)
                    {
                        _selectedSlot = -1;
                        _selectedCut = -1;
                        OnSelectChanged?.Invoke(-1, -1);
                        UpdateColumnsInPlace(_lastSnapshot);
                    }
                }
                else if (_selectedSlot >= 0)
                {
                    _selectedSlot = -1;
                    _selectedCut = -1;
                    OnSelectChanged?.Invoke(-1, -1);
                    UpdateColumnsInPlace(_lastSnapshot);
                }
            }
            else if (Input.GetMouseButton(0) && _dragSourceSlot >= 0)
            {
                Vector3 worldPt = boardCamera.ScreenToWorldPoint(Input.mousePosition);
                worldPt.z = 0f;
                if (!_isDragging && Vector3.Distance(worldPt, _dragStartWorld) > 0.14f)
                {
                    _isDragging = true;
                    BuildDragGhost(_dragSourceSlot, _dragCutIndex, worldPt + _dragGrabOffset + new Vector3(0f, 0.24f, 0f));
                    UpdateColumnsInPlace(_lastSnapshot);
                }
                if (_isDragging)
                {
                    if (_dragGhostRoot != null)
                        _dragGhostRoot.transform.position = worldPt + _dragGrabOffset + new Vector3(0f, 0.24f, 0f);
                    if (_rigBySlot.TryGetValue(_dragSourceSlot, out var srcRig))
                    {
                        float pullPx = Mathf.Clamp((worldPt.x - srcRig.Root.transform.position.x) * _ppu * 0.48f, -26f, 26f);
                        srcRig.RopeView.Feedback.SetPull(95f + _dragCutIndex * srcRig.SlotStepPx, pullPx, 0.30f);
                    }

                    int prevTarget = _dragTargetPreview;
                    bool prevLegal = _dragTargetLegal;
                    _dragTargetPreview = FindBestDropSlot(worldPt, _dragSourceSlot, _dragCutIndex, out _dragTargetLegal);
                    if (_dragTargetPreview != prevTarget || _dragTargetLegal != prevLegal)
                        UpdateColumnsInPlace(_lastSnapshot);
                }
            }
            else if (Input.GetMouseButtonUp(0) && _dragSourceSlot >= 0)
            {
                int src = _dragSourceSlot;
                int cut = _dragCutIndex;
                bool wasDragging = _isDragging;
                int target = _dragTargetPreview;
                Vector3 releaseGhostPos = _dragGhostRoot != null ? _dragGhostRoot.transform.position : _dragStartWorld;
                CancelDrag();

                if (wasDragging)
                {
                    if (target >= 0 && target != src)
                    {
                        _hasDragReleasePos = true;
                        _lastDragReleaseWorld = releaseGhostPos;
                        _selectedSlot = -1;
                        _selectedCut = -1;
                        OnSelectChanged?.Invoke(-1, -1);
                        OnMoveRequested?.Invoke(src, cut, target);
                        _hasDragReleasePos = false;
                    }
                    else
                    {
                        if (_rigBySlot.TryGetValue(src, out var r))
                        {
                            r.RopeView.Feedback.ReleasePull();
                            var srcCol = FindColumnSnapshot(_lastSnapshot, src);
                            if (srcCol != null && cut >= 0 && cut < srcCol.Flowers.Length)
                            {
                                int len = srcCol.Flowers.Length - cut;
                                var segColors = new int[len];
                                var segCov = new bool[len];
                                for (int k = 0; k < len; k++)
                                {
                                    segColors[k] = srcCol.Flowers[cut + k];
                                    segCov[k] = cut + k < srcCol.Covered.Length && srcCol.Covered[cut + k];
                                }
                                Vector3 homeSlot = r.Root.transform.position + new Vector3(0f, -(95f + cut * r.SlotStepPx) / _ppu, 0f);
                                SpawnFlightVisual(segColors, segCov, releaseGhostPos, homeSlot, 0.12f, 0.08f, 1.10f, 1.0f, false,
                                    src, cut, len, () => TriggerLandingBounce(r, cut, len));
                            }
                        }
                        if (_lastSnapshot != null) UpdateColumnsInPlace(_lastSnapshot);
                    }
                }
                else
                {
                    // Toggle tap selection (or re-cut on same column!)
                    if (_selectedSlot == src && _selectedCut == cut)
                    {
                        _selectedSlot = -1;
                        _selectedCut = -1;
                    }
                    else
                    {
                        _selectedSlot = src;
                        _selectedCut = cut;
                    }
                    OnSelectChanged?.Invoke(_selectedSlot, _selectedCut);
                    if (_lastSnapshot != null) UpdateColumnsInPlace(_lastSnapshot);
                }
            }
        }

        private int FindColumnAtWorld(Vector3 worldPt, out int flowerIndex)
        {
            flowerIndex = -1;
            if (_rigs.Count == 0 || _lastSnapshot == null) return -1;
            float bestDist = (_colPitchPx / _ppu) * 0.65f;
            int bestIdx = -1;
            for (int i = 0; i < _rigs.Count; i++)
            {
                float dx = Mathf.Abs(worldPt.x - _rigs[i].Root.transform.position.x);
                if (dx < bestDist && worldPt.y <= _ropeTopWorldY + 1.05f && worldPt.y >= _ropeTopWorldY - 7.1f)
                {
                    bestDist = dx;
                    bestIdx = i;
                }
            }
            if (bestIdx >= 0 && bestIdx < _lastSnapshot.Columns.Count)
            {
                var col = _lastSnapshot.Columns[bestIdx];
                var rig = _rigs[bestIdx];
                if (col.Flowers.Length > 0)
                {
                    float bestDy = (rig.SlotStepPx / _ppu) * 0.72f;
                    int bestF = -1;
                    for (int f = 0; f < col.Flowers.Length && f < rig.Flowers.Count; f++)
                    {
                        float fy = rig.Flowers[f].Root.transform.position.y;
                        float dy = Mathf.Abs(worldPt.y - fy);
                        if (dy < bestDy)
                        {
                            bestDy = dy;
                            bestF = f;
                        }
                    }
                    // Clicking below the bottom flower defaults to picking the bottom flower
                    if (bestF < 0 && col.Flowers.Length > 0)
                    {
                        float bottomY = rig.Flowers[col.Flowers.Length - 1].Root.transform.position.y;
                        if (worldPt.y <= bottomY + 0.2f)
                            bestF = col.Flowers.Length - 1;
                    }
                    flowerIndex = bestF;
                }
            }
            return bestIdx;
        }

        /// <summary>
        /// Mirrors GameScreen.Verified.FindBestDropColumn: prefers the nearest legal destination column
        /// within 0.78 * columnPitch so dragging feels snappy and forgiving.
        /// </summary>
        private int FindBestDropSlot(Vector3 worldPt, int sourceSlot, int cutIndex, out bool isLegalTarget)
        {
            isLegalTarget = false;
            if (_rigs.Count == 0 || _lastSnapshot == null) return -1;
            if (worldPt.y > _ropeTopWorldY + 1.35f || worldPt.y < _ropeTopWorldY - 7.4f) return -1;

            float colWidth = _colPitchPx / _ppu;
            float maxSnapDist = colWidth * 0.85f;
            float legalSnapDist = colWidth * 0.76f;

            ColumnSnapshot srcCol = FindColumnSnapshot(_lastSnapshot, sourceSlot);

            int nearestSlot = -1;
            float nearestDist = float.MaxValue;
            int bestLegalSlot = -1;
            float bestLegalDist = float.MaxValue;

            for (int i = 0; i < _rigs.Count && i < _lastSnapshot.Columns.Count; i++)
            {
                var col = _lastSnapshot.Columns[i];
                float dist = Mathf.Abs(worldPt.x - _rigs[i].Root.transform.position.x);
                if (dist > maxSnapDist) continue;

                if (dist < nearestDist)
                {
                    nearestDist = dist;
                    nearestSlot = col.SlotId;
                }

                if (srcCol != null && col.SlotId != sourceSlot && dist <= legalSnapDist && CanDropSegment(srcCol, cutIndex, col))
                {
                    if (dist < bestLegalDist)
                    {
                        bestLegalDist = dist;
                        bestLegalSlot = col.SlotId;
                    }
                }
            }

            if (nearestSlot == sourceSlot && nearestDist <= colWidth * 0.34f)
                return sourceSlot;

            if (bestLegalSlot >= 0)
            {
                isLegalTarget = true;
                return bestLegalSlot;
            }
            return nearestSlot;
        }

        private static bool CutContainsIce(ColumnSnapshot col, int cutIndex)
        {
            if (col == null || col.Ice == null) return false;
            for (int i = Mathf.Max(0, cutIndex); i < col.Ice.Length && i < col.Flowers.Length; i++)
                if (col.Ice[i]) return true;
            return false;
        }

        private static bool CanDropSegment(ColumnSnapshot src, int cutIndex, ColumnSnapshot dst)
        {
            if (src == null || dst == null || src.SlotId == dst.SlotId) return false;
            if (src.IsLocked || dst.IsLocked) return false;
            if (cutIndex < 0 || cutIndex >= src.Flowers.Length) return false;
            if (CutContainsIce(src, cutIndex)) return false;

            int size = src.Flowers.Length - cutIndex;
            int freeSlots = dst.Capacity - dst.Flowers.Length;
            if (size <= 0 || size > freeSlots) return false;

            if (dst.Flowers.Length == 0)
                return true;

            bool srcTopCovered = cutIndex < src.Covered.Length && src.Covered[cutIndex];
            int dstTailIdx = dst.Flowers.Length - 1;
            bool dstTailCovered = dstTailIdx < dst.Covered.Length && dst.Covered[dstTailIdx];
            if (srcTopCovered || dstTailCovered)
                return false;

            return src.Flowers[cutIndex] == dst.Flowers[dstTailIdx];
        }

        private static ColumnSnapshot FindColumnSnapshot(BoardViewSnapshot snap, int slotId)
        {
            if (snap == null) return null;
            for (int i = 0; i < snap.Columns.Count; i++)
                if (snap.Columns[i].SlotId == slotId)
                    return snap.Columns[i];
            return null;
        }

        private void BuildDragGhost(int slotId, int cutIndex, Vector3 worldPt)
        {
            if (_dragGhostRoot != null) Destroy(_dragGhostRoot);
            var col = FindColumnSnapshot(_lastSnapshot, slotId);
            if (col == null || cutIndex < 0 || cutIndex >= col.Flowers.Length) return;

            _dragGhostRoot = new GameObject("DragGhost");
            _dragGhostRoot.transform.SetParent(boardRoot, false);
            _dragGhostRoot.transform.position = worldPt;

            float stepWorld = _slotStepPx / _ppu;
            for (int i = cutIndex; i < col.Flowers.Length; i++)
            {
                bool covered = i < col.Covered.Length && col.Covered[i];
                var fg = new GameObject("Ghost_" + i);
                fg.transform.SetParent(_dragGhostRoot.transform, false);
                fg.transform.localPosition = new Vector3(0f, -(i - cutIndex) * stepWorld, 0f);

                var sr = fg.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 95 - (i - cutIndex);
                Sprite sp = covered
                    ? GodotThemeCatalog.GetMysterySprite(ActiveTheme)
                    : GetBoardItemSprite(col.Flowers[i]);
                sr.sprite = sp;
                if (sp != null)
                {
                    float mult = covered ? 1f : GetBoardItemScaleMult(col.Flowers[i]);
                    fg.transform.localScale = Vector3.one * ((_flowerTargetWorld * mult * 1.10f) / Mathf.Max(0.2f, sp.bounds.size.x));
                }

                // Subtle warm shadow behind lifted flower
                var shGo = new GameObject("Shadow");
                shGo.transform.SetParent(fg.transform, false);
                shGo.transform.localPosition = new Vector3(0.06f, -0.09f, 0f);
                shGo.transform.localScale = Vector3.one * 1.04f;
                var shSr = shGo.AddComponent<SpriteRenderer>();
                shSr.sortingOrder = sr.sortingOrder - 1;
                shSr.sprite = sp;
                shSr.color = new Color(0.08f, 0.06f, 0.04f, 0.28f);
            }
        }

        private void CancelDrag()
        {
            _dragSourceSlot = -1;
            _dragCutIndex = -1;
            _dragTargetPreview = -1;
            _dragTargetLegal = false;
            _isDragging = false;
            if (_dragGhostRoot != null)
            {
                Destroy(_dragGhostRoot);
                _dragGhostRoot = null;
            }
        }

        private void ClearRigs()
        {
            for (int i = _completionShows.Count - 1; i >= 0; i--)
                if (_completionShows[i].Root != null) Destroy(_completionShows[i].Root);
            _completionShows.Clear();

            for (int i = _flights.Count - 1; i >= 0; i--)
                if (_flights[i].Root != null) Destroy(_flights[i].Root);
            _flights.Clear();

            foreach (var r in _rigs)
            {
                if (r.PotMeltMat != null) Destroy(r.PotMeltMat);
                if (r.Root != null)
                {
                    r.Root.SetActive(false);
                    Destroy(r.Root);
                }
            }
            _rigs.Clear();
            _rigBySlot.Clear();
        }
    }
}
