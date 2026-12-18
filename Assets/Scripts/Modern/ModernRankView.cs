using System;
using SortStreak.Polish;
using Spine.Unity;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SortStreak.Modern
{
    /// <summary>
    /// 1:1 port of Godot Rank League Screen with real podium art, animal avatars, medals, and like Spine:
    /// - Top-3 Podium (`rank_opponent_streak_podium_1..3_bg` + crown icons + animal avatars)
    /// - Smooth ScrollRect with RectMask2D.softness = (0, 28) matching rank_scroll_fade.gdshader
    /// - Interactive Like button per row spawning effect_like Spine + rank_like_vote SFX!
    /// </summary>
    public sealed class ModernRankView : MonoBehaviour
    {
        public event Action OnCloseClicked;
        public event Action OnPlayClicked;
        public event Action<int> OnLikeRowClicked;
        public event Action OnClaimSeasonClicked;

        private RectTransform _root;
        private BoardVisualTheme _theme = BoardVisualTheme.GodotFlower;
        private Image _bgImg;
        private Image _backBgImg;
        private Image _backIconImg;
        private GameObject _claimSeasonBtnGo;
        private TMP_Text _tierTitle;
        private TMP_Text _subtitleText;
        private RectTransform _podiumRoot;
        private RectTransform _listContent;
        private ScrollRect _scrollRect;
        private RectTransform _playerBarRoot;
        private TMP_Text _playerBarRank;
        private TMP_Text _playerBarName;
        private TMP_Text _playerBarScore;
        private Image _playerBarCollectIcon;
        private RectTransform _fxOverlay;
        private int _playerRowIndex = -1;
        private int _totalRowCount = 1;

        public void Build(Transform canvasParent)
        {
            if (_root != null) return;
            var go = new GameObject("ModernRankView", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(canvasParent, false);
            _root = go.GetComponent<RectTransform>();
            Stretch(_root);
            _bgImg = go.GetComponent<Image>();

            // Dark scrim so Rank cards and podium pop with clarity
            var scrimGo = new GameObject("RankScrim", typeof(RectTransform), typeof(Image));
            scrimGo.transform.SetParent(_root, false);
            Stretch(scrimGo.GetComponent<RectTransform>());
            var scrimImg = scrimGo.GetComponent<Image>();
            scrimImg.color = new Color(0.08f, 0.14f, 0.24f, 0.78f);
            scrimImg.raycastTarget = false;

            // Header
            _tierTitle = CreateTmp("TierTitle", _root, new Vector2(0f, 835f), new Vector2(760f, 76f), "BOTANICAL LEAGUE", 48, Color.white, true);
            _subtitleText = CreateTmp("Subtitle", _root, new Vector2(0f, 770f), new Vector2(820f, 48f), "Top 10 promote to next league", 28, new Color(0.90f, 0.95f, 1f, 0.96f), true);

            // Back round icon button
            var closeGo = new GameObject("BtnClose", typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion));
            closeGo.transform.SetParent(_root, false);
            var crt = closeGo.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0f, 1f);
            crt.anchorMax = new Vector2(0f, 1f);
            crt.pivot = new Vector2(0f, 1f);
            crt.anchoredPosition = new Vector2(36f, -32f);
            crt.sizeDelta = new Vector2(114f, 114f);
            _backBgImg = closeGo.GetComponent<Image>();
            closeGo.GetComponent<Button>().onClick.AddListener(() => OnCloseClicked?.Invoke());

            var icGo = new GameObject("BackIcon", typeof(RectTransform), typeof(Image));
            icGo.transform.SetParent(crt, false);
            icGo.GetComponent<RectTransform>().sizeDelta = new Vector2(60f, 60f);
            _backIconImg = icGo.GetComponent<Image>();
            _backIconImg.raycastTarget = false;

            // Podium area
            var podGo = new GameObject("PodiumRoot", typeof(RectTransform));
            podGo.transform.SetParent(_root, false);
            _podiumRoot = podGo.GetComponent<RectTransform>();
            _podiumRoot.anchoredPosition = new Vector2(0f, 520f);
            _podiumRoot.sizeDelta = new Vector2(960f, 360f);

            // ScrollRect + RectMask2D with softness (leave room at bottom for pinned "You" bar!)
            var scrollGo = new GameObject("RankScroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            scrollGo.transform.SetParent(_root, false);
            var srt = scrollGo.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0.04f, 0.135f);
            srt.anchorMax = new Vector2(0.96f, 0.60f);
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;
            scrollGo.GetComponent<Image>().color = new Color(0.08f, 0.13f, 0.22f, 0.55f);

            var mask = scrollGo.GetComponent<RectMask2D>();
            mask.softness = new Vector2Int(0, 28);

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(scrollGo.transform, false);
            _listContent = contentGo.GetComponent<RectTransform>();
            _listContent.anchorMin = new Vector2(0f, 1f);
            _listContent.anchorMax = new Vector2(1f, 1f);
            _listContent.pivot = new Vector2(0.5f, 1f);
            _listContent.sizeDelta = new Vector2(0f, 800f);

            var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 12f;
            vlg.padding = new RectOffset(16, 16, 18, 24);
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            contentGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _scrollRect = scrollGo.GetComponent<ScrollRect>();
            _scrollRect.content = _listContent;
            _scrollRect.horizontal = false;
            _scrollRect.vertical = true;
            _scrollRect.scrollSensitivity = 36f;

            // Pinned "You" Sticky Bar at bottom so the player ALWAYS sees their exact rank & can jump to their row or Play!
            var barGo = new GameObject("PinnedPlayerBar", typeof(RectTransform), typeof(Image), typeof(Button));
            barGo.transform.SetParent(_root, false);
            _playerBarRoot = barGo.GetComponent<RectTransform>();
            _playerBarRoot.anchorMin = new Vector2(0.04f, 0.03f);
            _playerBarRoot.anchorMax = new Vector2(0.96f, 0.12f);
            _playerBarRoot.offsetMin = Vector2.zero;
            _playerBarRoot.offsetMax = Vector2.zero;
            var barImg = barGo.GetComponent<Image>();
            barImg.sprite = GodotThemeCatalog.GetGodotSprite("common_dialog_card_bg_blue_9");
            barImg.color = new Color(0.18f, 0.66f, 0.44f, 0.98f);
            barGo.GetComponent<Button>().onClick.AddListener(ScrollToPlayerRow);

            _playerBarRank = CreateTmp("MyRank", _playerBarRoot, new Vector2(-395f, 0f), new Vector2(120f, 70f), "#50", 36, new Color(1f, 0.94f, 0.46f, 1f), true);

            var myAvGo = new GameObject("MyAvatar", typeof(RectTransform), typeof(Image));
            myAvGo.transform.SetParent(_playerBarRoot, false);
            var myAvRt = myAvGo.GetComponent<RectTransform>();
            myAvRt.anchoredPosition = new Vector2(-290f, 0f);
            myAvRt.sizeDelta = new Vector2(78f, 78f);
            var myAvImg = myAvGo.GetComponent<Image>();
            myAvImg.raycastTarget = false;
            GodotThemeCatalog.ApplySprite(myAvImg, GodotThemeCatalog.GetGodotSprite("common_rank_avatar_animal_01"), Color.white, true);

            _playerBarName = CreateTmp("MyName", _playerBarRoot, new Vector2(-100f, 18f), new Vector2(280f, 44f), "You (Tap to locate)", 28, Color.white, true);

            var myColGo = new GameObject("MyCollectIcon", typeof(RectTransform), typeof(Image));
            myColGo.transform.SetParent(_playerBarRoot, false);
            var myColRt = myColGo.GetComponent<RectTransform>();
            myColRt.anchoredPosition = new Vector2(-175f, -22f);
            myColRt.sizeDelta = new Vector2(38f, 38f);
            _playerBarCollectIcon = myColGo.GetComponent<Image>();
            _playerBarCollectIcon.raycastTarget = false;
            _playerBarCollectIcon.preserveAspect = true;

            _playerBarScore = CreateTmp("MyScore", _playerBarRoot, new Vector2(-80f, -22f), new Vector2(180f, 38f), "0", 26, new Color(1f, 0.96f, 0.68f, 1f), true);

            var playGo = new GameObject("BtnPlayClimb", typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion));
            playGo.transform.SetParent(_playerBarRoot, false);
            var prt = playGo.GetComponent<RectTransform>();
            prt.anchoredPosition = new Vector2(305f, 0f);
            prt.sizeDelta = new Vector2(260f, 92f);
            GodotThemeCatalog.ApplySprite(playGo.GetComponent<Image>(),
                GodotThemeCatalog.GetGodotSprite("btn_primary_bg_orange", "common_btn_bg_primary"),
                new Color(0.95f, 0.60f, 0.14f, 1f), false);
            playGo.GetComponent<Button>().onClick.AddListener(() => OnPlayClicked?.Invoke());
            CreateTmp("PlayLbl", prt, Vector2.zero, new Vector2(240f, 70f), "PLAY & CLIMB", 26, Color.white, true);

            // Claim Season Reward button (visible when season ends)
            _claimSeasonBtnGo = new GameObject("BtnClaimSeason", typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion));
            _claimSeasonBtnGo.transform.SetParent(_root, false);
            var claimRt = _claimSeasonBtnGo.GetComponent<RectTransform>();
            claimRt.anchoredPosition = new Vector2(0f, 705f);
            claimRt.sizeDelta = new Vector2(420f, 78f);
            GodotThemeCatalog.ApplySprite(_claimSeasonBtnGo.GetComponent<Image>(),
                GodotThemeCatalog.GetGodotSprite("common_btn_bg_primary"),
                new Color(0.22f, 0.72f, 0.36f, 1f), false);
            _claimSeasonBtnGo.GetComponent<Button>().onClick.AddListener(() => OnClaimSeasonClicked?.Invoke());
            CreateTmp("ClaimLbl", claimRt, Vector2.zero, new Vector2(390f, 64f), "CLAIM SEASON REWARD!", 28, Color.white, true);
            _claimSeasonBtnGo.SetActive(false);

            // FX Overlay for effect_like Spine & season celebrations
            var fxGo = new GameObject("RankFxOverlay", typeof(RectTransform));
            fxGo.transform.SetParent(_root, false);
            _fxOverlay = fxGo.GetComponent<RectTransform>();
            Stretch(_fxOverlay);

            ApplyTheme(_theme);
            _root.gameObject.SetActive(false);
        }

        public void ApplyTheme(BoardVisualTheme theme)
        {
            _theme = theme;
            if (_root == null) return;
            GodotThemeCatalog.ApplySprite(_bgImg, GodotThemeCatalog.GetHomeBackgroundSprite(theme), new Color(0.11f, 0.17f, 0.28f, 1f), false);
            GodotThemeCatalog.ApplySprite(_backBgImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "common_nav_round_bg", "FruitSwipeArt/Sprites/UI/btn_round_blue"),
                new Color(0.24f, 0.42f, 0.64f, 1f), true);
            GodotThemeCatalog.ApplySprite(_backIconImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "Sprites/juice_sort/ic_back", "FruitSwipeArt/Sprites/UI/ic_back_arrow", "ic_back"),
                Color.white, true);
        }

        public void Show(RankSnapshot snap)
        {
            if (_root == null || snap == null) return;
            _root.gameObject.SetActive(true);
            _tierTitle.text = string.IsNullOrEmpty(snap.TierName) ? "BRONZE LEAGUE" : snap.TierName.ToUpperInvariant();
            string timePart = !string.IsNullOrEmpty(snap.CountdownText) ? snap.CountdownText : $"{snap.SeasonDaysLeft}d left";
            _subtitleText.text = $"Your Rank: #{snap.PlayerRank}  |  Score: {snap.PlayerScore}  |  {timePart}";
            if (_claimSeasonBtnGo != null) _claimSeasonBtnGo.SetActive(snap.CanClaimSeasonReward);

            RebuildPodium(snap);
            RebuildList(snap);
            if (_playerBarRank != null) _playerBarRank.text = $"#{snap.PlayerRank}";
            if (_playerBarName != null) _playerBarName.text = snap.PlayerRank <= 10 ? "You (Promotion Zone!)" : "You (Tap to locate)";
            if (_playerBarScore != null) _playerBarScore.text = snap.PlayerScore.ToString();
            if (_playerBarCollectIcon != null)
                GodotThemeCatalog.ApplySprite(_playerBarCollectIcon, GodotThemeCatalog.GetRankCollectSprite(snap.CollectIcon), Color.white, true);
            ScrollToPlayerRow();

            if (snap.PlayerRank < snap.PreviousPlayerRank)
            {
                AudioService.Instance.PlaySfx("rank_promote");
                var sp = GodotSpineHelper.SpawnUI("rank_completion", _fxOverlay, new Vector2(0f, 240f), 0.52f,
                    "season_win_intro", false, null, "season_win_idle", true);
                if (sp != null)
                {
                    CreateTmp("RankUpTxt", sp.transform, new Vector2(0f, 18f), new Vector2(640f, 90f),
                        $"RANK UP!  #{snap.PlayerRank}", 56, new Color(1f, 0.96f, 0.62f, 1f), true);
                    Destroy(sp.gameObject, 2.8f);
                }
            }
            else if (snap.SeasonFinished)
            {
                AudioService.Instance.PlaySfx("rank_season_win");
                var sp = GodotSpineHelper.SpawnUI("rank_new_season", _fxOverlay, new Vector2(0f, 220f), 0.52f,
                    "idle", true);
                if (sp != null)
                {
                    CreateTmp("NewSeasonTxt", sp.transform, new Vector2(0f, 12f), new Vector2(680f, 90f),
                        "NEW SEASON!", 58, Color.white, true);
                    Destroy(sp.gameObject, 2.8f);
                }
            }
        }

        public void Hide()
        {
            if (_root != null) _root.gameObject.SetActive(false);
        }

        private void RebuildPodium(RankSnapshot snap)
        {
            for (int i = _podiumRoot.childCount - 1; i >= 0; i--)
                Destroy(_podiumRoot.GetChild(i).gameObject);

            float[] xs = { 0f, -295f, 295f };
            float[] heights = { 260f, 212f, 188f };
            string[] podSprites =
            {
                "rank_opponent_streak_podium_1_bg",
                "rank_opponent_streak_podium_2_bg",
                "rank_opponent_streak_podium_3_bg"
            };
            string[] medalSprites =
            {
                "common_rank_ranks_detailpage_icon_top1",
                "common_rank_ranks_detailpage_icon_top2",
                "common_rank_ranks_detailpage_icon_top3"
            };
            Color[] fallbacks =
            {
                new Color(0.95f, 0.74f, 0.18f, 1f),
                new Color(0.76f, 0.80f, 0.86f, 1f),
                new Color(0.80f, 0.50f, 0.28f, 1f)
            };

            for (int i = 0; i < 3 && i < snap.Rows.Count; i++)
            {
                var row = snap.Rows[i];
                var colGo = new GameObject($"Podium_{i + 1}", typeof(RectTransform), typeof(Image));
                colGo.transform.SetParent(_podiumRoot, false);
                var rt = colGo.GetComponent<RectTransform>();
                rt.anchoredPosition = new Vector2(xs[i], -160f + heights[i] * 0.5f);
                rt.sizeDelta = new Vector2(262f, heights[i]);
                GodotThemeCatalog.ApplySprite(colGo.GetComponent<Image>(), GodotThemeCatalog.GetGodotSprite(podSprites[i]), fallbacks[i], false);

                // Consistent avatar by MemberId (Player = 01 Frog, Bots = 02..12)
                var avGo = new GameObject("Avatar", typeof(RectTransform), typeof(Image));
                avGo.transform.SetParent(rt, false);
                var avRt = avGo.GetComponent<RectTransform>();
                avRt.anchoredPosition = new Vector2(0f, heights[i] * 0.5f + 36f);
                avRt.sizeDelta = new Vector2(92f, 92f);
                GodotThemeCatalog.ApplySprite(avGo.GetComponent<Image>(), GodotThemeCatalog.GetGodotSprite(AvatarKeyForRow(row)), Color.white, true);

                // Medal badge
                var medGo = new GameObject("Medal", typeof(RectTransform), typeof(Image));
                medGo.transform.SetParent(rt, false);
                var medRt = medGo.GetComponent<RectTransform>();
                medRt.anchoredPosition = new Vector2(0f, 44f);
                medRt.sizeDelta = new Vector2(68f, 68f);
                GodotThemeCatalog.ApplySprite(medGo.GetComponent<Image>(), GodotThemeCatalog.GetGodotSprite(medalSprites[i]), Color.white, true);

                CreateTmp("Name", rt, new Vector2(0f, -14f), new Vector2(236f, 44f), row.Name, 26, Color.white, true);
                var podIcGo = new GameObject("CollectIcon", typeof(RectTransform), typeof(Image));
                podIcGo.transform.SetParent(rt, false);
                var podIcRt = podIcGo.GetComponent<RectTransform>();
                podIcRt.anchoredPosition = new Vector2(-46f, -54f);
                podIcRt.sizeDelta = new Vector2(36f, 36f);
                var podIcImg = podIcGo.GetComponent<Image>();
                podIcImg.raycastTarget = false;
                GodotThemeCatalog.ApplySprite(podIcImg, GodotThemeCatalog.GetRankCollectSprite(snap.CollectIcon), Color.white, true);
                CreateTmp("Score", rt, new Vector2(20f, -54f), new Vector2(130f, 38f), row.Score.ToString(), 26, new Color(1f, 0.94f, 0.62f, 1f), true);
            }
        }

        private void ScrollToPlayerRow()
        {
            if (_scrollRect == null || _totalRowCount <= 1 || _playerRowIndex < 0) return;
            Canvas.ForceUpdateCanvases();
            float norm = 1f - Mathf.Clamp01((float)_playerRowIndex / Mathf.Max(1, _totalRowCount - 1));
            _scrollRect.verticalNormalizedPosition = norm;
        }

        private void RebuildList(RankSnapshot snap)
        {
            for (int i = _listContent.childCount - 1; i >= 0; i--)
                Destroy(_listContent.GetChild(i).gameObject);

            _playerRowIndex = -1;
            _totalRowCount = Mathf.Max(1, snap.Rows.Count);

            var rowCardSp = GodotThemeCatalog.GetGodotSprite("common_dialog_card_bg_blue_9");
            var likeBtnSp = GodotThemeCatalog.GetThemeUiSprite(_theme, "btn_red_bg", "FruitSwipeArt/Sprites/UI/btn_pill_pink", "common_btn_bg_red");
            var likeIdleSp = GodotThemeCatalog.GetThemeUiSprite(_theme, "common_btn_bg_secondary", "FruitSwipeArt/Sprites/UI/btn_pill_blue");

            for (int i = 0; i < snap.Rows.Count; i++)
            {
                if (i == 10)
                {
                    // Visual Promotion Zone divider after Top 10
                    var divGo = new GameObject("PromotionDivider", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                    divGo.transform.SetParent(_listContent, false);
                    divGo.GetComponent<LayoutElement>().preferredHeight = 46f;
                    divGo.GetComponent<Image>().color = new Color(0.22f, 0.68f, 0.40f, 0.85f);
                    CreateTmp("DivTxt", divGo.transform, Vector2.zero, new Vector2(820f, 40f), "TOP 10 PROMOTE TO NEXT LEAGUE", 24, Color.white, true);
                }

                var row = snap.Rows[i];
                if (row.IsPlayer) _playerRowIndex = i;
                int rowIndex = i;
                var itemGo = new GameObject($"RankRow_{row.Rank}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                itemGo.transform.SetParent(_listContent, false);
                itemGo.GetComponent<LayoutElement>().preferredHeight = 104f;
                var rowImg = itemGo.GetComponent<Image>();
                rowImg.sprite = rowCardSp;
                rowImg.color = row.IsPlayer
                    ? new Color(0.32f, 0.80f, 0.56f, 0.96f)
                    : new Color(0.95f, 0.97f, 1f, 0.92f);

                var rt = itemGo.GetComponent<RectTransform>();
                CreateTmp("Rank", rt, new Vector2(-400f, 0f), new Vector2(96f, 70f), $"#{row.Rank}", 32, row.IsPlayer ? Color.white : new Color(0.18f, 0.28f, 0.42f, 1f), row.IsPlayer);

                // Consistent Animal Avatar (Player always uses 01 Frog matching pinned bar; bots use 02..12 by MemberId)
                var avGo = new GameObject("Avatar", typeof(RectTransform), typeof(Image));
                avGo.transform.SetParent(rt, false);
                var avRt = avGo.GetComponent<RectTransform>();
                avRt.anchoredPosition = new Vector2(-300f, 0f);
                avRt.sizeDelta = new Vector2(74f, 74f);
                GodotThemeCatalog.ApplySprite(avGo.GetComponent<Image>(), GodotThemeCatalog.GetGodotSprite(AvatarKeyForRow(row)), Color.white, true);

                string displayName = row.IsPlayer ? "You" : row.Name;
                CreateTmp("Name", rt, new Vector2(-100f, 0f), new Vector2(300f, 70f), displayName, 30, row.IsPlayer ? Color.white : new Color(0.14f, 0.22f, 0.34f, 1f), row.IsPlayer);

                // Seasonal Rank Collectible Icon next to score!
                var colIcGo = new GameObject("CollectIcon", typeof(RectTransform), typeof(Image));
                colIcGo.transform.SetParent(rt, false);
                var colIcRt = colIcGo.GetComponent<RectTransform>();
                colIcRt.anchoredPosition = new Vector2(105f, 0f);
                colIcRt.sizeDelta = new Vector2(42f, 42f);
                var colIcImg = colIcGo.GetComponent<Image>();
                colIcImg.raycastTarget = false;
                GodotThemeCatalog.ApplySprite(colIcImg, GodotThemeCatalog.GetRankCollectSprite(snap.CollectIcon), Color.white, true);

                CreateTmp("Score", rt, new Vector2(182f, 0f), new Vector2(120f, 70f), row.Score.ToString(), 32, row.IsPlayer ? new Color(1f, 0.96f, 0.52f, 1f) : new Color(0.84f, 0.48f, 0.06f, 1f), row.IsPlayer);

                // Like Vote Button spawning effect_like Spine
                var likeGo = new GameObject("BtnLike", typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion));
                likeGo.transform.SetParent(rt, false);
                var lrt = likeGo.GetComponent<RectTransform>();
                lrt.anchoredPosition = new Vector2(355f, 0f);
                lrt.sizeDelta = new Vector2(156f, 68f);
                var likeImg = likeGo.GetComponent<Image>();
                GodotThemeCatalog.ApplySprite(likeImg, row.LikedByPlayer ? likeBtnSp : likeIdleSp,
                    row.LikedByPlayer ? new Color(0.92f, 0.34f, 0.52f, 1f) : new Color(0.28f, 0.38f, 0.54f, 1f), false);

                // Real heart icon sprite instead of Unicode \u2665 (avoids missing glyph warning in BaggageGo-Bold SDF)
                var heartGo = new GameObject("HeartIcon", typeof(RectTransform), typeof(Image));
                heartGo.transform.SetParent(lrt, false);
                var hrt = heartGo.GetComponent<RectTransform>();
                hrt.anchoredPosition = new Vector2(-34f, 0f);
                hrt.sizeDelta = new Vector2(36f, 36f);
                var heartImg = heartGo.GetComponent<Image>();
                heartImg.raycastTarget = false;
                GodotThemeCatalog.ApplySprite(heartImg,
                    GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/heart_red")
                    ?? GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/ic_heart"),
                    new Color(1f, 0.35f, 0.50f, 1f), true);

                var likeLbl = CreateTmp("Likes", lrt, new Vector2(22f, 0f), new Vector2(88f, 56f), row.Likes.ToString(), 26, Color.white, true);
                likeGo.GetComponent<Button>().onClick.AddListener(() =>
                {
                    AudioService.Instance.PlaySfx("rank_like_vote");
                    HapticService.Instance.Trigger(HapticEvent.Button);
                    // Spawn effect_like ("like" anim) right over the clicked Like button in _fxOverlay space!
                    Vector3 localPos = _fxOverlay != null ? _fxOverlay.InverseTransformPoint(lrt.position) : new Vector3(300f, 0f, 0f);
                    var sp = GodotSpineHelper.SpawnUI("effect_like", _fxOverlay, new Vector2(localPos.x, localPos.y), 0.52f, "like", false);
                    if (sp != null) Destroy(sp.gameObject, 1.4f);
                    row.Likes++;
                    row.LikedByPlayer = true;
                    likeLbl.text = row.Likes.ToString();
                    GodotThemeCatalog.ApplySprite(likeImg, likeBtnSp, new Color(0.92f, 0.34f, 0.52f, 1f), false);
                    OnLikeRowClicked?.Invoke(row.MemberId);
                });
            }
        }

        private static string AvatarKeyForRow(RankRowSnapshot row)
        {
            if (row == null || row.IsPlayer || row.MemberId < 0)
                return "common_rank_avatar_animal_01";
            int botAvatar = (Mathf.Abs(row.MemberId) % 11) + 2; // 02..12
            return $"common_rank_avatar_animal_{botAvatar:00}";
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
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.raycastTarget = false;
            if (outlined)
            {
                tmp.outlineWidth = 0.22f;
                tmp.outlineColor = new Color32(28, 22, 16, 235);
            }
            return tmp;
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
