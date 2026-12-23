using TMPro;
using UnityEngine;

namespace SortStreak.Polish
{
    /// <summary>
    /// 1:1 port of Godot FinishTitleLabel / CurveLabel curved baseline text:
    /// Bends each TMP character quad smoothly along an upward rainbow arc and rotates it tangent to the arch.
    /// Uses deferred LateUpdate + re-entrancy guard so ForceMeshUpdate never recurses via TEXT_CHANGED_EVENT.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public sealed class GodotCurvedTitleTMP : MonoBehaviour
    {
        public float arcHeight = 32f;
        public float maxHalfSpan = 360f;

        private TMP_Text _tmp;
        private string _lastText;
        private float _lastFontSize;
        private Vector2 _lastSize;
        private bool _dirty = true;
        private bool _applying;

        private void Awake()
        {
            _tmp = GetComponent<TMP_Text>();
        }

        private void OnEnable()
        {
            if (_tmp == null) _tmp = GetComponent<TMP_Text>();
            TMPro_EventManager.TEXT_CHANGED_EVENT.Add(OnTmpChanged);
            _dirty = true;
        }

        private void OnDisable()
        {
            TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(OnTmpChanged);
        }

        private void OnTmpChanged(UnityEngine.Object obj)
        {
            if (!_applying && obj == _tmp)
                _dirty = true;
        }

        private void LateUpdate()
        {
            if (_tmp == null || _applying) return;
            var sz = _tmp.rectTransform.rect.size;
            if (_dirty || _tmp.havePropertiesChanged || _tmp.text != _lastText || !Mathf.Approximately(_tmp.fontSize, _lastFontSize) || sz != _lastSize)
            {
                ApplyCurve();
            }
        }

        public void MarkDirty()
        {
            _dirty = true;
        }

        public void ApplyCurve()
        {
            if (_applying) return;
            if (_tmp == null) _tmp = GetComponent<TMP_Text>();
            if (_tmp == null || string.IsNullOrEmpty(_tmp.text))
            {
                _dirty = false;
                return;
            }

            _applying = true;
            _dirty = false;
            try
            {
                _lastText = _tmp.text;
                _lastFontSize = _tmp.fontSize;
                _lastSize = _tmp.rectTransform.rect.size;

                _tmp.ForceMeshUpdate();
                var textInfo = _tmp.textInfo;
                int charCount = textInfo.characterCount;
                if (charCount == 0) return;

                float minX = float.MaxValue;
                float maxX = float.MinValue;
                for (int i = 0; i < charCount; i++)
                {
                    var ch = textInfo.characterInfo[i];
                    if (!ch.isVisible) continue;
                    if (ch.bottomLeft.x < minX) minX = ch.bottomLeft.x;
                    if (ch.topRight.x > maxX) maxX = ch.topRight.x;
                }
                if (minX >= maxX) return;

                float midX = (minX + maxX) * 0.5f;
                float halfW = Mathf.Max(140f, Mathf.Min(maxHalfSpan, (maxX - minX) * 0.5f));
                if (Mathf.Abs(arcHeight) < 0.1f) return;

                for (int i = 0; i < charCount; i++)
                {
                    var ch = textInfo.characterInfo[i];
                    if (!ch.isVisible) continue;

                    int matIdx = ch.materialReferenceIndex;
                    int vIdx = ch.vertexIndex;
                    var verts = textInfo.meshInfo[matIdx].vertices;

                    Vector3 charMid = new Vector3((verts[vIdx].x + verts[vIdx + 2].x) * 0.5f, ch.baseLine, 0f);
                    float nx = Mathf.Clamp((charMid.x - midX) / halfW, -1.25f, 1.25f);

                    float yOff = arcHeight * (1f - nx * nx);
                    float slope = -2f * arcHeight * nx / halfW;
                    float angleRad = Mathf.Atan(slope);
                    float cosA = Mathf.Cos(angleRad);
                    float sinA = Mathf.Sin(angleRad);

                    for (int k = 0; k < 4; k++)
                    {
                        Vector3 rel = verts[vIdx + k] - charMid;
                        float rx = rel.x * cosA - rel.y * sinA;
                        float ry = rel.x * sinA + rel.y * cosA;
                        verts[vIdx + k] = new Vector3(charMid.x + rx, charMid.y + ry + yOff, rel.z);
                    }
                }

                for (int m = 0; m < textInfo.meshInfo.Length; m++)
                {
                    var mi = textInfo.meshInfo[m];
                    if (mi.mesh == null) continue;
                    mi.mesh.vertices = mi.vertices;
                    _tmp.UpdateGeometry(mi.mesh, m);
                }
            }
            finally
            {
                _applying = false;
            }
        }
    }
}
