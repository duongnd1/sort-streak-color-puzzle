using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace SortStreak.Polish
{
    /// <summary>
    /// 1:1 Unity port of Godot WoodDoorLock (wood_door_lock.gd):
    /// - Full 10-part Godot wood_door sprites: backplate, left_front, right_front, frame, clasp (L/R), lock ring, lock body, wood_grain
    /// - Exact DESIGN_SIZE (170x877), LOCK_SIZE (137.55x168), LOCK_PIVOT (68.5, 102), SHATTER_ORIGIN (85.225, 458.9775)
    /// - Uniformly-scaled circular padlock medallion displaying either Target Fruit/Flower Condition (+ optional xN) OR Remaining Count
    /// - Exact Godot Reject Shake (0.32s), Count-Tick Bounce, and Full Unlock + Shatter Sequence:
    ///   wood_unlock SFX -> shackle pop-open -> padlock ballistic fall -> door tension tremor + spreading fracture cracks ->
    ///   wood_break SFX (t=0.46s) -> 26 UV-mapped 3D-tumbling wood door & frame shards + dual flying clasps + wood dust puff!
    /// </summary>
    public sealed class GodotWoodDoorLock : MonoBehaviour
    {
        // Exact Godot constants (wood_door_lock.gd)
        private const float DesignW = 170f;
        private const float DesignH = 877f;
        private const float LockSizeW = 137.55f;
        private const float LockSizeH = 168f;
        private const float LockPosX = 16.725f;
        private const float LockPosY = 356.9775f;
        private const float LockPivotX = 68.5f;
        private const float LockPivotY = 102f;
        private const float ShatterOriginX = LockPosX + LockPivotX; // 85.225
        private const float ShatterOriginY = LockPosY + LockPivotY; // 458.9775
        private const float RingPivotX = 88f;
        private const float RingPivotY = 38f;

        private const float ShatterLockFallTime = 0.19f;
        private const float ShatterLockFadeTime = 0.74f;
        private const float ShatterLockFadeDur = 0.20f;
        private const float ShatterBreakTime = 0.46f; // 0.422 + 0.038
        private const float ShatterFinishTime = 1.56f;
        private const float RejectDuration = 0.32f;
        private const float RejectDistanceDesign = 4.5f;

        private static readonly float[] ShatterLockTimes = { 0f, 0.055f, 0.115f, 0.155f, ShatterLockFallTime };
        private static readonly Vector4[] ShatterLockKeys =
        {
            new Vector4(0f, 0f, 0f, 1f),
            new Vector4(-2f, -1f, 4f, 1f),
            new Vector4(3f, 6f, -10f, 1f),
            new Vector4(1f, 10f, -6f, 1f),
            new Vector4(5f, 12f, -11f, 1f),
        };

        private static readonly float[] ShatterDoorTimes = { 0f, 0.105f, 0.19f, 0.275f, 0.36f, 0.418f, ShatterBreakTime };
        private static readonly Vector4[] ShatterDoorKeys =
        {
            new Vector4(0f, 0f, 0f, 1f),
            new Vector4(-0.35f, 0f, 0.03f, 1f),
            new Vector4(-1.8f, 0.5f, 0.22f, 1f),
            new Vector4(1.4f, 0.45f, -0.18f, 1f),
            new Vector4(-0.9f, 0f, 0.12f, 1f),
            new Vector4(-2.2f, 0.7f, 0.28f, 1.004f),
            new Vector4(1.6f, 0.8f, -0.16f, 1.012f),
        };

        private sealed class WoodShard
        {
            public GameObject Go;
            public MeshRenderer Renderer;
            public Mesh Mesh;
            public Vector3 OriginLocal;
            public Vector3 Velocity;
            public Vector3 AngularVel;
            public float Delay;
            public float FadeDelay;
            public Color BaseColor;
        }

        // Cached sliced L/R clasp sprites
        private static Sprite _cachedClaspLeft;
        private static Sprite _cachedClaspRight;
        private static Material _sharedCrackMat;
        private static Material _sharedShardBaseMat;

        private Transform _artRoot;
        private SpriteRenderer _backplateSr;
        private SpriteRenderer _leftDoorSr;
        private SpriteRenderer _rightDoorSr;
        private SpriteRenderer _frameSr;
        private Transform _claspLeftRoot;
        private SpriteRenderer _claspLeftSr;
        private Transform _claspRightRoot;
        private SpriteRenderer _claspRightSr;
        private Transform _lockRoot;
        private Transform _ringPivotRoot;
        private SpriteRenderer _ringSr;
        private SpriteRenderer _bodySr;
        private SpriteRenderer _condIconSr;
        private TextMeshPro _condCountTxt;
        private TextMeshPro _condIconQtyTxt;

        private readonly List<LineRenderer> _crackLines = new List<LineRenderer>();
        private readonly List<Vector3[]> _crackTargets = new List<Vector3[]>();
        private readonly List<WoodShard> _shards = new List<WoodShard>();
        private readonly List<Material> _runtimeMaterials = new List<Material>();
        private readonly List<Mesh> _runtimeMeshes = new List<Mesh>();
        private MaterialPropertyBlock _shardMpb;

        private float _doorWidthW = 1f;
        private float _doorHeightW = 4f;
        private float _sx = 1f / DesignW;
        private float _sy = 4f / DesignH;
        private float _uniformScale = 1f / DesignW;
        private Vector3 _lockAnchorLocal;
        private int _baseSortingOrder = 36;
        private Sprite _leftFrontSp;
        private Sprite _rightFrontSp;
        private Sprite _frameSp;

        // Current configured condition (preserved when cloning/detaching for shatter)
        private Sprite _currentCondSprite;
        private int _currentRemaining = 1;
        private bool _currentIsColorLock;
        private float _currentIconScaleMult = 1f;

        // Animation states
        private float _rejectTimer = -1f;
        private float _tickPulseTimer = -1f;
        private bool _shattering;
        private bool _shatterBroken;
        private float _shatterDelay;
        private float _shatterTime;
        private bool _unlockSfxPlayed;
        private bool _autoDestroyOnFinish;
        private Transform _vfxParent;

        public void Build(float doorWidthWorld, float doorHeightWorld, int baseSortingOrder = 36)
        {
            _doorWidthW = Mathf.Max(0.35f, doorWidthWorld);
            _doorHeightW = Mathf.Max(1.0f, doorHeightWorld);
            _baseSortingOrder = baseSortingOrder;
            _sx = _doorWidthW / DesignW;
            _sy = _doorHeightW / DesignH;
            _uniformScale = Mathf.Min(_sx, _sy * 1.15f);
            _lockAnchorLocal = DesignToLocal(ShatterOriginX, ShatterOriginY);

            if (_artRoot == null)
            {
                var artGo = new GameObject("WoodDoorArt");
                artGo.transform.SetParent(transform, false);
                _artRoot = artGo.transform;

                var backSp = GodotThemeCatalog.GetGodotSprite("Sprites/juice_sort/wood_door/backplate", "backplate");
                _leftFrontSp = GodotThemeCatalog.GetGodotSprite("Sprites/juice_sort/wood_door/left_front", "left_front");
                _rightFrontSp = GodotThemeCatalog.GetGodotSprite("Sprites/juice_sort/wood_door/right_front", "right_front");
                _frameSp = GodotThemeCatalog.GetGodotSprite("Sprites/juice_sort/wood_door/frame", "frame");
                var claspSp = GodotThemeCatalog.GetGodotSprite("Sprites/juice_sort/wood_door/clasp", "clasp");
                var ringSp = GodotThemeCatalog.GetGodotSprite("Sprites/juice_sort/wood_door/ring", "ring");
                var bodySp = GodotThemeCatalog.GetGodotSprite("Sprites/juice_sort/wood_door/body", "body");

                EnsureClaspHalves(claspSp);

                _backplateSr = CreatePart("Backplate", _artRoot, backSp, _baseSortingOrder);
                _leftDoorSr = CreatePart("LeftDoor", _artRoot, _leftFrontSp, _baseSortingOrder + 1);
                _rightDoorSr = CreatePart("RightDoor", _artRoot, _rightFrontSp, _baseSortingOrder + 1);
                _frameSr = CreatePart("Frame", _artRoot, _frameSp, _baseSortingOrder + 2);

                // Dual golden door clasps (left + right halves split cleanly so they fly apart on shatter!)
                var clGo = new GameObject("ClaspLeft");
                clGo.transform.SetParent(_artRoot, false);
                _claspLeftRoot = clGo.transform;
                _claspLeftSr = CreatePart("Img", _claspLeftRoot, _cachedClaspLeft ?? claspSp, _baseSortingOrder + 3);

                var crGo = new GameObject("ClaspRight");
                crGo.transform.SetParent(_artRoot, false);
                _claspRightRoot = crGo.transform;
                _claspRightSr = CreatePart("Img", _claspRightRoot, _cachedClaspRight ?? claspSp, _baseSortingOrder + 3);

                // Padlock assembly centered at SHATTER_ORIGIN (uniformly scaled so wooden circle stays perfectly round!)
                var lockGo = new GameObject("Padlock");
                lockGo.transform.SetParent(_artRoot, false);
                _lockRoot = lockGo.transform;

                var ringPivGo = new GameObject("RingPivot");
                ringPivGo.transform.SetParent(_lockRoot, false);
                _ringPivotRoot = ringPivGo.transform;
                _ringSr = CreatePart("Ring", _ringPivotRoot, ringSp, _baseSortingOrder + 4);

                _bodySr = CreatePart("Body", _lockRoot, bodySp, _baseSortingOrder + 5);

                // Condition icon (Fruit or Flower) centered on round wooden padlock medallion
                var icGo = new GameObject("ConditionIcon");
                icGo.transform.SetParent(_lockRoot, false);
                _condIconSr = icGo.AddComponent<SpriteRenderer>();
                _condIconSr.sortingOrder = _baseSortingOrder + 6;
                icGo.SetActive(false);

                // Condition count (for Count-Condition Lock: big bold number on medallion)
                var reg = PolishMaterialRegistry.Instance;
                var cntGo = new GameObject("ConditionCount");
                cntGo.transform.SetParent(_lockRoot, false);
                _condCountTxt = cntGo.AddComponent<TextMeshPro>();
                if (reg != null && reg.primaryFont != null) _condCountTxt.font = reg.primaryFont;
                _condCountTxt.alignment = TextAlignmentOptions.Center;
                _condCountTxt.fontStyle = FontStyles.Bold;
                _condCountTxt.color = new Color32(255, 251, 240, 255);
                _condCountTxt.outlineWidth = 0.24f;
                _condCountTxt.outlineColor = new Color32(96, 48, 14, 255);
                _condCountTxt.sortingOrder = _baseSortingOrder + 6;

                // Small xN badge at bottom-right of fruit icon when a Color-Condition Lock needs >1 pots
                var qtyGo = new GameObject("ConditionIconQty");
                qtyGo.transform.SetParent(_lockRoot, false);
                _condIconQtyTxt = qtyGo.AddComponent<TextMeshPro>();
                if (reg != null && reg.primaryFont != null) _condIconQtyTxt.font = reg.primaryFont;
                _condIconQtyTxt.alignment = TextAlignmentOptions.BottomRight;
                _condIconQtyTxt.fontStyle = FontStyles.Bold;
                _condIconQtyTxt.color = Color.white;
                _condIconQtyTxt.outlineWidth = 0.28f;
                _condIconQtyTxt.outlineColor = new Color32(84, 38, 10, 255);
                _condIconQtyTxt.sortingOrder = _baseSortingOrder + 7;
                qtyGo.SetActive(false);
            }

            ApplyStaticGeometry();
            ResetClosed();
        }

        public void ConfigureCondition(bool isColorLock, Sprite targetFruitOrFlowerSprite, int remainingCount, float iconScaleMult = 1f)
        {
            _currentIsColorLock = isColorLock;
            _currentCondSprite = targetFruitOrFlowerSprite;
            _currentRemaining = Mathf.Max(1, remainingCount);
            _currentIconScaleMult = iconScaleMult;

            if (_lockRoot == null) return;

            bool showIcon = isColorLock && targetFruitOrFlowerSprite != null;
            if (_condIconSr != null)
            {
                _condIconSr.gameObject.SetActive(showIcon);
                if (showIcon)
                {
                    _condIconSr.sprite = targetFruitOrFlowerSprite;
                    float medallionDiamW = 94f * _uniformScale;
                    float targetW = medallionDiamW * 0.84f * iconScaleMult;
                    var b = targetFruitOrFlowerSprite.bounds.size;
                    float maxDim = Mathf.Max(0.15f, Mathf.Max(b.x, b.y));
                    _condIconSr.transform.localPosition = new Vector3(0f, -2f * _uniformScale, -0.02f);
                    _condIconSr.transform.localScale = Vector3.one * (targetW / maxDim);
                    _condIconSr.color = Color.white;
                }
            }

            if (_condIconQtyTxt != null)
            {
                bool showQty = showIcon && _currentRemaining > 1;
                _condIconQtyTxt.gameObject.SetActive(showQty);
                if (showQty)
                {
                    _condIconQtyTxt.text = $"x{_currentRemaining}";
                    _condIconQtyTxt.fontSize = Mathf.Clamp(_uniformScale * 290f, 1.8f, 4.2f);
                    _condIconQtyTxt.rectTransform.sizeDelta = new Vector2(1.4f, 0.8f);
                    _condIconQtyTxt.transform.localPosition = new Vector3(18f * _uniformScale, -22f * _uniformScale, -0.03f);
                    _condIconQtyTxt.alpha = 1f;
                }
            }

            if (_condCountTxt != null)
            {
                _condCountTxt.gameObject.SetActive(!showIcon);
                if (!showIcon)
                {
                    _condCountTxt.text = _currentRemaining.ToString();
                    _condCountTxt.fontSize = Mathf.Clamp(_uniformScale * 560f, 3.2f, 6.8f);
                    _condCountTxt.rectTransform.sizeDelta = new Vector2(1.8f, 1.4f);
                    _condCountTxt.transform.localPosition = new Vector3(0f, -2f * _uniformScale, -0.02f);
                    _condCountTxt.alpha = 1f;
                }
            }
        }

        public void PlayRejectShake()
        {
            if (_shattering) return;
            _rejectTimer = 0f;
        }

        public void PlayCountTickBounce()
        {
            if (_shattering) return;
            _tickPulseTimer = 0f;
        }

        /// <summary>
        /// Spawns a detached transient copy at this door's exact world position and plays the full
        /// Godot unlock + fracture + 3D shatter sequence while the column underneath becomes immediately playable!
        /// </summary>
        public GodotWoodDoorLock SpawnDetachedShatter(Transform boardParent, float delaySec = 0f)
        {
            var go = new GameObject("WoodDoorLock_Shattering");
            if (boardParent != null) go.transform.SetParent(boardParent, false);
            go.transform.position = transform.position;
            go.transform.rotation = transform.rotation;
            go.transform.localScale = transform.lossyScale.x > 0.01f && boardParent != null
                ? new Vector3(
                    transform.lossyScale.x / Mathf.Max(0.01f, boardParent.lossyScale.x),
                    transform.lossyScale.y / Mathf.Max(0.01f, boardParent.lossyScale.y),
                    1f)
                : Vector3.one;

            var clone = go.AddComponent<GodotWoodDoorLock>();
            clone.Build(_doorWidthW, _doorHeightW, _baseSortingOrder + 30);
            clone.ConfigureCondition(_currentIsColorLock, _currentCondSprite, _currentRemaining, _currentIconScaleMult);
            clone.PlayShatter(boardParent, delaySec, true);
            return clone;
        }

        public void PlayShatter(Transform vfxParent, float delaySec = 0f, bool autoDestroyOnFinish = false)
        {
            ResetClosed();
            _vfxParent = vfxParent != null ? vfxParent : transform.parent;
            _shattering = true;
            _shatterBroken = false;
            _shatterDelay = Mathf.Max(0f, delaySec);
            _shatterTime = 0f;
            _unlockSfxPlayed = false;
            _autoDestroyOnFinish = autoDestroyOnFinish;
            BuildCrackLines();
        }

        public void ResetClosed()
        {
            _shattering = false;
            _shatterBroken = false;
            _shatterDelay = 0f;
            _shatterTime = 0f;
            _rejectTimer = -1f;
            _tickPulseTimer = -1f;
            ClearDynamicCracksAndShards();

            if (_artRoot == null) return;
            _artRoot.localPosition = Vector3.zero;
            _artRoot.localRotation = Quaternion.identity;
            _artRoot.localScale = Vector3.one;

            if (_backplateSr != null) { _backplateSr.gameObject.SetActive(true); _backplateSr.color = Color.white; }
            if (_leftDoorSr != null) { _leftDoorSr.gameObject.SetActive(true); _leftDoorSr.color = Color.white; }
            if (_rightDoorSr != null) { _rightDoorSr.gameObject.SetActive(true); _rightDoorSr.color = Color.white; }
            if (_frameSr != null) { _frameSr.gameObject.SetActive(true); _frameSr.color = Color.white; }

            if (_claspLeftRoot != null)
            {
                _claspLeftRoot.gameObject.SetActive(true);
                _claspLeftRoot.localPosition = _lockAnchorLocal;
                _claspLeftRoot.localRotation = Quaternion.identity;
                if (_claspLeftSr != null) _claspLeftSr.color = Color.white;
            }
            if (_claspRightRoot != null)
            {
                _claspRightRoot.gameObject.SetActive(true);
                _claspRightRoot.localPosition = _lockAnchorLocal;
                _claspRightRoot.localRotation = Quaternion.identity;
                if (_claspRightSr != null) _claspRightSr.color = Color.white;
            }

            if (_lockRoot != null)
            {
                _lockRoot.gameObject.SetActive(true);
                _lockRoot.localPosition = _lockAnchorLocal;
                _lockRoot.localRotation = Quaternion.identity;
                _lockRoot.localScale = Vector3.one;
            }
            if (_ringPivotRoot != null)
            {
                _ringPivotRoot.localPosition = new Vector3((RingPivotX - LockPivotX) * _uniformScale, (LockPivotY - RingPivotY) * _uniformScale, 0f);
                _ringPivotRoot.localRotation = Quaternion.identity;
            }
            if (_ringSr != null) _ringSr.color = Color.white;
            if (_bodySr != null) _bodySr.color = Color.white;
            if (_condIconSr != null) _condIconSr.color = Color.white;
            if (_condCountTxt != null) _condCountTxt.alpha = 1f;
            if (_condIconQtyTxt != null) _condIconQtyTxt.alpha = 1f;
        }

        private void ApplyStaticGeometry()
        {
            // Exact Godot door & frame bounding rectangles inside DESIGN_SIZE (170x877)
            FitPartToDesignRect(_backplateSr, 6f, 6f, 158f, 865f);
            FitPartToDesignRect(_leftDoorSr, 14f, 0f, 87f, 877f);
            FitPartToDesignRect(_rightDoorSr, 78f, 0f, 80f, 877f);
            FitPartToDesignRect(_frameSr, 0f, 0f, 170f, 877f);

            // Clasp halves aligned with LOCK_SIZE (137.55x168) around LOCK_PIVOT (68.5, 102)
            float lockW = LockSizeW * _uniformScale;
            float lockH = LockSizeH * _uniformScale;
            float pivotOffsetX = (LockSizeW * 0.5f - LockPivotX) * _uniformScale;
            float pivotOffsetY = (LockPivotY - LockSizeH * 0.5f) * _uniformScale;

            if (_claspLeftSr != null && _claspLeftSr.sprite != null)
            {
                // Left 54% of clasp texture (0..74.28 in design space)
                float lw = lockW * 0.54f;
                float cx = (0.27f * LockSizeW - LockPivotX) * _uniformScale;
                FitSpriteDirect(_claspLeftSr, new Vector3(cx, pivotOffsetY, 0f), lw, lockH);
            }
            if (_claspRightSr != null && _claspRightSr.sprite != null)
            {
                // Right 46% of clasp texture (74.28..137.55 in design space)
                float rw = lockW * 0.46f;
                float cx = (0.77f * LockSizeW - LockPivotX) * _uniformScale;
                FitSpriteDirect(_claspRightSr, new Vector3(cx, pivotOffsetY, 0f), rw, lockH);
            }

            if (_bodySr != null && _bodySr.sprite != null)
                FitSpriteDirect(_bodySr, new Vector3(pivotOffsetX, pivotOffsetY, 0f), lockW, lockH);

            if (_ringPivotRoot != null && _ringSr != null && _ringSr.sprite != null)
            {
                _ringPivotRoot.localPosition = new Vector3((RingPivotX - LockPivotX) * _uniformScale, (LockPivotY - RingPivotY) * _uniformScale, 0f);
                float ringOffX = (LockSizeW * 0.5f - RingPivotX) * _uniformScale;
                float ringOffY = (RingPivotY - LockSizeH * 0.5f) * _uniformScale;
                FitSpriteDirect(_ringSr, new Vector3(ringOffX, ringOffY, 0f), lockW, lockH);
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (_shattering)
            {
                if (_shatterDelay > 0f)
                {
                    _shatterDelay -= dt;
                    return;
                }
                if (!_unlockSfxPlayed)
                {
                    _unlockSfxPlayed = true;
                    AudioService.Instance.PlaySfx("wood_unlock");
                }
                _shatterTime += dt;
                StepShatter(_shatterTime, dt);
                if (_shatterTime >= ShatterFinishTime)
                {
                    _shattering = false;
                    if (_autoDestroyOnFinish)
                        Destroy(gameObject);
                    else
                        gameObject.SetActive(false);
                }
                return;
            }

            if (_rejectTimer >= 0f)
            {
                _rejectTimer += dt;
                if (_rejectTimer >= RejectDuration)
                {
                    _rejectTimer = -1f;
                    if (_artRoot != null) _artRoot.localPosition = Vector3.zero;
                    if (_lockRoot != null) _lockRoot.localRotation = Quaternion.identity;
                }
                else
                {
                    float u = _rejectTimer / RejectDuration;
                    float dx = Mathf.Sin(u * Mathf.PI * 4f) * Mathf.Sin(u * Mathf.PI) * RejectDistanceDesign * _sx;
                    if (_artRoot != null) _artRoot.localPosition = new Vector3(dx, 0f, 0f);
                    if (_lockRoot != null)
                        _lockRoot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(u * Mathf.PI * 6f) * (1f - u) * 7f);
                }
            }

            if (_tickPulseTimer >= 0f)
            {
                _tickPulseTimer += dt;
                const float dur = 0.24f;
                if (_tickPulseTimer >= dur)
                {
                    _tickPulseTimer = -1f;
                    if (_lockRoot != null) _lockRoot.localScale = Vector3.one;
                }
                else
                {
                    float u = _tickPulseTimer / dur;
                    float pulse = 1f + 0.22f * Mathf.Sin(u * Mathf.PI);
                    if (_lockRoot != null) _lockRoot.localScale = Vector3.one * pulse;
                }
            }
        }

        private void StepShatter(float t, float dt)
        {
            // 1. Trigger wood_break & spawn 26 textured 3D wood shards at exact SHATTER_BREAK_TIME = 0.46s!
            bool broken = t >= ShatterBreakTime;
            if (broken && !_shatterBroken)
            {
                _shatterBroken = true;
                AudioService.Instance.PlaySfx("wood_break");
                HapticService.Instance.Trigger(HapticEvent.HexBreak);
                if (_backplateSr != null) _backplateSr.gameObject.SetActive(false);
                if (_leftDoorSr != null) _leftDoorSr.gameObject.SetActive(false);
                if (_rightDoorSr != null) _rightDoorSr.gameObject.SetActive(false);
                if (_frameSr != null) _frameSr.gameObject.SetActive(false);
                for (int i = 0; i < _crackLines.Count; i++)
                    if (_crackLines[i] != null) _crackLines[i].gameObject.SetActive(false);

                SpawnWoodShards();
                Vector3 localFxPos = _vfxParent != null ? _vfxParent.InverseTransformPoint(transform.position) : transform.position;
                GodotVfxLibrary.SpawnWoodDoorBreak(_vfxParent, localFxPos, _baseSortingOrder + 12, false);
            }

            // 2. Door tension tremor & spreading fracture cracks (0.00s .. 0.46s)
            if (!broken && _artRoot != null)
            {
                Vector4 dPose = SampleHermitePose(ShatterDoorKeys, ShatterDoorTimes, t, Vector4.zero);
                _artRoot.localPosition = new Vector3(dPose.x * _sx, dPose.y * _sx, 0f);
                _artRoot.localRotation = Quaternion.Euler(0f, 0f, dPose.z);
                _artRoot.localScale = Vector3.one * dPose.w;

                float crackProg = Mathf.Clamp01((t - 0.12f) / (ShatterBreakTime - 0.12f));
                UpdateCrackLines(crackProg);
            }
            else if (_artRoot != null)
            {
                _artRoot.localPosition = Vector3.zero;
                _artRoot.localRotation = Quaternion.identity;
                _artRoot.localScale = Vector3.one;
            }

            // 3. Padlock shackle pop-open + padlock rattle -> ballistic fall & fade!
            if (_lockRoot != null)
            {
                float ringLift = SamplePiecewise(t,
                    new Vector2(0f, 0f), new Vector2(0.06f, 0f), new Vector2(0.11f, 17f),
                    new Vector2(0.135f, 10f), new Vector2(0.155f, 12f));
                float ringRot = SamplePiecewise(t,
                    new Vector2(0f, 0f), new Vector2(0.07f, 0f), new Vector2(0.125f, -29f),
                    new Vector2(0.155f, -24f));
                if (_ringPivotRoot != null)
                {
                    _ringPivotRoot.localPosition = new Vector3(
                        (RingPivotX - LockPivotX) * _uniformScale,
                        (LockPivotY - RingPivotY + ringLift) * _uniformScale, 0f);
                    _ringPivotRoot.localRotation = Quaternion.Euler(0f, 0f, ringRot);
                }

                Vector4 lPose;
                if (t <= ShatterLockFallTime)
                {
                    lPose = SampleHermitePose(ShatterLockKeys, ShatterLockTimes, t, new Vector4(110f, 30f, -125f, 0f));
                }
                else
                {
                    float f = t - ShatterLockFallTime;
                    Vector4 endK = ShatterLockKeys[ShatterLockKeys.Length - 1];
                    lPose = new Vector4(
                        endK.x + 110f * f,
                        endK.y + 30f * f - 0.5f * 2200f * f * f,
                        endK.z - 125f * f - 80f * f * f,
                        1f);
                }

                _lockRoot.localPosition = _lockAnchorLocal + new Vector3(lPose.x * _uniformScale, lPose.y * _uniformScale, 0f);
                _lockRoot.localRotation = Quaternion.Euler(0f, 0f, lPose.z);

                float lockAlpha = 1f - Smooth01((t - ShatterLockFadeTime) / ShatterLockFadeDur);
                float condAlpha = 1f - Smooth01((t - 0.08f) / 0.10f);
                _lockRoot.gameObject.SetActive(lockAlpha > 0.01f);
                if (_ringSr != null) _ringSr.color = new Color(1f, 1f, 1f, lockAlpha);
                if (_bodySr != null) _bodySr.color = new Color(1f, 1f, 1f, lockAlpha);
                if (_condIconSr != null && _condIconSr.gameObject.activeSelf) _condIconSr.color = new Color(1f, 1f, 1f, condAlpha * lockAlpha);
                if (_condCountTxt != null && _condCountTxt.gameObject.activeSelf) _condCountTxt.alpha = condAlpha * lockAlpha;
                if (_condIconQtyTxt != null && _condIconQtyTxt.gameObject.activeSelf) _condIconQtyTxt.alpha = condAlpha * lockAlpha;
            }

            // 4. Dual golden clasps fly apart on break (exact Godot _on_clasp_draw)
            if (broken)
            {
                float age = Mathf.Max(0f, t - ShatterBreakTime);
                float claspAlpha = 1f - Smooth01((age - 0.58f) / 0.24f);
                UpdateFlyingClasp(_claspLeftRoot, _claspLeftSr, -1f, Mathf.Max(0f, age - 0.02f), claspAlpha);
                UpdateFlyingClasp(_claspRightRoot, _claspRightSr, 1f, Mathf.Max(0f, age - 0.04f), claspAlpha);
                StepWoodShards(age);
            }
        }

        private void UpdateFlyingClasp(Transform root, SpriteRenderer sr, float dir, float age, float alpha)
        {
            if (root == null) return;
            root.gameObject.SetActive(alpha > 0.01f);
            float fa = age * 1.28f;
            float dx = dir * 95f * fa * _uniformScale;
            float dy = (35f * fa - 0.5f * 1320f * fa * fa) * _uniformScale;
            root.localPosition = _lockAnchorLocal + new Vector3(dx, dy, 0f);
            root.localRotation = Quaternion.Euler(0f, 0f, -dir * 2.4f * Mathf.Rad2Deg * age);
            if (sr != null) sr.color = new Color(1f, 1f, 1f, alpha);
        }

        private void BuildCrackLines()
        {
            ClearDynamicCracksAndShards();
            if (_sharedCrackMat == null)
            {
                var sh = Shader.Find("Sprites/Default");
                if (sh != null) _sharedCrackMat = new Material(sh);
            }

            // 6 jagged fracture lines radiating from the central padlock across the left & right wooden doors
            Vector2[][] paths =
            {
                new[] { new Vector2(85, 458), new Vector2(62, 365), new Vector2(44, 240), new Vector2(22, 110) },
                new[] { new Vector2(85, 458), new Vector2(114, 372), new Vector2(130, 265), new Vector2(152, 145) },
                new[] { new Vector2(85, 458), new Vector2(56, 545), new Vector2(40, 670), new Vector2(20, 795) },
                new[] { new Vector2(85, 458), new Vector2(116, 558), new Vector2(136, 685), new Vector2(150, 810) },
                new[] { new Vector2(85, 458), new Vector2(42, 430), new Vector2(15, 412) },
                new[] { new Vector2(85, 458), new Vector2(128, 488), new Vector2(156, 502) },
            };

            for (int i = 0; i < paths.Length; i++)
            {
                var go = new GameObject($"Crack_{i}");
                go.transform.SetParent(_artRoot, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.material = _sharedCrackMat;
                lr.startColor = new Color(0.24f, 0.11f, 0.04f, 0.92f);
                lr.endColor = new Color(0.32f, 0.16f, 0.06f, 0.72f);
                lr.startWidth = 4.2f * _sx;
                lr.endWidth = 1.6f * _sx;
                lr.sortingOrder = _baseSortingOrder + 3;
                lr.positionCount = paths[i].Length;

                var pts = new Vector3[paths[i].Length];
                for (int k = 0; k < paths[i].Length; k++)
                {
                    pts[k] = DesignToLocal(paths[i][k].x, paths[i][k].y);
                    pts[k].z = -0.01f;
                    lr.SetPosition(k, pts[0]);
                }
                _crackLines.Add(lr);
                _crackTargets.Add(pts);
            }
        }

        private void UpdateCrackLines(float progress)
        {
            for (int i = 0; i < _crackLines.Count; i++)
            {
                var lr = _crackLines[i];
                var pts = _crackTargets[i];
                if (lr == null || pts == null || pts.Length < 2) continue;
                int segs = pts.Length - 1;
                float scaled = progress * segs;
                lr.SetPosition(0, pts[0]);
                for (int k = 1; k < pts.Length; k++)
                {
                    float u = Mathf.Clamp01(scaled - (k - 1));
                    Vector3 prev = lr.GetPosition(k - 1);
                    lr.SetPosition(k, Vector3.Lerp(pts[k - 1], pts[k], u));
                    if (u <= 0f) lr.SetPosition(k, prev);
                }
            }
        }

        private void SpawnWoodShards()
        {
            var rng = new System.Random(108023 ^ GetInstanceID());
            if (_sharedShardBaseMat == null)
            {
                var sh = Shader.Find("Sprites/Default");
                if (sh != null) _sharedShardBaseMat = new Material(sh);
            }

            // Left door (2x5 = 10 jagged planks) + Right door (2x5 = 10 jagged planks) + Frame (6 strips) = 26 textured 3D shards!
            SpawnDoorGridShards(_leftFrontSp, 14f, 0f, 87f, 877f, 2, 5, -1f, rng);
            SpawnDoorGridShards(_rightFrontSp, 78f, 0f, 80f, 877f, 2, 5, 1f, rng);
            SpawnDoorGridShards(_frameSp, 0f, 0f, 170f, 877f, 2, 3, 0f, rng);
        }

        private void SpawnDoorGridShards(Sprite srcSp, float gx0, float gy0, float gw, float gh, int cols, int rows, float sideBias, System.Random rng)
        {
            if (srcSp == null || srcSp.texture == null) return;
            var mat = new Material(_sharedShardBaseMat);
            mat.mainTexture = srcSp.texture;
            _runtimeMaterials.Add(mat);

            Rect tr = srcSp.textureRect;
            float tw = srcSp.texture.width;
            float th = srcSp.texture.height;
            float uMin = tr.x / tw;
            float uMax = (tr.x + tr.width) / tw;
            float vMin = tr.y / th;
            float vMax = (tr.y + tr.height) / th;

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    float cu0 = (float)c / cols;
                    float cu1 = (float)(c + 1) / cols;
                    float cv0 = (float)r / rows;
                    float cv1 = (float)(r + 1) / rows;

                    float x0 = gx0 + cu0 * gw;
                    float x1 = gx0 + cu1 * gw;
                    float y0 = gy0 + cv0 * gh;
                    float y1 = gy0 + cv1 * gh;
                    float cx = (x0 + x1) * 0.5f;
                    float cy = (y0 + y1) * 0.5f;

                    // Slightly jitter quad corners for authentic jagged wood splinter silhouette!
                    float jx = gw * 0.08f;
                    float jy = gh * 0.025f;
                    Vector2[] dPts =
                    {
                        new Vector2(x0 + RngRange(rng, -jx, jx) * (c > 0 ? 1f : 0f), y0 + RngRange(rng, -jy, jy) * (r > 0 ? 1f : 0f)),
                        new Vector2(x1 + RngRange(rng, -jx, jx) * (c < cols - 1 ? 1f : 0f), y0 + RngRange(rng, -jy, jy) * (r > 0 ? 1f : 0f)),
                        new Vector2(x1 + RngRange(rng, -jx, jx) * (c < cols - 1 ? 1f : 0f), y1 + RngRange(rng, -jy, jy) * (r < rows - 1 ? 1f : 0f)),
                        new Vector2(x0 + RngRange(rng, -jx, jx) * (c > 0 ? 1f : 0f), y1 + RngRange(rng, -jy, jy) * (r < rows - 1 ? 1f : 0f)),
                    };

                    Vector3 origin = DesignToLocal(cx, cy);
                    var verts = new Vector3[4];
                    var uvs = new Vector2[4];
                    for (int k = 0; k < 4; k++)
                    {
                        verts[k] = DesignToLocal(dPts[k].x, dPts[k].y) - origin;
                        float nu = Mathf.Clamp01((dPts[k].x - gx0) / gw);
                        float nv = 1f - Mathf.Clamp01((dPts[k].y - gy0) / gh); // Unity V=1 top, Godot Y=0 top
                        uvs[k] = new Vector2(Mathf.Lerp(uMin, uMax, nu), Mathf.Lerp(vMin, vMax, nv));
                    }

                    var mesh = new Mesh { name = "WoodShard" };
                    mesh.vertices = verts;
                    mesh.uv = uvs;
                    mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                    mesh.RecalculateBounds();
                    _runtimeMeshes.Add(mesh);

                    var go = new GameObject("WoodShard");
                    go.transform.SetParent(transform, false);
                    go.transform.localPosition = origin;
                    var mf = go.AddComponent<MeshFilter>();
                    mf.sharedMesh = mesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = mat;
                    mr.sortingOrder = _baseSortingOrder + 5 + (r % 3);

                    // Radial impulse outward from SHATTER_ORIGIN + upward burst + 3D tumble!
                    Vector2 fromLock = new Vector2(cx - ShatterOriginX, ShatterOriginY - cy);
                    float dist = Mathf.Max(20f, fromLock.magnitude);
                    Vector2 dir = fromLock / dist;
                    float vx = (dir.x * RngRange(rng, 140f, 340f) + sideBias * RngRange(rng, 70f, 165f)) * _sx;
                    float vy = (dir.y * RngRange(rng, 60f, 190f) + RngRange(rng, 110f, 290f)) * _sy;

                    _shards.Add(new WoodShard
                    {
                        Go = go,
                        Renderer = mr,
                        Mesh = mesh,
                        OriginLocal = origin,
                        Velocity = new Vector3(vx, vy, 0f),
                        AngularVel = new Vector3(
                            RngRange(rng, -420f, 420f),
                            RngRange(rng, -520f, 520f),
                            RngRange(rng, -360f, 360f)),
                        Delay = Mathf.Clamp(dist / 1200f, 0f, 0.08f),
                        FadeDelay = RngRange(rng, 0.50f, 0.72f),
                        BaseColor = new Color(RngRange(rng, 0.92f, 1f), RngRange(rng, 0.90f, 1f), RngRange(rng, 0.88f, 1f), 1f)
                    });
                }
            }
        }

        private void StepWoodShards(float age)
        {
            float gravW = 2400f * _sy;
            if (_shardMpb == null) _shardMpb = new MaterialPropertyBlock();
            var mpb = _shardMpb;
            for (int i = 0; i < _shards.Count; i++)
            {
                var sh = _shards[i];
                if (sh.Go == null) continue;
                float t = Mathf.Max(0f, age - sh.Delay);
                float fallT = t * 1.24f;
                // Gentle horizontal air drag like Godot SHATTER_HORIZONTAL_TAIL_DRAG
                float dragX = (1f - Mathf.Exp(-2.2f * fallT)) / 2.2f;
                Vector3 pos = sh.OriginLocal + new Vector3(
                    sh.Velocity.x * dragX,
                    sh.Velocity.y * fallT - 0.5f * gravW * fallT * fallT,
                    -0.05f);
                sh.Go.transform.localPosition = pos;
                sh.Go.transform.localRotation = Quaternion.Euler(sh.AngularVel * t);

                float alpha = 1f - Smooth01((age - sh.FadeDelay) / 0.34f);
                sh.Go.SetActive(alpha > 0.01f);
                if (sh.Renderer != null)
                {
                    mpb.SetColor("_Color", new Color(sh.BaseColor.r, sh.BaseColor.g, sh.BaseColor.b, alpha));
                    sh.Renderer.SetPropertyBlock(mpb);
                }
            }
        }

        private void ClearDynamicCracksAndShards()
        {
            for (int i = 0; i < _crackLines.Count; i++)
                if (_crackLines[i] != null) Destroy(_crackLines[i].gameObject);
            _crackLines.Clear();
            _crackTargets.Clear();

            for (int i = 0; i < _shards.Count; i++)
                if (_shards[i].Go != null) Destroy(_shards[i].Go);
            _shards.Clear();

            for (int i = 0; i < _runtimeMeshes.Count; i++)
                if (_runtimeMeshes[i] != null) Destroy(_runtimeMeshes[i]);
            _runtimeMeshes.Clear();

            for (int i = 0; i < _runtimeMaterials.Count; i++)
                if (_runtimeMaterials[i] != null) Destroy(_runtimeMaterials[i]);
            _runtimeMaterials.Clear();
        }

        private void OnDestroy()
        {
            ClearDynamicCracksAndShards();
        }

        private Vector3 DesignToLocal(float gx, float gy)
        {
            return new Vector3((gx - DesignW * 0.5f) * _sx, (DesignH * 0.5f - gy) * _sy, 0f);
        }

        private void FitPartToDesignRect(SpriteRenderer sr, float gx, float gy, float gw, float gh)
        {
            if (sr == null || sr.sprite == null) return;
            Vector3 center = DesignToLocal(gx + gw * 0.5f, gy + gh * 0.5f);
            FitSpriteDirect(sr, center, gw * _sx, gh * _sy);
        }

        private static void FitSpriteDirect(SpriteRenderer sr, Vector3 localPos, float worldW, float worldH)
        {
            if (sr == null || sr.sprite == null) return;
            var b = sr.sprite.bounds.size;
            sr.transform.localPosition = localPos;
            sr.transform.localScale = new Vector3(
                worldW / Mathf.Max(0.05f, b.x),
                worldH / Mathf.Max(0.05f, b.y),
                1f);
        }

        private static SpriteRenderer CreatePart(string name, Transform parent, Sprite sp, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.sortingOrder = sortingOrder;
            return sr;
        }

        private static void EnsureClaspHalves(Sprite claspSp)
        {
            if (claspSp == null || claspSp.texture == null) return;
            if (_cachedClaspLeft != null && _cachedClaspRight != null) return;
            var tex = claspSp.texture;
            Rect r = claspSp.textureRect;
            float splitW = Mathf.Round(r.width * 0.54f);
            _cachedClaspLeft = Sprite.Create(tex, new Rect(r.x, r.y, splitW, r.height), new Vector2(0.5f, 0.5f), claspSp.pixelsPerUnit);
            _cachedClaspRight = Sprite.Create(tex, new Rect(r.x + splitW, r.y, r.width - splitW, r.height), new Vector2(0.5f, 0.5f), claspSp.pixelsPerUnit);
        }

        private static float Smooth01(float v)
        {
            float u = Mathf.Clamp01(v);
            return u * u * (3f - 2f * u);
        }

        private static float SamplePiecewise(float t, params Vector2[] keys)
        {
            if (keys == null || keys.Length == 0) return 0f;
            if (t <= keys[0].x) return keys[0].y;
            for (int i = 1; i < keys.Length; i++)
            {
                if (t <= keys[i].x)
                {
                    float u = Smooth01((t - keys[i - 1].x) / Mathf.Max(0.0001f, keys[i].x - keys[i - 1].x));
                    return Mathf.Lerp(keys[i - 1].y, keys[i].y, u);
                }
            }
            return keys[keys.Length - 1].y;
        }

        private static Vector4 SampleHermitePose(Vector4[] keys, float[] times, float sampleTime, Vector4 lastVelocity)
        {
            int last = keys.Length - 1;
            if (sampleTime <= times[0]) return keys[0];
            if (sampleTime >= times[last]) return keys[last];
            int idx = 0;
            while (idx + 1 < last && sampleTime > times[idx + 1]) idx++;
            Vector4 start = keys[idx];
            Vector4 end = keys[idx + 1];
            int before = Mathf.Max(0, idx - 1);
            int after = Mathf.Min(last, idx + 2);
            float dur = Mathf.Max(0.0001f, times[idx + 1] - times[idx]);
            Vector4 v0 = idx == 0 ? Vector4.zero : (end - keys[before]) / Mathf.Max(0.0001f, times[idx + 1] - times[before]);
            Vector4 v1 = idx + 1 == last ? lastVelocity : (keys[after] - start) / Mathf.Max(0.0001f, times[after] - times[idx]);
            float u = (sampleTime - times[idx]) / dur;
            float u2 = u * u;
            float u3 = u2 * u;
            return start * (2f * u3 - 3f * u2 + 1f)
                 + v0 * dur * (u3 - 2f * u2 + u)
                 + end * (-2f * u3 + 3f * u2)
                 + v1 * dur * (u3 - u2);
        }

        private static float RngRange(System.Random rng, float min, float max)
        {
            return min + (float)rng.NextDouble() * (max - min);
        }
    }
}
