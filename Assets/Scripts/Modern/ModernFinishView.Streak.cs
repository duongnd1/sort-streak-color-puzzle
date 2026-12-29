using System.Collections;
using SortStreak.Polish;
using UnityEngine;
using UnityEngine.UI;

namespace SortStreak.Modern
{
    public sealed partial class ModernFinishView
    {
        private RectTransform _treeNotice;
        private Sprite _treeTrack, _treeFill;

        private void OnDestroy()
        {
            foreach (var sprite in new[] { _treeTrack, _treeFill })
            {
                if (sprite == null) continue;
                Destroy(sprite.texture);
                Destroy(sprite);
            }
        }

        // The tree store has already granted this tier. No inventory writes in the animation.
        private IEnumerator PlayFruitTreeReward(FinishSnapshot snap)
        {
            const string art = "FruitSwipeArt/Sprites/";
            var tier = snap.FruitTreeReward;
            var panel = CreateImg("FruitTreeNotice", _root, Vector2.zero, new Vector2(936, 336),
                GodotThemeCatalog.LoadResourceSprite(art + "UI/popup_card_cream_lime"));
            panel.preserveAspect = false;
            _treeNotice = panel.rectTransform;
            _treeNotice.anchorMin = _treeNotice.anchorMax = _treeNotice.pivot = new Vector2(.5f, 1f);
            UiViewportMetrics.GetSafeInsets(_root, out float width, out _, out float top, out _,
                out float left, out float right);
            float scale = Mathf.Min(1f, (width - left - right - 60f) / 936f);
            _treeNotice.localScale = Vector3.one * scale;
            Vector2 resting = new Vector2((left - right) * .5f, -top - 44f);
            Vector2 hidden = new Vector2(resting.x, 360f * scale);
            bool vi = GodotLocalization.IsVietnamese;
            Color ink = new Color32(66, 45, 25, 255);
            CreateTmp("TreeTitle", _treeNotice, new Vector2(-95, 90), new Vector2(608, 76),
                "FRUIT TREE", 59, new Color32(50, 126, 32, 255), false);
            var status = CreateTmp("TreeStatus", _treeNotice, new Vector2(-95, -82), new Vector2(648, 72),
                "", 36, ink, false);
            status.enableAutoSizing = true;
            status.fontSizeMin = 22;
            status.fontSizeMax = 36;
            if (_treeTrack == null)
            {
                _treeTrack = ModernLoadingView.CreateBarSprite(68, 6, new Color32(44, 69, 101, 255), new Color32(27, 45, 76, 255));
                _treeFill = ModernLoadingView.CreateBarSprite(56, 0, new Color32(5, 154, 35, 255), new Color32(120, 228, 42, 255));
            }
            var track = CreateImg("TreeProgress", _treeNotice, new Vector2(-95, 0), new Vector2(608, 68), _treeTrack);
            var fill = CreateImg("TreeFill", track.transform, new Vector2(6, 0), new Vector2(596, 56), _treeFill);
            track.type = fill.type = Image.Type.Sliced;
            track.preserveAspect = fill.preserveAspect = false;
            fill.rectTransform.anchorMin = fill.rectTransform.anchorMax = fill.rectTransform.pivot = new Vector2(0, .5f);
            var count = CreateTmp("TreeCount", track.transform, Vector2.zero, new Vector2(430, 60),
                $"{tier.Threshold - 1}/{tier.Threshold}", 38, Color.white, true);
            var gift = CreateImg("TreeGift", _treeNotice, new Vector2(316, 0), new Vector2(188, 210),
                GodotThemeCatalog.LoadResourceSprite(art + "EventGift/gift_box_closed_1_green"));
            status.text = vi ? "Thắng liên tiếp để mở quà" : "Win in a row to open the gift";
            for (float t = 0; t < .95f; t += Time.unscaledDeltaTime)
            {
                _treeNotice.anchoredPosition = Vector2.Lerp(hidden, resting, Mathf.SmoothStep(0, 1, t / .28f));
                float u = Mathf.SmoothStep(0, 1, (t - .32f) / .61f);
                fill.rectTransform.sizeDelta = new Vector2(596f * (tier.Threshold - 1 + u) / tier.Threshold, 56f);
                yield return null;
            }
            _treeNotice.anchoredPosition = resting;
            fill.rectTransform.sizeDelta = new Vector2(596, 56);
            count.text = $"{tier.Threshold}/{tier.Threshold}";
            AudioService.Instance.PlaySfx("tower_touch_reward", .75f);
            status.text = vi ? "Đủ chuỗi thắng để mở quà!" : "Streak reached! Gift unlocked!";
            for (float t = 0; t < 1.05f; t += Time.unscaledDeltaTime)
            {
                gift.rectTransform.localRotation = Quaternion.Euler(0, 0, 11f * Mathf.Sin(t * 38f));
                yield return null;
            }
            gift.rectTransform.localRotation = Quaternion.identity;
            gift.sprite = GodotThemeCatalog.LoadResourceSprite(art + "EventGift/gift_box_open");
            AudioService.Instance.PlaySfx("special_challenge_chest_open");
            HapticService.Instance.Trigger(HapticEvent.IqScorePop);
            var prizes = new GameObject("TreeRewards", typeof(RectTransform)).GetComponent<RectTransform>();
            prizes.SetParent(_treeNotice, false);
            prizes.anchoredPosition = new Vector2(-95, -82);
            status.gameObject.SetActive(false);
            RectTransform Prize(int x, string path, int amount)
            {
                var icon = CreateImg("RewardIcon", prizes, new Vector2(x - 62, 0), Vector2.one * 78,
                    GodotThemeCatalog.LoadResourceSprite(art + "UI/" + path));
                CreateTmp("Amount", prizes, new Vector2(x + 54, 0), new Vector2(166, 64),
                    "+" + amount, 42, ink, false);
                return icon.rectTransform;
            }
            var coin = Prize(-138, "FruitHome/game_coin_icon", tier.Coins);
            Prize(122, tier.Hint > 0 ? "PlayHud/play_btn_hint" : "PlayHud/play_btn_undo", tier.Hint + tier.Undo);
            for (float t = 0; t < .3f; t += Time.unscaledDeltaTime)
            {
                float u = t / .3f;
                prizes.localScale = Vector3.one * Mathf.SmoothStep(.3f, 1, u);
                gift.rectTransform.localScale = Vector3.one * (1 + .18f * Mathf.Sin(u * Mathf.PI));
                yield return null;
            }
            prizes.localScale = gift.rectTransform.localScale = Vector3.one;
            GetComponent<ModernCoinFlights>()?.PlayTree(coin);
            yield return new WaitForSecondsRealtime(1.15f);
            for (float t = 0; t < .24f; t += Time.unscaledDeltaTime)
            {
                _treeNotice.anchoredPosition = Vector2.Lerp(resting, hidden, Mathf.SmoothStep(0, 1, t / .24f));
                yield return null;
            }
            ClearTreeNotice();
            ShowFinishIntro(snap);
        }

        private void ClearTreeNotice()
        {
            if (_treeNotice == null) return;
            _treeNotice.gameObject.SetActive(false);
            Destroy(_treeNotice.gameObject);
            _treeNotice = null;
        }
    }
}
