using System;
using System.Collections.Generic;
using UnityEngine;

namespace SortStreak.Polish
{
    /// <summary>
    /// 1:1 port of Godot juice_rope_feedback_settings.gd.
    /// </summary>
    [Serializable]
    public sealed class GodotRopeFeedbackSettings
    {
        public const float DefaultMaxAngle = 12.0f;
        public const float EnhancedMaxAngle = 20.0f;
        public const float EnhancedUpperResponse = 1.35f;
        public const float EnhancedBottomResponse = 1.2f;

        public const float PickupReturnDuration = 0.3f;
        public const float PickupAmplitudeRatio = 0.0468f;
        public const float DropAmplitudeRatio = 0.0468f;
        public const float PullDistanceRatio = 0.5f;
        public const float PullVerticalDistanceRatio = 0.65f;
        public const float PullFullAmplitudeDistanceRatio = 0.25f;
        public const float DropRiseDuration = 0.12f;

        public int BoneCount = 10;
        public int Subdivisions = 2;
        public float WeightBlend = 0.65f;
        public float Frequency = 2.2f;
        public float Damping = 0.56f;
        public float MaxAngle = EnhancedMaxAngle; // Full-Juice default ON
        public float MaxOffset = 34.0f;
        public float InteractionAmplitude = 1f;
        public bool EnhancedResponseEnabled = true;

        public void SetEnhancedResponseEnabled(bool enabled)
        {
            EnhancedResponseEnabled = enabled;
            MaxAngle = enabled ? EnhancedMaxAngle : DefaultMaxAngle;
        }

        public float PositionResponse(float positionRatio)
        {
            if (EnhancedResponseEnabled)
            {
                float lowerRatio = Mathf.Clamp01((positionRatio - 0.5f) * 2.0f);
                return Mathf.Lerp(EnhancedUpperResponse, EnhancedBottomResponse, lowerRatio);
            }
            return 1.0f;
        }
    }

    /// <summary>
    /// 1:1 port of Godot juice_rope_feedback.gd:
    /// - MAX_PULSES = 8, MAX_CONTROL_POINTS = 17, 4 fixed hook controls.
    /// - Exact second-order damped oscillator response(), response_rate(), and 0.002s sub-stepped 7-node follow chain.
    /// - Uploads _Controls[17] and _FixedControls[4] to SortStreak/RopeDeformAA shader via MaterialPropertyBlock.
    /// </summary>
    public sealed class GodotRopeFeedback
    {
        public const int MaxPulses = 8;
        public const int MaxControlPoints = 17;
        private const float Tau = Mathf.PI * 2.0f;

        private sealed class Pulse
        {
            public float Height;
            public float Amplitude;
            public float T0;
            public float ReturnDuration;
            public float RiseDuration;
            public readonly float[] Xs = new float[7];
            public readonly float[] Vx = new float[7];
        }

        public GodotRopeFeedbackSettings Settings { get; }
        public float AttachmentY { get; set; }

        private float[] _boneY = Array.Empty<float>();
        private float[] _offsets = Array.Empty<float>();
        private float[] _feedbackOffsets = Array.Empty<float>();
        private float[] _carryOffsets = Array.Empty<float>();
        private float[] _carryVelocities = Array.Empty<float>();
        private readonly Vector4[] _gpuControls = new Vector4[MaxControlPoints];
        private readonly Vector4[] _gpuFixedControls = new Vector4[4];
        private readonly List<Pulse> _pulses = new List<Pulse>(MaxPulses);
        private Pulse _pull;

        private float _time;
        private float _topY;
        private float _anchor;
        private float _bottom = 1.0f;
        private int _count = 10;
        private float _blend;

        public GodotRopeFeedback(GodotRopeFeedbackSettings settings = null)
        {
            Settings = settings ?? new GodotRopeFeedbackSettings();
        }

