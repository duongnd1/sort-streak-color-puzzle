using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SortStreak.Polish
{
    /// <summary>
    /// 1:1 port of Godot popup_motion.gd (0.25s QuadOut appear from 0.9 scale, 0.28s QuadIn disappear),
    /// wave_jump_effect.gd (per-character TMP mesh wave bounce), curved chapter title text,
    /// common button squash + SFX/haptic, and micro camera shake.
    /// </summary>
    public static class UiMotion
    {
        public const float PopupInDuration = 0.25f;
        public const float PopupOutDuration = 0.28f;
        public const float PopupStartScale = 0.9f;

        public static float EaseQuadOut(float t)
        {
            t = Mathf.Clamp01(t);
            return 1f - (1f - t) * (1f - t);
        }

        public static float EaseQuadIn(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t;
        }

        public static float EaseBackOut(float t, float overshoot = 1.70158f)
        {
            t = Mathf.Clamp01(t) - 1f;
            return t * t * ((overshoot + 1f) * t + overshoot) + 1f;
        }

        public static IEnumerator AppearPopup(RectTransform content, CanvasGroup group, float duration = PopupInDuration, Action onComplete = null)
        {
            if (content == null) yield break;
            content.gameObject.SetActive(true);
            content.localScale = Vector3.one * PopupStartScale;
            if (group != null) group.alpha = 0f;

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = EaseQuadOut(elapsed / Mathf.Max(duration, 0.001f));
                content.localScale = Vector3.one * Mathf.Lerp(PopupStartScale, 1f, u);
                if (group != null) group.alpha = u;
                yield return null;
            }

            content.localScale = Vector3.one;
            if (group != null) group.alpha = 1f;
            onComplete?.Invoke();
        }

        public static IEnumerator DisappearPopup(RectTransform content, CanvasGroup layerGroup, float duration = PopupOutDuration, Action onComplete = null)
        {
            if (content == null) yield break;
            float startAlpha = layerGroup != null ? layerGroup.alpha : 1f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = EaseQuadIn(elapsed / Mathf.Max(duration, 0.001f));
                if (layerGroup != null) layerGroup.alpha = Mathf.Lerp(startAlpha, 0f, u);
                yield return null;
            }

            content.localScale = Vector3.one;
            content.gameObject.SetActive(false);
            if (layerGroup != null) layerGroup.alpha = 1f;
            onComplete?.Invoke();
        }
    }

    /// <summary>
    /// 1:1 port of Godot wave_jump_effect.gd on TMP_Text vertices.
    /// Exact constants: DURATION=0.8, START_INTERVAL=0.05, HEIGHT=30, MAIN_RATIO=0.5,
    /// TAIL_COUNT=2, TAIL_DECAY=0.1, UNDERSHOOT_RATIO=0.3, UPWARD_END=0.58, LOOP_INTERVAL=1.0.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public sealed class WaveJumpEffectTMP : MonoBehaviour
    {
        public const float Duration = 0.8f;
        public const float StartInterval = 0.05f;
        public const float DefaultHeight = 30.0f;
        public const float MainRatio = 0.5f;
        public const int TailCount = 2;
        public const float TailDecay = 0.1f;
        public const float UndershootRatio = 0.3f;
        public const float UpwardEnd = 0.58f;
        public const float LoopInterval = 1.0f;

        public float jumpHeight = DefaultHeight;
        public bool autoPlay = true;

        private TMP_Text _tmp;
        private float _startTime;
        private string _lastText = "";
        private int[] _visibleOrder = Array.Empty<int>();
        private int _visibleCount;

        private void Awake()
        {
            _tmp = GetComponent<TMP_Text>();
            _startTime = Time.time;
        }

        public void Restart()
        {
            _startTime = Time.time;
        }

        private void RebuildVisibleOrder(string text)
        {
            _lastText = text ?? "";
            _visibleOrder = new int[_lastText.Length];
            _visibleCount = 0;
            for (int i = 0; i < _lastText.Length; i++)
            {
                if (char.IsWhiteSpace(_lastText[i]))
                {
                    _visibleOrder[i] = -1;
                }
                else
                {
                    _visibleOrder[i] = _visibleCount++;
                }
            }
        }

        private void LateUpdate()
        {
            if (!autoPlay || _tmp == null) return;
            string current = _tmp.text ?? "";
            if (current != _lastText)
                RebuildVisibleOrder(current);
            if (_visibleCount <= 0) return;

            _tmp.ForceMeshUpdate();
            var textInfo = _tmp.textInfo;
            if (textInfo == null || textInfo.characterCount == 0) return;

            float cycle = Mathf.Max(_visibleCount - 1, 0) * StartInterval + Duration + LoopInterval;
            float elapsed = Mathf.Repeat(Mathf.Max(0f, Time.time - _startTime), cycle);

            for (int i = 0; i < textInfo.characterCount; i++)
            {
                var ch = textInfo.characterInfo[i];
                if (!ch.isVisible) continue;
                int order = (ch.index >= 0 && ch.index < _visibleOrder.Length) ? _visibleOrder[ch.index] : i;
                if (order < 0) continue;

                float t = (elapsed - order * StartInterval) / Duration;
                if (t <= 0f || t >= 1f) continue;

                float dy = WaveJumpY(t, jumpHeight);
                var meshInfo = textInfo.meshInfo[ch.materialReferenceIndex];
                int vIdx = ch.vertexIndex;
                Vector3 offset = new Vector3(0f, dy, 0f);
                meshInfo.vertices[vIdx + 0] += offset;
                meshInfo.vertices[vIdx + 1] += offset;
                meshInfo.vertices[vIdx + 2] += offset;
                meshInfo.vertices[vIdx + 3] += offset;
            }

            for (int m = 0; m < textInfo.meshInfo.Length; m++)
            {
                var mi = textInfo.meshInfo[m];
                mi.mesh.vertices = mi.vertices;
                _tmp.UpdateGeometry(mi.mesh, m);
            }
        }

        public static float WaveJumpY(float t, float height = DefaultHeight)
        {
            t = Mathf.Clamp01(t);
            if (t <= MainRatio) return Oscillation(t / MainRatio, height);
            float tailProgress = (t - MainRatio) / (1f - MainRatio);
            float tailPos = tailProgress * TailCount;
            int tailIndex = Mathf.Min(Mathf.FloorToInt(tailPos), TailCount - 1);
            float localT = tailPos - tailIndex;
            float tailHeight = height * Mathf.Pow(TailDecay, tailIndex + 1);
            return Oscillation(localT, tailHeight);
        }

        private static float Oscillation(float t, float height)
        {
            t = Mathf.Clamp01(t);
            if (t < UpwardEnd)
            {
                float up = Mathf.Sin(Mathf.PI * (t / UpwardEnd));
                return height * up * up;
            }
            float progress = (t - UpwardEnd) / (1f - UpwardEnd);
            float down = Mathf.Sin(Mathf.PI * progress);
            return -height * UndershootRatio * down * down;
        }
    }

    /// <summary>
    /// Replaces Godot curve_label.gd: bends TMP_Text along a smooth parabolic/circular arch for chapter titles & banners.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public sealed class CurveTextTMP : MonoBehaviour
    {
        public float archRadius = 900f;
        public float archAmount = 1.0f;

        private TMP_Text _tmp;

        private void Awake()
        {
            _tmp = GetComponent<TMP_Text>();
        }

        private void LateUpdate()
        {
            if (_tmp == null || Mathf.Abs(archAmount) < 0.001f || Mathf.Abs(archRadius) < 1f) return;
            _tmp.ForceMeshUpdate();
            var info = _tmp.textInfo;
            if (info == null || info.characterCount == 0) return;

            for (int i = 0; i < info.characterCount; i++)
            {
                var ch = info.characterInfo[i];
                if (!ch.isVisible) continue;
                var mi = info.meshInfo[ch.materialReferenceIndex];
                int vIdx = ch.vertexIndex;

                Vector3 center = (mi.vertices[vIdx] + mi.vertices[vIdx + 2]) * 0.5f;
                float angle = (center.x / archRadius) * archAmount;
                float cosA = Mathf.Cos(-angle);
                float sinA = Mathf.Sin(-angle);
                float dropY = archRadius * (Mathf.Cos(angle) - 1f);

                for (int k = 0; k < 4; k++)
                {
                    Vector3 rel = mi.vertices[vIdx + k] - center;
                    float rx = rel.x * cosA - rel.y * sinA;
                    float ry = rel.x * sinA + rel.y * cosA;
                    mi.vertices[vIdx + k] = new Vector3(center.x + rx, center.y + ry + dropY, rel.z);
                }
            }

            for (int m = 0; m < info.meshInfo.Length; m++)
            {
                var mi = info.meshInfo[m];
                mi.mesh.vertices = mi.vertices;
                _tmp.UpdateGeometry(mi.mesh, m);
            }
        }
    }

    /// <summary>
    /// Stagger nearby icons once when their screen becomes visible.
    /// </summary>
    public class IconEntrance : MonoBehaviour
    {
        protected Vector3 RestScale;
        protected bool Entering;
        private float _elapsed;

        protected virtual void OnEnable()
        {
            RestScale = transform.localScale;
            PlayEntrance();
        }

        protected void OnDisable()
        {
            transform.localScale = RestScale;
            Entering = false;
        }

        public void PlayEntrance()
        {
            _elapsed = -(transform.GetSiblingIndex() % 6) * .027f;
            Entering = true;
            transform.localScale = RestScale * .55f;
        }

        public void FinishEntrance()
        {
            if (!Entering) return;
            Entering = false;
            transform.localScale = RestScale;
        }

        protected virtual void Update()
        {
            if (!Entering) return;
            _elapsed += Mathf.Min(Time.unscaledDeltaTime, .05f);
            float t = Mathf.Clamp01(_elapsed / .31f);
            float u = t - 1f;
            float scale = 1f + .45f * u * u * (2.9f * u + 1.9f);
            transform.localScale = RestScale * scale;
            Entering = t < 1f;
        }
    }

    public sealed class CommonButtonMotion : IconEntrance, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public float pressedScale = 0.93f;
        public float animSpeed = 18f;
        public bool playSfx = true;
        public bool playHaptic = true;

        private Vector3 _targetScale = Vector3.one;

        protected override void OnEnable()
        {
            base.OnEnable();
            _targetScale = RestScale;
        }

        protected override void Update()
        {
            if (Entering)
            {
                base.Update();
                return;
            }
            if ((transform.localScale - _targetScale).sqrMagnitude > 0.00001f)
            {
                transform.localScale = Vector3.Lerp(transform.localScale, _targetScale, 1f - Mathf.Exp(-animSpeed * Time.unscaledDeltaTime));
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            Entering = false;
            _targetScale = RestScale * pressedScale;
            if (playSfx) AudioService.Instance.PlaySfx("button_click");
            if (playHaptic) HapticService.Instance.Trigger(HapticEvent.Button);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _targetScale = RestScale;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _targetScale = RestScale;
        }
    }

    /// <summary>
    /// Smooth damped micro-camera shake matching Godot combo/slam impacts.
    /// </summary>
    public sealed class MicroCameraShake : MonoBehaviour
    {
        private Vector3 _restLocalPos;
        private float _amplitude;
        private float _duration;
        private float _elapsed;
        private float _frequency = 34f;
        private float _seed;
        private bool _initialized;

        private void Awake()
        {
            _restLocalPos = transform.localPosition;
            _initialized = true;
        }

        public void Shake(float amplitudeWorld, float duration = 0.22f, float frequency = 34f)
        {
            if (!_initialized)
            {
                _restLocalPos = transform.localPosition;
                _initialized = true;
            }
            _amplitude = Mathf.Max(_amplitude, amplitudeWorld);
            _duration = Mathf.Max(_duration - _elapsed, duration);
            _elapsed = 0f;
            _frequency = frequency;
            _seed = UnityEngine.Random.value * 100f;
        }

        private void LateUpdate()
        {
            if (_amplitude <= 0.0001f) return;
            _elapsed += Time.deltaTime;
            if (_elapsed >= _duration)
            {
                _amplitude = 0f;
                transform.localPosition = _restLocalPos;
                return;
            }
            float decay = 1f - (_elapsed / Mathf.Max(_duration, 0.001f));
            decay *= decay;
            float t = _elapsed * _frequency;
            float ox = Mathf.Sin(t + _seed) * _amplitude * decay;
            float oy = Mathf.Cos(t * 1.17f + _seed * 1.7f) * _amplitude * decay;
            transform.localPosition = _restLocalPos + new Vector3(ox, oy, 0f);
        }
    }
}
