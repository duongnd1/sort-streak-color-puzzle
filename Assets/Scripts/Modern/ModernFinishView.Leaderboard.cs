using System.Collections;
using SortStreak.Polish;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SortStreak.Modern
{
    public sealed partial class ModernFinishView
    {
        private RectTransform _winStandings;

        // Use the same rounded rank as the moving card, including jumps onto the podium.
        internal static int RivalsPassed(int previous, int place, float motion) =>
            Mathf.Max(0, previous - Mathf.RoundToInt(Mathf.Lerp(previous, place, motion)));

        private void ClearWinStandings()
        {
            if (!_winStandings) return;
            _winStandings.gameObject.SetActive(false);
            Destroy(_winStandings.gameObject);
            _winStandings = null;
        }

        private void ShowWinStandings(FinishSnapshot snap)
        {
            var board = snap.Standings;
            if (snap.IsPreviewMode || board == null || board.SeasonFinished || board.Rows.Count < 3 ||
                board.PlayerRank < 1 || board.PlayerRank > board.Rows.Count ||
                !board.Rows[board.PlayerRank - 1].IsPlayer)
            {
                BeginMainFinishSequence();
                return;
            }
            _mainContainer.gameObject.SetActive(false);
            StartCoroutine(PlayWinStandings(snap));
        }

        private IEnumerator PlayWinStandings(FinishSnapshot snap)
        {
            var board = snap.Standings;
            bool vi = GodotLocalization.IsVietnamese;
            int place = board.PlayerRank;
            int previous = Mathf.Clamp(snap.RankBefore, 1, board.Rows.Count);
            int initialScore = Mathf.Max(0, board.PlayerScore - snap.RankAward);
            const string path = "FruitSwipeArt/Sprites/UI/FruitRank/";
            const string clock = "img_finishpage_clock_";
            Color ink = new Color32(36, 45, 64, 255);
            Color gold = new Color32(255, 229, 110, 255);
            var icon = GodotThemeCatalog.GetRankCollectSprite(board.CollectIcon);
            var go = new GameObject("WinLeaderboard", typeof(RectTransform), typeof(CanvasGroup));
            _winStandings = go.GetComponent<RectTransform>();
            _winStandings.SetParent(_root, false);
            var group = go.GetComponent<CanvasGroup>();
            UiViewportMetrics.GetSafeInsets(_root, out float width, out float height, out float top,
                out float bottom, out float left, out float right);
            float scale = Mathf.Min((width-left-right)/1020f, (height-top-bottom)/1780f);
            Vector2 center = new Vector2((left-right)/2, (bottom-top)/2);
            _winStandings.localScale = Vector3.one * scale;

            RectTransform parent = _winStandings;
            Image Art(string key, float x, float y, float w, float h, bool stretch = false)
            {
                var sprite = key == "points" ? icon :
                    key.StartsWith("rank_game_") ? GodotThemeCatalog.LoadResourceSprite("Rank/" + key) :
                    Resources.Load<Sprite>(path + key);
                var img = CreateImg(key, parent, new Vector2(x,y), new Vector2(w,h), sprite);
                img.enabled = sprite != null;
                img.preserveAspect = !stretch;
                return img;
            }

            TMP_Text Label(string value, float x, float y, float w, float size, Color color, bool outline = false)
            {
                var label = CreateTmp("Label", parent, new Vector2(x,y), new Vector2(w,size*1.55f),
                    value, size, color, outline);
                label.richText = false;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.overflowMode = TextOverflowModes.Ellipsis;
                label.fontSizeMin = size * .7f;
                label.fontSizeMax = size;
                label.enableAutoSizing = true;
                return label;
            }

            var title = Label(GodotLocalization.Tr("RANK_LEADERBOARD_TITLE","Leaderboard"),0,812,980,78,Color.white,true);
            Art(clock+"time_bg",14,707,270,70);
            Art(clock+"board",-100,707,56,56);
            Art(clock+"bg",-100,707,88,88);
            Art(clock+"point",-100,721,12,28);
            Art(clock+"center_dot",-100,707,16,16);
            var timer = Label(board.CountdownText,37,707,180,34,Color.white);
            TMP_Text playerScore = null;
            RectTransform highlight = null;
            Image glow = null;
            Vector2 target = Vector2.zero;
            // The saved standings already contain the win. Undo just the player's
            // move for the opening frame, without changing the season or its scores.
            var opening = new System.Collections.Generic.List<RankRowSnapshot>(board.Rows);
            var player = opening[place-1];
            opening.RemoveAt(place-1);
            opening.Insert(previous-1,player);
            int lastStart = Mathf.Max(4,board.Rows.Count-4);
            int first = Mathf.Clamp(Mathf.Min(place,previous)-1,4,lastStart);
            int last = first;
            if (Mathf.Max(place,previous) > first+4)
            {
                first = Mathf.Clamp(previous - (previous > place ? 4 : 0),4,lastStart);
                last = Mathf.Clamp(place - (place > previous ? 4 : 0),4,lastStart);
            }

            Vector2 Slot(int rank, int start)
            {
                if (rank == 1) return new Vector2(0,361);
                if (rank <= 3) return new Vector2(rank == 2 ? -308 : 308,319);
                return new Vector2(0,-67-(rank-start)*143);
            }
            Vector2 Portrait(int rank, int start) => Slot(rank,start) +
                (rank <= 3 ? new Vector2(0,139) : new Vector2(-292,0));

            bool moving = previous != place;
            bool crossPodium = moving && (place <= 3 || previous <= 3);
            var motions = new System.Collections.Generic.List<System.Action<float>>();
            for (int i=1; i<=3; i++)
            {
                Vector2 pos = Slot(i,first);
                Art("rank_game_finish_podium_"+i,pos.x,pos.y,310,i == 1 ? 510 : 426,true);
                if (i == place)
                    glow = Art("rank_game_finish_crown_glow",pos.x,pos.y+202,330,330);
                Art("rank_game_finish_crown_"+i,pos.x,pos.y+222,116,89);
                Art("ranks_gift_icon_"+i,pos.x,pos.y-42,88,88);
                Art("rank_game_finish_score_"+i,pos.x,pos.y-137,220,67,true);
                Art("ranks_detailpage_icon_top"+i,pos.x,81,76,76);
            }

            // Keep podium decorations in place. Move neighbouring entries into the
            // vacated slots and fade only entries that switch layout or leave view.
            void Entry(RankRowSnapshot row, int from, int to, bool entering = false)
            {
                bool oldVisible = from <= 3 || (from >= first && from < first+5);
                bool newVisible = to <= 3 || (to >= last && to < last+5);
                if (!oldVisible && !newVisible) return;
                bool morph = (from <= 3) != (to <= 3);
                if (morph && oldVisible && newVisible && !entering) Entry(row,from,to,true);
                bool fadeIn = entering || !oldVisible;
                bool fadeOut = !fadeIn && (morph || !newVisible);
                bool podium = (fadeIn ? to : from) <= 3;
                Vector2 start = Slot(from,first), end = Slot(to,last);
                if (fadeIn) start = end + Vector2.up * (previous > place ? -65 : 65);
                if (fadeOut) end = start + Vector2.up * (previous > place ? 65 : -65);
                var entry = new GameObject("Standing_"+row.MemberId,typeof(RectTransform),typeof(CanvasGroup));
                var rt = entry.GetComponent<RectTransform>();
                rt.SetParent(_winStandings,false);
                rt.anchoredPosition = start;
                parent = rt;
                var opacity = entry.GetComponent<CanvasGroup>();
                TMP_Text number = null;
                if (!podium)
                {
                    var strip = Art("ranks_detailpage_singleline_normal"+(row.IsPlayer ? "_me_bg" : "_bg"),0,0,936,146,true);
                    strip.type = Image.Type.Sliced;
                    strip.pixelsPerUnitMultiplier = 1.65f;
                    number = Label((fadeIn ? to : from).ToString(),-393,0,88,43,ink);
                }
                if (!row.IsPlayer || !crossPodium)
                {
                    float x = podium ? 0 : -292, y = podium ? 139 : 0, size = podium ? 125 : 96;
                    Art(row.Portrait ?? "avatar_animal_01",x,y,size,size);
                    var border = Art(row.IsPlayer ? "avatar_frame_current" : "avatar_frame_list",x,y,size+12,size+12);
                    if (row.IsPlayer) highlight = border.rectTransform;
                }
                Label(row.Name,podium ? 0 : -12,podium ? 42 : 0,podium ? 280 : 423,
                    podium ? 36 : 41,ink).alignment =
                    podium ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineLeft;
                Vector2 point = podium ? new Vector2(-72,-137) : new Vector2(259,0);
                Art("points",point.x,point.y,68,68);
                var score = Label((row.IsPlayer && !fadeIn ? initialScore : row.Score).ToString(),
                    point.x+88,point.y,112,39,podium ? Color.white : ink);
                if (row.IsPlayer && !fadeIn)
                {
                    target = start + point;
                    playerScore = score;
                }
                if (!moving) return;
                motions.Add(u =>
                {
                    float arc = Mathf.Sin(u*Mathf.PI);
                    rt.anchoredPosition = Vector2.Lerp(start,end,u);
                    if (fadeIn) opacity.alpha = Mathf.SmoothStep(0,1,(u-.45f)/.55f);
                    else if (fadeOut) opacity.alpha = Mathf.SmoothStep(1,0,u/.55f);
                    else if (!podium && from != to)
                    {
                        if (row.IsPlayer) rt.localScale = Vector3.one*(1+.05f*arc);
                        int rank = row.IsPlayer ? Mathf.RoundToInt(Mathf.Lerp(from,to,u)) : (u < .5f ? from : to);
                        number.SetText("{0}",rank);
                    }
                    else if (from != to && podium)
                    {
                        rt.anchoredPosition += Vector2.down * (row.IsPlayer ? 0 : 65*arc);
                        opacity.alpha = 1-(row.IsPlayer ? .85f : .35f)*arc;
                    }
                });
            }
            // Add the player last so their moving card stays in the foreground.
            for (int i=1; i<=opening.Count; i++)
            {
                if (i == previous) continue;
                int to = i;
                if (i >= place && i < previous) to++;
                if (i > previous && i <= place) to--;
                Entry(opening[i-1],i,to);
            }
            Entry(player,previous,place);
            parent = _winStandings;
            if (crossPodium)
            {
                Vector2 start = Portrait(previous,first), end = Portrait(place,last);
                var portrait = Art(player.Portrait ?? "avatar_animal_01",0,0,125,125).rectTransform;
                highlight = Art("avatar_frame_current",0,0,137,137).rectTransform;
                motions.Add(u =>
                {
                    float arc = Mathf.Sin(u*Mathf.PI);
                    portrait.anchoredPosition = highlight.anchoredPosition = Vector2.Lerp(start,end,u)
                        + new Vector2(previous > 3 || place > 3 ? 140*arc : 0,105*arc);
                    float size = Mathf.Lerp(previous <= 3 ? 125 : 96,place <= 3 ? 125 : 96,u) + 42*arc;
                    portrait.sizeDelta = Vector2.one*size;
                    highlight.sizeDelta = Vector2.one*(size+12);
                });
            }

            var message = Label("+" + snap.RankAward,0,-775,960,57,gold,true);
            var tokens = new RectTransform[Mathf.Clamp(snap.RankAward,1,10)];
            for (int i=0; i<tokens.Length; i++)
                tokens[i] = Art("points",0,-775,75,75).rectTransform;
            long lastSecond = -1;
            bool landed = false;
            const float countEnd = 2.17f;
            float moveStart = countEnd + .12f;
            float landTime = moving ? moveStart + (crossPodium ? .88f : .72f) : countEnd;
            float extra = landTime - countEnd;
            float lastMotion = -1f;
            bool climbing = previous > place;
            int passed = 0;
            int collected = 0;
            for (float t=0; t<4.35f+extra; t+=Time.unscaledDeltaTime)
            {
                long seconds = System.Math.Max(0,board.EndsAtMs-System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())/1000;
                if (seconds != lastSecond)
                {
                    lastSecond = seconds;
                    timer.text = $"{seconds/3600:00}:{seconds/60%60:00}:{seconds%60:00}";
                }
                float enter = Mathf.SmoothStep(0,1,t/.4f);
                float exit = Mathf.SmoothStep(0,1,(t-4.05f-extra)/.3f);
                group.alpha = enter-exit;
                _winStandings.anchoredPosition = center + Vector2.up * scale * (-135*(1-enter)+100*exit);
                float progress = Mathf.Clamp01((t-1.35f)/.82f);
                int points = Mathf.RoundToInt(Mathf.Lerp(initialScore,board.PlayerScore,progress));
                playerScore.SetText("{0}",points);
                if (glow)
                {
                    glow.color = new Color(1,1,1,Mathf.Clamp01((t-landTime)*3));
                    glow.rectTransform.localRotation = Quaternion.Euler(0,0,t*64);
                }
                playerScore.transform.localScale = Vector3.one * (1+.15f*Mathf.Sin(progress*Mathf.PI));
                for (int i=0; i<tokens.Length; i++)
                {
                    float p = Mathf.Clamp01((t-.7f-.82f*i/Mathf.Max(1,tokens.Length-1))/.65f);
                    float arc = Mathf.Sin(p*Mathf.PI);
                    tokens[i].anchoredPosition = Vector2.Lerp(new Vector2(0,-730),target,p)
                        + new Vector2((i%2==0 ? 155 : -155)*arc,65*arc);
                    tokens[i].localScale = Vector3.one * Mathf.Clamp01(arc*3);
                    if (p >= 1f && i >= collected)
                    {
                        collected = i + 1;
                        AudioService.Instance.PlaySfx("rank_collect", .48f);
                    }
                }
                if (moving && lastMotion < 1f)
                {
                    float u = Mathf.SmoothStep(0,1,Mathf.InverseLerp(moveStart,landTime,t));
                    if (u != lastMotion)
                    {
                        if (climbing && u > 0f)
                        {
                            if (lastMotion <= 0f) AudioService.Instance.PlaySfx("rank_rise_begin", .75f);
                            int crossed = RivalsPassed(previous, place, u);
                            if (crossed > passed)
                            {
                                passed = crossed;
                                AudioService.Instance.PlaySfx("rank_over_item_" + Mathf.Min(passed, 10), .62f);
                            }
                        }
                        foreach (var motion in motions) motion(u);
                        lastMotion = u;
                    }
                }
                if (!landed && t>=landTime)
                {
                    landed = true;
                    if (climbing)
                        AudioService.Instance.PlaySfx(place <= 3 ? "rank_podium_landed" : "rank_rise_landed", .8f);
                    if (place == 1)
                    {
                        title.text = vi ? "Bùng cháy!" : "On Fire!";
                        title.color = gold;
                    }
                    message.text = place == 1 ? (vi ? "Bạn đang dẫn đầu!" : "You're in first place!") :
                        previous != place ? $"#{previous}  →  #{place}" :
                        (vi ? $"Bạn đang ở hạng {place}" : $"You're ranked #{place}");
                    if (place == 1 || place < previous)
                    {
                        HapticService.Instance.Trigger(HapticEvent.IqScorePop);
                        if (_worldFxParent != null)
                            GodotVfxLibrary.SpawnConfettiRain(_worldFxParent,new Vector3(0,5.8f,-5.4f),6.8f,54,2f,110);
                    }
                }
                float pop = Mathf.Sin(Mathf.Clamp01((t-landTime)/.42f)*Mathf.PI);
                highlight.localScale = Vector3.one*(1+.14f*pop);
                message.transform.localScale = Vector3.one*(1+.12f*pop);
                yield return null;
            }
            ClearWinStandings();
            BeginMainFinishSequence();
        }
    }
}