        public int SegmentCount => _count;
        public float AnchorY => _anchor;
        public float BottomY => _bottom;
        public Vector4[] GpuControls => _gpuControls;
        public Vector4[] GpuFixedControls => _gpuFixedControls;

        public void ConfigureGeometry(float topY, float anchor, float bottom, float attachmentY)
        {
            _topY = topY;
            _anchor = anchor;
            _bottom = Mathf.Max(anchor + 1.0f, bottom);
            AttachmentY = attachmentY;
            _count = Mathf.Clamp(Settings.BoneCount, 2, MaxControlPoints - 1);
            _blend = Settings.WeightBlend;

            _boneY = new float[_count + 1];
            _offsets = new float[_count + 1];
            _feedbackOffsets = new float[_count + 1];
            _carryOffsets = new float[_count + 1];
            _carryVelocities = new float[_count + 1];

            float firstY = Mathf.Clamp(AttachmentY, _anchor + 1.0f, _bottom - 1.0f);
            _boneY[0] = _anchor;
            for (int i = 1; i <= _count; i++)
            {
                _boneY[i] = Mathf.Lerp(firstY, _bottom, (float)(i - 1) / Mathf.Max(1, _count - 1));
            }

            for (int i = 0; i < MaxControlPoints; i++)
                _gpuControls[i] = Vector4.zero;
            for (int i = 0; i <= _count; i++)
                _gpuControls[i] = new Vector4(_boneY[i], 0f, 0f, 0f);

            _gpuFixedControls[0] = new Vector4(_topY, 0f, 0f, 0f);
            _gpuFixedControls[1] = new Vector4(_anchor, 0f, 0f, 0f);
            _gpuFixedControls[2] = new Vector4(_anchor, 0f, 0f, 0f);
            _gpuFixedControls[3] = new Vector4(_anchor, 0f, 0f, 0f);
        }

        public static float Response(float age, float frequency, float damping)
        {
            if (age <= 0f) return 0f;
            float omega = Tau * frequency;
            if (damping < 0.999f)
            {
                float wd = omega * Mathf.Sqrt(1f - damping * damping);
                return Mathf.Exp(-damping * omega * age) * Mathf.Sin(wd * age) * omega / wd;
            }
            if (damping <= 1.001f)
            {
                return omega * age * Mathf.Exp(-omega * age);
            }
            float root = Mathf.Sqrt(damping * damping - 1f);
            float r1 = -omega * (damping - root);
            float r2 = -omega * (damping + root);
            return omega * (Mathf.Exp(r1 * age) - Mathf.Exp(r2 * age)) / (r1 - r2);
        }

        public static float ResponseRate(float age, float frequency, float damping)
        {
            if (age < 0f) return 0f;
            float omega = Tau * frequency;
            if (damping < 0.999f)
            {
                float wd = omega * Mathf.Sqrt(1f - damping * damping);
                return omega * Mathf.Exp(-damping * omega * age) * (Mathf.Cos(wd * age) - damping * omega / wd * Mathf.Sin(wd * age));
            }
            if (damping <= 1.001f)
            {
                return omega * Mathf.Exp(-omega * age) * (1f - omega * age);
            }
            float root = Mathf.Sqrt(damping * damping - 1f);
            float r1 = -omega * (damping - root);
            float r2 = -omega * (damping + root);
            return omega * (r1 * Mathf.Exp(r1 * age) - r2 * Mathf.Exp(r2 * age)) / (r1 - r2);
        }

