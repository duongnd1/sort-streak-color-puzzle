#if UNITY_EDITOR || SORTSTREAK_QA_TEST
using System;
using SortStreak.Polish;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SortStreak.Modern
{
    /// <summary>
    /// QA / Test-build-only Level Picker overlay (compiled ONLY in Unity Editor or when SORTSTREAK_QA_TEST is defined).
    /// Lets testers jump to any level 1..999 with or without syncing prior cleared progress, plus quick milestone buttons.
    /// Stripped 100% from Production Release APK builds.
    /// </summary>
    public sealed class ModernQaOverlay : MonoBehaviour
    {
        public event Action<int, bool> OnJumpLevelRequested;

        private RectTransform _root;
        private TMP_InputField _levelInput;
        private int _selectedLevel = 1;

        public void Build(Transform canvasParent)
        {
            if (_root != null) return;
            var reg = PolishMaterialRegistry.Instance;
            TMP_FontAsset font = reg != null ? reg.primaryFont : null;

            var scrimGo = new GameObject("ModernQaOverlay", typeof(RectTransform), typeof(Image));
            scrimGo.transform.SetParent(canvasParent, false);
            _root = scrimGo.GetComponent<RectTransform>();
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            _root.offsetMin = Vector2.zero;
            _root.offsetMax = Vector2.zero;
            var scrimImg = scrimGo.GetComponent<Image>();
            scrimImg.color = new Color(0f, 0f, 0f, 0.65f);
            scrimImg.raycastTarget = true;
            scrimGo.AddComponent<Button>().onClick.AddListener(Hide);

            // Center modal card
            var cardGo = new GameObject("QaCard", typeof(RectTransform), typeof(Image));
            cardGo.transform.SetParent(_root, false);
            var cardRt = cardGo.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(880f, 760f);
            var cardImg = cardGo.GetComponent<Image>();
            cardImg.color = new Color32(252, 245, 228, 255);
            cardImg.raycastTarget = true;

            // Header bar
            var hdrGo = new GameObject("Header", typeof(RectTransform), typeof(Image));
            hdrGo.transform.SetParent(cardRt, false);
            var hdrRt = hdrGo.GetComponent<RectTransform>();
            hdrRt.anchorMin = new Vector2(0f, 1f);
            hdrRt.anchorMax = new Vector2(1f, 1f);
            hdrRt.pivot = new Vector2(0.5f, 1f);
            hdrRt.sizeDelta = new Vector2(0f, 108f);
            hdrGo.GetComponent<Image>().color = new Color32(42, 132, 214, 255);

            CreateTmp("Title", hdrRt, new Vector2(-24f, 0f), new Vector2(720f, 70f), "QA TEST - CHON LEVEL", 40, Color.white, font);
            var closeBtn = CreateBtn("CloseBtn", hdrRt, new Vector2(382f, 0f), new Vector2(76f, 76f), "X", 34, new Color32(224, 68, 62, 255), font, Hide);
            closeBtn.GetComponent<RectTransform>().anchorMin = new Vector2(0.5f, 0.5f);
            closeBtn.GetComponent<RectTransform>().anchorMax = new Vector2(0.5f, 0.5f);

            // Stepper row: [-10] [-1] [Input] [+1] [+10]
            CreateBtn("BtnM10", cardRt, new Vector2(-330f, 185f), new Vector2(116f, 82f), "-10", 30, new Color32(96, 118, 148, 255), font, () => AdjustLevel(-10));
            CreateBtn("BtnM1", cardRt, new Vector2(-200f, 185f), new Vector2(116f, 82f), "-1", 32, new Color32(96, 118, 148, 255), font, () => AdjustLevel(-1));

            var inpGo = new GameObject("LevelInput", typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
            inpGo.transform.SetParent(cardRt, false);
            var inpRt = inpGo.GetComponent<RectTransform>();
            inpRt.anchoredPosition = new Vector2(0f, 185f);
            inpRt.sizeDelta = new Vector2(246f, 86f);
            inpGo.GetComponent<Image>().color = Color.white;
            var textArea = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D));
            textArea.transform.SetParent(inpRt, false);
            var taRt = textArea.GetComponent<RectTransform>();
            taRt.anchorMin = Vector2.zero; taRt.anchorMax = Vector2.one;
            taRt.offsetMin = new Vector2(12f, 6f); taRt.offsetMax = new Vector2(-12f, -6f);
            var inpText = CreateTmp("Text", taRt, Vector2.zero, Vector2.zero, "1", 42, new Color32(42, 26, 12, 255), font);
            inpText.rectTransform.anchorMin = Vector2.zero; inpText.rectTransform.anchorMax = Vector2.one;
            _levelInput = inpGo.GetComponent<TMP_InputField>();
            _levelInput.textViewport = taRt;
            _levelInput.textComponent = inpText;
            _levelInput.contentType = TMP_InputField.ContentType.IntegerNumber;
            _levelInput.characterLimit = 4;
            _levelInput.text = "1";
            _levelInput.onEndEdit.AddListener(val =>
            {
                if (int.TryParse(val, out int parsed))
                    SetLevel(parsed);
                else
                    SetLevel(_selectedLevel);
            });

            CreateBtn("BtnP1", cardRt, new Vector2(200f, 185f), new Vector2(116f, 82f), "+1", 32, new Color32(96, 118, 148, 255), font, () => AdjustLevel(1));
            CreateBtn("BtnP10", cardRt, new Vector2(330f, 185f), new Vector2(116f, 82f), "+10", 30, new Color32(96, 118, 148, 255), font, () => AdjustLevel(10));

            // Quick Milestone Chips (2 rows x 5 buttons)
            var presets = new (int lv, string label)[]
            {
                (1, "Lv 1\nTut"), (5, "Lv 5\nRope"), (8, "Lv 8\nLock"), (10, "Lv 10\nGate"), (11, "Lv 11\nRank+Tw"),
                (15, "Lv 15"), (20, "Lv 20"), (26, "Lv 26\nIce"), (41, "Lv 41\nSun"), (201, "Lv 201\nGen")
            };
            for (int i = 0; i < presets.Length; i++)
            {
                int col = i % 5;
                int row = i / 5;
                int target = presets[i].lv;
                float x = (col - 2) * 164f;
                float y = 48f - row * 106f;
                CreateBtn($"Preset_{target}", cardRt, new Vector2(x, y), new Vector2(148f, 88f),
                    presets[i].label, 22, new Color32(236, 164, 52, 255), font, () => SetLevel(target));
            }

            // Action Buttons
            CreateBtn("BtnGoSync", cardRt, new Vector2(0f, -186f), new Vector2(760f, 94f),
                "VAO MAN NAY (MO KHOA TIEN DO)", 31, new Color32(48, 178, 72, 255), font, () =>
                {
                    int lv = ParseCurrentLevel();
                    Hide();
                    OnJumpLevelRequested?.Invoke(lv, true);
                });

            CreateBtn("BtnGoKeepSave", cardRt, new Vector2(0f, -296f), new Vector2(760f, 84f),
                "CHOI THU MAN NAY (GIU SAVE CU)", 28, new Color32(42, 132, 214, 255), font, () =>
                {
                    int lv = ParseCurrentLevel();
                    Hide();
                    OnJumpLevelRequested?.Invoke(lv, false);
                });

            _root.gameObject.SetActive(false);
        }

        public void Show(int currentLevel)
        {
            if (_root == null) return;
            SetLevel(Mathf.Clamp(currentLevel, 1, 999));
            _root.SetAsLastSibling();
            _root.gameObject.SetActive(true);
        }

        public void Hide()
        {
            if (_root != null) _root.gameObject.SetActive(false);
        }

        private void AdjustLevel(int delta) => SetLevel(_selectedLevel + delta);

        private void SetLevel(int lv)
        {
            _selectedLevel = Mathf.Clamp(lv, 1, 999);
            if (_levelInput != null)
                _levelInput.text = _selectedLevel.ToString();
        }

        private int ParseCurrentLevel()
        {
            if (_levelInput != null && int.TryParse(_levelInput.text, out int parsed))
                return Mathf.Clamp(parsed, 1, 999);
            return Mathf.Clamp(_selectedLevel, 1, 999);
        }

        private static GameObject CreateBtn(string name, Transform parent, Vector2 pos, Vector2 size, string label, float fontSize, Color bg, TMP_FontAsset font, Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = bg;
            go.GetComponent<Button>().onClick.AddListener(() => onClick?.Invoke());
            CreateTmp("Label", rt, Vector2.zero, size - new Vector2(12f, 8f), label, fontSize, Color.white, font);
            return go;
        }

        private static TMP_Text CreateTmp(string name, Transform parent, Vector2 pos, Vector2 size, string text, float fontSize, Color color, TMP_FontAsset font)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 16f;
            tmp.fontSizeMax = fontSize;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
#endif
