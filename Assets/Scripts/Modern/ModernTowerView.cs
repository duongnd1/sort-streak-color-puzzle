using System;
using System.Collections;
using System.Collections.Generic;
using SortStreak.Polish;
using SortStreak.Tower;
using Spine;
using Spine.Unity;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SortStreak.Modern
{
    // One static UI mesh in scroll-content coordinates. Branch tops coincide with chest bases.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class OrchardTreeGraphic : MaskableGraphic
    {
        public TowerPassLayoutMath Track;
        // The same anchor drives the leaf cradle, chest button and glint.
        public static float ChestX(int floor) => 531f + 119f*Mathf.Sin(floor*2.34f-1.23f);

        static readonly Color32[] Stem = {
            new Color32(21,99,34,255), new Color32(31,135,30,255),
            new Color32(62,167,27,255), new Color32(103,196,29,255),
            new Color32(145,216,40,255), new Color32(185,236,71,255)
        };
        static readonly Color32[] Shoot = {
            new Color32(45,140,24,255), new Color32(151,222,42,255),
            new Color32(115,201,25,255), new Color32(54,153,17,255), new Color32(31,121,20,255)
        };
        static readonly Color32[] Leaf = {
            new Color32(77,153,18,255), new Color32(171,226,35,255),
            new Color32(216,246,73,255), new Color32(103,183,15,255),
            new Color32(55,149,24,255), new Color32(22,105,33,255)
        };
        static readonly Color32[] Shade = {new Color32(9,68,18,0),new Color32(9,68,18,106),new Color32(9,68,18,0)};

        // Adjacent helical turns share their end rows. Round the silhouette between seams
        // and light the upper left of each coil while shading the overlapping edge.
        static void DrawStalk(VertexHelper mesh, float bottom)
        {
            const int turns=17, rows=24, cols=34;
            for(int i=0;i<=turns*rows;i++)
            {
                float t=i/(float)rows;
                float bulge=Mathf.Sin(Mathf.PI*(i%rows)/rows);
                float y=Mathf.Lerp(884,bottom,t/turns);
                float bend=23*Mathf.Sin(t*1.37f)+9*Mathf.Sin(t*2.7f);
                float radius=228+48*Mathf.Sqrt(bulge)+13*Mathf.Cos(t*1.74f);
                float pitch=(154+25*Mathf.Sin(t*1.43f))*Mathf.Clamp01(turns-t);
                for(int j=0;j<=cols;j++)
                {
                    float u=j*2f/cols-1f;
                    float x=527+bend+radius*u;
                    float light=Mathf.Sqrt(Mathf.Max(0,1-u*u));
                    float intensity=(.12f+.72f*Mathf.Pow(bulge,.64f))*light
                        +.15f*(1-u)*bulge-.08f*u;
                    float band=Mathf.Clamp01(intensity)*(Stem.Length-1);
                    int k=Mathf.Min((int)band,Stem.Length-2);
                    var shade=Color32.Lerp(Stem[k],Stem[k+1],band-k);
                    int v=mesh.currentVertCount;
                    mesh.AddVert(new Vector3(x,-y+pitch*(u+.12f*Mathf.Sin(3*u)),0),shade,Vector2.zero);
                    if(i==0 || j==0) continue;
                    mesh.AddTriangle(v-cols-2,v-cols-1,v);
                    mesh.AddTriangle(v-cols-2,v,v-1);
                }
            }
        }

        static void DrawLeaf(VertexHelper mesh,Vector2 root,Vector2 tip,float width)
        {
            var delta=tip-root;
            var normal=new Vector2(-delta.y,delta.x).normalized;
            if(normal.y<0) normal=-normal;
            Vector2 Spine(float t) => root+delta*t+Vector2.down*(width*.43f*Mathf.Sin(Mathf.PI*t));
            float Radius(float t) => width*Mathf.Pow(Mathf.Max(0,Mathf.Sin(Mathf.PI*t)),.68f);
            Strip(mesh,16,t=>Spine(t)-normal*Radius(t),t=>Spine(t)+normal*Radius(t),Leaf);
        }

        static void DrawTendril(VertexHelper mesh, Vector2 start, Vector2 a, Vector2 b, Vector2 end, float width)
        {
            Vector2 Path(float t)
            {
                float u=1-t;
                return u*u*u*start+3*u*u*t*a+3*u*t*t*b+t*t*t*end;
            }
            float sign = end.x>start.x ? 1f : -1f;
            Vector2 Rim(float t)
            {
                float u=1-t;
                Vector2 tangent=(u*u*(a-start)+2*u*t*(b-a)+t*t*(end-b)).normalized;
                return new Vector2(-tangent.y,tangent.x)*(sign*width*Mathf.Pow(u,.69f));
            }
            Strip(mesh,36,t=>Path(t)-Rim(t)+Vector2.up*7,t=>Path(t)+Rim(t)*1.7f+Vector2.up*7,Shade);
            Strip(mesh,36,t=>Path(t)-Rim(t),t=>Path(t)+Rim(t),Shoot);
        }

        // A curved, tapered strip with a highlight and a shaded edge.
        static void Strip(VertexHelper mesh, int steps, Func<float,Vector2> start,
            Func<float,Vector2> end, Color32[] colors)
        {
            int n = colors.Length;
            for (int i=0; i<=steps; i++)
            {
                float t = i/(float)steps;
                Vector2 a = start(t), b = end(t);
                for (int j=0; j<n; j++)
                {
                    Vector2 p = Vector2.Lerp(a,b,j/(float)(n-1));
                    int k = mesh.currentVertCount;
                    mesh.AddVert(new Vector3(p.x,-p.y,0),colors[j],Vector2.zero);
                    if (i==0 || j==0) continue;
                    mesh.AddTriangle(k-n-1,k-n,k);
                    mesh.AddTriangle(k-n-1,k,k-1);
                }
            }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (Track == null) return;
            float origin = Track.OriginY();
            DrawStalk(mesh,origin+310f);
            for(int i=0;i<Track.Entries.Length;i++)
            {
                float y=Track.FloorY(i);
                float x=ChestX(i);
                var seat=new Vector2(x,y+28);
                float side=x<527 ? 1f : -1f;
                // Taper the shoot back into the stalk rather than extending a rigid shelf.
                Vector2 Offset(float dx,float dy) => seat + new Vector2(side*dx,dy);
                float curl=18f*Mathf.Sin(i*1.73f);
                DrawTendril(mesh,seat,Offset(40,202+curl),Offset(298,79+curl),Offset(173,47+curl),31);
                DrawTendril(mesh,seat,Offset(-178,36),Offset(-215,-127),Offset(-151,-90),20);
                DrawLeaf(mesh,seat,new Vector2(x-170,y-16),39);
                DrawLeaf(mesh,seat,new Vector2(x+174,y-29),42);
                DrawLeaf(mesh,seat,new Vector2(x+side*46,y+77),24);
                Strip(mesh,18,t=>new Vector2(x-130+260*t,y-21*Mathf.Sin(Mathf.PI*t)),
                    t=>new Vector2(x-130+260*t,y+32*Mathf.Sin(Mathf.PI*t)),Shade);

                // Small paired shoots on alternating outer edges.
                float edge=527+side*(225+13*Mathf.Sin(i*3.4f));
                var bud=new Vector2(edge,y+127);
                DrawTendril(mesh,bud,bud+new Vector2(side*121,-82),bud+new Vector2(side*105,35),bud+new Vector2(side*62,-2),13);
                DrawLeaf(mesh,bud,bud+new Vector2(side*69,-47),23);
                DrawLeaf(mesh,bud,bud+new Vector2(side*18,-74),20);
            }

            // Tiered foliage with round lobes, shaded below and sunlit above.
            for(int layer=0;layer<3;layer++)
            {
                int count = 6-layer;
                for(int i=0;i<count;i++)
                {
                    float x = 527f+(i-(count-1)*.5f)*137f, y = 946f-layer*161f+55f*Mathf.Cos(i*2.3f+layer);
                    Strip(mesh,32,t=>{
                        float a = Mathf.PI*t;
                        return new Vector2(x-169*Mathf.Cos(a),y-161*Mathf.Sin(a));
                    },t=>new Vector2(x-169*Mathf.Cos(Mathf.PI*t),y+146*Mathf.Sin(Mathf.PI*t)),
                    new[] {new Color32(205,247,64,255),new Color32(140,214,32,255),
                        new Color32(62,168,33,255),new Color32(23,125,39,255),new Color32(13,87,48,255)});
                }
            }
        }
    }

    /// <summary>
    /// uGUI and Spine tower with a fruit tree or masonry track.
    /// - Exact 1080-wide left-top coordinate space (FloorPitch=500, TopPadding=1640, BottomPadding=650, ContentHeight=7290)
    /// - Progress rail at X=108 and 260px Spine chests seated on the branch at each milestone.
    /// - Exact scrolling Title (scrolls with tower top) + pinned Analog Clock Countdown + Info/Close + Blue 9-sliced CTA
    /// - Exact TowerBird bounds-fitted 205px companion at X=896 + 3 parallax drifting clouds + seamless sky-to-orchard gradient
    /// - Dual theme support: FruitSwipeArt ("FRUIT TREE") & GodotFlower ("BLOOM TOWER").
    /// </summary>
    public sealed class ModernTowerView : MonoBehaviour
    {
        private const string FruitTowerArt = "FruitSwipeArt/Sprites/UI/Tower/";
        private const string PlayHudArt = "FruitSwipeArt/Sprites/UI/PlayHud/";

        public event Action OnCloseClicked;
        public event Action OnPlayChallengeClicked;
        public event Func<string, string, bool> OnClaimRewardRequested;
        public event Action OnIntroClosed;
        public event Action OnCompleteNextLevelClicked;

        private sealed class FloorView
        {
            public int Index;
            public BloomTowerTier Tier;
            public RectTransform Root;
            public Image BadgeImg;
            public TMP_Text BadgeNum;
            public RectTransform ChestHitRt;
            public SkeletonGraphic ChestSpine;
            public Button ChestBtn;
            public TowerRewardState State = (TowerRewardState)(-1);
        }

        private RectTransform _root;
        private Transform _worldFxRoot;
        private BoardVisualTheme _theme = BoardVisualTheme.FruitSwipeArt;

        // Scroll Track
        private ScrollRect _scrollRect;
        private RectTransform _contentRt;
        private RectTransform _trackViewportRt;
        private RawImage _skyGradientImg;
        private Texture2D _skyGradientTex;
        private Image _bottomBgImg;

        // Clouds (exact Godot tower_pass_preview_visuals.tres anchors & TowerPassTrack drift)
        private readonly Image[] _cloudImgs = new Image[3];
        private readonly Vector2[] _cloudAnchors = { new Vector2(-205f, 0.18f), new Vector2(-430f, 0.50f), new Vector2(-215f, 0.74f) };
        private readonly float[] _cloudPeriods = { 9.0f, 12.0f, 10.0f };
        private readonly float[] _cloudDists = { -130f, -170f, -110f };
        private readonly float[] _cloudDelays = { 0.0f, 0.5f, 1.0f };
        private const float CloudScale = 0.65f;
        private const float CloudParallax = 0.35f;

        // Tower Structure & Decorations
        private Image _towerBaseImg;
        private RectTransform _tree;
        private readonly List<RectTransform> _branchStars = new List<RectTransform>();
        private Image _towerTopImg;
        private readonly List<Image> _towerMidImgs = new List<Image>();
        private readonly Image[] _bottomDecoImgs = new Image[3];
        private readonly List<Image> _bodyDecoImgs = new List<Image>();

        // Exact Godot body_decoration config (6 placements)
        private static readonly int[] BodyDecoTexIdx = { 1, 2, 4, 3, 4, 2 };
        private static readonly int[] BodyDecoFloorIndices = { 0, 1, 3, 6, 7, 9 };
        private static readonly Rect[] BodyDecoRects =
        {
            new Rect(-10f, 200f, 286.64f, 147.99f),
            new Rect(-20f, -170f, 278.02f, 182.47f),
            new Rect(0f, -350f, 284.48f, 400.86f),
            new Rect(0f, 100f, 260.0f, 268.56f),
            new Rect(0f, -350f, 284.48f, 400.86f),
            new Rect(-20f, 0f, 278.02f, 182.47f),
        };
        private static readonly Rect[] BottomDecoRects =
        {
            new Rect(55f, 475.18f, 178.76f, 164.82f),
            new Rect(260f, 560.66f, 161.54f, 71.34f),
            new Rect(415f, 360.56f, 203.36f, 239.44f),
        };

        // Progress Rail (exact Godot metrics)
        private const float RailX = 108f;
        private const float RailWidth = 93.05f;
        private const float RailFillWidth = 65.32f;
        private const float CompanionCenterX = 896f;
        private const float ChestCenterX = 436f;
        private const float ChestWidth = 260f;

        private Image _railTrackImg;
        private RectTransform _railFillRt;
        private Image _railFillImg;
        private Image _zeroNodeImg;
        private readonly List<Image> _gridLines = new List<Image>();
        private readonly List<FloorView> _floors = new List<FloorView>();

        // Companion Bird
        private RectTransform _birdSlotRt;
        private SkeletonGraphic _birdSpine;

        // Scrolling Header & Pinned Controls
        private RectTransform _titleRt;
        private Image _titleImg;
        private GameObject _fruitTreeLogo;
        private TMP_Text _introTitle;
        private RectTransform _countdownRt;
        private TMP_Text _countdownText;
        private RectTransform _clockHandRt;
        private Button _infoBtn;
        private Button _closeBtn;
        private Button _playBtn;
        private RectTransform _infoBtnRt;
        private RectTransform _closeBtnRt;
        private RectTransform _playBtnRt;
        private float _topSafeInset;
        private float _lastBannerSlot;
        private Rect _lastSafeArea;
        private Vector2 _lastScreenSize;
        private Image _playBtnImg;
        private Sprite _slicedBlueBtnSp;
        private TMP_Text _playBtnText;

        // Reward Tooltip & Toast
        private RectTransform _tooltipRoot;
        private RectTransform _tooltipCard;
        private RectTransform _tooltipItemsRow;
        private Coroutine _tooltipPopRoutine;
        private CanvasGroup _toastGroup;
        private TMP_Text _toastText;

        // Sub-dialogs: Intro & Complete
        private RectTransform _introRoot;
        private CanvasGroup _introGroup;
        private RectTransform _introCard;
        private Sprite _introPanelSprite;
        private Image _introBreakImg;
        private Image _introRewardsImg;
        private TMP_Text _introLine2Text;

        private RectTransform _completeRoot;
        private CanvasGroup _completeGroup;
        private SkeletonGraphic _completeBirdSpine;
        private float _completeBirdTimer;

        // Runtime State
        private TowerPassLayoutMath _layout;
        private BloomTowerState _state;
        private float _displayProgress;
        private bool _busyAnimating;
        private Coroutine _activeRoutine;
        private float _cloudClock;
        private float _countdownTick;
        private static Material _outlineMat;
        private static Material _blueOutlineMat;
        private static Material _tooltipQtyOutlineMat;

        public bool IsVisible => _root != null && _root.gameObject.activeSelf;

        private TowerPassLayoutMath EnsureLayout()
        {
            if (_layout == null || _layout.Entries == null || _layout.Entries.Length == 0)
                _layout = new TowerPassLayoutMath(BloomTowerRules.Tiers, 1640f, 650f, 500f);
            return _layout;
        }

        public void Build(Transform canvasParent, Transform worldFxRoot)
        {
            if (_root != null) return;
            _worldFxRoot = worldFxRoot;
            EnsureLayout();

            var rootGo = new GameObject("ModernTowerView", typeof(RectTransform), typeof(Image));
            rootGo.transform.SetParent(canvasParent, false);
            _root = rootGo.GetComponent<RectTransform>();
            Stretch(_root);
            rootGo.GetComponent<Image>().color = new Color(0.28f, 0.67f, 0.96f, 1f);

            BuildScrollTrack();
            BuildHeaderAndFooter();
            BuildRewardTooltip();
            BuildToast();
            BuildIntroDialog();
            BuildCompleteDialog();

            ApplyTheme(_theme);
            _root.gameObject.SetActive(false);
        }

        private void BuildScrollTrack()
        {
            var vpGo = new GameObject("TrackViewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
            vpGo.transform.SetParent(_root, false);
            _trackViewportRt = vpGo.GetComponent<RectTransform>();
            Stretch(_trackViewportRt);
            vpGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);

            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.transform.SetParent(_trackViewportRt, false);
            _contentRt = contentGo.GetComponent<RectTransform>();
            _contentRt.anchorMin = new Vector2(0f, 1f);
            _contentRt.anchorMax = new Vector2(1f, 1f);
            _contentRt.pivot = new Vector2(0.5f, 1f);
            _contentRt.anchoredPosition = Vector2.zero;
            _contentRt.sizeDelta = new Vector2(0f, _layout.ContentHeight);

            _scrollRect = vpGo.AddComponent<ScrollRect>();
            _scrollRect.viewport = _trackViewportRt;
            _scrollRect.content = _contentRt;
            _scrollRect.horizontal = false;
            _scrollRect.vertical = true;
            _scrollRect.movementType = ScrollRect.MovementType.Clamped;
            _scrollRect.decelerationRate = 0.12f;
            _scrollRect.scrollSensitivity = 60f;
            _scrollRect.onValueChanged.AddListener(_ => UpdateScrollDrivenElements());

            // 1. Continuous Full-Height Sky Gradient (deep royal sky at top -> pale sunny sky at bottom, matching Godot Images 2 & 3!)
            var skyGo = new GameObject("SkyGradient", typeof(RectTransform), typeof(RawImage));
            skyGo.transform.SetParent(_contentRt, false);
            var skyRt = skyGo.GetComponent<RectTransform>();
            Stretch(skyRt);
            _skyGradientImg = skyGo.GetComponent<RawImage>();
            _skyGradientImg.raycastTarget = false;
            _skyGradientTex = CreateSkyGradientTexture();
            _skyGradientImg.texture = _skyGradientTex;

            // 2. Full-Width Bottom Meadow / Orchard Backdrop anchored edge-to-edge to very bottom of content (ZERO box borders!)
            _bottomBgImg = CreateTopLeftRectImg("BottomBackground", _contentRt, new Rect(0f, _layout.ContentHeight - 1340f, 1080f, 1340f));

            // 3. Three Parallax Drifting Clouds (exact Godot tower_pass_track.gd)
            for (int c = 0; c < 3; c++)
            {
                _cloudImgs[c] = CreateTopLeftRectImg($"Cloud_{c}", _contentRt, new Rect(500f, 1000f, 400f, 180f));
                _cloudImgs[c].preserveAspect = true;
            }

            // 4. Back Bottom Bush (drawn BEHIND tower base)
            float originY = _layout.OriginY();
            var backR = BottomDecoRects[2];
            _bottomDecoImgs[2] = CreateTopLeftRectImg("BottomDecoBack", _contentRt,
                new Rect(backR.x, originY + backR.y, backR.width, backR.height));
            _bottomDecoImgs[2].preserveAspect = true;

            // 5. Tower Masonry Stack (10 middle arch tiles, left edge = -99.2 bleeding flush off left border!)
            float wallTop = _layout.TopPadding;
            for (int i = 0; i < _layout.Entries.Length; i++)
            {
                float tileY = wallTop + i * _layout.FloorPitch - 5.75f;
                var mid = CreateTopLeftRectImg($"TowerMid_{i}", _contentRt, new Rect(-99.20f, tileY, 714.08f, 505.75f));
                _towerMidImgs.Add(mid);
            }

            // 6. Tower Top Turret (aligned flush with pillar neck!)
            _towerTopImg = CreateTopLeftRectImg("TowerTop", _contentRt, new Rect(-335.15f, wallTop - 1630.60f, 831.10f, 1630.60f));

            // 7. Tower Base Pedestal (bleeding off left edge -304.66, balustrade sitting right behind the '0' badge!)
            _towerBaseImg = CreateTopLeftRectImg("TowerBase", _contentRt, new Rect(-304.66f, originY - 57.47f, 826.87f, 678.88f));
            BuildOrchardTree();

            // 8. Front Bottom Bushes (drawn in front of tower base)
            for (int d = 0; d < 2; d++)
            {
                var r = BottomDecoRects[d];
                _bottomDecoImgs[d] = CreateTopLeftRectImg($"BottomDecoFront_{d}", _contentRt,
                    new Rect(r.x, originY + r.y, r.width, r.height));
                _bottomDecoImgs[d].preserveAspect = true;
            }

            // 9. Six Body Vine/Flower Decorations (exact Godot positions, drawn BEHIND rail & badges!)
            for (int b = 0; b < BodyDecoRects.Length; b++)
            {
                int fIdx = BodyDecoFloorIndices[b];
                float fy = _layout.FloorY(fIdx);
                var r = BodyDecoRects[b];
                var deco = CreateTopLeftRectImg($"BodyDeco_{b}", _contentRt, new Rect(r.x, fy + r.y, r.width, r.height));
                deco.preserveAspect = true;
                _bodyDecoImgs.Add(deco);
            }

            // 10. Left Vertical Progress Rail (rail_x = 108, rail_width = 93.05, rail_fill_width = 65.32)
            float topY = _layout.FloorY(_layout.Entries.Length - 1);
            float railH = Mathf.Max(100f, originY - topY);
            _railTrackImg = CreateTopLeftRectImg("ProgressRailBg", _contentRt,
                new Rect(RailX - RailWidth * 0.5f, topY, RailWidth, railH));

            // Step divider grid lines along the rail
            for (int i = 0; i < _layout.Entries.Length; i++)
            {
                int steps = _layout.GridCount(i);
                for (int s = 1; s < steps; s++)
                {
                    float gy = _layout.GridLineY(i, s);
                    var gl = CreateTopLeftRectImg($"Grid_{i}_{s}", _contentRt,
                        new Rect(RailX - RailFillWidth * 0.5f, gy - 3f, RailFillWidth, 6f));
                    gl.color = new Color(1f, 1f, 1f, 0.55f);
                    _gridLines.Add(gl);
                }
            }

            // Golden Progress Fill (grows upward from OriginY!)
            var fillGo = new GameObject("ProgressRailFill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(_contentRt, false);
            _railFillRt = fillGo.GetComponent<RectTransform>();
            _railFillRt.anchorMin = new Vector2(0f, 1f);
            _railFillRt.anchorMax = new Vector2(0f, 1f);
            _railFillRt.pivot = new Vector2(0.5f, 0f);
            _railFillRt.anchoredPosition = new Vector2(RailX, -originY);
            _railFillRt.sizeDelta = new Vector2(RailFillWidth, 0f);
            _railFillImg = fillGo.GetComponent<Image>();
            _railFillImg.raycastTarget = false;

            // Zero Node Badge centered at (108, OriginY)
            _zeroNodeImg = CreateTopLeftCenteredImg("ZeroNode", _contentRt, new Vector2(RailX, originY), new Vector2(136f, 140f));
            _zeroNodeImg.preserveAspect = true;
            CreateTmp("ZeroNum", _zeroNodeImg.transform, new Vector2(0f, 2f), new Vector2(116f, 84f), "0", 54, Color.white, true);

            // 11. Ten milestone floors with a rail badge and a tappable chest.
            for (int i = 0; i < _layout.Entries.Length; i++)
            {
                var tier = _layout.Entries[i];
                float fy = _layout.FloorY(i);
                bool isTopRed = i >= _layout.Entries.Length - 2;

                var fGo = new GameObject($"Floor_{tier.Threshold}", typeof(RectTransform));
                fGo.transform.SetParent(_contentRt, false);
                var fRt = fGo.GetComponent<RectTransform>();
                fRt.anchorMin = new Vector2(0f, 1f);
                fRt.anchorMax = new Vector2(0f, 1f);
                fRt.pivot = new Vector2(0f, 1f);
                fRt.anchoredPosition = new Vector2(0f, -fy);
                fRt.sizeDelta = new Vector2(1080f, _layout.FloorPitch);

                // Milestone Badge centered at (RailX, 0) in floor space -> (108, fy)
                Vector2 badgeSz = isTopRed ? new Vector2(154f, 152f) : new Vector2(136f, 140f);
                var badgeImg = CreateTopLeftCenteredImg("Badge", fRt, new Vector2(RailX, 0f), badgeSz);
                badgeImg.preserveAspect = true;
                var numTxt = CreateTmp("Num", badgeImg.transform, new Vector2(0f, isTopRed ? -4f : 2f), new Vector2(124f, 86f), tier.Id, 52, Color.white, true);

                // The button and Spine chest share a bottom pivot at the reward level.
                var chestGo = new GameObject("Chest", typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion));
                chestGo.transform.SetParent(fRt, false);
                var chestRt = chestGo.GetComponent<RectTransform>();
                chestRt.anchorMin = new Vector2(0f, 1f);
                chestRt.anchorMax = new Vector2(0f, 1f);
                chestRt.pivot = new Vector2(0.5f, 0f); // bottom-center pivot right on the shelf ledge!
                chestRt.anchoredPosition = new Vector2(ChestCenterX, 0f);
                chestRt.sizeDelta = new Vector2(ChestWidth, 250f);
                chestGo.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.004f);

                // Real Spine 4.2 Chest (tower_treasure_box) fitted 1:1 via bx14 slot bounds to exact ChestWidth=260!
                string skinName = BloomTowerRules.ChestSkinFor(tier.Threshold);
                var chestSpine = GodotSpineHelper.SpawnUI("tower_treasure_box", chestRt, Vector2.zero, 1f, "待机", true);
                if (chestSpine != null)
                {
                    ApplyCombinedChestSkin(chestSpine, skinName);
                    FitChestSpineToLedge(chestSpine, skinName, ChestWidth);
                    chestSpine.raycastTarget = false;
                }

                string capturedId = tier.Id;
                var btn = chestGo.GetComponent<Button>();
                btn.onClick.AddListener(() => HandleChestTapped(capturedId));

                _floors.Add(new FloorView
                {
                    Index = i,
                    Tier = tier,
                    Root = fRt,
                    BadgeImg = badgeImg,
                    BadgeNum = numTxt,
                    ChestHitRt = chestRt,
                    ChestSpine = chestSpine,
                    ChestBtn = btn
                });
            }

            // 12. Companion Bird (tower_bird Spine) bounds-fitted cleanly to 205x205 at X=896!
            var birdGo = new GameObject("CompanionBirdSlot", typeof(RectTransform));
            birdGo.transform.SetParent(_contentRt, false);
            _birdSlotRt = birdGo.GetComponent<RectTransform>();
            _birdSlotRt.anchorMin = new Vector2(0f, 1f);
            _birdSlotRt.anchorMax = new Vector2(0f, 1f);
            _birdSlotRt.pivot = new Vector2(0.5f, 0.5f);
            _birdSlotRt.anchoredPosition = new Vector2(CompanionCenterX, -(originY - 36f));
            _birdSlotRt.sizeDelta = new Vector2(210f, 210f);
            _birdSpine = GodotSpineHelper.SpawnUI("tower_bird", _birdSlotRt, Vector2.zero, 1f, "idle_fly", true);
            if (_birdSpine != null)
            {
                FitBirdSpineToBox(_birdSpine, 205f);
                _birdSpine.raycastTarget = false;
            }
        }

        private void BuildOrchardTree()
        {
            var tree = new GameObject("MagicFruitTree",typeof(RectTransform),typeof(CanvasRenderer),typeof(OrchardTreeGraphic));
            _tree = tree.GetComponent<RectTransform>();
            _tree.SetParent(_contentRt,false);
            SetTopLeftRect(_tree,new Rect(0,0,1080,_layout.ContentHeight));
            var wood = tree.GetComponent<OrchardTreeGraphic>();
            wood.Track = _layout;
            wood.raycastTarget = false;

            void Decor(string key, float x, float y, float w, float h, float angle=0)
            {
                var img = CreateTopLeftCenteredImg(key,_tree,new Vector2(x,y),new Vector2(w,h));
                img.rectTransform.localRotation = Quaternion.Euler(0,0,angle);
                GodotThemeCatalog.ApplySprite(img,GodotThemeCatalog.LoadResourceSprite(FruitTowerArt+key),Color.clear,true);
            }
            Decor("fruit_bottom_deco_3",778,901,395,201,-9);
            Decor("fruit_body_deco_2",384,995,465,206,12);
            Decor("fruit_body_deco_4",805,1080,191,186,-12);
            Decor("fruit_body_deco_1",233,793,174,285,-17);
            Decor("fruit_bottom_deco_3",504,665,365,187,12);
            Decor("fruit_bottom_deco_3",692,_layout.OriginY()+277,459,230);
            Decor("fruit_bottom_deco_3",348,_layout.OriginY()+285,424,212);
            for (int i=0;i<_layout.Entries.Length;i++)
            {
                float y = _layout.FloorY(i);
                float x = OrchardTreeGraphic.ChestX(i);
                var glint = CreateTopLeftCenteredImg("StarGlint",_tree,new Vector2(x+148,y-52),new Vector2(73,76));
                glint.sprite = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/VFX/part_sparkle_4pt");
                _branchStars.Add(glint.rectTransform);
            }
        }

        private void BuildFruitTreeLogo()
        {
            _fruitTreeLogo = new GameObject("FruitTreeLogo",typeof(RectTransform));
            var logo = _fruitTreeLogo.GetComponent<RectTransform>();
            logo.SetParent(_titleRt,false);
            Stretch(logo);
            var plaque = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/header_wood_plaque");
            void Word(string word, float y, float width, Color top, Color bottom, Color bevel)
            {
                var board = CreateCenteredImg("WoodPlaque",logo,new Vector2(0,y),new Vector2(width,164));
                board.sprite = plaque;
                board.preserveAspect = false;
                board.color = new Color32(131,64,25,255);
                TMP_Text Lettering(string layer,float offset,Color tint)
                {
                    var label = CreateTmp(word+layer,logo,new Vector2(0,y+offset),new Vector2(width-88,134),word,132,tint,true);
                    label.textWrappingMode = TextWrappingModes.NoWrap;
                    label.enableAutoSizing = true;
                    label.fontSizeMin = 54;
                    label.fontSizeMax = 132;
                    return label;
                }
                Lettering("Depth",-5,bevel);
                var face = Lettering("Face",3,Color.white);
                face.enableVertexGradient = true;
                face.colorGradient = new VertexGradient(top,top,bottom,bottom);
            }
            Word("TREE",-64,498,new Color32(255,249,99,255),new Color32(255,173,6,255),new Color32(199,87,5,255));
            Word("FRUIT",65,468,Color.white,new Color32(255,226,175,255),new Color32(209,131,57,255));
            var grapes = CreateCenteredImg("GrapeVine",logo,new Vector2(-239,4),new Vector2(112,62));
            grapes.sprite = GodotThemeCatalog.LoadResourceSprite(FruitTowerArt+"fruit_body_deco_2");
            var berries = CreateCenteredImg("Strawberries",logo,new Vector2(227,-109),new Vector2(136,70));
            berries.sprite = GodotThemeCatalog.LoadResourceSprite(FruitTowerArt+"fruit_bottom_deco_3");
        }

        private void BuildHeaderAndFooter()
        {
            // 1. Scrolling Title Banner (1:1 Godot TowerPass._update_header_scroll: rides the top of the tower, off-screen when at bottom!)
            var titleGo = new GameObject("TitleBanner", typeof(RectTransform), typeof(Image));
            titleGo.transform.SetParent(_root, false);
            _titleRt = titleGo.GetComponent<RectTransform>();
            _titleRt.anchorMin = new Vector2(0.5f, 1f);
            _titleRt.anchorMax = new Vector2(0.5f, 1f);
            _titleRt.pivot = new Vector2(0.5f, 1f);
            _titleRt.anchoredPosition = new Vector2(26f, -44f);
            _titleRt.sizeDelta = new Vector2(510f, 312f);
            _titleImg = titleGo.GetComponent<Image>();
            _titleImg.preserveAspect = true;
            _titleImg.raycastTarget = false;
            BuildFruitTreeLogo();

            // 2. Pinned Analog Clock Countdown Pill (stays cleanly pinned at top center when scrolled down, sits under Title at top!)
            var cdGo = new GameObject("CountdownGroup", typeof(RectTransform));
            cdGo.transform.SetParent(_root, false);
            _countdownRt = cdGo.GetComponent<RectTransform>();
            _countdownRt.anchorMin = new Vector2(0.5f, 1f);
            _countdownRt.anchorMax = new Vector2(0.5f, 1f);
            _countdownRt.pivot = new Vector2(0.5f, 1f);
            _countdownRt.anchoredPosition = new Vector2(0f, -44f);
            _countdownRt.sizeDelta = new Vector2(316f, 68f);

            var pillGo = new GameObject("PillBg", typeof(RectTransform), typeof(Image));
            pillGo.transform.SetParent(_countdownRt, false);
            var pillRt = pillGo.GetComponent<RectTransform>();
            pillRt.anchorMin = new Vector2(0.5f, 0.5f);
            pillRt.anchorMax = new Vector2(0.5f, 0.5f);
            pillRt.anchoredPosition = new Vector2(18f, 0f);
            pillRt.sizeDelta = new Vector2(276f, 58f);
            var pillImg = pillGo.GetComponent<Image>();
            GodotThemeCatalog.ApplySprite(pillImg,
                GodotThemeCatalog.GetGodotSprite("common_rank_img_finishpage_clock_time_bg", "common_rank_home_ranks_countdown_bg"),
                new Color(0.18f, 0.24f, 0.42f, 0.88f), false);
            pillImg.raycastTarget = false;

            // Analog clock overlapping left end of countdown pill (1:1 Godot ActivityCountdown!)
            var clkBg = CreateCenteredImg("ClockBg", _countdownRt, new Vector2(-118f, 0f), new Vector2(82f, 82f));
            GodotThemeCatalog.ApplySprite(clkBg, GodotThemeCatalog.GetGodotSprite("common_rank_img_finishpage_clock_bg"), new Color(0.95f, 0.72f, 0.16f, 1f), true);
            var clkBoard = CreateCenteredImg("ClockBoard", clkBg.transform, Vector2.zero, new Vector2(68f, 68f));
            GodotThemeCatalog.ApplySprite(clkBoard, GodotThemeCatalog.GetGodotSprite("common_rank_img_finishpage_clock_board"), Color.white, true);
            var clkPoint = CreateCenteredImg("ClockPoint", clkBg.transform, new Vector2(0f, 4f), new Vector2(22f, 34f));
            GodotThemeCatalog.ApplySprite(clkPoint, GodotThemeCatalog.GetGodotSprite("common_rank_img_finishpage_clock_point"), new Color(0.20f, 0.28f, 0.46f, 1f), true);
            _clockHandRt = clkPoint.rectTransform;
            var clkDot = CreateCenteredImg("ClockDot", clkBg.transform, Vector2.zero, new Vector2(12f, 12f));
            GodotThemeCatalog.ApplySprite(clkDot, GodotThemeCatalog.GetGodotSprite("common_rank_img_finishpage_clock_center_dot"), new Color(0.85f, 0.42f, 0.10f, 1f), true);

            _countdownText = CreateTmp("CountdownText", pillRt, new Vector2(14f, 1f), new Vector2(236f, 52f), "52:46:45", 34, Color.white, true);

            // 3. Top-Right Info (i) & Close (X) White Circle Buttons (1:1 Images 2 & 3!)
            var closeGo = new GameObject("BtnClose", typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion));
            closeGo.transform.SetParent(_root, false);
            var crt = closeGo.GetComponent<RectTransform>();
            _closeBtnRt = crt;
            crt.anchorMin = new Vector2(1f, 1f);
            crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(1f, 1f);
            crt.anchoredPosition = new Vector2(-28f, -34f);
            crt.sizeDelta = new Vector2(96f, 96f);
            GodotThemeCatalog.ApplySprite(closeGo.GetComponent<Image>(),
                GodotThemeCatalog.GetGodotSprite("icon_tower_close", "common_btn_close"),
                Color.white, true);
            _closeBtn = closeGo.GetComponent<Button>();
            _closeBtn.onClick.AddListener(() =>
            {
                if (_busyAnimating) return;
                HideTooltip();
                OnCloseClicked?.Invoke();
            });

            var infoGo = new GameObject("BtnInfo", typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion));
            infoGo.transform.SetParent(_root, false);
            var irt = infoGo.GetComponent<RectTransform>();
            _infoBtnRt = irt;
            irt.anchorMin = new Vector2(1f, 1f);
            irt.anchorMax = new Vector2(1f, 1f);
            irt.pivot = new Vector2(1f, 1f);
            irt.anchoredPosition = new Vector2(-144f, -34f);
            irt.sizeDelta = new Vector2(96f, 96f);
            GodotThemeCatalog.ApplySprite(infoGo.GetComponent<Image>(),
                GodotThemeCatalog.GetGodotSprite("i"),
                Color.white, true);
            _infoBtn = infoGo.GetComponent<Button>();
            _infoBtn.onClick.AddListener(() =>
            {
                if (_busyAnimating) return;
                HideTooltip();
                ShowIntroDialog();
            });

            // 4. Bottom Primary Vibrant Blue CTA Button (9-sliced common_btn_bg_secondary, 1:1 Images 2 & 3!)
            var playGo = new GameObject("BtnTakeChallenge", typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion));
            playGo.transform.SetParent(_root, false);
            var prt = playGo.GetComponent<RectTransform>();
            _playBtnRt = prt;
            prt.anchorMin = new Vector2(0.5f, 0f);
            prt.anchorMax = new Vector2(0.5f, 0f);
            prt.pivot = new Vector2(0.5f, 0f);
            prt.anchoredPosition = new Vector2(0f, 34f);
            prt.sizeDelta = new Vector2(740f, 146f);
            _playBtnImg = playGo.GetComponent<Image>();
            ApplyBluePrimaryPillSprite(_playBtnImg);
            _playBtn = playGo.GetComponent<Button>();
            _playBtn.onClick.AddListener(() =>
            {
                if (_busyAnimating) return;
                HideTooltip();
                OnPlayChallengeClicked?.Invoke();
            });
            _playBtnText = CreateTmp("PlayLabel", prt, new Vector2(0f, 4f), new Vector2(660f, 90f),
                UiText.Pick("Take Challenge!", "Nhận thử thách"), 50, Color.white, false);
            ApplyBlueButtonTextStyle(_playBtnText);
        }

        private void BuildRewardTooltip()
        {
            // Transparent tap-anywhere dismiss catcher (matches Godot BloomTowerRewardTip: clear sky behind bubble!)
            var go = new GameObject("RewardTooltip", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(_root, false);
            _tooltipRoot = go.GetComponent<RectTransform>();
            Stretch(_tooltipRoot);
            go.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.001f);
            go.GetComponent<Button>().onClick.AddListener(HideTooltip);

            // Speech bubble with bottom-center tail pointing right at the tapped chest (410x212 native aspect = 1.934)
            var cardGo = new GameObject("Card", typeof(RectTransform), typeof(Image));
            cardGo.transform.SetParent(_tooltipRoot, false);
            _tooltipCard = cardGo.GetComponent<RectTransform>();
            _tooltipCard.anchorMin = new Vector2(0.5f, 0.5f);
            _tooltipCard.anchorMax = new Vector2(0.5f, 0.5f);
            _tooltipCard.pivot = new Vector2(0.5f, 0f);
            _tooltipCard.sizeDelta = new Vector2(436f, 224f);
            var cardImg = cardGo.GetComponent<Image>();
            GodotThemeCatalog.ApplySprite(cardImg,
                GodotThemeCatalog.GetGodotSprite("common_rank_ranks_reward_tooltip_bg", "common_dialog_bg"),
                new Color(1f, 0.97f, 0.88f, 0.98f), false);
            cardImg.raycastTarget = false;

            // Centered horizontal icon + xN row strictly inside the cream oval above the downward pointer tail
            var rowGo = new GameObject("ItemsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rowGo.transform.SetParent(_tooltipCard, false);
            _tooltipItemsRow = rowGo.GetComponent<RectTransform>();
            _tooltipItemsRow.anchorMin = new Vector2(0.07f, 0.21f);
            _tooltipItemsRow.anchorMax = new Vector2(0.93f, 0.88f);
            _tooltipItemsRow.offsetMin = Vector2.zero;
            _tooltipItemsRow.offsetMax = Vector2.zero;
            var hlg = rowGo.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 18f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            _tooltipRoot.gameObject.SetActive(false);
        }

        private void ShowChestRewardTooltip(FloorView floor, BloomTowerTier tier)
        {
            if (_root == null || _tooltipRoot == null || _tooltipCard == null || _tooltipItemsRow == null) return;

            for (int i = _tooltipItemsRow.childCount - 1; i >= 0; i--)
                Destroy(_tooltipItemsRow.GetChild(i).gameObject);

            // 1:1 Godot order: Booster (Hint / Undo / Rope) on the left, Coin on the right!
            int itemCount = 0;
            if (tier.Hint > 0)
            {
                AddTooltipRewardItem(LoadTowerRewardIcon("hint"), $"x{tier.Hint}");
                itemCount++;
            }
            if (tier.Undo > 0)
            {
                AddTooltipRewardItem(LoadTowerRewardIcon("undo"), $"x{tier.Undo}");
                itemCount++;
            }
            if (tier.FillPot > 0)
            {
                AddTooltipRewardItem(LoadTowerRewardIcon("rope"), $"x{tier.FillPot}");
                itemCount++;
            }
            if (tier.Coins > 0)
            {
                AddTooltipRewardItem(LoadTowerRewardIcon("coin"), $"x{tier.Coins}");
                itemCount++;
            }

            // Resize bubble width gracefully for 1, 2, or 3 items while keeping crisp speech-bubble proportions
            float cardW = itemCount <= 1 ? 260f : (itemCount == 2 ? 436f : 580f);
            float cardH = 224f;
            _tooltipCard.sizeDelta = new Vector2(cardW, cardH);

            // Position directly ABOVE the tapped chest so the bottom pointer arrow aims right at the chest lid!
            Vector2 pos = new Vector2(0f, 80f);
            if (floor != null && floor.ChestHitRt != null)
            {
                Vector3 worldTop = floor.ChestHitRt.TransformPoint(new Vector3(0f, 198f, 0f));
                Vector3 localInRoot = _root.InverseTransformPoint(worldTop);
                float halfW = (_root.rect.width > 10f ? _root.rect.width : 1080f) * 0.5f;
                float halfH = (_root.rect.height > 10f ? _root.rect.height : 1920f) * 0.5f;
                float clampedX = Mathf.Clamp(localInRoot.x, -halfW + cardW * 0.5f + 22f, halfW - cardW * 0.5f - 22f);
                float clampedY = Mathf.Clamp(localInRoot.y, -halfH + 220f, halfH - cardH - 140f);
                pos = new Vector2(clampedX, clampedY);
            }
            _tooltipCard.anchoredPosition = pos;
            _tooltipRoot.gameObject.SetActive(true);

            if (_tooltipPopRoutine != null) StopCoroutine(_tooltipPopRoutine);
            _tooltipPopRoutine = StartCoroutine(PopTooltipRoutine());
        }

        private void AddTooltipRewardItem(Sprite iconSp, string qtyText)
        {
            var slotGo = new GameObject("RewardItem", typeof(RectTransform));
            slotGo.transform.SetParent(_tooltipItemsRow, false);
            var srt = slotGo.GetComponent<RectTransform>();
            srt.sizeDelta = new Vector2(162f, 128f);

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(srt, false);
            var irt = iconGo.GetComponent<RectTransform>();
            irt.anchorMin = new Vector2(0.5f, 0.5f);
            irt.anchorMax = new Vector2(0.5f, 0.5f);
            irt.anchoredPosition = new Vector2(-14f, 4f);
            irt.sizeDelta = new Vector2(114f, 114f);
            var img = iconGo.GetComponent<Image>();
            img.sprite = iconSp;
            img.preserveAspect = true;
            img.color = iconSp != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            img.raycastTarget = false;

            // Bold white quantity text with crisp slate-navy outline overlapping bottom-right of icon (1:1 reference!)
            var qty = CreateTmp("Qty", srt, new Vector2(22f, -34f), new Vector2(142f, 56f), qtyText, 42, Color.white, false);
            qty.alignment = TextAlignmentOptions.BottomRight;
            qty.enableAutoSizing = true;
            qty.fontSizeMin = 28f;
            qty.fontSizeMax = 42f;
            ApplyTooltipQtyStyle(qty);
        }

        private static Sprite LoadTowerRewardIcon(string kind)
        {
            switch (kind)
            {
                case "hint":
                    return GodotThemeCatalog.LoadResourceSprite(PlayHudArt + "play_btn_hint")
                        ?? GodotThemeCatalog.GetGodotSprite("prop_btn_hint");
                case "undo":
                    return GodotThemeCatalog.LoadResourceSprite(PlayHudArt + "play_btn_undo")
                        ?? GodotThemeCatalog.GetGodotSprite("prop_btn_undo");
                case "rope":
                    return GodotThemeCatalog.LoadResourceSprite(PlayHudArt + "play_btn_rope")
                        ?? GodotThemeCatalog.GetGodotSprite("prop_btn_rope");
                default:
                    return GodotThemeCatalog.LoadResourceSprite(PlayHudArt + "play_ic_coin")
                        ?? GodotThemeCatalog.GetGodotSprite("game_coin_icon");
            }
        }

        private static void ApplyTooltipQtyStyle(TMP_Text tmp)
        {
            if (tmp == null) return;
            if (_tooltipQtyOutlineMat == null && tmp.font != null && tmp.font.material != null)
            {
                _tooltipQtyOutlineMat = new Material(tmp.font.material);
                _tooltipQtyOutlineMat.EnableKeyword("OUTLINE_ON");
                _tooltipQtyOutlineMat.EnableKeyword("UNDERLAY_ON");
                _tooltipQtyOutlineMat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.30f);
                _tooltipQtyOutlineMat.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(52, 66, 92, 255));
                _tooltipQtyOutlineMat.SetFloat(ShaderUtilities.ID_FaceDilate, 0.08f);
                _tooltipQtyOutlineMat.SetColor(ShaderUtilities.ID_UnderlayColor, new Color32(34, 44, 62, 140));
                _tooltipQtyOutlineMat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
                _tooltipQtyOutlineMat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.35f);
                _tooltipQtyOutlineMat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.25f);
            }
            if (_tooltipQtyOutlineMat != null)
                tmp.fontSharedMaterial = _tooltipQtyOutlineMat;
        }

        private IEnumerator PopTooltipRoutine()
        {
            if (_tooltipCard == null) yield break;
            float dur = 0.16f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / dur);
                // Crisp BackOut pop
                float c = 1.70158f;
                float p = u - 1f;
                float eased = 1f + (c + 1f) * p * p * p + c * p * p;
                _tooltipCard.localScale = Vector3.one * Mathf.LerpUnclamped(0.72f, 1f, eased);
                yield return null;
            }
            _tooltipCard.localScale = Vector3.one;
            _tooltipPopRoutine = null;
        }

        private void BuildToast()
        {
            var go = new GameObject("TowerToast", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            go.transform.SetParent(_root, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, 220f);
            rt.sizeDelta = new Vector2(680f, 92f);
            go.GetComponent<Image>().color = new Color(0.14f, 0.10f, 0.08f, 0.88f);
            _toastGroup = go.GetComponent<CanvasGroup>();
            _toastGroup.alpha = 0f;
            _toastGroup.blocksRaycasts = false;
            _toastText = CreateTmp("ToastText", rt, Vector2.zero, new Vector2(640f, 76f), "", 34, Color.white, true);
        }

        private void BuildIntroDialog()
        {
            var go = new GameObject("TowerIntroDialog", typeof(RectTransform), typeof(Image), typeof(CanvasGroup), typeof(Button));
            go.transform.SetParent(_root, false);
            _introRoot = go.GetComponent<RectTransform>();
            Stretch(_introRoot);
            go.GetComponent<Image>().color = new Color(0.025f, 0.11f, 0.09f, 0.76f);
            _introGroup = go.GetComponent<CanvasGroup>();
            go.GetComponent<Button>().onClick.AddListener(HideIntroDialog);

            const string ui = "FruitSwipeArt/Sprites/UI/";
            var card = CreateCenteredImg("OrchardCard",_introRoot,Vector2.zero,new Vector2(972,1480));
            _introCard = card.rectTransform;
            var tex = GodotThemeCatalog.LoadResourceTexture(ui+"popup_card_cream_lime");
            if (tex != null)
            {
                _introPanelSprite = Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),Vector2.one*.5f,
                    100,0,SpriteMeshType.FullRect,new Vector4(52,52,52,52));
                card.sprite = _introPanelSprite;
                card.type = Image.Type.Sliced;
                card.pixelsPerUnitMultiplier = .52f;
                card.preserveAspect = false;
            }
            var ink = new Color32(99,54,26,255);
            var title = CreateCenteredImg("WoodTitle",_introCard,new Vector2(0,722),new Vector2(838,230));
            title.sprite = GodotThemeCatalog.LoadResourceSprite(ui+"header_wood_plaque");
            var heading = CreateTmp("IntroTitle",_introCard,new Vector2(0,729),new Vector2(658,115),
                "FRUIT TREE",70,new Color32(56,118,30,255),false);
            _introTitle = heading;
            heading.enableAutoSizing = true;
            heading.fontSizeMin = 36;
            heading.fontSizeMax = 70;
            heading.textWrappingMode = TextWrappingModes.NoWrap;
            for (int side=-1;side<=1;side+=2)
            {
                var leaves = CreateCenteredImg("TitleLeaves",_introCard,new Vector2(409*side,715),new Vector2(184,126));
                leaves.sprite = GodotThemeCatalog.LoadResourceSprite(FruitTowerArt+"fruit_bottom_deco_3");
                leaves.rectTransform.localRotation = Quaternion.Euler(0,0,side*28);
                var arrow = CreateCenteredImg("StreakArrow",_introCard,new Vector2(side*138,468),new Vector2(48,60));
                arrow.sprite = GodotThemeCatalog.LoadResourceSprite(ui+"FruitRank/btn_tier_arrow");
            }
            int[] colors = {1,7,0};
            for (int i=0;i<colors.Length;i++)
            {
                var basket = CreateCenteredImg("StreakBasket"+i,_introCard,new Vector2((i-1)*276,470),new Vector2(213,238));
                basket.sprite = GodotThemeCatalog.GetHarvestSprite(colors[i],BoardVisualTheme.FruitSwipeArt);
                basket.gameObject.AddComponent<IconEntrance>();
            }
            TMP_Text Caption(string name,float y,string text,Color color)
            {
                var label = CreateTmp(name,_introCard,new Vector2(0,y),new Vector2(810,104),text,38,color,false);
                label.enableAutoSizing = true;
                label.fontSizeMin = 28;
                label.fontSizeMax = 38;
                return label;
            }
            Caption("IntroLine1",285,UiText.Pick("Win levels in a row to climb higher!", "Thắng liên tiếp để leo cao hơn!"),ink);
            _introBreakImg = CreateCenteredImg("IntroBreak",_introCard,new Vector2(0,92),new Vector2(250,248));
            _introLine2Text = Caption("IntroLine2",-99,"",ink);
            _introRewardsImg = CreateCenteredImg("IntroRewards",_introCard,new Vector2(0,-328),new Vector2(465,302));
            Caption("IntroLine3",-548,UiText.Pick("Reach 60 wins for 9,000 Coins & 15 Boosters!",
                "Đạt 60 trận thắng nhận tổng 9.000 Xu & 15 Vật phẩm!"),new Color32(50,113,26,255));
            CreateTmp("IntroTapHint",_introCard,new Vector2(0,-651),new Vector2(790,68),
                GodotLocalization.Tr("JUICE_LOCK_GUIDE_TAP", "Tap to Continue"),32,ink,false);

            _introRoot.gameObject.SetActive(false);
        }

        private void BuildCompleteDialog()
        {
            var go = new GameObject("TowerCompleteDialog", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            go.transform.SetParent(_root, false);
            _completeRoot = go.GetComponent<RectTransform>();
            Stretch(_completeRoot);
            go.GetComponent<Image>().color = new Color(0.05f, 0.08f, 0.18f, 0.88f);
            _completeGroup = go.GetComponent<CanvasGroup>();

            CreateTmp("CompleteTitle", _completeRoot, new Vector2(0f, 540f), new Vector2(960f, 150f),
                UiText.Pick("YOU REACHED THE TOP!", "BẠN ĐÃ LÊN ĐỈNH!"), 68, new Color(1f, 0.90f, 0.30f, 1f), true);

            CreateTmp("CompleteSub", _completeRoot, new Vector2(0f, 410f), new Vector2(860f, 90f),
                UiText.Pick("You conquered all 60 floors and claimed every treasure!", "Bạn đã chinh phục cả 60 tầng và nhận trọn kho báu!"), 36, Color.white, true);

            var birdMount = new GameObject("CompleteBird", typeof(RectTransform));
            birdMount.transform.SetParent(_completeRoot, false);
            var bmRt = birdMount.GetComponent<RectTransform>();
            bmRt.anchoredPosition = new Vector2(0f, 20f);
            bmRt.sizeDelta = new Vector2(360f, 360f);
            _completeBirdSpine = GodotSpineHelper.SpawnUI("tower_bird", bmRt, Vector2.zero, 1f, "happy_fly", false);
            if (_completeBirdSpine != null)
            {
                FitBirdSpineToBox(_completeBirdSpine, 340f);
                _completeBirdSpine.raycastTarget = false;
            }

            var nextGo = new GameObject("BtnCompleteNext", typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion));
            nextGo.transform.SetParent(_completeRoot, false);
            var nrt = nextGo.GetComponent<RectTransform>();
            nrt.anchoredPosition = new Vector2(0f, -460f);
            nrt.sizeDelta = new Vector2(620f, 138f);
            ApplyBluePrimaryPillSprite(nextGo.GetComponent<Image>());
            nextGo.GetComponent<Button>().onClick.AddListener(() =>
            {
                _completeRoot.gameObject.SetActive(false);
                OnCompleteNextLevelClicked?.Invoke();
            });
            var nextTxt = CreateTmp("NextTxt", nrt, new Vector2(0f, 4f), new Vector2(540f, 80f),
                UiText.Pick("Next Level", "Màn tiếp theo"), 46, Color.white, false);
            ApplyBlueButtonTextStyle(nextTxt);

            _completeRoot.gameObject.SetActive(false);
        }

        public void ApplyTheme(BoardVisualTheme theme)
        {
            _theme = theme;
            if (_root == null) return;
            var layout = EnsureLayout();
            bool fruit = theme == BoardVisualTheme.FruitSwipeArt;

            _fruitTreeLogo.SetActive(fruit);
            _titleImg.enabled = !fruit;
            if (!fruit) GodotThemeCatalog.ApplySprite(_titleImg,GodotThemeCatalog.GetGodotSprite("bloom_tower_title"),Color.white,true);
            _introTitle.text = fruit ? "FRUIT TREE" : "BLOOM TOWER";

            // Bottom Background: full 1080px width anchored flush to bottom of ContentHeight (ZERO gaps!)
            var bgSp = fruit
                ? (GodotThemeCatalog.LoadResourceSprite(FruitTowerArt + "fruit_tower_bottom_bg") ?? GodotThemeCatalog.GetGodotSprite("tower_bottom_background"))
                : GodotThemeCatalog.GetGodotSprite("tower_bottom_background");
            GodotThemeCatalog.ApplySprite(_bottomBgImg, bgSp, new Color(0.55f, 0.85f, 0.55f, 1f), false);
            if (bgSp != null && bgSp.texture != null)
            {
                float bgAspect = (float)bgSp.texture.width / Mathf.Max(1, bgSp.texture.height);
                float bgH = fruit ? Mathf.Max(820f, 1080f / bgAspect) : Mathf.Max(1326f, 1080f / bgAspect);
                SetTopLeftRect(_bottomBgImg.rectTransform, new Rect(0f, layout.ContentHeight - bgH, 1080f, bgH));
            }

            _tree.gameObject.SetActive(fruit);
            foreach (var floor in _floors)
                floor.ChestHitRt.anchoredPosition = new Vector2(fruit ? OrchardTreeGraphic.ChestX(floor.Index) : ChestCenterX,0);
            _towerTopImg.gameObject.SetActive(!fruit);
            _towerBaseImg.gameObject.SetActive(!fruit);
            for (int i = 0; i < _towerMidImgs.Count; i++)
                _towerMidImgs[i].gameObject.SetActive(!fruit);
            if (!fruit)
            {
                var midSp = GodotThemeCatalog.GetGodotSprite("tower_middle");
                foreach (var mid in _towerMidImgs) GodotThemeCatalog.ApplySprite(mid,midSp,Color.white);
                GodotThemeCatalog.ApplySprite(_towerTopImg,GodotThemeCatalog.GetGodotSprite("tower_top"),Color.white);
                GodotThemeCatalog.ApplySprite(_towerBaseImg,GodotThemeCatalog.GetGodotSprite("tower_bottom"),Color.white);
            }

            // Clouds (exact Godot order: cloud_1, cloud_3, cloud_2)
            int[] cloudOrder = { 1, 3, 2 };
            for (int c = 0; c < 3; c++)
            {
                int cid = cloudOrder[c];
                var csp = fruit
                    ? (GodotThemeCatalog.LoadResourceSprite($"{FruitTowerArt}fruit_cloud_{cid}") ?? GodotThemeCatalog.GetGodotSprite($"tower_cloud_{cid}"))
                    : GodotThemeCatalog.GetGodotSprite($"tower_cloud_{cid}");
                GodotThemeCatalog.ApplySprite(_cloudImgs[c], csp, Color.white, true);
                if (csp != null && csp.texture != null)
                {
                    float w = csp.texture.width * CloudScale * (fruit ? 0.72f : 1f);
                    float h = csp.texture.height * CloudScale * (fruit ? 0.72f : 1f);
                    _cloudImgs[c].rectTransform.sizeDelta = new Vector2(w, h);
                }
            }

            // Bottom Bushes (3)
            for (int d = 0; d < 3; d++)
            {
                string fKey = $"{FruitTowerArt}fruit_bottom_deco_{d + 1}";
                string gKey = $"tower_bottom_decoration_{d + 1}";
                GodotThemeCatalog.ApplySprite(_bottomDecoImgs[d],
                    fruit ? (GodotThemeCatalog.LoadResourceSprite(fKey) ?? GodotThemeCatalog.GetGodotSprite(gKey))
                          : GodotThemeCatalog.GetGodotSprite(gKey),
                    Color.white, true);
            }

            // The old wall decorations belong only to the masonry track.
            for (int v = 0; v < _bodyDecoImgs.Count; v++)
            {
                _bodyDecoImgs[v].gameObject.SetActive(!fruit);
                if (fruit) continue;
                int tid = BodyDecoTexIdx[v];
                string gKey = $"tower_body_decoration_{tid}";
                GodotThemeCatalog.ApplySprite(_bodyDecoImgs[v],GodotThemeCatalog.GetGodotSprite(gKey),Color.white,true);
            }

            // Rail & Nodes
            GodotThemeCatalog.ApplySprite(_railTrackImg, GodotThemeCatalog.GetGodotSprite("tower_progress_bar"), new Color(0.32f, 0.20f, 0.10f, 0.92f), false);
            GodotThemeCatalog.ApplySprite(_railFillImg, GodotThemeCatalog.GetGodotSprite("tower_progress_fill"), new Color(0.98f, 0.78f, 0.16f, 1f), false);
            var gridSp = GodotThemeCatalog.GetGodotSprite("tower_progress_grid_lines");
            for (int i = 0; i < _gridLines.Count; i++)
                GodotThemeCatalog.ApplySprite(_gridLines[i], gridSp, new Color(1f, 1f, 1f, 0.45f), false);

            var blueNode = GodotThemeCatalog.GetGodotSprite("tower_reward_node_blue");
            var redNode = fruit
                ? (GodotThemeCatalog.LoadResourceSprite(FruitTowerArt + "fruit_reward_node_red") ?? GodotThemeCatalog.GetGodotSprite("tower_reward_node_red"))
                : GodotThemeCatalog.GetGodotSprite("tower_reward_node_red");
            GodotThemeCatalog.ApplySprite(_zeroNodeImg, blueNode, new Color(0.20f, 0.56f, 0.94f, 1f), true);

            for (int i = 0; i < _floors.Count; i++)
            {
                bool isTopRed = i >= _floors.Count - 2;
                GodotThemeCatalog.ApplySprite(_floors[i].BadgeImg, isTopRed ? redNode : blueNode,
                    isTopRed ? new Color(0.92f, 0.24f, 0.24f, 1f) : new Color(0.20f, 0.56f, 0.94f, 1f), true);
            }

            // Intro illustrations
            GodotThemeCatalog.ApplySprite(_introBreakImg,
                fruit ? (GodotThemeCatalog.LoadResourceSprite(FruitTowerArt + "fruit_intro_break") ?? GodotThemeCatalog.GetGodotSprite("bloom_tower_intro_break"))
                      : GodotThemeCatalog.GetGodotSprite("bloom_tower_intro_break"),
                Color.white, true);
            GodotThemeCatalog.ApplySprite(_introRewardsImg,
                fruit ? (GodotThemeCatalog.LoadResourceSprite(FruitTowerArt + "fruit_intro_rewards") ?? GodotThemeCatalog.GetGodotSprite("bloom_tower_intro_rewards"))
                      : GodotThemeCatalog.GetGodotSprite("bloom_tower_intro_rewards"),
                Color.white, true);

            UpdateScrollDrivenElements();
        }

        public void ShowTower(BloomTowerState state, bool keepStageOnBreak, bool showIntroAuto = false)
        {
            if (_root == null || state == null || state.IsEmpty) return;
            StopActiveRoutine();
            _state = state.Clone();
            _displayProgress = _state.Progress;
            _busyAnimating = false;

            _root.gameObject.SetActive(true);
            _completeRoot.gameObject.SetActive(false);
            HideTooltip();
            ApplySafeAreaLayout(true);

            if (_introLine2Text != null)
            {
                _introLine2Text.text = keepStageOnBreak
                    ? GodotLocalization.Tr("BLOOM_TOWER_INTRO_KEEP_STAGE", "Each failure will send you back to the previous stage.")
                    : GodotLocalization.Tr("BLOOM_TOWER_INTRO_RESET", "Each failure will reset your progress to zero.");
            }
            if (_playBtnText != null)
                _playBtnText.text = GodotLocalization.IsVietnamese ? "Nhận thử thách" : GodotLocalization.Tr("RANK_NEW_SEASON_GO", "GO!");

            SetControlsInteractable(true);
            RefreshAllFloors();
            Canvas.ForceUpdateCanvases();
            UpdateProgressVisuals(_displayProgress, true);
            UpdateScrollDrivenElements();
            RefreshCountdown();
            PlayBirdAnim("idle_fly", true);

            if (showIntroAuto)
                ShowIntroDialog();
        }

        public void Hide()
        {
            StopActiveRoutine();
            _busyAnimating = false;
            HideTooltip();
            if (_introRoot != null) _introRoot.gameObject.SetActive(false);
            if (_completeRoot != null) _completeRoot.gameObject.SetActive(false);
            if (_root != null) _root.gameObject.SetActive(false);
        }

        public void PlayWinPresentation(BloomTowerReceipt receipt, bool keepStageOnBreak, Action onFinished)
        {
            if (_root == null || receipt == null || receipt.Before == null || receipt.After == null)
            {
                onFinished?.Invoke();
                return;
            }
            ShowTower(receipt.Before, keepStageOnBreak, false);
            _activeRoutine = StartCoroutine(WinPresentationRoutine(receipt, onFinished));
        }

        public void PlayResetPresentation(BloomTowerReceipt receipt, bool keepStageOnBreak, Action onFinished)
        {
            if (_root == null || receipt == null || receipt.Before == null || receipt.After == null)
            {
                onFinished?.Invoke();
                return;
            }
            ShowTower(receipt.Before, keepStageOnBreak, false);
            _activeRoutine = StartCoroutine(ResetPresentationRoutine(receipt, onFinished));
        }

        private IEnumerator WinPresentationRoutine(BloomTowerReceipt receipt, Action onFinished)
        {
            _busyAnimating = true;
            SetControlsInteractable(false);

            yield return new WaitForSecondsRealtime(0.25f);

            float from = receipt.Before.Progress;
            float to = receipt.After.Progress;
            float dur = 0.80f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / dur);
                float eased = 0.5f - 0.5f * Mathf.Cos(u * Mathf.PI);
                _displayProgress = Mathf.Lerp(from, to, eased);
                UpdateProgressVisuals(_displayProgress, false);
                yield return null;
            }

            _state = receipt.After.Clone();
            _displayProgress = _state.Progress;
            UpdateProgressVisuals(_displayProgress, false);

            AudioService.Instance.PlaySfx("tower_touch_reward");
            PlayBirdAnim("happy_fly", false, "idle_fly");
            TriggerChestOpen(receipt.RewardId);

            yield return new WaitForSecondsRealtime(1.15f);

            AudioService.Instance.PlaySfx("coin_fly");
            if (receipt.Reward.Hint > 0 || receipt.Reward.Undo > 0)
                AudioService.Instance.PlaySfx("prop_reward_arrive");

            ShowToast($"+{receipt.Reward.Coins} Coins" +
                (receipt.Reward.Hint > 0 ? $"  +{receipt.Reward.Hint} Hint" : "") +
                (receipt.Reward.Undo > 0 ? $"  +{receipt.Reward.Undo} Undo" : ""));

            yield return new WaitForSecondsRealtime(0.85f);

            if (receipt.RewardId == BloomTowerRules.MaxThreshold.ToString())
            {
                ShowCompleteDialog();
                _busyAnimating = false;
                yield break;
            }

            _busyAnimating = false;
            Hide();
            onFinished?.Invoke();
        }

        private IEnumerator ResetPresentationRoutine(BloomTowerReceipt receipt, Action onFinished)
        {
            _busyAnimating = true;
            SetControlsInteractable(false);

            yield return new WaitForSecondsRealtime(0.25f);

            ShowToast(GodotLocalization.Tr("BLOOM_TOWER_STREAK_ENDED", "Your streak ended. Climb again!"));
            PlayBirdAnim("fall", false);
            AudioService.Instance.PlaySfx("tower_fail");

            float from = receipt.Before.Progress;
            float to = receipt.After.Progress;
            float dur = 1.20f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / dur);
                float eased = 0.5f - 0.5f * Mathf.Cos(u * Mathf.PI);
                _displayProgress = Mathf.Lerp(from, to, eased);
                UpdateProgressVisuals(_displayProgress, true);
                yield return null;
            }

            _state = receipt.After.Clone();
            _displayProgress = _state.Progress;
            UpdateProgressVisuals(_displayProgress, true);
            PlayBirdAnim("idle_fly", true);
            RefreshAllFloors();

            yield return new WaitForSecondsRealtime(0.25f);

            _busyAnimating = false;
            Hide();
            onFinished?.Invoke();
        }

        private void HandleChestTapped(string rewardId)
        {
            if (_busyAnimating || _state == null) return;
            if (!BloomTowerRules.TryGetReward(rewardId, out var tier)) return;
            var st = BloomTowerRules.StateFor(_state, tier);
            if (st == TowerRewardState.Claimed) return;

            if (st == TowerRewardState.Locked)
            {
                FloorView tappedFloor = null;
                for (int i = 0; i < _floors.Count; i++)
                {
                    if (_floors[i].Tier.Id == rewardId) { tappedFloor = _floors[i]; break; }
                }
                ShowChestRewardTooltip(tappedFloor, tier);
                AudioService.Instance.PlaySfx("btn_click");
                return;
            }

            string activityId = BloomTowerRules.PeriodId(_state);
            if (OnClaimRewardRequested != null && OnClaimRewardRequested.Invoke(activityId, rewardId))
            {
                _state.MarkClaimed(rewardId);
                TriggerChestOpen(rewardId);
                PlayBirdAnim("happy_fly", false, "idle_fly");
                AudioService.Instance.PlaySfx("coin_fly");
                if (tier.Hint > 0 || tier.Undo > 0) AudioService.Instance.PlaySfx("prop_reward_arrive");
                ShowToast($"+{tier.Coins} Coins" +
                    (tier.Hint > 0 ? $"  +{tier.Hint} Hint" : "") +
                    (tier.Undo > 0 ? $"  +{tier.Undo} Undo" : ""));

                if (rewardId == BloomTowerRules.MaxThreshold.ToString())
                    StartCoroutine(DelayedCompleteRoutine());
            }
        }

        private IEnumerator DelayedCompleteRoutine()
        {
            _busyAnimating = true;
            yield return new WaitForSecondsRealtime(1.0f);
            _busyAnimating = false;
            ShowCompleteDialog();
        }

        private void TriggerChestOpen(string rewardId)
        {
            for (int i = 0; i < _floors.Count; i++)
            {
                var fl = _floors[i];
                if (fl.Tier.Id != rewardId) continue;
                fl.State = TowerRewardState.Claimed;
                AudioService.Instance.PlaySfx("special_challenge_chest_open");
                if (fl.ChestSpine != null && fl.ChestSpine.AnimationState != null && fl.ChestSpine.SkeletonData != null)
                    GodotSpineHelper.PlaySequence(fl.ChestSpine.AnimationState, fl.ChestSpine.SkeletonData, "开箱", false, "开箱后待机", true, 1f, 0f);
                break;
            }
        }

        private void RefreshAllFloors()
        {
            if (_state == null) return;
            for (int i = 0; i < _floors.Count; i++)
            {
                var fl = _floors[i];
                var nextState = BloomTowerRules.StateFor(_state, fl.Tier);
                if (fl.State == nextState) continue;
                fl.State = nextState;
                if (fl.ChestSpine != null && fl.ChestSpine.AnimationState != null)
                {
                    string anim = nextState == TowerRewardState.Claimed ? "开箱后待机" : "待机";
                    GodotSpineHelper.ReplayUI(fl.ChestSpine, anim, true);
                }
            }
        }

        private void UpdateProgressVisuals(float progress, bool centerScroll)
        {
            var layout = EnsureLayout();
            float py = layout.ProgressY(progress);
            float botY = layout.OriginY();
            if (_railFillRt != null)
                _railFillRt.sizeDelta = new Vector2(RailFillWidth, Mathf.Max(0f, botY - py));
            if (_birdSlotRt != null)
                _birdSlotRt.anchoredPosition = new Vector2(CompanionCenterX, -(py - 36f));

            if (centerScroll && _scrollRect != null && _trackViewportRt != null)
            {
                float vpH = _trackViewportRt.rect.height > 10f ? _trackViewportRt.rect.height : 1920f;
                float maxScroll = Mathf.Max(1f, layout.ContentHeight - vpH);
                float targetScrollFromTop = layout.CenteredScroll(py, vpH);
                _scrollRect.verticalNormalizedPosition = Mathf.Clamp01(1f - targetScrollFromTop / maxScroll);
                UpdateScrollDrivenElements();
            }
        }

        /// <summary>
        /// 1:1 port of Godot TowerPass._update_header_scroll() + TowerPassTrack._cloud_rect():
        /// - Title banner scrolls naturally with the top of the tower (hidden when scrolled down to bottom!)
        /// - Countdown Pill stays pinned cleanly at the top center when scrolled down, and drops right below Title at the top!
        /// - Clouds move with exact 0.35 vertical parallax + sinusoidal horizontal drift!
        /// </summary>
        private void UpdateScrollDrivenElements()
        {
            if (_contentRt == null || _trackViewportRt == null) return;
            var layout = EnsureLayout();
            if (layout.Entries == null || layout.Entries.Length == 0) return;

            float scrollY = Mathf.Max(0f, _contentRt.anchoredPosition.y); // pixels scrolled down from top of content
            float vpH = _trackViewportRt.rect.height > 10f ? _trackViewportRt.rect.height : 1920f;

            // 1. Scrolling Title & Pinned Clock Countdown (exact Godot tower_pass.gd:263-265 + SafeArea)
            float titleTopFromScreenTop = 44f + _topSafeInset - scrollY;
            if (_titleRt != null)
            {
                _titleRt.anchoredPosition = new Vector2(26f, -titleTopFromScreenTop);
                _titleRt.gameObject.SetActive(titleTopFromScreenTop + _titleRt.sizeDelta.y > -20f);
            }
            if (_countdownRt != null)
            {
                float cdY = Mathf.Max(46f + _topSafeInset, titleTopFromScreenTop + 316f);
                _countdownRt.anchoredPosition = new Vector2(0f, -cdY);
            }

            // 2. Parallax Clouds (exact Godot tower_pass_track.gd:515-524)
            if (_cloudImgs == null || _cloudAnchors == null || _cloudPeriods == null || _cloudDists == null || _cloudDelays == null)
                return;

            float topTierY = layout.FloorY(layout.Entries.Length - 1);
            float originY = layout.OriginY();
            float refY = vpH * 0.5f;
            int cloudCount = Mathf.Min(_cloudImgs.Length, _cloudAnchors.Length);
            for (int c = 0; c < cloudCount; c++)
            {
                if (_cloudImgs[c] == null) continue;
                var rt = _cloudImgs[c].rectTransform;
                if (rt == null) continue;
                float elapsed = Mathf.Max(0f, _cloudClock - _cloudDelays[c]);
                float period = _cloudPeriods[c] > 0.01f ? _cloudPeriods[c] : 10f;
                float angle = elapsed * Mathf.PI / period;
                float driftX = _cloudDists[c] * (0.5f - 0.5f * Mathf.Cos(angle));

                float worldY = Mathf.Lerp(topTierY, originY, _cloudAnchors[c].y);
                float screenCenterY = refY + (worldY - scrollY - refY) * CloudParallax;
                float contentY = screenCenterY + scrollY;
                float xLeft = 1080f + _cloudAnchors[c].x + driftX;
                rt.anchoredPosition = new Vector2(xLeft, -(contentY - rt.sizeDelta.y * 0.5f));
            }
        }

        private void PlayBirdAnim(string anim, bool loop, string thenLoopAnim = null)
        {
            if (_birdSpine == null || _birdSpine.AnimationState == null || _birdSpine.SkeletonData == null) return;
            GodotSpineHelper.PlaySequence(_birdSpine.AnimationState, _birdSpine.SkeletonData, anim, loop, thenLoopAnim, true, 1f, 0.18f);
        }

        private void ShowIntroDialog()
        {
            if (_introRoot == null) return;
            _introRoot.gameObject.SetActive(true);
            _introGroup.alpha = 1f;
        }

        private void HideIntroDialog()
        {
            if (_introRoot != null) _introRoot.gameObject.SetActive(false);
            OnIntroClosed?.Invoke();
        }

        private void ShowCompleteDialog()
        {
            if (_completeRoot == null) return;
            _completeRoot.gameObject.SetActive(true);
            _completeGroup.alpha = 1f;
            _completeBirdTimer = 3.0f;
            AudioService.Instance.PlaySfx("tower_top");
            if (_completeBirdSpine != null && _completeBirdSpine.AnimationState != null && _completeBirdSpine.SkeletonData != null)
                GodotSpineHelper.PlaySequence(_completeBirdSpine.AnimationState, _completeBirdSpine.SkeletonData, "happy_fly", false, "idle_fly", true, 1f, 0.18f);
            if (_worldFxRoot != null)
            {
                GodotVfxLibrary.SpawnConfettiRain(_worldFxRoot, new Vector3(0f, 6.2f, 0f), 7.5f, 110);
                GodotVfxLibrary.SpawnFireworkBurst(_worldFxRoot, new Vector3(-1.4f, 1.8f, 0f), new Color(1f, 0.85f, 0.25f, 1f), 112);
                GodotVfxLibrary.SpawnFireworkBurst(_worldFxRoot, new Vector3(1.4f, 2.2f, 0f), new Color(1f, 0.45f, 0.65f, 1f), 112);
            }
        }

        private void HideTooltip()
        {
            if (_tooltipPopRoutine != null)
            {
                StopCoroutine(_tooltipPopRoutine);
                _tooltipPopRoutine = null;
            }
            if (_tooltipRoot != null) _tooltipRoot.gameObject.SetActive(false);
        }

        private void ShowToast(string msg)
        {
            if (_toastText == null || _toastGroup == null) return;
            _toastText.text = msg;
            StopCoroutine(nameof(ToastFadeRoutine));
            StartCoroutine(ToastFadeRoutine());
        }

        private IEnumerator ToastFadeRoutine()
        {
            _toastGroup.alpha = 1f;
            yield return new WaitForSecondsRealtime(1.6f);
            float t = 0f;
            while (t < 0.35f)
            {
                t += Time.unscaledDeltaTime;
                _toastGroup.alpha = 1f - t / 0.35f;
                yield return null;
            }
            _toastGroup.alpha = 0f;
        }

        private void SetControlsInteractable(bool enabled)
        {
            if (_closeBtn != null) _closeBtn.interactable = enabled;
            if (_infoBtn != null) _infoBtn.interactable = enabled;
            if (_playBtn != null) _playBtn.interactable = enabled;
            if (_scrollRect != null) _scrollRect.enabled = enabled;
        }

        private void StopActiveRoutine()
        {
            if (_activeRoutine != null)
            {
                StopCoroutine(_activeRoutine);
                _activeRoutine = null;
            }
        }

        private void ApplySafeAreaLayout(bool force = false)
        {
            if (_root == null) return;
            Vector2 curScreen = new Vector2(Screen.width, Screen.height);
            Rect curSafe = Screen.safeArea;
            if (!force && curScreen == _lastScreenSize && curSafe == _lastSafeArea && _lastBannerSlot == UiViewportMetrics.BannerSlot) return;
            _lastBannerSlot = UiViewportMetrics.BannerSlot;
            _lastScreenSize = curScreen;
            _lastSafeArea = curSafe;
            if (_introCard != null)
            {
                float fit = UiViewportMetrics.ComputeSafeFitScale(_root,1040,1620,.97f,out var center);
                _introCard.localScale = Vector3.one*fit;
                _introCard.anchoredPosition = center - Vector2.up*(48*fit);
            }

            UiViewportMetrics.GetSafeInsets(_root, out _, out _, out _topSafeInset, out _, out _, out _);
            if (_closeBtnRt != null) _closeBtnRt.anchoredPosition = new Vector2(-28f, -34f - _topSafeInset);
            if (_infoBtnRt != null) _infoBtnRt.anchoredPosition = new Vector2(-144f, -34f - _topSafeInset);
            if (_playBtnRt != null) _playBtnRt.anchoredPosition = new Vector2(0f,
                UiViewportMetrics.BottomActionCenter - _playBtnRt.rect.height * .5f);
        }

        private void Update()
        {
            if (!IsVisible) return;
            ApplySafeAreaLayout();
            float dt = Time.unscaledDeltaTime;

            _cloudClock += dt;
            UpdateScrollDrivenElements();
            if (_tree != null && _tree.gameObject.activeInHierarchy &&
                _introRoot != null && !_introRoot.gameObject.activeSelf)
            {
                for (int i=0;i<_branchStars.Count;i++)
                {
                    var star = _branchStars[i];
                    if (star == null) continue;
                    float phase = _cloudClock*3f+i*2.4f;
                    star.localScale = Vector3.one*(.8f+.32f*Mathf.Sin(phase));
                    star.localRotation = Quaternion.Euler(0f,0f,phase*18f);
                }
            }

            // Gentle ticking analog clock hand
            if (_clockHandRt != null)
                _clockHandRt.localRotation = Quaternion.Euler(0f, 0f, -(_cloudClock * 18f) % 360f);

            _countdownTick += dt;
            if (_countdownTick >= 0.5f)
            {
                _countdownTick = 0f;
                RefreshCountdown();
            }

            if (_completeRoot != null && _completeRoot.gameObject.activeSelf && _completeBirdSpine != null && _completeBirdSpine.AnimationState != null && _completeBirdSpine.SkeletonData != null)
            {
                _completeBirdTimer -= dt;
                if (_completeBirdTimer <= 0f)
                {
                    _completeBirdTimer = 3.0f;
                    GodotSpineHelper.PlaySequence(_completeBirdSpine.AnimationState, _completeBirdSpine.SkeletonData, "happy_fly", false, "idle_fly", true, 1f, 0.18f);
                }
            }
        }

        private void RefreshCountdown()
        {
            if (_countdownText == null || _state == null) return;
            long rem = BloomTowerRules.RemainingSeconds(_state, BloomTowerRules.NowLocalSeconds());
            _countdownText.text = BloomTowerRules.FormatCountdown(rem);
        }

        // =========================================================================
        // EXACT GODOT SPINE BOUNDS FITTING (TowerPassFloor._bind_spine & TowerBird.prepare)
        // =========================================================================

        private static void ApplyCombinedChestSkin(SkeletonGraphic sg, string skinName)
        {
            if (sg == null || sg.Skeleton == null || sg.SkeletonData == null) return;
            var data = sg.SkeletonData;
            var combined = new Skin("tower_" + skinName);
            var defSkin = data.FindSkin("default");
            var colSkin = data.FindSkin(skinName) ?? data.FindSkin("blue");
            if (defSkin != null) combined.AddSkin(defSkin);
            if (colSkin != null) combined.AddSkin(colSkin);
            sg.Skeleton.SetSkin(combined);
            sg.Skeleton.SetSlotsToSetupPose();
            sg.AnimationState?.Apply(sg.Skeleton);
            sg.Update(0f);
        }

        private static float GetGraphicMeshScale(SkeletonGraphic sg)
        {
            if (sg == null) return 100f;
            if (sg.MeshScale > 1.5f) return sg.MeshScale;
            return sg.canvas != null && sg.canvas.referencePixelsPerUnit > 1f ? sg.canvas.referencePixelsPerUnit : 100f;
        }

        private static void FitChestSpineToLedge(SkeletonGraphic sg, string skinName, float targetWidthPx)
        {
            if (sg == null || sg.Skeleton == null) return;
            var skel = sg.Skeleton;
            skel.SetToSetupPose();
            sg.AnimationState?.Apply(skel);
            skel.UpdateWorldTransform(Skeleton.Physics.Reset);

            // Isolate support slot "bx14" exactly like Godot TowerPassFloor._measure_support_bounds()!
            var slots = skel.Slots;
            var saved = new Attachment[slots.Count];
            bool foundSupport = false;
            for (int i = 0; i < slots.Count; i++)
            {
                saved[i] = slots.Items[i].Attachment;
                if (slots.Items[i].Data.Name == "bx14")
                    foundSupport = true;
                else
                    slots.Items[i].Attachment = null;
            }

            float minX = 0f, minY = 0f, bw = 0f, bh = 0f;
            float[] buf = null;
            if (foundSupport)
                skel.GetBounds(out minX, out minY, out bw, out bh, ref buf);

            for (int i = 0; i < slots.Count; i++)
                slots.Items[i].Attachment = saved[i];

            if (!foundSupport || bw <= 0.01f)
                skel.GetBounds(out minX, out minY, out bw, out bh, ref buf);

            float meshScale = GetGraphicMeshScale(sg);
            float bwPx = bw * meshScale;
            float minXPx = minX * meshScale;
            float minYPx = minY * meshScale;

            float scale = bwPx > 1f ? (targetWidthPx / bwPx) : 0.98f;
            float insetPx = BloomTowerRules.ChestSupportInsetFor(skinName) * targetWidthPx;
            float centerXPx = minXPx + bwPx * 0.5f;

            // Parent chestRt has pivot (0.5, 0) sitting ON the balcony ledge (local y = 0).
            // In Unity Spine Y-up, minYPx is the bottom of the chest -> y = -minYPx * scale - insetPx seats it FLUSH on the ledge!
            var rt = sg.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.localScale = new Vector3(scale, scale, 1f);
            rt.anchoredPosition = new Vector2(-centerXPx * scale, -minYPx * scale - insetPx);
            sg.Update(0f);
        }

        private static void FitBirdSpineToBox(SkeletonGraphic sg, float boxSizePx)
        {
            if (sg == null || sg.Skeleton == null) return;
            var skel = sg.Skeleton;
            skel.SetToSetupPose();
            sg.AnimationState?.Apply(skel);
            skel.UpdateWorldTransform(Skeleton.Physics.Reset);

            float minX, minY, bw, bh;
            float[] buf = null;
            skel.GetBounds(out minX, out minY, out bw, out bh, ref buf);
            float meshScale = GetGraphicMeshScale(sg);
            float bwPx = bw * meshScale;
            float bhPx = bh * meshScale;
            if (bwPx <= 1f || bhPx <= 1f)
            {
                sg.rectTransform.localScale = Vector3.one * 0.16f;
                return;
            }
            float scale = Mathf.Min(boxSizePx / bwPx, boxSizePx / bhPx);
            float cxPx = (minX + bw * 0.5f) * meshScale;
            float cyPx = (minY + bh * 0.5f) * meshScale;
            var rt = sg.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.localScale = new Vector3(scale, scale, 1f);
            rt.anchoredPosition = new Vector2(-cxPx * scale, -cyPx * scale);
            sg.Update(0f);
        }

        private void ApplyBluePrimaryPillSprite(Image img)
        {
            if (img == null) return;
            if (_slicedBlueBtnSp == null)
            {
                var baseSp = GodotThemeCatalog.GetGodotSprite("common_btn_bg_secondary");
                if (baseSp != null && baseSp.texture != null)
                {
                    var tex = baseSp.texture;
                    float bx = tex.width * 0.42f;
                    float by = tex.height * 0.42f;
                    _slicedBlueBtnSp = Sprite.Create(
                        tex,
                        new Rect(0f, 0f, tex.width, tex.height),
                        new Vector2(0.5f, 0.5f),
                        100f,
                        0u,
                        SpriteMeshType.FullRect,
                        new Vector4(bx, by, bx, by));
                }
            }
            if (_slicedBlueBtnSp != null)
            {
                img.sprite = _slicedBlueBtnSp;
                img.type = Image.Type.Sliced;
                img.fillCenter = true;
                img.pixelsPerUnitMultiplier = _slicedBlueBtnSp.rect.height / 146f;
                img.color = Color.white;
            }
            else
            {
                img.color = new Color(0.10f, 0.56f, 0.98f, 1f);
            }
        }

        private static void ApplyBlueButtonTextStyle(TMP_Text tmp)
        {
            if (tmp == null) return;
            if (_blueOutlineMat == null && tmp.font != null && tmp.font.material != null)
            {
                _blueOutlineMat = new Material(tmp.font.material);
                _blueOutlineMat.EnableKeyword("OUTLINE_ON");
                _blueOutlineMat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.16f);
                _blueOutlineMat.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(12, 74, 158, 240));
            }
            if (_blueOutlineMat != null)
                tmp.fontSharedMaterial = _blueOutlineMat;
        }

        private static Texture2D CreateSkyGradientTexture()
        {
            var tex = new Texture2D(1, 256, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            // Unity texture row 0 = bottom (pale sunny sky), row 255 = top (deep royal blue sky matching Image 3!)
            Color cBot = new Color(0.60f, 0.90f, 1.00f, 1f);
            Color cMid = new Color(0.32f, 0.75f, 0.98f, 1f);
            Color cTop = new Color(0.13f, 0.46f, 0.89f, 1f);
            for (int y = 0; y < 256; y++)
            {
                float t = y / 255f;
                Color c = t < 0.55f ? Color.Lerp(cBot, cMid, t / 0.55f) : Color.Lerp(cMid, cTop, (t - 0.55f) / 0.45f);
                tex.SetPixel(0, y, c);
            }
            tex.Apply();
            return tex;
        }

        private static Image CreateTopLeftRectImg(string name, Transform parent, Rect r)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            SetTopLeftRect(rt, r);
            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            return img;
        }

        private static void SetTopLeftRect(RectTransform rt, Rect r)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(r.x, -r.y);
            rt.sizeDelta = new Vector2(r.width, r.height);
        }

        private static Image CreateTopLeftCenteredImg(string name, Transform parent, Vector2 centerTopDown, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(centerTopDown.x, -centerTopDown.y);
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            return img;
        }

        private static Image CreateCenteredImg(string name, Transform parent, Vector2 anchoredPos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        private static TMP_Text CreateTmp(string name, Transform parent, Vector2 pos, Vector2 size, string text, float fontSize, Color color, bool outlined)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var tmp = go.GetComponent<TextMeshProUGUI>();
            var reg = PolishMaterialRegistry.Instance;
            if (reg != null && reg.primaryFont != null) tmp.font = reg.primaryFont;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.raycastTarget = false;
            if (outlined && tmp.font != null && tmp.font.material != null)
            {
                if (_outlineMat == null)
                {
                    _outlineMat = new Material(tmp.font.material);
                    _outlineMat.EnableKeyword("OUTLINE_ON");
                    _outlineMat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.24f);
                    _outlineMat.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(48, 22, 8, 250));
                }
                tmp.fontSharedMaterial = _outlineMat;
            }
            return tmp;
        }

        private void OnDestroy()
        {
            if (_introPanelSprite != null) Destroy(_introPanelSprite);
            if (_skyGradientTex != null) Destroy(_skyGradientTex);
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
