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
    /// - Solid pastel backdrop and wooden hanging shelf behind pots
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
            public SpriteRenderer Shadow;
            public SpriteRenderer HaloSr;
            public SpriteRenderer IceSr;
            public SpriteRenderer MysterySr;
            public int ColorIndex = -1;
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
            public SpriteRenderer DropTick;
            public Transform PotTransform;
            public SpriteRenderer PotSr;
            public SpriteRenderer PotShadow;
            public float PotFootHeight;
            public SpriteRenderer PotIceSr;
            public Material PotMeltMat;
            public GameObject WoodLockRoot;
            public GodotWoodDoorLock WoodDoorLock;
            public bool WasLocked;
            public int LastLockRemaining = -1;
            public int LastLockTargetColor = -99;
            public BoardVisualTheme LastLockTheme = (BoardVisualTheme)(-1);
            public bool LastIsSunPot;
            public bool Thawing;
            public GameObject RankBadgeRoot;
            public SpriteRenderer RankBadgeSr;
            public readonly List<FlowerVisual> Flowers = new List<FlowerVisual>();
            public Vector3 BaseLocalPos;
            public float RopeLengthPx;
            public float BreezeScale = 1f;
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
            public bool IsParrotNest;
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
            public SpriteRenderer[] UndoLights;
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
            public Action OnArrived;
        }

        private sealed class CompletionShowVisual
        {
            public GameObject Root;
            public Transform PotTransform;
            public SpriteRenderer PotSr;
            public SpriteRenderer FlashHaloSr;
            public Transform OldRopeTransform;
            public int NextPulse;
            public Color Tint;
            public readonly List<Transform> Flowers = new List<Transform>();
            public readonly List<Vector3> FlowerStarts = new List<Vector3>();
            public readonly List<Vector3> FlowerScatter = new List<Vector3>();
            public readonly List<float> FlowerScales = new List<float>();
            public float PotBaseScale;
            public Vector3 PotLocalPos;
            public float Elapsed;
            public bool BurstFired;
            public Action OnPotBurst;
        }

        public event Action<int, int, int> OnMoveRequested;
        public event Action<int, int> OnSelectChanged;
        public event Action<int> OnRankCollectArrived;
        public event Action<BoardViewSnapshot> OnQuotaHarvestArrived;
        // Reserve slots during the rope clear as well as the flight to the shelf.
        private readonly SortedSet<int> _pendingQuotaSlots = new SortedSet<int>();
        public int QuotaDisplayLimit => _pendingQuotaSlots.Count == 0 ? int.MaxValue : _pendingQuotaSlots.Min;
        private const float ClearDuration = 0.81f;
        public bool IsHarvesting => _completionShows.Count > 0 || _flights.Exists(f => f.ShrinkAtEnd);
        private const double FinalBasketHoldSeconds = 1.0;
        private double _finalBasketHoldUntil;
        public bool WaitingForFinish => IsHarvesting || Time.unscaledTimeAsDouble < _finalBasketHoldUntil;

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
        public BoardVisualTheme ActiveTheme { get; set; } = BoardVisualTheme.FruitSwipeArt;
        public bool FullJuiceEnabled { get; set; } = true;
        public Func<Vector3> GetRankCollectTargetWorld;
        public Func<int, Vector3> GetQuotaSlotTargetWorld;
        public Canvas HudCanvas { get; set; }

        private MicroCameraShake _cameraShake;
        private readonly List<ColumnRig> _rigs = new List<ColumnRig>();
        private readonly Dictionary<int, ColumnRig> _rigBySlot = new Dictionary<int, ColumnRig>();
        private readonly List<FlightVisual> _flights = new List<FlightVisual>();
        private readonly List<RankCollectFlight> _rankFlights = new List<RankCollectFlight>();
        private readonly List<CompletionShowVisual> _completionShows = new List<CompletionShowVisual>();
        private readonly List<GameObject> _transientVfx = new List<GameObject>();

        // Board backdrop & hanging wooden shelf
        private static readonly Color32[] BoardColors =
        {
            new Color32(211, 241, 255, 255), // Sky
            new Color32(217, 248, 233, 255), // Mint
            new Color32(255, 232, 220, 255)  // Peach
        };
        private readonly System.Random _backdropRandom = new System.Random();
        private int _boardColorIndex;
        private SpriteRenderer _shelfSr;
        private const float ShelfTargetH = 1.38f;
        internal const float MaxBasketWidthPulse = 1.015f;
        // The beam center is at row 42.5 of board.png. Seat the base on its top lip.
        private const float ShelfSeatY = ShelfTargetH * (42.5f - 21f) / 243f;
        private float _potTargetWorld = 0.94f;
        private const float FirstItemPx = 82f;
        private float _lastCameraAspect = -1f;
        private Rect _lastSafeArea;

        private BoardViewSnapshot _lastSnapshot;
        private BoardVisualTheme _appliedTheme = (BoardVisualTheme)(-1);
        private GodotIntroMotion _introMotion;
        private int _lastBoardLevelId = -1;
        private int _introStyleCounter;
        private float _ppu = 100f;
        private float _colPitchPx = 148f;
        private float _slotStepPx = 88f;
        private float _selectionLiftWorld;
        private float _flowerTargetWorld = 0.86f;
        private float _ropeTopWorldY = 1.95f;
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
        private readonly Dictionary<Sprite, Material> _itemRims = new Dictionary<Sprite, Material>();
        // Dark shades in the same order as GodotThemeCatalog.FruitSwipeFruitPaths.
        private static readonly Color32[] FruitRimColors =
        {
            new Color32(6, 61, 174, 255), new Color32(187, 101, 2, 255),
            new Color32(10, 128, 27, 255), new Color32(191, 48, 99, 255),
            new Color32(107, 14, 155, 255), new Color32(202, 73, 3, 255),
            new Color32(0, 133, 156, 255), new Color32(163, 5, 41, 255),
            new Color32(146, 63, 182, 255), new Color32(174, 102, 40, 255)
        };
        private Material _sharedHaloMat;

        // 1:1 Godot Hint Visual Overlay (source spotlight + destination green capsule + checkmark + curved dot arc + animated hand & ghost fruit!)
        private GameObject _hintOverlayRoot;
        private SpriteRenderer _hintDestCapsuleSr;
        private SpriteRenderer _hintDestRingSr;
        private SpriteRenderer _hintDestTickSr;
        private SpriteRenderer _hintSrcRingSr;
        private SpriteRenderer _hintTapRippleSr;
        private SpriteRenderer _hintGhostFruitSr;
        private SpriteRenderer _hintHandSr;
        private readonly List<SpriteRenderer> _hintArcDots = new List<SpriteRenderer>();
        private float _hintAnimClock;
        private int _lastHintKey = -1;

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
                boardCamera.backgroundColor = BoardColors[_boardColorIndex];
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
            if (_shelfSr != null)
            {
                var shelfSp = GodotThemeCatalog.GetBoardShelfSprite(ActiveTheme);
                _shelfSr.sprite = shelfSp;
                _shelfSr.enabled = shelfSp != null;
                if (shelfSp != null)
                {
                    float camH = boardCamera != null ? boardCamera.orthographicSize * 2f : 12.8f;
                    float aspect = boardCamera != null && boardCamera.aspect > 0.25f ? boardCamera.aspect : ((float)Screen.width / Mathf.Max(1f, Screen.height));
                    float camW = camH * aspect;
                    float pitchWorld = _colPitchPx / Mathf.Max(1f, _ppu);
                    float targetW = Mathf.Min(camW * 1.058f, Mathf.Max(5.2f, _boardSpanWidthWorld + pitchWorld * 0.95f));
                    float targetH = ShelfTargetH;
                    var b = shelfSp.bounds.size;
                    // Align board.png's opaque horizontal beam center (+0.3251 * targetH) directly to _ropeTopWorldY
                    _shelfSr.transform.localPosition = new Vector3(0f, _ropeTopWorldY - 0.3251f * targetH, 0.1f);
                    _shelfSr.transform.localScale = new Vector3(
                        targetW / Mathf.Max(0.1f, b.x),
                        targetH / Mathf.Max(0.1f, b.y),
                        1f);
                }
            }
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
            if (forceIntro || snap.LevelId != _lastBoardLevelId)
            {
                _boardColorIndex = _backdropRandom.Next(BoardColors.Length);
                if (boardCamera != null) boardCamera.backgroundColor = BoardColors[_boardColorIndex];
            }
            // An empty won board may still be showing the final basket flight.
            bool isActualNewLevel = forceIntro || snap.LevelId != _lastBoardLevelId || (_rigs.Count == 0 && !snap.IsWon);
            if (isActualNewLevel || !snap.IsWon) _finalBasketHoldUntil = 0;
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

        private void ComputeResponsiveBoardMetrics(
            int count,
            int maxCap,
            out float pitchWorld,
            out float startX,
            out float ropeLengthPx,
            out float potTargetWorld)
        {
            float camH = boardCamera != null ? boardCamera.orthographicSize * 2f : 12.8f;
            float aspect = boardCamera != null && boardCamera.aspect > 0.25f
                ? boardCamera.aspect
                : ((float)Screen.width / Mathf.Max(1f, Screen.height));
            float camW = camH * aspect;

            UiViewportMetrics.GetSafeInsets(null, out float canvasW, out float canvasH,
                out float topSafe, out _, out float leftSafe, out float rightSafe);
            _lastCameraAspect = aspect;
            _lastSafeArea = Screen.safeArea;

            float safeWorldW = camW * Mathf.Max(0.75f, (canvasW - leftSafe - rightSafe) / Mathf.Max(1f, canvasW));
            // Reserve ~3.5% margin on each side; cap pitchWorld at 1.22 so 4-column levels (Level 1) keep balanced proportions matching 5-6 column levels!
            float maxBoardWidthWorld = Mathf.Min(6.35f, safeWorldW * 0.93f);
            pitchWorld = Mathf.Min(1.22f, maxBoardWidthWorld / Mathf.Max(count, 1));
            _colPitchPx = pitchWorld * _ppu;
            _boardSpanWidthWorld = count * pitchWorld;
            startX = -((count - 1) * 0.5f) * pitchWorld;

            // The painted rim spans 96–97% of the fruit sprite. Its padding is the gap.
            potTargetWorld = pitchWorld;
            _potTargetWorld = potTargetWorld;

            // The rope origin is the beam center. Rest the basket base on its upper edge.
            float potH = potTargetWorld * (220f / 190f);
            float topHudPx = ModernHudView.HeaderInset(topSafe, canvasH) + ModernHudView.ShelfBottom + 23f;
            float botHudPx = ModernHudView.DockPad(canvasH) + 216f;
            // The no-moves notice overlays the board without changing its play area.
            float topPlayWorldY = (camH * 0.5f) - (topHudPx / Mathf.Max(1f, canvasH)) * camH;
            float botPlayWorldY = -(camH * 0.5f) + (botHudPx / Mathf.Max(1f, canvasH)) * camH;

            _ropeTopWorldY = topPlayWorldY - ShelfSeatY - potH;
            float checkClearance = Mathf.Lerp(0.70f, 1.30f, Mathf.InverseLerp(1920f, 2400f, canvasH));
            float firstItem = FirstItemPx / _ppu;
            float tail = ActiveTheme == BoardVisualTheme.FruitSwipeArt ? 0.65f : 0.72f;
            float steps = maxCap - 1 + tail;
            float available = _ropeTopWorldY - botPlayWorldY - checkClearance;
            float originalStep = Mathf.Clamp((available - firstItem) / Mathf.Max(steps, 1f), 0.25f, 0.95f);
            ropeLengthPx = (firstItem + steps * originalStep) * _ppu;
            float slack = available - ropeLengthPx / _ppu;
            _ropeTopWorldY -= Mathf.Max(0f, slack) * 0.5f;
            _flowerTargetWorld = Mathf.Min(0.90f, Mathf.Min(pitchWorld * 0.90f, originalStep * 0.94f));

            // Fruit art occupies about 92% of its square, including the rim. Halve the
            // visible gap, keeping one shared pitch for placement, dragging and hit testing.
            float itemHeight = _flowerTargetWorld * (ActiveTheme == BoardVisualTheme.FruitSwipeArt ? 0.92f : 1f);
            float gap = (originalStep - itemHeight) * 0.5f;
            _slotStepPx = (itemHeight + gap) * _ppu;
            _selectionLiftWorld = Mathf.Min(0.12f, gap * 0.6f);
        }

        private void ReconcileColumnsInPlace(BoardViewSnapshot snap)
        {
            CancelDrag();
            int count = Mathf.Max(1, snap.Columns.Count);
            int maxCap = 4;
            foreach (var col in snap.Columns)
                if (col.Capacity > maxCap) maxCap = col.Capacity;

            ComputeResponsiveBoardMetrics(count, maxCap, out float pitchWorld, out float startX,
                out float ropeLengthPx, out float potTargetWorld);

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
                    existing.SlotStepPx = _slotStepPx;
                    FitPotToShelf(existing, potTargetWorld);
                    nextRigs.Add(existing);
                    keptSlots.Add(colSnap.SlotId);
                }
                else
                {
                    var created = CreateColumnRig(colSnap, targetPos, ropeLengthPx, _slotStepPx, potTargetWorld, _flowerTargetWorld);
                    if (FullJuiceEnabled)
                    {
                        var depths = new float[colSnap.Flowers.Length];
                        for (int f = 0; f < depths.Length; f++) depths[f] = FirstItemPx + f * created.SlotStepPx;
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
            int maxCap = 4;
            foreach (var col in snap.Columns)
                if (col.Capacity > maxCap) maxCap = col.Capacity;

            ComputeResponsiveBoardMetrics(count, maxCap, out float pitchWorld, out float startX,
                out float ropeLengthPx, out float potTargetWorld);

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
                        depths[f] = FirstItemPx + f * _slotStepPx;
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

                if (FullJuiceEnabled && !snap.ShowTutorialIntro)
                {
                    if (snap.Difficulty >= 1)
                        StartCoroutine(PlayDifficultyBannerRoutine(snap.Difficulty, snap.LevelId));
                    else
                        GodotVfxLibrary.SpawnStartPetals(boardRoot, new Vector3(-2.6f, 4.2f, 0f), 6.8f, 34, 85);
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

            float ropeW = Mathf.Clamp(flowerTargetWorld * _ppu * 0.105f, 6f, 10f);

            var rig = new ColumnRig
            {
                SlotId = col.SlotId,
                Root = colGo,
                BaseLocalPos = baseLocalPos,
                RopeLengthPx = ropeLengthPx,
                SlotStepPx = slotStepPx,
                RopeWidthPx = ropeW
            };

            // The rank target uses its own rope color.
            bool isRankPot = !col.IsSunPot && IsRankItem(col.TargetColor);

            var ropeGo = new GameObject("Rope");
            ropeGo.transform.SetParent(colGo.transform, false);
            rig.RopeView = ropeGo.AddComponent<GodotRopeMeshView>();
            rig.RopeView.Feedback.Settings.SetEnhancedResponseEnabled(FullJuiceEnabled);
            rig.RopeView.Feedback.Settings.InteractionAmplitude = RopeSpringSystem.ItemMotionScale;

            // 1b. Rope Top Cap (hook knot below pot)
            var topCapGo = new GameObject("RopeTopCap");
            topCapGo.transform.SetParent(colGo.transform, false);
            topCapGo.transform.localPosition = Vector3.zero;
            rig.RopeTopSr = topCapGo.AddComponent<SpriteRenderer>();
            rig.RopeTopSr.sortingOrder = 17;

            // 1c. Rope Bottom Cap (tassel / knot that sways with the bottom bone)
            var botCapGo = new GameObject("RopeBottomCap");
            botCapGo.transform.SetParent(colGo.transform, false);
            botCapGo.transform.localPosition = new Vector3(0f, -ropeLengthPx / _ppu, 0f);
            rig.RopeBottomTransform = botCapGo.transform;
            rig.RopeBottomSr = botCapGo.AddComponent<SpriteRenderer>();
            rig.RopeBottomSr.sortingOrder = 16;

            rig.DropHintSr = CreateDestinationMarker(colGo.transform, "DropLane",
                "col_capsule_green", 13);
            RoundLaneEnds(rig.DropHintSr);
            rig.DropTick = CreateDestinationMarker(colGo.transform, "DropCheck", "mark_tick", 18);

            // 2. Flower pot, fruit basket or rank target
            rig.PotShadow = new GameObject("BasketContactShadow").AddComponent<SpriteRenderer>();
            rig.PotShadow.transform.SetParent(colGo.transform, false);
            rig.PotShadow.sprite = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/FruitRank/shadow");
            rig.PotShadow.sortingOrder = 11;
            rig.PotShadow.color = Color.clear;
            var potGo = new GameObject("Pot");
            potGo.transform.SetParent(colGo.transform, false);
            rig.PotTransform = potGo.transform;
            rig.PotSr = potGo.AddComponent<SpriteRenderer>();
            rig.PotSr.sortingOrder = 32;

            // 3. Frozen Pot Ice Layer (SunlightIceMelt shader)
            var potIceGo = new GameObject("PotIce");
            potIceGo.transform.SetParent(potGo.transform, false);
            potIceGo.transform.localPosition = Vector3.zero;
            rig.PotIceSr = potIceGo.AddComponent<SpriteRenderer>();
            rig.PotIceSr.sortingOrder = 35;
            rig.PotIceSr.sprite = GodotThemeCatalog.GetPotIceSprite();
            var reg = PolishMaterialRegistry.Instance;
            var meltSh = reg != null ? reg.GetShader("SortStreak/SunlightIceMelt") : Shader.Find("SortStreak/SunlightIceMelt");
            if (meltSh != null)
            {
                rig.PotMeltMat = new Material(meltSh);
                rig.PotIceSr.sharedMaterial = rig.PotMeltMat;
            }
            potIceGo.SetActive(col.IsFrozenPot);
            ApplyColumnRopeAndPotVisuals(rig, col, isRankPot, potTargetWorld);

            // 4. Full 1:1 Godot Wood Door Lock (frame + double wooden doors + golden clasp + silver shackle + wooden padlock medallion with Fruit/Flower or Count condition + full fracture/shatter FX!)
            // Top edge sits cleanly BELOW the basket bottom rim (~ -0.11) so the basket & its fruit badge are never overlapped!
            float ropeLenWorld = ropeLengthPx / _ppu;
            float lockTopY = ActiveTheme == BoardVisualTheme.FruitSwipeArt ? -0.18f : -0.14f;
            float lockBottomY = -ropeLenWorld - (ActiveTheme == BoardVisualTheme.FruitSwipeArt ? 0.32f : 0.20f);
            float fullLockH = Mathf.Max(1.0f, lockTopY - lockBottomY);
            float lockCenterY = (lockTopY + lockBottomY) * 0.5f;
            var lockGo = new GameObject("WoodLock");
            lockGo.transform.SetParent(colGo.transform, false);
            lockGo.transform.localPosition = new Vector3(0f, lockCenterY, 0f);
            rig.WoodLockRoot = lockGo;
            rig.WoodDoorLock = lockGo.AddComponent<GodotWoodDoorLock>();
            // The door covers the rope, independently of the wider basket above it.
            rig.WoodDoorLock.Build(Mathf.Min(0.80f, potTargetWorld * 0.92f) * 0.92f, fullLockH, 36);
            ConfigureWoodDoorCondition(rig, col);
            rig.WasLocked = col.IsLocked;
            rig.LastLockRemaining = col.LockRemaining;
            rig.LastLockTargetColor = col.LockTargetColor;
            rig.LastLockTheme = ActiveTheme;
            lockGo.SetActive(col.IsLocked);

            // 5. Centered preview silhouette inside the empty Rank Gift Box window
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
                var fv = CreateFlowerVisual(colGo.transform, f, slotStepPx);
                rig.Flowers.Add(fv);
            }

            return rig;
        }

        private void ConfigureWoodDoorCondition(ColumnRig rig, ColumnSnapshot col)
        {
            if (rig == null || rig.WoodDoorLock == null || col == null) return;
            bool isColorLock = col.LockTargetColor >= 0;
            Sprite condSp = isColorLock ? GetBoardItemSprite(col.LockTargetColor) : null;
            float scaleMult = isColorLock ? GetBoardItemScaleMult(col.LockTargetColor) : 1f;
            rig.WoodDoorLock.ConfigureCondition(isColorLock, condSp, Mathf.Max(1, col.LockRemaining), scaleMult);
        }

        private void ApplyColumnRopeAndPotVisuals(ColumnRig rig, ColumnSnapshot col, bool isRankPot, float potTargetWorld)
        {
            if (rig == null) return;
            int targetColor = col.TargetColor;
            rig.LastTargetColor = targetColor;
            rig.LastIsRankPot = isRankPot;
            rig.IsParrotNest = isRankPot && _lastSnapshot.RankCollectIcon == RankSeason.ParrotIcon;
            rig.LastIsSunPot = col.IsSunPot;
            rig.Thawing = false;
            Texture2D midTex = GodotThemeCatalog.GetRopeMidTexture(targetColor, ActiveTheme);
            Vector4 uvBounds = GodotThemeCatalog.GetRopeSampleUvBounds(ActiveTheme);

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
                    uvBounds,
                    false);
                rig.RopeView.EnableShadow(rig.RopeTopSr, rig.RopeBottomSr);
            }

            if (rig.RopeTopSr != null)
            {
                Sprite topSp = GodotThemeCatalog.GetRopeTopSprite(targetColor, ActiveTheme);
                float topMult = ActiveTheme == BoardVisualTheme.FruitSwipeArt ? 2.25f : 1.15f;
                ApplyRopeCapSprite(rig.RopeTopSr, topSp, rig.RopeWidthPx * topMult / _ppu);
            }

            if (rig.RopeBottomSr != null)
            {
                Sprite botSp = GodotThemeCatalog.GetRopeBottomSprite(targetColor, ActiveTheme);
                float botMult = ActiveTheme == BoardVisualTheme.FruitSwipeArt ? 1.88f : 1.20f;
                ApplyRopeCapSprite(rig.RopeBottomSr, botSp, rig.RopeWidthPx * botMult / _ppu);
            }

            if (rig.PotSr != null)
            {
                Sprite potSp = col.IsSunPot ? GodotThemeCatalog.GetSunPotSprite()
                    : rig.IsParrotNest ? GodotThemeCatalog.GetRankGiftSprite(RankSeason.ParrotIcon)
                    : isRankPot ? GodotThemeCatalog.GetRankEmptyPotSprite() : null;
                if (potSp == null) potSp = GodotThemeCatalog.GetPotSprite(targetColor, col.IsLocked, ActiveTheme);
                rig.PotSr.sprite = potSp;
                FitPotToShelf(rig, potTargetWorld);
            }

        }

        // Normalize the visible rim using the transparent borders of each source sprite.
        internal static float BasketWidthFactor(bool sun, bool giftBox, bool flowerPot)
        {
            if (sun) return 0.96f * 199f / 144f;
            if (giftBox) return 0.96f * 540f / 392f;
            return flowerPot ? 0.96f * 180f / 144f : 1f;
        }

        private void FitPotToShelf(ColumnRig rig, float width)
        {
            var sprite = rig.PotSr.sprite;
            if (sprite == null) return;
            bool fruit = ActiveTheme == BoardVisualTheme.FruitSwipeArt;
            bool giftBox = rig.LastIsRankPot && !rig.IsParrotNest;
            float widthMult = BasketWidthFactor(rig.LastIsSunPot, giftBox, !fruit && !rig.IsParrotNest);
            rig.PotBaseScale = width * widthMult / Mathf.Max(0.2f, sprite.bounds.size.x);
            float bottomPad = rig.IsParrotNest ? 0.01f : giftBox ? 66f / 540f
                : rig.LastIsSunPot ? 31f / 198f : fruit ? 4f / 220f : 21f / 184f;
            rig.PotFootHeight = (-sprite.bounds.min.y - bottomPad * sprite.bounds.size.y) * rig.PotBaseScale;
            rig.PotTransform.localScale = Vector3.one * rig.PotBaseScale;
            rig.PotTransform.localPosition = Vector3.up * (ShelfSeatY + rig.PotFootHeight);

            if (rig.PotIceSr.sprite != null)
            {
                // Match the 140 visible pixels of ice to the rim, even on padded sprites.
                float iceWidth = sprite.bounds.size.x * (0.96f * 180f / 140f) / widthMult;
                rig.PotIceSr.transform.localScale = Vector3.one * (iceWidth / rig.PotIceSr.sprite.bounds.size.x);
                // The ice has 22 pixels of padding on the left and 18 on the right.
                rig.PotIceSr.transform.localPosition = new Vector3(-iceWidth * (2f / 180f), -sprite.bounds.size.y * 0.09f, 0f);
            }

            if (rig.PotShadow.sprite == null) return;
            Vector3 size = rig.PotShadow.sprite.bounds.size;
            rig.PotShadow.transform.localPosition = Vector3.up * ShelfSeatY;
            rig.PotShadow.transform.localScale = new Vector3(width / size.x, width * 0.16f / size.y, 1f);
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

        private static SpriteRenderer CreateDestinationMarker(Transform parent, string name, string token, int order)
        {
            var sr = new GameObject(name).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(parent, false);
            sr.sprite = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/" + token);
            sr.sortingOrder = order;
            sr.gameObject.SetActive(false);
            return sr;
        }

        private const float ItemShadowAlpha = 0.14f;
        private const float ItemShadowOffset = 0.0325f;

        private static SpriteRenderer AddShadow(SpriteRenderer item, int order, float offset = ItemShadowOffset)
        {
            var shadow = new GameObject("ItemShadow").AddComponent<SpriteRenderer>();
            shadow.transform.SetParent(item.transform, false);
            shadow.sortingOrder = order;
            shadow.color = new Color(0.14f, 0.07f, 0.05f, ItemShadowAlpha);
            BindShadow(shadow, item.sprite, offset);
            return shadow;
        }

        private static void BindShadow(SpriteRenderer shadow, Sprite sprite, float offset)
        {
            shadow.sprite = sprite;
            float width = sprite != null ? sprite.bounds.size.x : 0f;
            shadow.transform.localPosition = new Vector3(0.55f, -1f, 0f) * (width * offset);
        }

        private FlowerVisual CreateFlowerVisual(Transform parent, int index, float slotStepPx)
        {
            var root = new GameObject($"Flower_{index}");
            root.transform.SetParent(parent, false);
            float hPx = FirstItemPx + index * slotStepPx;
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
                Shadow = AddShadow(mainSr, 19),
                HaloSr = haloSr,
                IceSr = iceSr,
                MysterySr = mysSr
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

                bool isRankPot = !col.IsSunPot && IsRankItem(col.TargetColor);
                if (rig.LastTargetColor != col.TargetColor || rig.LastIsRankPot != isRankPot || rig.LastIsSunPot != col.IsSunPot ||
                    rig.IsParrotNest != (isRankPot && snap.RankCollectIcon == RankSeason.ParrotIcon))
                    ApplyColumnRopeAndPotVisuals(rig, col, isRankPot, _potTargetWorld);

                if (col.IsFrozenPot)
                {
                    rig.Thawing = false;
                    if (rig.PotMeltMat != null) rig.PotMeltMat.SetFloat("_MeltProgress", 0f);
                }
                rig.PotIceSr.gameObject.SetActive(col.IsFrozenPot || rig.Thawing);
                if (rig.WoodDoorLock != null)
                {
                    if (rig.WasLocked && !col.IsLocked)
                    {
                        // Authentic 1:1 Godot unlock + shackle pop + cracks + 3D wood shatter right on this column!
                        var shatter = rig.WoodDoorLock.SpawnDetachedShatter(boardRoot, _flights.Count > 0 ? 0.12f : 0f);
                        if (shatter != null) _transientVfx.Add(shatter.gameObject);
                        rig.WoodLockRoot.SetActive(false);
                    }
                    else if (col.IsLocked)
                    {
                        bool justAppeared = !rig.WoodLockRoot.activeSelf;
                        if (justAppeared)
                        {
                            rig.WoodLockRoot.SetActive(true);
                            rig.WoodDoorLock.ResetClosed();
                        }
                        bool condChanged = justAppeared
                            || rig.LastLockRemaining != col.LockRemaining
                            || rig.LastLockTargetColor != col.LockTargetColor
                            || rig.LastLockTheme != ActiveTheme;
                        if (condChanged)
                            ConfigureWoodDoorCondition(rig, col);
                        if (rig.WasLocked && col.LockRemaining < rig.LastLockRemaining)
                            rig.WoodDoorLock.PlayCountTickBounce();
                    }
                    else
                    {
                        rig.WoodLockRoot.SetActive(false);
                    }
                    rig.WasLocked = col.IsLocked;
                    rig.LastLockRemaining = col.LockRemaining;
                    rig.LastLockTargetColor = col.LockTargetColor;
                    rig.LastLockTheme = ActiveTheme;
                }

                // The nest already includes its parrot. Only empty boxes need a separate badge.
                if (rig.RankBadgeRoot != null)
                {
                    bool showBadge = isRankPot && !rig.IsParrotNest;
                    rig.RankBadgeRoot.SetActive(showBadge);
                    if (showBadge && rig.RankBadgeSr != null)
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

                bool legal = rig.RefillHoldTimer <= 0f && CanDropSegment(activeSrcCol, activeSrcCut, col);
                if (snap.IsTutorialLevel && col.SlotId != snap.HintToSlot) legal = false;
                rig.DropHintSr.gameObject.SetActive(legal);
                rig.DropTick.gameObject.SetActive(legal);

                // Ensure enough pooled flower slots
                while (rig.Flowers.Count < col.Flowers.Length)
                    rig.Flowers.Add(CreateFlowerVisual(rig.Root.transform, rig.Flowers.Count, rig.SlotStepPx));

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
                            fv.ComputedScale = (_flowerTargetWorld * GetBoardItemScaleMult(colorIdx)) / Mathf.Max(0.2f, sp.bounds.size.x);
                            fv.Root.transform.localScale = Vector3.one * fv.ComputedScale;
                            if (iced && fv.IceSr.sprite != null)
                            {
                                // The frozen hexagon has 23px side padding in a 200px canvas.
                                float width = ActiveTheme == BoardVisualTheme.FruitSwipeArt ? 1.20f : 1.04f;
                                fv.IceSr.transform.localScale = Vector3.one * (width * sp.bounds.size.x / fv.IceSr.sprite.bounds.size.x);
                            }
                        }

                        // Hint outline shader on hint source or selected flowers
                        bool useHintOutline = lifted || (isHintSource && f >= snap.HintCut) || (isHintTarget && f == col.Flowers.Length - 1);
                        fv.MainSr.sharedMaterial = (useHintOutline && _sharedHintMat != null)
                            ? _sharedHintMat
                            : GetItemRim(sp, colorIdx);

                        // Same-color adjacent group halo
                        bool sameAdj = (f > 0 && !col.Covered[f - 1] && col.Flowers[f - 1] == colorIdx) ||
                                       (f + 1 < col.Flowers.Length && !col.Covered[f + 1] && col.Flowers[f + 1] == colorIdx);
                        fv.HaloSr.gameObject.SetActive(sameAdj && FullJuiceEnabled);
                        if (sameAdj && FullJuiceEnabled)
                        {
                            bool sun = IsSunItem(colorIdx);
                            bool rank = IsRankItem(colorIdx);
                            fv.HaloSr.sprite = sun || rank
                                ? GodotThemeCatalog.GetSpecialHaloSprite(sun, snap.RankCollectIcon)
                                : GodotThemeCatalog.GetGroupHaloSprite(colorIdx, ActiveTheme);
                            fv.HaloSr.color = sun || rank ? Color.white : GodotThemeCatalog.ColorForIndex(colorIdx);
                            // The baked 194px event halos have larger transparent borders than their items.
                            fv.HaloSr.transform.localScale = Vector3.one * (sun ? 1.38f : rank ? 1.65f : 1f);
                        }
                    }
                    else
                    {
                        fv.HaloSr.gameObject.SetActive(false);
                        if (fv.MysterySr.sprite != null)
                        {
                            fv.ComputedScale = _flowerTargetWorld / Mathf.Max(0.2f, fv.MysterySr.sprite.bounds.size.x);
                            fv.Root.transform.localScale = Vector3.one * fv.ComputedScale;
                        }
                    }
                    BindShadow(fv.Shadow, covered ? fv.MysterySr.sprite : fv.MainSr.sprite, lifted ? 0.0525f : ItemShadowOffset);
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
                    for (int f = 0; f < depths.Length; f++) depths[f] = FirstItemPx + f * rig.SlotStepPx;
                    if (rig.RefillHoldTimer > 0f)
                    {
                        rig.PendingRefill = true;
                        rig.PendingRefillLocked = col.IsLocked;
                        rig.PendingRefillDepths = depths;
                    }
                    else
                    {
                        AudioService.Instance.PlaySfx("supply_pot_refill", .55f);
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
                    if (rejRig.WasLocked && rejRig.WoodDoorLock != null)
                        rejRig.WoodDoorLock.PlayRejectShake();
                }
                if (_rigBySlot.TryGetValue(ev.FromSlot, out var srcRejRig))
                {
                    srcRejRig.RopeView.Feedback.ReleasePull();
                    // Smooth snap-back flight from release spot back to source column instead of harsh teleport!
                    if (fromDragRelease && ev.MovedColors != null && ev.MovedColors.Length > 0)
                    {
                        Vector3 homeSlot = srcRejRig.Root.transform.position + new Vector3(0f, -(FirstItemPx + ev.CutIndex * srcRejRig.SlotStepPx) / _ppu, 0f);
                        SpawnFlightVisual(ev.MovedColors, ev.MovedCovered, releaseWorld, homeSlot, 0.13f, 0.10f, 1f, 1f, false,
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
            float landHeightPx = FirstItemPx + Mathf.Max(0, ev.DestinationStartIndex) * _slotStepPx;

            if (_rigBySlot.TryGetValue(ev.FromSlot, out var fromRig))
            {
                fromRig.RopeView.Feedback.ReleasePull();
                fromRig.RopeView.Feedback.TriggerDrop(FirstItemPx + ev.CutIndex * fromRig.SlotStepPx, -1f, 12f, 0.26f);
                fromWorld = fromRig.Root.transform.position + new Vector3(0f, -(FirstItemPx + ev.CutIndex * fromRig.SlotStepPx) / _ppu, 0f);
            }
            if (_rigBySlot.TryGetValue(ev.ToSlot, out var toRig))
            {
                landHeightPx = FirstItemPx + Mathf.Max(0, ev.DestinationStartIndex) * toRig.SlotStepPx;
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
                toRig.RefillHoldTimer = flightDur + ClearDuration + 0.06f;
                toRig.PendingRefill = true;
                // Keep a temporary visual of the old pot + retracting rope + existing flowers while the final fruit flies in
                SpawnCompletingHoldShow(colRootPos, preCompletePotSprite, colPotScale, preCompleteColor, preCompleteCount, colStepPx,
                    toRig, flightDur, ev, preCompleteWasRankPot);
            }

            // Capture landing effects to trigger right on exact touchdown (no premature rope swing or double fruit!)
            Action onTouchdown = () =>
            {
                // An accepted move may retire its destination before the fruit lands.
                // The event retains both the original stack and the actual segment size.
                if (movedLen > 0)
                {
                    AudioService.Instance.PlaySfx(AudioService.FruitSound(movedLen, false));
                    if (ev.DestinationStartIndex > 0)
                        AudioService.Instance.PlaySfx("juice_merge_set2", .43f);
                }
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

                    HapticService.Instance.Trigger(movedLen >= 2 ? HapticEvent.FlowerMerge : HapticEvent.MoveOk);
                }

                // First-Link audio & Spine banner (Godot FirstLinkFeedbackPlayer: effect_combo_flower_clear + combo_play + skin)
                bool firstLink = !_firstLinkPlayed && FullJuiceEnabled && movedLen >= 2;
                if (firstLink)
                {
                    _firstLinkPlayed = true;
                    string[] firstLinks = { "first_link_perfect_match", "first_link_nice_link", "first_link_smart_move", "first_link_full_bloom" };
                    int pickIdx = UnityEngine.Random.Range(0, firstLinks.Length);
                    if (!ev.LastPotCompleted && (ev.CupsCollected == 0 || ev.ComboStreak < 2))
                        AudioService.Instance.PlaySfx(firstLinks[pickIdx]);
                    SpawnTransientSpine("effect_combo_flower_clear", new Vector3(0f, 1.55f, 0f), 0.66f, 1.35f, 92,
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
                    SpawnTransientSpine("effect_smart_move", new Vector3(0f, 1.35f, 0f), 0.69f, 1.35f, 90,
                        "Animation", false, "Smart Move!");
                    if (!firstLink) AudioService.Instance.PlaySfx("smart_move");
                }

                // Mechanics on touchdown - spawn IceShatter at exact thawed flower position!
                if (ev.IceShattered)
                {
                    Vector3 icePos = toWorld;
                    if (_rigBySlot.TryGetValue(ev.FromSlot, out var iceSrcRig) && ev.CutIndex > 0)
                        icePos = iceSrcRig.Root.transform.position + new Vector3(0f, -(FirstItemPx + (ev.CutIndex - 1) * iceSrcRig.SlotStepPx) / _ppu, 0f);
                    GodotVfxLibrary.SpawnIceShatter(boardRoot, icePos, 86);
                }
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
                    revealPos = fromRig.Root.transform.position + new Vector3(0f, -(FirstItemPx + revIdx * fromRig.SlotStepPx) / _ppu, 0f);
                    if (revIdx >= 0 && revIdx < fromRig.Flowers.Count)
                        fromRig.Flowers[revIdx].RevealFlipTimer = 0.30f;
                }
                var source = FindColumnSnapshot(_lastSnapshot, ev.FromSlot);
                int revealed = ev.CutIndex - 1;
                bool iced = source != null && revealed >= 0 && revealed < source.Ice.Length && source.Ice[revealed];
                GodotVfxLibrary.SpawnMysteryReveal(boardRoot, revealPos, 86, iced);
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
                SpawnFlightVisual(ev.MovedColors, ev.MovedCovered, flightOrigin, toWorld, flightDur, arcH, 1f, 1f, false,
                    hideSlot, ev.DestinationStartIndex, movedLen, onTouchdown);
                if (_lastSnapshot != null) UpdateColumnsInPlace(_lastSnapshot);
            }
            else
            {
                onTouchdown();
            }

            // The next snapshot already contains thawed pots. Keep the old ice until
            // the sun reaches its collector, then let the melt shader clear it.
            if (ev.SunlightTriggered)
            {
                foreach (var rig in _rigs)
                    rig.Thawing = rig.PotIceSr.gameObject.activeSelf;
            }
        }

        public void TriggerSunlightMeltSequence()
        {
            if (_rigs.Exists(r => r.Thawing))
                AudioService.Instance.PlaySfx("frozen_pot_thaw");
            _sunlightClock = 0f;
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
                var bTex = reg?.GetTexture("sunlight_collected_halo_back");
                var mTex = reg?.GetTexture("sunlight_collected_halo_main");
                var uTex = reg?.GetTexture("sunlight_collected_halo_upper");
                var rTex = reg?.GetTexture("sunlight_collected_halo_radial_user");
                if (bTex != null) _sunlightMat.SetTexture("_HaloBackTex", bTex);
                if (mTex != null) _sunlightMat.SetTexture("_HaloMainTex", mTex);
                if (uTex != null) _sunlightMat.SetTexture("_HaloUpperTex", uTex);
                if (rTex != null) _sunlightMat.SetTexture("_HaloRadialTex", rTex);
                var mr = _sunlightQuad.GetComponent<MeshRenderer>();
                mr.sharedMaterial = _sunlightMat;
                mr.sortingOrder = 96;
            }
            _sunlightQuad.SetActive(true);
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

        public bool UndoBlockedByMotion => _isDragging || _flights.Count > 0 || _completionShows.Count > 0;
        public bool IsUndoing => _flights.Exists(f => f.UndoLights != null);

        public Vector3? UndoOrigin(int slot, int start, bool collected)
        {
            if (collected || !_rigBySlot.TryGetValue(slot, out var rig) ||
                start >= rig.Flowers.Count || !rig.Flowers[start].Root.activeSelf) return null;
            return rig.Flowers[start].Root.transform.position;
        }

        public void PlayUndo(Board.SegmentMove move, Vector3? origin)
        {
            var source = FindColumnSnapshot(_lastSnapshot, move.Source);
            if (source == null || !_rigBySlot.TryGetValue(move.Source, out var rig)) return;
            int cut = move.StartIndex;
            int count = source.Flowers.Length - cut;
            if (count <= 0) return;
            if (!origin.HasValue && _rigBySlot.TryGetValue(move.Destination, out var basket))
                origin = basket.PotSr.transform.position;
            if (!origin.HasValue) return;

            _selectedSlot = _selectedCut = -1;
            var colors = new int[count];
            var covered = new bool[count];
            Array.Copy(source.Flowers, cut, colors, 0, count);
            if (source.Covered.Length > cut)
                Array.Copy(source.Covered, cut, covered, 0, Mathf.Min(count, source.Covered.Length - cut));
            Vector3 home = rig.Root.transform.position + Vector3.down * ((FirstItemPx + cut * rig.SlotStepPx) / _ppu);
            SpawnFlightVisual(colors, covered, origin.Value, home, 0.42f, 0.38f, 1f, 1f, false,
                move.Source, cut, count, undo: true);
            UpdateColumnsInPlace(_lastSnapshot);
        }

        private void SpawnFlightVisual(int[] colors, bool[] covered, Vector3 fromWorld, Vector3 toWorld, float duration, float arcHeight,
            float startScale, float endScale, bool shrinkAtEnd, int hideSlot = -1, int hideStartIndex = 0, int hideCount = 0, Action onComplete = null, bool undo = false)
        {
            var go = new GameObject("FlightRun");
            go.transform.SetParent(boardRoot, false);
            go.transform.position = fromWorld;
            go.transform.localScale = Vector3.one * startScale;
            float stepWorld = _slotStepPx / _ppu;
            var lights = undo ? new SpriteRenderer[colors.Length] : null;
            var glow = undo ? GodotThemeCatalog.GetGodotSprite("et_glow_601", "et_shine_701") : null;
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
                if (!isCov) sr.sharedMaterial = GetItemRim(sp, colors[i]);
                AddShadow(sr, 80, 0.05f);
                if (glow != null)
                {
                    var light = new GameObject("UndoGlow").AddComponent<SpriteRenderer>();
                    light.transform.SetParent(go.transform, false);
                    light.transform.localPosition = fGo.transform.localPosition;
                    light.transform.localScale = Vector3.one * (1.6f * _flowerTargetWorld / Mathf.Max(0.01f, glow.bounds.size.x));
                    light.sprite = glow;
                    light.sortingOrder = 95;
                    light.color = Color.clear;
                    lights[i] = light;
                }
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
                UndoLights = lights,
                HideSlot = hideSlot,
                HideStartIndex = hideStartIndex,
                HideCount = hideCount,
                OnComplete = onComplete
            });
        }

        private void SpawnHarvestQuotaFlight(int colorIdx, Vector3 fromWorld, Vector3 toWorld, int firstSlot, string rankGiftIcon = null)
        {
            var go = new GameObject("HarvestQuotaFlight");
            go.transform.SetParent(boardRoot, false);
            var sr = go.AddComponent<SpriteRenderer>();
            // Keep both ends of the flight in front of the tray until the HUD takes over.
            if (HudCanvas != null && HudCanvas.renderMode == RenderMode.ScreenSpaceCamera)
            {
                sr.sortingLayerID = HudCanvas.sortingLayerID;
                sr.sortingOrder = HudCanvas.sortingOrder + 1;
                fromWorld.z = toWorld.z = HudCanvas.transform.position.z - 0.4f;
            }
            else sr.sortingOrder = 92;
            go.transform.position = fromWorld;
            sr.sprite = IsSunItem(colorIdx) ? GodotThemeCatalog.GetSunPotSprite()
                : !string.IsNullOrEmpty(rankGiftIcon) ? GodotThemeCatalog.GetRankGiftSprite(rankGiftIcon)
                : null;
            if (sr.sprite == null) sr.sprite = GodotThemeCatalog.GetHarvestSprite(colorIdx, ActiveTheme);
            bool rankGift = !string.IsNullOrEmpty(rankGiftIcon);
            float widthFactor = BasketWidthFactor(IsSunItem(colorIdx), rankGift && rankGiftIcon != RankSeason.ParrotIcon,
                !rankGift && ActiveTheme != BoardVisualTheme.FruitSwipeArt);
            float scale = _potTargetWorld * widthFactor / (sr.sprite != null ? Mathf.Max(0.2f, sr.sprite.bounds.size.x) : 1f);
            go.transform.localScale = Vector3.one * scale;

            _flights.Add(new FlightVisual
            {
                Root = go,
                FromWorld = fromWorld,
                ToWorld = toWorld,
                Elapsed = 0f,
                Duration = 0.55f,
                StartScale = scale,
                EndScale = scale * 0.54f,
                ArcHeight = 0.76f,
                ShrinkAtEnd = true,
                OnComplete = () =>
                {
                    _pendingQuotaSlots.Remove(firstSlot);
                    OnQuotaHarvestArrived?.Invoke(_lastSnapshot);
                    if (_lastSnapshot != null && _lastSnapshot.IsWon && _pendingQuotaSlots.Count == 0)
                        _finalBasketHoldUntil = Time.unscaledTimeAsDouble + FinalBasketHoldSeconds;
                }
            });
        }

        private bool IsSunItem(int colorIdx) =>
            colorIdx >= 0 && _lastSnapshot != null && colorIdx == _lastSnapshot.SunColor;

        private bool IsRankItem(int colorIdx) =>
            colorIdx >= 0 && _lastSnapshot != null && colorIdx == _lastSnapshot.RankCollectColor &&
            !string.IsNullOrEmpty(_lastSnapshot.RankCollectIcon) && !IsSunItem(colorIdx);

        private float GetBoardItemScaleMult(int colorIdx)
        {
            if (IsRankItem(colorIdx))
            {
                // The parrot's crest fills the square. Keep it within the fruit slot.
                if (_lastSnapshot.RankCollectIcon == RankSeason.ParrotIcon) return 0.97f;
                return ActiveTheme == BoardVisualTheme.FruitSwipeArt ? 1.22f : 1.14f;
            }
            return 1.0f;
        }

        private Material GetItemRim(Sprite sprite, int colorIdx)
        {
            if (sprite == null || _sharedHintMat == null) return _defaultSpriteMat;
            if (_itemRims.TryGetValue(sprite, out var rim)) return rim;

            rim = new Material(_sharedHintMat.shader);
            rim.EnableKeyword("ITEM_RIM");
            rim.SetFloat("_PixelsPerUnit", sprite.pixelsPerUnit);
            rim.SetFloat("_OutlineWidth", Mathf.Clamp(sprite.rect.width * 0.012f, 1f, 6f));
            rim.SetFloat("_GlowWidth", 0f);
            Color tint = Color.clear;
            if (ActiveTheme == BoardVisualTheme.FruitSwipeArt && colorIdx >= 0 && !IsSunItem(colorIdx) && !IsRankItem(colorIdx))
                tint = FruitRimColors[colorIdx % FruitRimColors.Length];
            rim.SetColor("_OutlineColor", tint);
            _itemRims.Add(sprite, rim);
            return rim;
        }

        private Sprite GetBoardItemSprite(int colorIdx)
        {
            Sprite special = IsSunItem(colorIdx) ? GodotThemeCatalog.GetSunItemSprite()
                : IsRankItem(colorIdx) ? GodotThemeCatalog.GetRankCollectSprite(_lastSnapshot.RankCollectIcon)
                : null;
            return special ?? GodotThemeCatalog.GetFlowerSprite(colorIdx, ActiveTheme);
        }

        /// <summary>
        /// Exact 1:1 Godot RankCollectFlyLayer post-win flight from QuotaTray gift slot into the slid-in RankCollectBar!
        /// </summary>
        public void PlayWinRankCollectFly(Vector3 fromWorld, int totalCount, string iconName, Action<int> onEachArrived, Action onAllDone)
        {
            EnsureSetup();
            if (totalCount <= 0)
            {
                onAllDone?.Invoke();
                return;
            }
            var headSp = GodotThemeCatalog.GetRankCollectSprite(iconName);
            var dotSp = GodotThemeCatalog.GetRankCollectSprite("collect_dot");
            int flyCount = Mathf.Clamp(totalCount, 1, 8);
            Vector3 toWorld = GetRankCollectTargetWorld != null ? GetRankCollectTargetWorld() : new Vector3(2.85f, 5.28f, 0f);
            // Place at Z = -5.4f (in front of ModernUiCanvas planeDistance=5 at Z=-5) so collectibles & sparkle trails fly cleanly OVER QuotaTray & RankCollectBar!
            fromWorld = new Vector3(fromWorld.x, fromWorld.y, -5.4f);
            toWorld = new Vector3(toWorld.x, toWorld.y, -5.4f);
            int arrivedSoFar = 0;

            GodotVfxLibrary.SpawnComboClearBurst(boardRoot, fromWorld, new Color(1f, 0.72f, 0.86f, 1f), 115);

            for (int i = 0; i < flyCount; i++)
            {
                var root = new GameObject($"WinRankCollectFly_{i}");
                root.transform.SetParent(boardRoot, false);
                root.transform.position = fromWorld;

                var headGo = new GameObject("Head");
                headGo.transform.SetParent(root.transform, false);
                var headSr = headGo.AddComponent<SpriteRenderer>();
                headSr.sortingOrder = 114;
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
                    CtrlWorld = new Vector3(
                        (fromWorld.x + toWorld.x) * 0.5f + ((i % 3) - 1) * 0.72f,
                        (fromWorld.y + toWorld.y) * 0.5f - 0.85f - (i % 3) * 0.24f,
                        -5.4f),
                    Delay = i * 0.08f,
                    Elapsed = 0f,
                    Duration = 0.58f,
                    OnArrived = () =>
                    {
                        arrivedSoFar++;
                        int displayProgress = (totalCount * arrivedSoFar) / flyCount;
                        onEachArrived?.Invoke(displayProgress);
                        if (arrivedSoFar >= flyCount)
                            onAllDone?.Invoke();
                    }
                };

                for (int k = 0; k < 5; k++)
                {
                    var dGo = new GameObject($"Dot_{k}");
                    dGo.transform.SetParent(root.transform, false);
                    var dSr = dGo.AddComponent<SpriteRenderer>();
                    dSr.sortingOrder = 113;
                    dSr.sprite = dotSp;
                    dSr.color = new Color(1f, 0.72f, 0.88f, Mathf.Lerp(0.85f, 0.22f, k / 4f));
                    if (dotSp != null)
                        dGo.transform.localScale = Vector3.one * (Mathf.Lerp(0.28f, 0.12f, k / 4f) / Mathf.Max(0.1f, dotSp.bounds.size.x));
                    dGo.SetActive(false);
                    rf.TrailDots[k] = dGo.transform;
                }
                _rankFlights.Add(rf);
            }
        }

        private void SpawnRankCollectFlights(Vector3 fromWorld, int count, string iconName)
        {
            var headSp = GodotThemeCatalog.GetRankCollectSprite(iconName);
            var dotSp = GodotThemeCatalog.GetRankCollectSprite("collect_dot");
            int n = Mathf.Clamp(count, 3, 6);
            Vector3 toWorld = GetRankCollectTargetWorld != null ? GetRankCollectTargetWorld() : new Vector3(2.85f, 5.28f, 0f);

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

        private static SpriteRenderer BannerDecoration(Transform parent, string name, Sprite sprite, int order)
        {
            var image = new GameObject(name).AddComponent<SpriteRenderer>();
            image.transform.SetParent(parent, false);
            image.sprite = sprite;
            image.sortingOrder = order;
            return image;
        }

        private static void DecorateDifficultyBanner(SkeletonAnimation banner, bool superHard)
        {
            if (banner == null || banner.Skeleton == null) return;
            var skeleton = banner.Skeleton;
            var icon = skeleton.FindSlot("flower_icon");
            if (icon == null) return;

            var fruit = GodotThemeCatalog.GetFlowerSprite(superHard ? 4 : 7, BoardVisualTheme.FruitSwipeArt);
            var cream = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/FruitHome/common_nav_round_bg");
            var glint = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/VFX/part_sparkle_4pt");
            if (!fruit || !cream || !glint) return;

            // Follow the existing badge bone so the fruit lands with the diamond.
            var badge = new GameObject("FruitBadge").transform;
            badge.SetParent(banner.transform, false);
            var disc = BannerDecoration(badge, "CreamInset", cream, 96);
            var item = BannerDecoration(badge, superHard ? "Grapes" : "Strawberry", fruit, 97);
            disc.transform.localScale = Vector3.one * (1.64f / cream.bounds.size.x);
            item.transform.localScale = Vector3.one * (1.06f / fruit.bounds.size.x);

            var lights = new SpriteRenderer[6];
            for (int i = 0; i < lights.Length; i++)
                lights[i] = BannerDecoration(banner.transform, "RibbonGlint", glint, 96);

            float started = Time.time;
            void ApplyDecorations(ISkeletonAnimation animation)
            {
                // Spine can reattach these at a keyframe. Only change this playing instance.
                foreach (var slot in skeleton.Slots)
                {
                    if (!(slot.Attachment is Spine.RegionAttachment region)) continue;
                    switch (region.Path)
                    {
                        case "arrow_inner": case "arrow_outer": case "particle_flower":
                        case "flower_icon": case "flower_left": case "flower_right":
                            slot.Attachment = null;
                            break;
                    }
                }

                float elapsed = Time.time - started;
                float alpha = skeleton.A * icon.A;
                badge.localPosition = new Vector3(icon.Bone.WorldX, icon.Bone.WorldY, 0f);
                badge.localScale = Vector3.one * icon.Bone.WorldScaleX;
                disc.color = item.color = new Color(1f, 1f, 1f, alpha);
                item.transform.localRotation = Quaternion.Euler(0f, 0f, 6f * Mathf.Sin(elapsed * 5f));

                for (int i = 0; i < lights.Length; i++)
                {
                    int pair = i / 2;
                    float side = i % 2 == 0 ? -1f : 1f;
                    float pulse = .5f + .5f * Mathf.Sin(elapsed * 6f - pair * 1.7f);
                    var light = lights[i];
                    light.transform.localPosition = new Vector3(side * (4.74f + pair * .51f),
                        .76f + (pair == 1 ? .21f : -.13f), 0f);
                    light.transform.localScale = Vector3.one * ((.26f + .35f * pulse) / glint.bounds.size.x);
                    light.color = new Color(1f, 1f, 1f, alpha * (.3f + .7f * pulse));
                }
            }
            ApplyDecorations(banner);
            banner.UpdateComplete += ApplyDecorations;
        }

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
            DecorateDifficultyBanner(sa, superHard);

            // Exact Godot game_start_banner.gd randomized challenge percentage copy
            int chapterIdx = Mathf.Max(1, (levelId - 1) / 25 + 1);
            int bodyIdx = UnityEngine.Random.Range(0, 4);
            float minPct = chapterIdx <= 2 ? 40f : ((bodyIdx == 0 || bodyIdx == 3) ? 15f : 60f);
            float maxPct = chapterIdx <= 2 ? 60f : ((bodyIdx == 0 || bodyIdx == 3) ? 40f : 85f);
            string pctStr = $"{UnityEngine.Random.Range(minPct, maxPct):0.0}%";

            string titleStr = UiText.DifficultyLabel(difficulty).ToUpperInvariant();

            string coloredPct = $"<color=#EF6400>{pctStr}</color>";
            string subStr;
            switch (bodyIdx)
            {
                case 0:
                    subStr = GodotLocalization.TrFmt("GAME_HARD_BANNER_PASS_CHALLENGE", coloredPct);
                    break;
                case 1:
                    subStr = GodotLocalization.TrFmt("GAME_HARD_BANNER_FAIL_TRY", coloredPct);
                    break;
                case 2:
                    subStr = GodotLocalization.TrFmt("GAME_HARD_BANNER_LEGENDS", coloredPct);
                    break;
                default:
                    subStr = GodotLocalization.TrFmt("GAME_HARD_BANNER_FINISH", coloredPct);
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
            subTmp.textWrappingMode = TextWrappingModes.Normal;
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

        // Combo_title03 keeps transparent margins of different widths around each word.
        // Anchor each fruit and its two effect layers to the visible outline, in Spine units.
        private static void AlignComboFruit(SkeletonAnimation banner, string skin)
        {
            if (banner.Skeleton == null || string.IsNullOrEmpty(skin) || skin == "Nice!") return;
            var word = skin.TrimEnd('!').ToLowerInvariant();
            var anchors = new List<(Spine.Bone bone, float x)>(15);
            float unit = banner.SkeletonDataAsset.scale;

            void AddLayer(string name, float x)
            {
                var bone = banner.Skeleton.FindBone(name);
                if (bone != null) anchors.Add((bone, x * unit));
            }

            void Fruit(string id, float x)
            {
                string prefix = "flower_" + id + "_";
                AddLayer(prefix + word, x);
                AddLayer(prefix + "shadow_" + word, x);
                AddLayer(prefix + "glow_" + word, x);
            }

            // 1 and 2 are the left and right fruit. The smaller accents use s and ss.
            switch (word)
            {
                case "great":
                    Fruit("1", -175); Fruit("2", 165);
                    break;
                case "excellent":
                    Fruit("1", -239); Fruit("2", 239);
                    break;
                case "amazing":
                    Fruit("1", -237); Fruit("2", 238); Fruit("1s", -225);
                    break;
                case "incredible":
                    Fruit("1", -302); Fruit("2", 302); Fruit("1s", -283);
                    break;
                case "unstoppable":
                    Fruit("1", -360); Fruit("2", 352); Fruit("1s", -359); Fruit("2s", 339);
                    break;
                case "legendary":
                    Fruit("1", -309); Fruit("2", 303); Fruit("1s", -297); Fruit("2s", 299); Fruit("2ss", 289);
                    break;
                default: return;
            }

            // Spine keys the shadow and glow translations. Reapply X after each pose,
            // preserving the authored bounce, rotation, opacity and vertical offsets.
            banner.UpdateLocal += _ =>
            {
                foreach (var anchor in anchors) anchor.bone.X = anchor.x;
            };
            banner.Update(0f);
        }

        private static void AlignFirstLinkFruit(SkeletonAnimation banner, string skin)
        {
            if (banner.Skeleton == null) return;
            // These four labels pop independently of their side icons. Measure the two
            // visible half-widths separately, before their animated scales are applied.
            string suffix, leftId, rightId;
            float textRadius, fruitRadius;
            switch (skin)
            {
                case "fullbloom":    suffix = "";  leftId = "";  rightId = "2"; textRadius = 370; fruitRadius = 41; break;
                case "smartmove":    suffix = "2"; leftId = "3"; rightId = "4"; textRadius = 377; fruitRadius = 37; break;
                case "nicelink":     suffix = "3"; leftId = "5"; rightId = "6"; textRadius = 294; fruitRadius = 44; break;
                case "perfectmatch": suffix = "4"; leftId = "7"; rightId = "8"; textRadius = 444; fruitRadius = 42; break;
                default: return;
            }

            var text = banner.Skeleton.FindBone("combo_fullbioom_main" + suffix);
            var left = banner.Skeleton.FindBone("image_combo_fullbioom_flower" + leftId);
            var right = banner.Skeleton.FindBone("image_combo_fullbioom_flower" + rightId);
            if (text == null || left == null || right == null) return;
            float unit = banner.SkeletonDataAsset.scale;
            banner.UpdateLocal += _ =>
            {
                float edge = textRadius * Mathf.Abs(text.ScaleX) + 4f;
                left.X = text.X - (edge + fruitRadius * Mathf.Abs(left.ScaleX)) * unit;
                right.X = text.X + (edge + fruitRadius * Mathf.Abs(right.ScaleX)) * unit;
            };
            banner.Update(0f);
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
                if (key == "Combo_title03") AlignComboFruit(sa, skinName);
                else if (key == "effect_combo_flower_clear") AlignFirstLinkFruit(sa, skinName);
                _transientVfx.Add(sa.gameObject);
                Destroy(sa.gameObject, lifeSec);
            }
        }

        private void Update()
        {
            if (boardRoot == null || !boardRoot.gameObject.activeInHierarchy) return;
            if (boardCamera != null && !IsHarvesting &&
                (!Mathf.Approximately(boardCamera.aspect, _lastCameraAspect) || Screen.safeArea != _lastSafeArea))
            {
                _lastCameraAspect = boardCamera.aspect;
                _lastSafeArea = Screen.safeArea;
                if (_lastSnapshot != null && _rigs.Count > 0)
                    RebuildColumns(_lastSnapshot, false);
            }

            float dt = Time.deltaTime;
            // Handle pointer input FIRST so releasing a drag spawns its flight on the exact same frame (zero 1-frame blink!)
            HandlePointerInput();
            StepFlights(dt);
            StepCompletionShows(dt);
            StepRankFlights(dt);
            StepBoardAnimations(dt);
            StepSunlight(dt);
            StepHintOverlay(dt);
        }

        private void EnsureHintOverlay()
        {
            if (_hintOverlayRoot != null || boardRoot == null) return;
            _hintOverlayRoot = new GameObject("GodotHintOverlay");
            _hintOverlayRoot.transform.SetParent(boardRoot, false);

            var capsuleSp = GodotThemeCatalog.GetGodotSprite("Sprites/juice_sort/gp_col_highlight_green", "gp_col_highlight_green")
                ?? GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/col_capsule_green");
            var ringSp = GodotThemeCatalog.GetDropHintCircleSprite() ?? GodotThemeCatalog.GetDropHintOutlineSprite();
            var tickSp = GodotThemeCatalog.GetGodotSprite("Sprites/juice_sort/gp_col_mark_tick", "gp_col_mark_tick")
                ?? GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/mark_tick");
            var handSp = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/hand_pointer");
            var dotSp = GodotThemeCatalog.GetGodotSprite("et_glow_601", "et_dot_001") ?? ringSp;

            _hintDestCapsuleSr = CreateHintSr("DestCapsule", capsuleSp, 13);
            RoundLaneEnds(_hintDestCapsuleSr);
            _hintDestRingSr = CreateHintSr("DestRing", ringSp, 25);
            _hintSrcRingSr = CreateHintSr("SrcSpotlight", dotSp, 24);
            _hintTapRippleSr = CreateHintSr("TapRipple", ringSp, 90);
            _hintDestTickSr = CreateHintSr("DestCheckmark", tickSp, 88);
            _hintGhostFruitSr = CreateHintSr("GhostFruit", null, 92);
            _hintHandSr = CreateHintSr("GuidingHand", handSp, 96);

            _hintArcDots.Clear();
            for (int d = 0; d < 9; d++)
                _hintArcDots.Add(CreateHintSr($"ArcDot_{d}", dotSp, 86));

            _hintOverlayRoot.SetActive(false);
        }

        private SpriteRenderer CreateHintSr(string name, Sprite sp, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_hintOverlayRoot.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.sortingOrder = sortingOrder;
            return sr;
        }

        private void StepHintOverlay(float dt)
        {
            if (_lastSnapshot == null || _lastSnapshot.HintFromSlot < 0 || _lastSnapshot.HintToSlot < 0 || _selectedSlot >= 0 || _isDragging)
            {
                if (_hintOverlayRoot != null) _hintOverlayRoot.SetActive(false);
                _lastHintKey = -1;
                return;
            }

            if (!_rigBySlot.TryGetValue(_lastSnapshot.HintFromSlot, out var srcRig) ||
                !_rigBySlot.TryGetValue(_lastSnapshot.HintToSlot, out var dstRig))
            {
                if (_hintOverlayRoot != null) _hintOverlayRoot.SetActive(false);
                return;
            }

            var srcCol = FindColumnSnapshot(_lastSnapshot, _lastSnapshot.HintFromSlot);
            var dstCol = FindColumnSnapshot(_lastSnapshot, _lastSnapshot.HintToSlot);
            if (srcCol == null || dstCol == null || srcCol.Flowers.Length == 0)
            {
                if (_hintOverlayRoot != null) _hintOverlayRoot.SetActive(false);
                return;
            }

            EnsureHintOverlay();
            if (_hintOverlayRoot == null) return;

            int cutIdx = Mathf.Clamp(_lastSnapshot.HintCut, 0, srcCol.Flowers.Length - 1);
            int key = (_lastSnapshot.HintFromSlot << 16) ^ (_lastSnapshot.HintToSlot << 8) ^ cutIdx ^ (_lastSnapshot.BoardVersion << 20);
            if (key != _lastHintKey)
            {
                _lastHintKey = key;
                _hintAnimClock = 0f;
            }
            _hintOverlayRoot.SetActive(true);
            _hintAnimClock += dt;

            // Compute exact source grab world position & destination landing world position
            float srcHPx = FirstItemPx + cutIdx * srcRig.SlotStepPx;
            float srcDx = srcRig.RopeView != null ? srcRig.RopeView.SampleWorldDx(srcHPx) : 0f;
            Vector3 srcPos = srcRig.Root.transform.localPosition + new Vector3(srcDx, -srcHPx / _ppu, 0f);

            int dstIdx = Mathf.Clamp(dstCol.Flowers.Length, 0, Mathf.Max(0, dstCol.Capacity - 1));
            float dstHPx = FirstItemPx + dstIdx * dstRig.SlotStepPx;
            float dstDx = dstRig.RopeView != null ? dstRig.RopeView.SampleWorldDx(dstHPx) : 0f;
            Vector3 dstPos = dstRig.Root.transform.localPosition + new Vector3(dstDx, -dstHPx / _ppu, 0f);

            float tNow = Time.unscaledTime;
            float breathe = 0.5f + 0.5f * Mathf.Sin(tNow * 5.2f);

            // 1. Full Destination Column Glowing Green Capsule (1:1 Godot _hint_target!)
            if (_hintDestCapsuleSr != null && _hintDestCapsuleSr.sprite != null)
            {
                PositionLane(dstRig, _hintDestCapsuleSr, _hintDestTickSr, breathe, false);
            }

            // 2. Destination Landing Ring + Green Checkmark (1:1 Godot JuiceColMark.Kind.OK!)
            if (_hintDestRingSr != null && _hintDestRingSr.sprite != null)
            {
                float ringSize = _flowerTargetWorld * Mathf.Lerp(0.96f, 1.14f, breathe);
                var b = _hintDestRingSr.sprite.bounds.size;
                _hintDestRingSr.transform.localPosition = dstPos;
                _hintDestRingSr.transform.localScale = Vector3.one * (ringSize / Mathf.Max(0.1f, b.x));
                _hintDestRingSr.color = new Color(0.28f, 0.96f, 0.42f, Mathf.Lerp(0.70f, 1.0f, breathe));
            }

            // 3. Golden Spotlight behind Source Fruit
            if (_hintSrcRingSr != null && _hintSrcRingSr.sprite != null)
            {
                float glowSize = _flowerTargetWorld * Mathf.Lerp(1.32f, 1.56f, breathe);
                var b = _hintSrcRingSr.sprite.bounds.size;
                _hintSrcRingSr.transform.localPosition = srcPos;
                _hintSrcRingSr.transform.localScale = Vector3.one * (glowSize / Mathf.Max(0.1f, b.x));
                _hintSrcRingSr.color = new Color(1.00f, 0.88f, 0.24f, Mathf.Lerp(0.58f, 0.92f, breathe));
            }

            // 4. Curved Luminous Dotted Guide Path from Source -> Destination (instant visual clarity!)
            float arcLift = Mathf.Clamp(0.55f + Vector3.Distance(srcPos, dstPos) * 0.16f, 0.55f, 1.25f);
            Vector3 ctrl = (srcPos + dstPos) * 0.5f + new Vector3(0f, arcLift, 0f);
            for (int d = 0; d < _hintArcDots.Count; d++)
            {
                var dotSr = _hintArcDots[d];
                if (dotSr == null || dotSr.sprite == null) continue;
                float u = (d + 1f) / (_hintArcDots.Count + 1f);
                float inv = 1f - u;
                Vector3 p = inv * inv * srcPos + 2f * inv * u * ctrl + u * u * dstPos;
                float wave = 0.5f + 0.5f * Mathf.Sin(tNow * 7.5f - d * 0.72f);
                float dotW = Mathf.Lerp(0.14f, 0.22f, wave);
                var b = dotSr.sprite.bounds.size;
                dotSr.transform.localPosition = p;
                dotSr.transform.localScale = Vector3.one * (dotW / Mathf.Max(0.05f, b.x));
                dotSr.color = Color.Lerp(new Color(1.00f, 0.92f, 0.28f, 0.45f), new Color(0.45f, 1.00f, 0.48f, 0.96f), u * 0.65f + wave * 0.35f);
            }

            // 5. Looping 1.65s Animated Guiding Hand + Translucent Ghost Fruit (1:1 Godot _hint_hand.play!)
            const float cycle = 1.65f;
            float phase = Mathf.Repeat(_hintAnimClock, cycle);
            Vector3 handPos;
            float handScale = 1f;
            float handAlpha = 1f;
            float ghostAlpha = 0f;
            float rippleAlpha = 0f;
            float rippleScale = 0.6f;

            if (phase < 0.26f)
            {
                float u = phase / 0.26f;
                handPos = srcPos;
                handScale = Mathf.Lerp(1.16f, 0.90f, u * u);
                handAlpha = Mathf.Clamp01(u * 3.5f);
                rippleAlpha = (1f - u) * 0.95f;
                rippleScale = Mathf.Lerp(0.55f, 1.45f, u);
            }
            else if (phase < 1.06f)
            {
                float u = (phase - 0.26f) / 0.80f;
                float eased = u * u * (3f - 2f * u);
                float inv = 1f - eased;
                handPos = inv * inv * srcPos + 2f * inv * eased * ctrl + eased * eased * dstPos;
                handScale = 0.90f;
                handAlpha = 1f;
                ghostAlpha = 0.62f * Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI * 0.85f + 0.15f);
            }
            else if (phase < 1.38f)
            {
                float u = (phase - 1.06f) / 0.32f;
                handPos = dstPos;
                handScale = Mathf.Lerp(0.90f, 1.12f, u);
                handAlpha = 1f;
                ghostAlpha = Mathf.Lerp(0.52f, 0f, u);
                rippleAlpha = (1f - u) * 0.85f;
                rippleScale = Mathf.Lerp(0.65f, 1.35f, u);
            }
            else
            {
                float u = (phase - 1.38f) / (cycle - 1.38f);
                handPos = dstPos;
                handScale = 1.12f;
                handAlpha = 1f - u;
            }

            if (_hintTapRippleSr != null && _hintTapRippleSr.sprite != null)
            {
                _hintTapRippleSr.enabled = rippleAlpha > 0.02f;
                if (_hintTapRippleSr.enabled)
                {
                    var b = _hintTapRippleSr.sprite.bounds.size;
                    _hintTapRippleSr.transform.localPosition = phase < 0.5f ? srcPos : dstPos;
                    _hintTapRippleSr.transform.localScale = Vector3.one * (_flowerTargetWorld * rippleScale / Mathf.Max(0.1f, b.x));
                    _hintTapRippleSr.color = phase < 0.5f
                        ? new Color(1.00f, 0.92f, 0.25f, rippleAlpha)
                        : new Color(0.35f, 1.00f, 0.48f, rippleAlpha);
                }
            }

            if (_hintGhostFruitSr != null)
            {
                int leadColor = srcCol.Flowers[cutIdx];
                var fruitSp = GetBoardItemSprite(leadColor);
                _hintGhostFruitSr.sprite = fruitSp;
                _hintGhostFruitSr.sharedMaterial = GetItemRim(fruitSp, leadColor);
                _hintGhostFruitSr.enabled = fruitSp != null && ghostAlpha > 0.02f;
                if (_hintGhostFruitSr.enabled)
                {
                    var b = fruitSp.bounds.size;
                    float targetW = _flowerTargetWorld * GetBoardItemScaleMult(leadColor) * 0.96f;
                    _hintGhostFruitSr.transform.localPosition = handPos;
                    _hintGhostFruitSr.transform.localScale = Vector3.one * (targetW / Mathf.Max(0.15f, b.x));
                    _hintGhostFruitSr.color = new Color(1f, 1f, 1f, ghostAlpha);
                }
            }

            if (_hintHandSr != null && _hintHandSr.sprite != null)
            {
                _hintHandSr.enabled = handAlpha > 0.02f;
                if (_hintHandSr.enabled)
                {
                    var b = _hintHandSr.sprite.bounds.size;
                    float handW = _flowerTargetWorld * 0.88f * handScale;
                    // Offset slightly down-right so the fingertip points directly at the fruit center!
                    _hintHandSr.transform.localPosition = handPos + new Vector3(0.24f, -0.28f, -0.04f);
                    _hintHandSr.transform.localScale = Vector3.one * (handW / Mathf.Max(0.15f, b.x));
                    _hintHandSr.color = new Color(1f, 1f, 1f, handAlpha);
                }
            }
        }

        private readonly Dictionary<Sprite, Sprite> _laneSprites = new Dictionary<Sprite, Sprite>();

        private void RoundLaneEnds(SpriteRenderer lane)
        {
            var source = lane.sprite;
            if (source == null) return;
            if (!_laneSprites.TryGetValue(source, out var sliced))
            {
                // Only stretch the straight middle. Both caps keep the original aspect ratio.
                var rect = source.rect;
                float cap = Mathf.Min(Mathf.Ceil(rect.width * .5f) + 2f, Mathf.Floor((rect.height - 1f) * .5f));
                sliced = Sprite.Create(source.texture, rect, new Vector2(.5f, .5f), source.pixelsPerUnit,
                    0, SpriteMeshType.FullRect, new Vector4(0f, cap, 0f, cap));
                _laneSprites.Add(source, sliced);
            }
            lane.sprite = sliced;
            lane.drawMode = SpriteDrawMode.Sliced;
        }

        private void OnDestroy()
        {
            foreach (var sprite in _laneSprites.Values) Destroy(sprite);
            foreach (var rim in _itemRims.Values) Destroy(rim);
        }

        private void PositionLane(ColumnRig rig, SpriteRenderer lane, SpriteRenderer tick, float phase, bool hovered)
        {
            float width = Mathf.Min(_colPitchPx / _ppu * 0.92f, _flowerTargetWorld * 1.18f);
            float bottom = rig.RopeLengthPx / _ppu + 0.36f;
            const float top = 0.16f;
            if (lane.sprite != null)
            {
                float spriteWidth = lane.sprite.bounds.size.x;
                float scale = width / spriteWidth;
                lane.transform.position = rig.Root.transform.position + Vector3.down * ((bottom + top) * 0.5f);
                lane.transform.localScale = new Vector3(scale, scale, 1f);
                lane.size = new Vector2(spriteWidth, (bottom - top) / scale);
                lane.color = new Color(1f, 1f, 1f, hovered ? 0.95f : 0.62f + phase * 0.14f);
            }
            if (tick.sprite != null)
            {
                tick.transform.position = rig.Root.transform.position + Vector3.down * (bottom + 0.08f + phase * 0.02f);
                float tickWidth = Mathf.Min(0.42f, width * (hovered ? 0.46f : 0.4f));
                tick.transform.localScale = Vector3.one * (tickWidth / tick.sprite.bounds.size.x);
            }
        }

        private void StepBoardAnimations(float dt)
        {
            if (_introMotion != null)
            {
                _introMotion.Time += dt;
                if (_introMotion.IsFinished)
                    _introMotion = null;
            }

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);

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
                            if (rig.PendingRefillDepths != null)
                                AudioService.Instance.PlaySfx("supply_pot_refill", .55f);
                            var depths = rig.PendingRefillDepths ?? Array.Empty<float>();
                            rig.PendingRefillDepths = null;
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
                    rig.PotTransform.localPosition = new Vector3(pp.x / _ppu, ShelfSeatY + rig.PotFootHeight * pp.z - pp.y / _ppu, 0f);
                    rig.PotTransform.localRotation = Quaternion.Euler(0f, 0f, -_introMotion.PotRotationRad(i) * Mathf.Rad2Deg);
                    rig.PotTransform.localScale = new Vector3(rig.PotBaseScale, rig.PotBaseScale * pp.z, 1f);
                    SetPotAlpha(rig, pp.w, pp.y / _ppu);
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
                    rig.PotTransform.localPosition = new Vector3(pp.x / _ppu, ShelfSeatY + rig.PotFootHeight * pScale.y - pp.y / _ppu, 0f);
                    rig.PotTransform.localRotation = Quaternion.identity;
                    rig.PotTransform.localScale = new Vector3(rig.PotBaseScale * Mathf.Min(pScale.x, MaxBasketWidthPulse), rig.PotBaseScale * pScale.y, 1f);
                    SetPotAlpha(rig, pp.w, pp.y / _ppu);
                }
                else
                {
                    float rejectShakeX = 0f;
                    float rejectTint = 0f;
                    if (rig.RejectShakeTimer > 0f)
                    {
                        rig.RejectShakeTimer = Mathf.Max(0f, rig.RejectShakeTimer - dt);
                        float u = 1f - rig.RejectShakeTimer / 0.32f;
                        rejectShakeX = Mathf.Sin(u * Mathf.PI * 4f) * (1f - u) * _potTargetWorld * 0.025f;
                        rejectTint = Mathf.Sin(u * Mathf.PI) * 0.45f;
                    }
                    rig.PotTransform.localRotation = Quaternion.identity;
                    float popMult = 1f;
                    if (rig.PotPopTimer > 0f)
                    {
                        rig.PotPopTimer = Mathf.Max(0f, rig.PotPopTimer - dt);
                        float u = 1f - rig.PotPopTimer / 0.26f;
                        popMult = 1f + 0.05f * Mathf.Sin(u * Mathf.PI);
                    }
                    rig.PotTransform.localPosition = new Vector3(rejectShakeX, ShelfSeatY + rig.PotFootHeight * popMult, 0f);
                    rig.PotTransform.localScale = new Vector3(Mathf.Min(popMult, MaxBasketWidthPulse), popMult, 1f) * rig.PotBaseScale;
                    SetPotAlpha(rig, 1f);
                    if (rejectTint > 0.001f && rig.PotSr != null)
                        rig.PotSr.color = Color.Lerp(Color.white, new Color(1f, 0.52f, 0.48f, 1f), rejectTint);

                    // Idle sway increases towards the knot.
                    if (FullJuiceEnabled)
                    {
                        float phase = Time.unscaledTime * 1.45f + i * 1.18f;
                        bool holding = rig.SlotId == _dragSourceSlot || rig.SlotId == _selectedSlot;
                        rig.BreezeScale = Mathf.MoveTowards(rig.BreezeScale, holding ? RopeSpringSystem.ItemMotionScale : 1f, dt * 8f);
                        float breezeAmp = (ActiveTheme == BoardVisualTheme.FruitSwipeArt ? 3.4f : 1.8f) * rig.BreezeScale;
                        float sway = (Mathf.Sin(phase) + 0.35f * Mathf.Sin(phase * 1.73f + 0.8f)) * breezeAmp;
                        float invLen = 1f / Mathf.Max(rig.RopeLengthPx, 1f);
                        baseDx = h =>
                        {
                            float norm = Mathf.Clamp01(h * invLen);
                            if (rig.LastIsRankPot)
                            {
                                // Keep the hook fixed as the free end swings.
                                float wave = Mathf.Sin(phase - 1.6f * norm) + 0.3f * Mathf.Sin(phase * 1.73f - 2.4f * norm);
                                return wave * breezeAmp * 1.5f * norm * norm;
                            }
                            return sway * norm * norm;
                        };
                    }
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

                // Keep bottom rope cap seamlessly joined to the rope tip & rotated along the bottom tangent!
                if (rig.RopeBottomTransform != null)
                {
                    float activeRopePx = rig.RopeLengthPx * ropeLenNorm;
                    float tipDx = rig.RopeView.SampleWorldDx(activeRopePx);
                    float tangentDeg = rig.RopeView.SampleTangentDeg(activeRopePx, 32f);
                    float rad = tangentDeg * Mathf.Deg2Rad;
                    float capDrop = 0f;
                    if (rig.RopeBottomSr != null && rig.RopeBottomSr.sprite != null && (rig.LastIsRankPot || ActiveTheme == BoardVisualTheme.FruitSwipeArt))
                    {
                        // Overlap the knot slightly to hide subpixel gaps.
                        float halfCapH = rig.RopeBottomSr.sprite.bounds.size.y * rig.RopeBottomTransform.localScale.y * 0.5f;
                        capDrop = Mathf.Max(0f, halfCapH - 0.02f);
                    }
                    rig.RopeBottomTransform.localPosition = new Vector3(
                        tipDx + Mathf.Sin(rad) * capDrop,
                        -activeRopePx / _ppu - Mathf.Cos(rad) * capDrop,
                        0f);
                    rig.RopeBottomTransform.localRotation = Quaternion.Euler(0f, 0f, tangentDeg);
                }

                if (rig.DropHintSr.gameObject.activeSelf)
                    PositionLane(rig, rig.DropHintSr, rig.DropTick, pulse,
                        _isDragging && _dragTargetPreview == rig.SlotId && _dragTargetLegal);

                bool isSelCol = _selectedSlot == rig.SlotId;
                // Position & scale flowers along deformed 17-point rope (SampleWorldDx already includes baseDx + feedback!)
                for (int f = 0; f < rig.Flowers.Count; f++)
                {
                    var fv = rig.Flowers[f];
                    if (!fv.Root.activeSelf) continue;
                    float hPx = FirstItemPx + f * rig.SlotStepPx;
                    float dxWorld = rig.RopeView.SampleWorldDx(hPx);
                    float extraY = (isSelCol && _selectedCut >= 0 && f >= _selectedCut && !_isDragging)
                        ? (_selectedCut == 0 ? 0.12f : _selectionLiftWorld) : 0f;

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
                float u = fl.ShrinkAtEnd ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.32f, 1f, t)) : 1f - inv * inv * inv;
                float arcTime = t;
                if (fl.UndoLights != null)
                {
                    // A restored column can still be sliding into place after a basket clear.
                    if (_rigBySlot.TryGetValue(fl.HideSlot, out var homeRig))
                    {
                        float height = FirstItemPx + fl.HideStartIndex * homeRig.SlotStepPx;
                        fl.ToWorld = homeRig.Root.transform.position +
                            new Vector3(homeRig.RopeView.SampleWorldDx(height), -height / _ppu, 0f);
                    }
                    // Light the group at rest, then fade the highlight as it returns.
                    arcTime = Mathf.InverseLerp(0.20f, 1f, t);
                    u = Mathf.SmoothStep(0f, 1f, arcTime);
                    float alpha = Mathf.Min(1f, t / 0.16f) * (1f - u) * 0.68f;
                    foreach (var light in fl.UndoLights)
                        if (light != null) light.color = new Color(1f, 0.94f, 0.64f, alpha);
                }
                Vector3 pos = Vector3.Lerp(fl.FromWorld, fl.ToWorld, u);
                pos.y += Mathf.Sin(arcTime * Mathf.PI) * fl.ArcHeight;
                if (fl.Root != null)
                {
                    fl.Root.transform.position = pos;
                    if (fl.ShrinkAtEnd)
                        fl.Root.transform.localScale = Vector3.one * (Mathf.Lerp(fl.StartScale, fl.EndScale, u) * (1f + 0.16f * Mathf.Sin(Mathf.PI * t)));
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

        private static void SetPotAlpha(ColumnRig rig, float alpha, float verticalOffset = 0f)
        {
            if (rig == null) return;
            float a = Mathf.Clamp01(alpha);
            if (rig.PotSr != null) rig.PotSr.color = new Color(1f, 1f, 1f, a);
            if (rig.PotShadow != null && rig.PotShadow.sprite != null)
            {
                float contact = Mathf.Clamp01(1f - Mathf.Abs(verticalOffset) / 0.28f);
                rig.PotShadow.transform.localPosition = new Vector3(rig.PotTransform.localPosition.x, ShelfSeatY, 0f);
                rig.PotShadow.color = new Color(1f, 1f, 1f, 0.5f * a * contact);
            }
            if (rig.PotIceSr != null) rig.PotIceSr.color = new Color(1f, 1f, 1f, a);
            if (rig.RankBadgeSr != null) rig.RankBadgeSr.color = new Color(1f, 1f, 1f, 0.55f * a);
        }

        private static void SetFlowerAlpha(FlowerVisual fv, float alpha)
        {
            if (fv == null) return;
            float a = Mathf.Clamp01(alpha);
            if (fv.MainSr != null) fv.MainSr.color = new Color(1f, 1f, 1f, a);
            fv.Shadow.color = new Color(0.14f, 0.07f, 0.05f, ItemShadowAlpha * a);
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
            int existingCount, float stepPx, ColumnRig source, float startDelay, MoveFxEvent ev, bool wasRankPot)
        {
            var root = new GameObject("CompletingColumnShow");
            root.transform.SetParent(boardRoot, false);
            root.transform.position = colWorldPos;

            Vector3 potLocal = Vector3.up * (ShelfSeatY + source.PotFootHeight);
            Instantiate(source.PotShadow, root.transform, false);

            // Preserve the original weave and both knots while the next rig is being populated.
            var oldRopeGo = new GameObject("OldRope");
            oldRopeGo.transform.SetParent(root.transform, false);
            var strand = oldRopeGo.AddComponent<GodotRopeMeshView>();
            strand.BuildRope(GodotThemeCatalog.GetRopeMidTexture(source.LastTargetColor, ActiveTheme),
                source.RopeWidthPx, source.RopeLengthPx, 32f, 82f, _ppu, 30,
                GodotThemeCatalog.GetRopeSampleUvBounds(ActiveTheme));
            var top = Instantiate(source.RopeTopSr, oldRopeGo.transform, false);
            var bottom = Instantiate(source.RopeBottomSr, oldRopeGo.transform, false);
            top.sortingOrder = bottom.sortingOrder = 31;
            strand.EnableShadow(top, bottom);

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
                Tint = tint,
                PotBaseScale = potScale,
                PotLocalPos = potLocal,
                Elapsed = -startDelay,
                BurstFired = false
            };

            for (int f = 0; f < totalFl; f++)
            {
                var fGo = new GameObject("CompleteFl_" + f);
                fGo.transform.SetParent(root.transform, false);
                float hPx = FirstItemPx + f * stepPx;
                Vector3 startPos = new Vector3(0f, -hPx / _ppu, 0f);
                fGo.transform.localPosition = startPos;
                fGo.transform.localScale = Vector3.one * itemScale;
                var fsr = fGo.AddComponent<SpriteRenderer>();
                fsr.sortingOrder = 42 - f;
                fsr.sprite = itemSp;
                fsr.sharedMaterial = GetItemRim(itemSp, colorIdx);
                AddShadow(fsr, 32);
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
            int firstSlot = Mathf.Max(0, ev.TotalCupsAfterMove - ev.CupsCollected);
            int quotaTargetSlot = firstSlot + ev.CupsCollected - 1;
            _pendingQuotaSlots.Add(firstSlot);
            show.OnPotBurst = () =>
            {
                Color c = GodotThemeCatalog.ColorForIndex(colorIdx);
                GodotVfxLibrary.SpawnComboClearBurst(boardRoot, potWorldOrigin, c, 84);
                Vector3 quotaDest = GetQuotaSlotTargetWorld != null
                    ? GetQuotaSlotTargetWorld(quotaTargetSlot)
                    : new Vector3(0f, 4.95f, 0f);
                // 1:1 Godot: mid-level rank gift flies into its QuotaTray slot and waits there until level win!
                SpawnHarvestQuotaFlight(colorIdx, potWorldOrigin, quotaDest, firstSlot, (ev.CollectedRankItem || wasRankPot) ? ev.RankItemIcon : null);

                AudioService.Instance.PlaySfx("juice_burst");
                if (ev.LastPotCompleted)
                    AudioService.Instance.PlaySfx("last_pot_full_bloom");
                HapticService.Instance.Trigger(HapticEvent.CupDone);
                _cameraShake?.Shake(0.08f + Mathf.Min(ev.ComboStreak, 8) * 0.012f, 0.22f);

                if (ev.ComboStreak >= 2)
                {
                    AudioService.Instance.PlayComboSfx(ev.ComboStreak, playVoice: !ev.LastPotCompleted);
                    HapticService.Instance.TriggerCombo(ev.ComboStreak);
                    string comboSkin = GodotComboSkins[Mathf.Clamp(ev.ComboStreak - 2, 0, GodotComboSkins.Length - 1)];
                    SpawnTransientSpine("Combo_title03", new Vector3(0f, 1.65f, 0f), 0.78f, 1.40f, 94, "Animation", false, comboSkin);
                    if (FullJuiceEnabled && ev.ComboStreak >= 3)
                        SpawnTransientSpine("Combo_confetti5", Vector3.zero, 0.50f, 1.45f, 90, null, false);
                }
                else if (!_firstLinkPlayed && FullJuiceEnabled)
                {
                    _firstLinkPlayed = true;
                    SpawnTransientSpine("effect_combo_flower_clear", new Vector3(0f, 1.55f, 0f), 0.66f, 1.35f, 92,
                        "combo_play", false, "fullbloom");
                    if (!ev.LastPotCompleted) AudioService.Instance.PlaySfx("first_link_full_bloom");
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

                // Pulse from the hook to the knot, then sweep up in a tight arc.
                float t = Mathf.Clamp01(sh.Elapsed / ClearDuration);
                float retract = Mathf.SmoothStep(1f, 0f, sh.Elapsed / 0.28f);
                sh.OldRopeTransform.localScale = new Vector3(1f, retract, 1f);
                for (int f = 0; f < sh.Flowers.Count; f++)
                {
                    Transform ft = sh.Flowers[f];
                    float depth = f / (float)Mathf.Max(1, sh.Flowers.Count - 1);
                    float beat = sh.Elapsed - depth * 0.26f;
                    if (beat >= 0f && f == sh.NextPulse)
                    {
                        sh.NextPulse++;
                        if (FullJuiceEnabled)
                            GodotVfxLibrary.SpawnLandingSparkles(boardRoot, boardRoot.InverseTransformPoint(ft.position), sh.Tint, 43);
                    }
                    float pop = Mathf.Sin(Mathf.PI * Mathf.Clamp01(beat / 0.23f));
                    float zip = Mathf.Clamp01((sh.Elapsed - 0.42f - depth * 0.12f) / (ClearDuration - 0.54f));
                    float u = zip * zip;
                    if (ft.gameObject.activeSelf != (zip < 1f)) ft.gameObject.SetActive(zip < 1f);
                    Vector3 start = sh.FlowerStarts[f];
                    Vector3 control = Vector3.Lerp(start, sh.PotLocalPos, 0.46f) + sh.FlowerScatter[f];
                    ft.localPosition = EvalQuadBezier(start, control, sh.PotLocalPos, u);
                    ft.localScale = Vector3.one * (sh.FlowerScales[f] * (1f + 0.28f * pop) * Mathf.Lerp(1f, 0.24f, zip));
                }

                float intake = Mathf.InverseLerp(0.50f, ClearDuration, sh.Elapsed);
                // Swell pot & brighten flash halo as flowers pour in
                if (sh.PotTransform != null)
                {
                    float swell = 1f + 0.07f * Mathf.Sin(intake * Mathf.PI);
                    sh.PotTransform.localPosition = Vector3.up * (ShelfSeatY + (sh.PotLocalPos.y - ShelfSeatY) * swell);
                    sh.PotTransform.localScale = new Vector3(Mathf.Min(swell, MaxBasketWidthPulse), swell, 1f) * sh.PotBaseScale;
                }
                if (sh.FlashHaloSr != null)
                {
                    float haloScale = Mathf.Lerp(0.6f, 2.1f, intake);
                    sh.FlashHaloSr.transform.localScale = Vector3.one * haloScale;
                    Color c = sh.FlashHaloSr.color;
                    sh.FlashHaloSr.color = new Color(c.r, c.g, c.b, Mathf.Sin(intake * Mathf.PI) * 0.85f);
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
                    if (rf.OnArrived != null) rf.OnArrived.Invoke();
                    else OnRankCollectArrived?.Invoke(1);
                    if (rf.Root != null) Destroy(rf.Root);
                    _rankFlights.RemoveAt(i);
                }
            }
        }

        private void StepSunlight(float dt)
        {
            if (_sunlightClock < 0f) return;
            _sunlightClock += dt;
            _sunlightMat?.SetFloat("_Clock", _sunlightClock);
            // Godot sunlight_fx.gd smoothstep envelope: fade-in 0.35s, hold until 2.52s, fade-out until 3.40s
            float fadeIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_sunlightClock / 0.35f));
            float fadeOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_sunlightClock - 2.52f) / 0.88f));
            _sunlightMat?.SetFloat("_Envelope", fadeIn * fadeOut);
            float meltP = Mathf.Clamp01((_sunlightClock - 0.35f) / 2.0f);
            foreach (var rig in _rigs)
            {
                if (!rig.Thawing) continue;
                if (rig.PotMeltMat != null)
                    rig.PotMeltMat.SetFloat("_MeltProgress", meltP);
                if (meltP >= 1f || rig.PotMeltMat == null)
                {
                    rig.Thawing = false;
                    rig.PotIceSr.gameObject.SetActive(false);
                }
            }
            if (_sunlightClock >= 3.45f)
            {
                _sunlightClock = -1f;
                if (_sunlightQuad != null) _sunlightQuad.SetActive(false);
            }
        }

        private void HandlePointerInput()
        {
            if (IsUndoing) return;
            if (_lastSnapshot == null || _lastSnapshot.IsWon || _lastSnapshot.ShowTutorialIntro ||
                _lastSnapshot.GuidedBooster != BoosterLesson.None || _introMotion != null || boardCamera == null)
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
                    if (_lastSnapshot.IsTutorialLevel)
                    {
                        bool picking = col.SlotId == _lastSnapshot.HintFromSlot && hitCut >= _lastSnapshot.HintCut;
                        bool placing = _selectedSlot >= 0 && col.SlotId == _lastSnapshot.HintToSlot;
                        if (!picking && !placing)
                        {
                            AudioService.Instance.PlaySfx("move_rejected");
                            return;
                        }
                        if (picking) hitCut = _lastSnapshot.HintCut;
                    }
                    if (col.IsLocked)
                    {
                        if (hitColIdx >= 0 && hitColIdx < _rigs.Count && _rigs[hitColIdx].WoodDoorLock != null)
                            _rigs[hitColIdx].WoodDoorLock.PlayRejectShake();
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

                        AudioService.Instance.PlaySfx(AudioService.FruitSound(col.Flowers.Length - hitCut, true));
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
                        srcRig.RopeView.Feedback.SetPull(FirstItemPx + _dragCutIndex * srcRig.SlotStepPx, pullPx, 0.30f);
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
                                Vector3 homeSlot = r.Root.transform.position + new Vector3(0f, -(FirstItemPx + cut * r.SlotStepPx) / _ppu, 0f);
                                SpawnFlightVisual(segColors, segCov, releaseGhostPos, homeSlot, 0.12f, 0.08f, 1f, 1f, false,
                                    src, cut, len, () =>
                                    {
                                        AudioService.Instance.PlaySfx(AudioService.FruitSound(len, false), .65f);
                                        TriggerLandingBounce(r, cut, len);
                                    });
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
                if (_rigs[i].RefillHoldTimer > 0f) continue;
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
                if (_rigs[i].RefillHoldTimer > 0f) continue;
                if (_lastSnapshot.IsTutorialLevel && col.SlotId != _lastSnapshot.HintToSlot) continue;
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
                    fg.transform.localScale = Vector3.one * ((_flowerTargetWorld * mult) / Mathf.Max(0.2f, sp.bounds.size.x));
                }

                AddShadow(sr, 81, 0.055f);
                if (!covered) sr.sharedMaterial = GetItemRim(sp, col.Flowers[i]);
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
            _sunlightClock = -1f;
            if (_sunlightQuad != null) _sunlightQuad.SetActive(false);

            for (int i = _completionShows.Count - 1; i >= 0; i--)
                if (_completionShows[i].Root != null) Destroy(_completionShows[i].Root);
            _completionShows.Clear();
            _pendingQuotaSlots.Clear();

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
