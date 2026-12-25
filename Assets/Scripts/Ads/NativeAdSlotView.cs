using UnityEngine;
using UnityEngine.UI;

namespace SortStreak.Ads
{
    /// <summary>Lightweight placeholder slot used when no native-ad SDK is installed.</summary>
    public sealed class NativeAdSlotView : MonoBehaviour
    {
        private RectTransform _root;

        public static NativeAdSlotView Create(RectTransform parent, Vector2 anchoredPosition, Vector2 size)
        {
            var go = new GameObject("NativeAdSlot", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var slot = go.AddComponent<NativeAdSlotView>();
            slot._root = go.GetComponent<RectTransform>();
            slot._root.SetParent(parent, false);
            slot._root.anchoredPosition = anchoredPosition;
            slot._root.sizeDelta = size;
            go.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
            go.SetActive(false);
            return slot;
        }

        public void Show(NativeAdPayload payload) { gameObject.SetActive(true); }
        public void Hide() { gameObject.SetActive(false); }
    }
}
