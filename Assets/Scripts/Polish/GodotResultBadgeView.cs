using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace SortStreak.Polish
{
    /// <summary>
    /// 1:1 port of Godot result_badge.gd:
    /// - Supports S / A / B static badges and full layered Rise badge:
    ///   finish_rise_body + finish_rise_rim + finish_rise_arrow + finish_rise_mask (SortStreak/FinishRiseSweep)
    ///   + 9 twinkling stars (finish_rise_spark_1..3, finish_rise_idle_1..6) over 12.0s cycle.
    /// - Exact Godot stamp slam: scale 10.0 -> 0.9 (0.175s) -> 1.0 (0.075s) with impact callback.
    /// </summary>
    public sealed class GodotResultBadgeView : MonoBehaviour
    {
        public const float StampDuration = 0.25f;
        public const float StampPressDuration = 0.175f;
        public const float StampFromScale = 10.0f;
        public const float StampDipScale = 0.9f;
        public const float RiseCycleDuration = 12.0f;

        private RectTransform _rt;
        private CanvasGroup _cg;
        private Image _ratingImg;
        private GameObject _riseRoot;
        private Image _riseSweepImg;
        private Material _riseSweepMat;
        private readonly Image[] _riseStars = new Image[9];
        private readonly float[] _starPhases = { 0.12f, 0.76f, 1.15f, 0.27f, 0.56f, 1.04f, 1.20f, 1.57f, 1.88f };
        private readonly float[] _starFreqs = { 2.4f, 2.8f, 2.1f, 1.9f, 2.2f, 1.7f, 2.0f, 2.3f, 1.8f };

        private FinishBadgeKind _kind = FinishBadgeKind.None;
        private bool _riseActive;
        private float _riseTime;
        private Coroutine _stampRoutine;

        public FinishBadgeKind Kind => _kind;
        public bool HasBadge => _kind != FinishBadgeKind.None;

        public static GodotResultBadgeView Create(Transform parent, Vector2 anchoredPos, Vector2 size)
        {
            var go = new GameObject("ResultBadge", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            var view = go.AddComponent<GodotResultBadgeView>();
            view.Build(rt);
            return view;
        }

        private void Build(RectTransform rt)
        {
            _rt = rt;
            _cg = GetComponent<CanvasGroup>();
            var reg = PolishMaterialRegistry.Instance;

            // Static S / A / B image
            _ratingImg = CreateLayer("Rating", _rt, Vector2.zero, _rt.sizeDelta);
            _ratingImg.preserveAspect = true;

            // Layered Rise badge (exact Godot finish_rise_* stack)
            _riseRoot = new GameObject("Rise", typeof(RectTransform));
            _riseRoot.transform.SetParent(_rt, false);
            var riseRt = _riseRoot.GetComponent<RectTransform>();
            riseRt.anchorMin = Vector2.zero;
            riseRt.anchorMax = Vector2.one;
            riseRt.offsetMin = Vector2.zero;
            riseRt.offsetMax = Vector2.zero;

            var body = CreateLayer("Body", riseRt, Vector2.zero, _rt.sizeDelta);
            body.sprite = reg != null ? reg.GetSprite("finish_rise_body") : null;
            body.preserveAspect = true;

            // Sweep shine clipped by finish_rise_mask using SortStreak/FinishRiseSweep
            _riseSweepImg = CreateLayer("Sweep", riseRt, Vector2.zero, _rt.sizeDelta);
            _riseSweepImg.sprite = reg != null ? reg.GetSprite("finish_rise_mask") : null;
            _riseSweepImg.preserveAspect = true;
            Shader swSh = reg != null ? reg.GetShader("SortStreak/FinishRiseSweep") : Shader.Find("SortStreak/FinishRiseSweep");
            if (swSh != null)
            {
                _riseSweepMat = new Material(swSh);
                _riseSweepImg.material = _riseSweepMat;
            }

            var rim = CreateLayer("Rim", riseRt, Vector2.zero, _rt.sizeDelta);
            rim.sprite = reg != null ? reg.GetSprite("finish_rise_rim") : null;
            rim.preserveAspect = true;

            var arrow = CreateLayer("Arrow", riseRt, Vector2.zero, _rt.sizeDelta * 0.56f);
            arrow.sprite = reg != null ? reg.GetSprite("finish_rise_arrow") : null;
            arrow.preserveAspect = true;

            // 9 twinkling stars matching Godot result_badge.gd (Spark1..3 + Idle1..6)
            string[] starKeys =
            {
                "finish_rise_spark_1", "finish_rise_spark_2", "finish_rise_spark_3",
                "finish_rise_idle_1", "finish_rise_idle_2", "finish_rise_idle_3",
                "finish_rise_idle_4", "finish_rise_idle_5", "finish_rise_idle_6"
            };
            Vector2[] starOffsets =
            {
                new Vector2(-28f,  30f), new Vector2( 30f,  26f), new Vector2( 22f, -26f),
                new Vector2(-34f,  10f), new Vector2(-14f,  36f), new Vector2( 16f,  35f),
                new Vector2( 36f,   4f), new Vector2(-26f, -24f), new Vector2(  2f, -34f)
            };
            float[] starSizes = { 24f, 22f, 20f, 16f, 15f, 16f, 15f, 14f, 14f };

            for (int i = 0; i < 9; i++)
            {
                var st = CreateLayer("Star_" + i, riseRt, starOffsets[i], new Vector2(starSizes[i], starSizes[i]));
                st.sprite = reg != null ? reg.GetSprite(starKeys[i]) : null;
                st.preserveAspect = true;
                st.color = new Color(1f, 1f, 1f, 0f);
                _riseStars[i] = st;
            }

            ResetBadge();
        }

        public void Configure(FinishBadgeKind kind)
        {
            _kind = kind;
            var reg = PolishMaterialRegistry.Instance;
            bool isRise = kind == FinishBadgeKind.Rise;

            if (_ratingImg != null)
            {
                _ratingImg.gameObject.SetActive(!isRise && kind != FinishBadgeKind.None);
                if (!isRise && kind != FinishBadgeKind.None && reg != null)
                {
                    string key = kind == FinishBadgeKind.S ? "S" : (kind == FinishBadgeKind.A ? "A" : "B");
                    _ratingImg.sprite = reg.GetSprite(key);
                }
            }
            if (_riseRoot != null)
                _riseRoot.SetActive(isRise);

            ResetBadge();
        }

        public void ResetBadge()
        {
            if (_stampRoutine != null) { StopCoroutine(_stampRoutine); _stampRoutine = null; }
            _riseActive = false;
            _riseTime = 0f;
            if (_cg != null) _cg.alpha = 0f;
            if (_rt != null) _rt.localScale = Vector3.one * StampFromScale;
            if (_riseSweepMat != null) _riseSweepMat.SetFloat("_SweepOffset", 0f);
            if (_riseSweepImg != null) _riseSweepImg.color = new Color(1f, 1f, 1f, 0f);
            for (int i = 0; i < _riseStars.Length; i++)
                if (_riseStars[i] != null) _riseStars[i].color = new Color(1f, 1f, 1f, 0f);
            gameObject.SetActive(false);
        }

        public void PlayStamp(Action onImpact = null)
        {
            if (_kind == FinishBadgeKind.None) return;
            gameObject.SetActive(true);
            if (_stampRoutine != null) StopCoroutine(_stampRoutine);
            _stampRoutine = StartCoroutine(StampRoutine(onImpact));
        }

        private IEnumerator StampRoutine(Action onImpact)
        {
            _cg.alpha = 0f;
            _rt.localScale = Vector3.one * StampFromScale;
            float t = 0f;
            bool impactFired = false;

            while (t < StampDuration)
            {
                t += Time.unscaledDeltaTime;
                float alphaU = Mathf.Clamp01(t / (StampDuration * 0.5f));
                _cg.alpha = Mathf.Sin(alphaU * Mathf.PI * 0.5f);

                if (t < StampPressDuration)
                {
                    float u = Mathf.Clamp01(t / StampPressDuration);
                    float eased = Mathf.Sin(u * Mathf.PI * 0.5f);
                    float sc = Mathf.Lerp(StampFromScale, StampDipScale, eased);
                    _rt.localScale = Vector3.one * sc;
                }
                else
                {
                    if (!impactFired)
                    {
                        impactFired = true;
                        onImpact?.Invoke();
                    }
                    float u = Mathf.Clamp01((t - StampPressDuration) / (StampDuration - StampPressDuration));
                    float eased = (1f - Mathf.Cos(u * Mathf.PI)) * 0.5f;
                    float sc = Mathf.Lerp(StampDipScale, 1.0f, eased);
                    _rt.localScale = Vector3.one * sc;
                }
                yield return null;
            }

            if (!impactFired) onImpact?.Invoke();
            _cg.alpha = 1f;
            _rt.localScale = Vector3.one;
            _stampRoutine = null;

            if (_kind == FinishBadgeKind.Rise)
            {
                _riseTime = 0f;
                _riseActive = true;
            }
        }

        private void Update()
        {
            if (!_riseActive || _kind != FinishBadgeKind.Rise) return;
            _riseTime = Mathf.Repeat(_riseTime + Time.unscaledDeltaTime, RiseCycleDuration);

            // Godot result_badge.gd: 3 sweep passes over 12s (0.45..3.25, 4.45..7.25, 8.45..11.25)
            float local4 = Mathf.Repeat(_riseTime, 4.0f);
            float sweepOffset = 0f;
            float sweepAlpha = 0f;
            if (local4 >= 0.45f && local4 <= 3.25f)
            {
                float u = (local4 - 0.45f) / 2.80f;
                sweepOffset = Mathf.Lerp(0f, 371.0f, u);
                if (local4 < 0.95f) sweepAlpha = Mathf.SmoothStep(0f, 0.82f, (local4 - 0.45f) / 0.50f);
                else if (local4 > 2.75f) sweepAlpha = Mathf.SmoothStep(0.82f, 0f, (local4 - 2.75f) / 0.50f);
                else sweepAlpha = 0.82f;
            }

            if (_riseSweepMat != null) _riseSweepMat.SetFloat("_SweepOffset", sweepOffset);
            if (_riseSweepImg != null) _riseSweepImg.color = new Color(1f, 1f, 1f, sweepAlpha);

            for (int i = 0; i < _riseStars.Length; i++)
            {
                var st = _riseStars[i];
                if (st == null) continue;
                float pulse = Mathf.Sin((_riseTime + _starPhases[i]) * _starFreqs[i] * Mathf.PI);
                float a = Mathf.Clamp01((pulse - 0.25f) / 0.75f) * 0.92f;
                float sc = Mathf.Lerp(0.35f, 1.0f, a);
                st.color = new Color(1f, 1f, 1f, a);
                st.rectTransform.localScale = Vector3.one * sc;
            }
        }

        private static Image CreateLayer(string name, Transform parent, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            return img;
        }
    }
}