        private static float Smoothstep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(edge1 - edge0, 0.00001f));
            return t * t * (3f - 2f * t);
        }

        private Pulse NewPulse(float height, float amplitude, float returnDuration)
        {
            return new Pulse
            {
                Height = height,
                Amplitude = amplitude,
                T0 = _time,
                ReturnDuration = Mathf.Max(0.05f, returnDuration),
                RiseDuration = 0f
            };
        }

        private void AppendPulse(Pulse pulse)
        {
            if (_pulses.Count == MaxPulses)
            {
                Pulse prev = _pulses[0];
                _pulses.RemoveAt(0);
                float span = Mathf.Max(_bottom - _anchor, 1f);
                for (int i = 0; i < _boneY.Length; i++)
                {
                    float depth = (_boneY[i] - _anchor) / span;
                    float end = FollowDuration(prev);
                    float fade = 1f - Smoothstep(end - 0.35f, end, _time - prev.T0);
                    _carryOffsets[i] += FollowSample(prev, depth, false) * fade;
                    _carryVelocities[i] += FollowSample(prev, depth, true) * fade;
                }
            }
            _pulses.Add(pulse);
        }

        public void SetPull(float height, float offset, float returnDuration = GodotRopeFeedbackSettings.PickupReturnDuration)
        {
            if (_pull == null)
                _pull = NewPulse(height, offset, returnDuration);
            _pull.Height = height;
            _pull.Amplitude = offset;
        }

        public void ReleasePull()
        {
            if (_pull == null) return;
            _pull.T0 = _time;
            AppendPulse(_pull);
            _pull = null;
        }

        public void TriggerDrop(float height, float direction, float amplitude, float returnDuration = GodotRopeFeedbackSettings.PickupReturnDuration)
        {
            if (Mathf.Approximately(direction, 0f) || Mathf.Approximately(amplitude, 0f))
                return;
            var pulse = NewPulse(height, direction * amplitude, returnDuration);
            pulse.RiseDuration = GodotRopeFeedbackSettings.DropRiseDuration;
            AppendPulse(pulse);
        }

        public void Stop()
        {
            _pull = null;
            _pulses.Clear();
            Array.Clear(_feedbackOffsets, 0, _feedbackOffsets.Length);
            Array.Clear(_carryOffsets, 0, _carryOffsets.Length);
            Array.Clear(_carryVelocities, 0, _carryVelocities.Length);
        }

        public bool IsActive()
        {
            if (_pulses.Count > 0 || _pull != null) return true;
            for (int i = 0; i < _carryOffsets.Length; i++)
            {
                if (Mathf.Abs(_carryOffsets[i]) > 1e-5f || Mathf.Abs(_carryVelocities[i]) > 1e-5f)
                    return true;
            }
            return false;
        }

        private float DriveDepth(Pulse pulse)
        {
            return Mathf.Clamp((pulse.Height - _anchor) / Mathf.Max(_bottom - _anchor, 1f), 0.001f, 0.999f);
        }

        private static float SampleDepth(int index, float driveDepth)
        {
            return index <= 3
                ? driveDepth * index / 3f
                : Mathf.Lerp(driveDepth, 1f, (index - 3) / 3f);
        }

        private float FollowSample(Pulse pulse, float depth, bool velocity)
        {
            float[] nodes = velocity ? pulse.Vx : pulse.Xs;
            float driveDepth = DriveDepth(pulse);
            float at = depth <= driveDepth
                ? (depth / driveDepth * 3f)
                : (3f + (depth - driveDepth) / (1f - driveDepth) * 3f);
            int idx = Mathf.Clamp(Mathf.FloorToInt(at), 0, 5);
            return Mathf.Lerp(nodes[idx], nodes[idx + 1], Mathf.Clamp01(at - idx));
        }

        private static float FollowDuration(Pulse pulse)
        {
            return Mathf.Max(1.2f, pulse.RiseDuration + pulse.ReturnDuration + 0.65f);
        }

        private void AdvanceFollow(Pulse pulse, float delta, bool pulling)
        {
            float remaining = Mathf.Min(Mathf.Max(delta, 0f), 0.04f);
            float age = _time - pulse.T0 - remaining;
            float omega = 28f * Settings.Frequency / 2.2f;
            float damping = Settings.Damping;
            float strength = pulse.Amplitude;
            float returnDur = pulse.ReturnDuration;
            float riseDur = pulse.RiseDuration;
            float driveDepth = DriveDepth(pulse);

            while (remaining > 1e-6f)
            {
                float dt = Mathf.Min(remaining, 0.002f);
                age += dt;
                float wave = 1f;
                if (!pulling)
                {
                    wave = (riseDur > 0f && age <= riseDur)
                        ? Mathf.Sin(Mathf.PI * 0.5f * Mathf.Clamp01(age / riseDur))
                        : Mathf.Cos(Mathf.PI * 0.5f * Mathf.Clamp01((age - riseDur) / returnDur));
                }

                float target = strength * wave * wave;
                pulse.Vx[3] += (omega * omega * (target - pulse.Xs[3]) - 2f * damping * omega * pulse.Vx[3]) * dt;
                pulse.Xs[3] += pulse.Vx[3] * dt;

                for (int i = 1; i < pulse.Xs.Length; i++)
                {
                    if (i == 3) continue;
                    float depth = SampleDepth(i, driveDepth);
                    float segOmega = omega * Mathf.Lerp(1f, 0.78f, depth);
                    float followTarget = i < 3 ? (pulse.Xs[3] * depth / driveDepth) : pulse.Xs[i - 1];
                    pulse.Vx[i] += (segOmega * segOmega * (followTarget - pulse.Xs[i]) - 2f * damping * segOmega * pulse.Vx[i]) * dt;
                    pulse.Xs[i] += pulse.Vx[i] * dt;
                }
                remaining -= dt;
            }
        }

        public void Advance(float delta)
        {
            float dt = Mathf.Max(delta, 0f);
            _time += dt;
            if (_pull != null)
                AdvanceFollow(_pull, dt, true);

            float freq = Settings.Frequency;
            float damp = Settings.Damping;
            float omega = Tau * freq;
            float resp = Response(dt, freq, damp);
            float rate = ResponseRate(dt, freq, damp);

            for (int i = 0; i < _carryOffsets.Length; i++)
            {
                float off = _carryOffsets[i];
                float vel = _carryVelocities[i];
                _carryOffsets[i] = off * (rate / omega + 2f * damp * resp) + vel * resp / omega;
                _carryVelocities[i] = -off * omega * resp + vel * rate / omega;
            }

            for (int i = _pulses.Count - 1; i >= 0; i--)
            {
                var p = _pulses[i];
                if (_time - p.T0 >= FollowDuration(p))
                    _pulses.RemoveAt(i);
                else
                    AdvanceFollow(p, dt, false);
            }

            if (_boneY.Length == 0) return;

            float span = Mathf.Max(_bottom - _anchor, 1f);
            float attachDepth = Mathf.Max((_boneY[1] - _anchor) / span, 0.001f);
            float maxSlope = Mathf.Tan(Settings.MaxAngle * Mathf.Deg2Rad);

            for (int i = 0; i <= _count; i++)
            {
                float depth = (_boneY[i] - _anchor) / span;
                float rootWeight = Smoothstep(0f, attachDepth, depth);
                float offset = _carryOffsets[i];
                if (_pull != null)
                    offset += FollowSample(_pull, depth, false);
                for (int p = 0; p < _pulses.Count; p++)
                {
                    var pulse = _pulses[p];
                    float end = FollowDuration(pulse);
                    float fade = 1f - Smoothstep(end - 0.35f, end, _time - pulse.T0);
                    offset += FollowSample(pulse, depth, false) * fade;
                }
                float limit = Settings.MaxOffset * rootWeight;
                offset = Mathf.Clamp(offset, -limit, limit);
                if (i > 0)
                {
                    float maxStep = maxSlope * (_boneY[i] - _boneY[i - 1]);
                    offset = Mathf.Clamp(offset, _feedbackOffsets[i - 1] - maxStep, _feedbackOffsets[i - 1] + maxStep);
                }
                _feedbackOffsets[i] = offset;
            }
        }

        public void Pose(Func<float, float> baseDx = null)
        {
            for (int i = 0; i < _boneY.Length; i++)
            {
                float h = _boneY[i];
                // Scale after the spring limits so even a full pull has the same reduction.
                float dx = (baseDx != null ? baseDx(h) : 0f) + _feedbackOffsets[i] * Settings.InteractionAmplitude;
                _offsets[i] = dx;
                _gpuControls[i] = new Vector4(h, dx, 0f, 0f);
            }
            for (int i = 0; i < 4; i++)
            {
                float h = _gpuFixedControls[i].x;
                _gpuFixedControls[i] = new Vector4(h, baseDx != null ? baseDx(h) : 0f, 0f, 0f);
            }
        }

        public float SampleDx(float height)
        {
            if (_boneY.Length < 2 || height <= _anchor) return 0f;
            int low = 0;
            int high = _count;
            while (high - low > 1)
            {
                int mid = (low + high) / 2;
                if (_boneY[mid] <= height) low = mid;
                else high = mid;
            }
            float w = Mathf.Clamp01((height - _boneY[low]) / Mathf.Max(_boneY[low + 1] - _boneY[low], 0.001f));
            w = Mathf.Lerp(w, Smoothstep(0f, 1f, w), _blend);
            return _offsets[low] * (1f - w) + _offsets[low + 1] * w;
        }
    }

    /// <summary>
    /// Renders a subdivided rope strip mesh deformed in real time by GodotRopeFeedback + SortStreak/RopeDeformAA shader.
    /// World scale: rope local Y goes downwards (0 at top -> -length at bottom), while UV2.x carries Godot positive height (0 -> lengthPx).
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class GodotRopeMeshView : MonoBehaviour
    {
        private static readonly int PropControls = Shader.PropertyToID("_Controls");
        private static readonly int PropFixedControls = Shader.PropertyToID("_FixedControls");
        private static readonly int PropSegmentCount = Shader.PropertyToID("_SegmentCount");
        private static readonly int PropWeightBlend = Shader.PropertyToID("_WeightBlend");
        private static readonly int PropSampleUvBounds = Shader.PropertyToID("_SampleUvBounds");
        private static readonly int PropUnrollProgress = Shader.PropertyToID("_UnrollProgress");
        private static readonly int PropSmoothSpanV = Shader.PropertyToID("_SmoothSpanV");
        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PropColor = Shader.PropertyToID("_Color");

        private Material _ownedMaterial;
        private MeshRenderer _shadow;
        private SpriteRenderer _top, _bottom, _topShadow, _bottomShadow;

        public void EnableShadow(SpriteRenderer top, SpriteRenderer bottom)
        {
            if (_shadow != null) return;
            _top = top;
            _bottom = bottom;
            var root = new GameObject("RopeShadow");
            root.transform.SetParent(transform, false);
            root.transform.localPosition = new Vector3(0.026f, -0.032f, 0f);
            root.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _shadow = root.AddComponent<MeshRenderer>();
            _shadow.sharedMaterial = _mr.sharedMaterial;
            _shadow.sortingOrder = _mr.sortingOrder - 1;
            _topShadow = CreateCapShadow();
            _bottomShadow = CreateCapShadow();
        }

        private SpriteRenderer CreateCapShadow()
        {
            var cap = new GameObject("KnotShadow").AddComponent<SpriteRenderer>();
            cap.transform.SetParent(_shadow.transform, false);
            cap.sortingOrder = _shadow.sortingOrder;
            return cap;
        }

        private void LateUpdate()
        {
            if (_shadow == null) return;
            // Reuse the final bend and unroll controls, including during refill.
            _mr.GetPropertyBlock(_mpb);
            var tint = new Color(0.14f, 0.07f, 0.05f, 0.12f * _mpb.GetColor(PropColor).a);
            _mpb.SetColor(PropColor, tint);
            _shadow.SetPropertyBlock(_mpb);
            SyncCapShadow(_top, _topShadow, tint);
            SyncCapShadow(_bottom, _bottomShadow, tint);
        }

        private static void SyncCapShadow(SpriteRenderer cap, SpriteRenderer shadow, Color tint)
        {
            shadow.enabled = cap.enabled && cap.gameObject.activeSelf;
            if (!shadow.enabled) return;
            shadow.sprite = cap.sprite;
            shadow.color = tint;
            shadow.transform.SetLocalPositionAndRotation(cap.transform.localPosition, cap.transform.localRotation);
            shadow.transform.localScale = cap.transform.localScale;
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_ownedMaterial != null) Destroy(_ownedMaterial);
        }

        private MeshFilter _mf;
        private MeshRenderer _mr;
        private Mesh _mesh;
        private MaterialPropertyBlock _mpb;

        public GodotRopeFeedback Feedback { get; private set; } = new GodotRopeFeedback();
        public float PixelsPerUnit { get; private set; } = 100f;
        public float RopeLengthPx { get; private set; } = 600f;
        public float RopeWidthPx { get; private set; } = 28f;

        private readonly Vector4[] _worldControls = new Vector4[GodotRopeFeedback.MaxControlPoints];
        private readonly Vector4[] _worldFixedControls = new Vector4[4];

        private void Awake()
        {
            EnsureComponents();
        }

        private void EnsureComponents()
        {
            if (_mf == null) _mf = GetComponent<MeshFilter>();
            if (_mr == null) _mr = GetComponent<MeshRenderer>();
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            if (Feedback == null) Feedback = new GodotRopeFeedback();
        }

        public void BuildRope(Texture2D ropeTexture, float widthPx, float lengthPx, float anchorPx = 40f, float attachmentPx = 90f, float ppu = 100f, int sortingOrder = 5, Vector4? sampleUvBounds = null, bool smoothSingleSpanV = false)
        {
            EnsureComponents();
            PixelsPerUnit = Mathf.Max(1f, ppu);
            RopeWidthPx = widthPx;
            RopeLengthPx = Mathf.Max(anchorPx + 20f, lengthPx);

            Feedback.ConfigureGeometry(0f, anchorPx, RopeLengthPx, attachmentPx);

            int rows = Mathf.Max(32, Feedback.SegmentCount * 4);
            if (_mesh == null)
            {
                _mesh = new Mesh { name = "GodotRopeStrip" };
                _mesh.MarkDynamic();
            }
            else
            {
                _mesh.Clear();
            }

            int vertCount = (rows + 1) * 2;
            var verts = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var uv2s = new Vector2[vertCount];
            var colors = new Color[vertCount];
            var tris = new int[rows * 6];

            float halfW = (widthPx * 0.5f) / PixelsPerUnit;
            float tileV = smoothSingleSpanV ? 1.0f : Mathf.Max(1f, RopeLengthPx / Mathf.Max(widthPx * 2.1f, 44f));

            for (int r = 0; r <= rows; r++)
            {
                float t = (float)r / rows;
                float hPx = t * RopeLengthPx;
                float yWorld = -hPx / PixelsPerUnit;
                float vCoord = 1f - t * tileV;

                int vi = r * 2;
                verts[vi] = new Vector3(-halfW, yWorld, 0f);
                verts[vi + 1] = new Vector3(halfW, yWorld, 0f);

                uvs[vi] = new Vector2(0f, vCoord);
                uvs[vi + 1] = new Vector2(1f, vCoord);

                uv2s[vi] = new Vector2(hPx, t);
                uv2s[vi + 1] = new Vector2(hPx, t);

                colors[vi] = Color.white;
                colors[vi + 1] = Color.white;

                if (r < rows)
                {
                    int ti = r * 6;
                    tris[ti + 0] = vi;
                    tris[ti + 1] = vi + 1;
                    tris[ti + 2] = vi + 2;
                    tris[ti + 3] = vi + 1;
                    tris[ti + 4] = vi + 3;
                    tris[ti + 5] = vi + 2;
                }
            }

            _mesh.vertices = verts;
            _mesh.uv = uvs;
            _mesh.uv2 = uv2s;
            _mesh.colors = colors;
            _mesh.triangles = tris;
            _mesh.RecalculateBounds();
            _mf.sharedMesh = _mesh;

            if (_mr.sharedMaterial == null)
            {
                var reg = PolishMaterialRegistry.Instance;
                var sh = reg != null ? reg.GetShader("SortStreak/RopeDeformAA") : Shader.Find("SortStreak/RopeDeformAA");
                if (sh != null)
                    _mr.sharedMaterial = _ownedMaterial = new Material(sh);
            }

            _mr.sortingOrder = sortingOrder;
            _mr.GetPropertyBlock(_mpb);
            if (ropeTexture != null)
                _mpb.SetTexture(PropMainTex, ropeTexture);
            _mpb.SetColor(PropColor, Color.white);
            Vector4 uvBounds = sampleUvBounds ?? new Vector4(0f, 0.16f, 1f, 0.98f);
            _mpb.SetVector(PropSampleUvBounds, uvBounds);
            _mpb.SetFloat(PropUnrollProgress, 1f);
            _mpb.SetFloat(PropSmoothSpanV, smoothSingleSpanV ? 1f : 0f);
            _mr.SetPropertyBlock(_mpb);

            ApplyPoseToShader(null);
        }

        public void SetUnrollProgress(float unroll01)
        {
            EnsureComponents();
            _mr.GetPropertyBlock(_mpb);
            _mpb.SetFloat(PropUnrollProgress, Mathf.Clamp01(unroll01));
            _mr.SetPropertyBlock(_mpb);
        }

        public void SetTint(Color color)
        {
            EnsureComponents();
            _mr.GetPropertyBlock(_mpb);
            _mpb.SetColor(PropColor, color);
            _mr.SetPropertyBlock(_mpb);
        }

        public void StepAndUpload(float deltaTime, Func<float, float> baseDxPx = null)
        {
            EnsureComponents();
            Feedback.Advance(deltaTime);
            ApplyPoseToShader(baseDxPx);
        }

        public void ApplyPoseToShader(Func<float, float> baseDxPx)
        {
            EnsureComponents();
            Feedback.Pose(baseDxPx);
            float invPpu = 1f / PixelsPerUnit;
            var src = Feedback.GpuControls;
            for (int i = 0; i < GodotRopeFeedback.MaxControlPoints; i++)
                _worldControls[i] = new Vector4(src[i].x, src[i].y * invPpu, 0f, 0f);
            var fsrc = Feedback.GpuFixedControls;
            for (int i = 0; i < 4; i++)
                _worldFixedControls[i] = new Vector4(fsrc[i].x, fsrc[i].y * invPpu, 0f, 0f);

            _mr.GetPropertyBlock(_mpb);
            _mpb.SetVectorArray(PropControls, _worldControls);
            _mpb.SetVectorArray(PropFixedControls, _worldFixedControls);
            _mpb.SetInt(PropSegmentCount, Feedback.SegmentCount);
            _mpb.SetFloat(PropWeightBlend, Feedback.Settings.WeightBlend);
            _mr.SetPropertyBlock(_mpb);
        }

        public float SampleWorldDx(float heightPx)
        {
            return Feedback != null ? Feedback.SampleDx(heightPx) / PixelsPerUnit : 0f;
        }

        public float SampleTangentDeg(float heightPx, float stepPx = 28f)
        {
            if (Feedback == null) return 0f;
            float h0 = Mathf.Max(0f, heightPx - stepPx);
            float h1 = Mathf.Max(h0 + 1f, heightPx);
            float dx = Feedback.SampleDx(h1) - Feedback.SampleDx(h0);
            float dy = h1 - h0;
            return Mathf.Atan2(dx, dy) * Mathf.Rad2Deg;
        }
    }
}
