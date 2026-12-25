using System;
using System.Collections.Generic;
using SortStreak.Polish;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SortStreak.Modern
{
    public sealed class ModernRankView : MonoBehaviour
    {
        public event Action OnCloseClicked;
        public event Action OnPlayClicked;
        public event Action<int> OnLikeRowClicked;
        public event Action OnClaimSeasonClicked;
        public event Action OnSeasonExpired;

        const string Path = "FruitSwipeArt/Sprites/UI/FruitRank/";
        const string Clock = "img_finishpage_clock_";
        static readonly string[] TierKeys = { "RANK_LEVEL_1", "RANK_LEVEL_2", "RANK_LEVEL_3", "RANK_LEVEL_4", "RANK_LEVEL_6", "RANK_LEVEL_5", "RANK_LEVEL_7" };
        static readonly string[] Titles = { "Bronze", "Silver", "Gold", "Platinum", "Amethyst", "Diamond", "Glory" };
        static readonly Color Ink = new Color32(32, 43, 54, 255);
        RectTransform root, page, header, footer, viewport, content, listBg, hand, ring;
        RectTransform arch, backdrop;
        float lastBannerSlot;
        const float StageScale = .9f;
        readonly RectTransform[] petals = new RectTransform[3];
        Image trophy, previous, next, left, right, padlock;
        TMP_Text titleLabel, tier, timer, actionLabel;
        ScrollRect scroll;
        RankSnapshot data;
        int selected;
        long lastSecond;
        Vector2 lastSize;
        Rect safe;
        bool expired;
        readonly Dictionary<Color,Material> outlines = new Dictionary<Color,Material>();

        void OnDestroy()
        {
            foreach (var material in outlines.Values) Destroy(material);
        }

        // Design coordinates use the top-left of the 585-wide reference as origin.
        static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.up;
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        static Sprite Art(string key) => Resources.Load<Sprite>(Path + key);

        static Image Pic(Transform parent, string key, float x, float y, float w, float h, bool fit = false)
        {
            var im = Box(parent, key, x, y, w, h).gameObject.AddComponent<Image>();
            im.sprite = Art(key);
            im.raycastTarget = false;
            im.preserveAspect = fit;
            if (fit)
            {
                im.rectTransform.pivot = new Vector2(.5f,.5f);
                im.rectTransform.anchoredPosition = new Vector2(x+w*.5f,-y-h*.5f);
            }
            if (!im.sprite) im.enabled = false;
            if (im.sprite && im.sprite.border != Vector4.zero)
            {
                im.type = Image.Type.Sliced;
                im.pixelsPerUnitMultiplier = 2.15f;
            }
            return im;
        }

        static void Click(Image im, Action action, bool animate = true)
        {
            im.raycastTarget = true;
            var b = im.gameObject.AddComponent<Button>();
            if (animate) im.gameObject.AddComponent<IconEntrance>();
            b.targetGraphic = im;
            b.onClick.AddListener(() => action());
        }

        TMP_Text Label(Transform parent, string text, float x, float y, float w, float h, float size, Color color, Color? edge = null)
        {
            var t = Box(parent, "Label", x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            var reg = PolishMaterialRegistry.Instance;
            if (reg && reg.primaryFont) t.font = reg.primaryFont;
            t.raycastTarget = false;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.richText = false;
            t.fontSize = size;
            t.color = color;
            t.text = text;
            if (edge.HasValue)
            {
                if (!outlines.TryGetValue(edge.Value, out var material))
                {
                    material = new Material(t.font.material);
                    material.EnableKeyword("OUTLINE_ON");
                    material.SetColor(ShaderUtilities.ID_OutlineColor, edge.Value);
                    material.SetFloat(ShaderUtilities.ID_OutlineWidth, edge.Value == Ink ? .22f : .34f);
                    material.SetFloat(ShaderUtilities.ID_FaceDilate, .10f);
                    outlines.Add(edge.Value,material);
                }
                t.fontSharedMaterial = material;
            }
            return t;
        }

        public void Build(Transform canvasParent)
        {
            root = Box(canvasParent,"ModernRankView",0,0,0,0);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.gameObject.AddComponent<Image>().color = new Color32(110,59,55,255);
            page = Box(root,"RankPage",0,0,585,1280);
            page.anchorMin = page.anchorMax = page.pivot = new Vector2(.5f,1);
            listBg = Pic(page,"rank_list_bg",0,0,585,1280).rectTransform;
            viewport = Box(page,"RankScroll",0,495,585,630);
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            content = Box(viewport,"Players",0,0,585,0);
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.scrollSensitivity = 44;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            arch = Box(page,"Arch",0,0,585,482);
            arch.gameObject.AddComponent<RectMask2D>();
            backdrop = Pic(arch,"rank_header_bg",0,0,585,590).rectTransform;
            header = Box(page,"Stage",0,0,585,495);
            header.localScale = new Vector3(1f,StageScale,1f);
            Pic(header,"rank_list_divider",0,472,585,28);
            Pic(header,"fruit_left",-13,441,133,59,true);
            Pic(header,"fruit_right",462,440,141,61,true);
            for (int i=0;i<petals.Length;i++)
                petals[i] = Pic(header,"petal_"+i,0,0,11,12,true).rectTransform;
            Click(Pic(header,"rank_back_button",1,36,85,85),()=>OnCloseClicked?.Invoke());
            titleLabel = Label(header,GodotLocalization.Tr("RANK_LEADERBOARD_TITLE","Leaderboard"),78,51,429,64,45,Color.white,new Color32(47,82,17,255));
            titleLabel.enableAutoSizing = true;
            titleLabel.fontSizeMin = 24;
            titleLabel.fontSizeMax = 45;
            Pic(header,Clock+"time_bg",223,110,135,35);
            Pic(header,Clock+"board",224,112,28,28);
            Pic(header,Clock+"bg",216,105,44,44);
            hand = Pic(header,Clock+"point",235,113,6,14).rectTransform;
            hand.pivot = new Vector2(.5f,0);
            hand.anchoredPosition = new Vector2(238,-127);
            Pic(header,Clock+"center_dot",234,123,8,8);
            timer = Label(header,"",256,111,93,30,17,Color.white);
            Pic(header,"shadow",186,372,213,42);
            previous = Pic(header,"trophy_1",30,228,144,211,true);
            next = Pic(header,"locked_2",410,228,144,211,true);
            padlock = Pic(header,"badge_tier_lock",459,295,47,55,true);
            ring = Pic(header,"sparkle_ring",146,142,286,275,true).rectTransform;
            ring.GetComponent<Image>().color = new Color(1,1,1,.18f);
            trophy = Pic(header,"trophy_1",171,149,234,253,true);
            trophy.gameObject.AddComponent<IconEntrance>();
            tier = Label(header,"",157,400,264,47,30,Color.white,new Color32(99,54,22,255));
            left = Pic(header,"btn_tier_arrow",6,233,48,60,true);
            left.rectTransform.pivot = new Vector2(.5f,.5f);
            left.rectTransform.anchoredPosition = new Vector2(33,-263);
            left.rectTransform.localScale = new Vector3(-1,1,1);
            right = Pic(header,"btn_tier_arrow",531,233,48,60,true);
            Click(left,()=>SelectTier(selected-1));
            Click(right,()=>SelectTier(selected+1));
            Click(previous,()=>SelectTier(selected-1));
            Click(next,()=>SelectTier(selected+1));

            const float footerH = 122f;
            footer = Box(page,"Footer",0,1158,585,footerH);
            Pic(footer,"rank_bottom_bg",0,0,585,footerH+2f);
            Pic(footer,"rank_bottom_divider",0,-10,585,15);
            var btn = Pic(footer,"common_btn_bg_secondary",75,14,435,96);
            actionLabel = Label(btn.transform,GodotLocalization.Tr("RANK_NEW_SEASON_GO","GO!"),6,0,423,88,42,Color.white,new Color32(24,89,156,255));
            actionLabel.enableAutoSizing = true;
            actionLabel.fontSizeMin = 22;
            actionLabel.fontSizeMax = 42;
            Click(btn,()=>{
                if (data.CanClaimSeasonReward) OnClaimSeasonClicked?.Invoke();
                else OnPlayClicked?.Invoke();
            });
            Hide();
        }

        void Layout()
        {
            const float footerH = 122f;
            lastSize = root.rect.size;
            safe = Screen.safeArea;
            if (lastSize.x <= 0 || lastSize.y <= 0) return;
            float scale = Mathf.Min(lastSize.x/585f,lastSize.y/935f);
            float height = lastSize.y/scale;
            float px = height/Mathf.Max(1,Screen.height);
            float top = Mathf.Max(0,(Screen.height-safe.yMax)*px-35f*StageScale);
            lastBannerSlot = UiViewportMetrics.BannerSlot;
            // GO's center is 14 + 96/2 units from the top of the footer.
            float bottom = UiViewportMetrics.BottomActionCenter/scale - (footerH - 62f);
            page.localScale = Vector3.one*scale;
            page.sizeDelta = listBg.sizeDelta = new Vector2(585,height);
            // Extend only the artwork through the notch, leaving controls in the safe area.
            float fullWidth = lastSize.x/scale;
            arch.anchoredPosition = new Vector2((585f-fullWidth)*.5f,0f);
            arch.sizeDelta = new Vector2(fullWidth,top + 482f*StageScale);
            backdrop.sizeDelta = new Vector2(fullWidth,590f*StageScale + top*590f/390f);
            header.anchoredPosition = new Vector2(0,-top);
            footer.anchoredPosition = new Vector2(0,footerH+bottom-height);
            footer.GetChild(0).GetComponent<RectTransform>().sizeDelta = new Vector2(585,footerH+2f+bottom);
            float listTop = top + 495f*StageScale;
            viewport.anchoredPosition = new Vector2(0,-listTop);
            viewport.sizeDelta = new Vector2(585,height-listTop-footerH-bottom);
        }

        void SelectTier(int index)
        {
            selected = Mathf.Clamp(index,1,Titles.Length);
            string Key(int n) => (n > data.Tier ? "locked_" : "trophy_")+n;
            trophy.sprite = Art(Key(selected));
            tier.text = GodotLocalization.Tr(TierKeys[selected-1], Titles[selected-1]);
            var shade = new Color(.43f,.43f,.48f,1);
            trophy.color = selected>data.Tier ? shade : Color.white;
            previous.color = selected-1>data.Tier ? shade : Color.white;
            next.color = selected+1>data.Tier ? shade : Color.white;
            previous.gameObject.SetActive(selected>1);
            left.gameObject.SetActive(selected>1);
            next.gameObject.SetActive(selected<Titles.Length);
            right.gameObject.SetActive(selected<Titles.Length);
            if (selected>1) previous.sprite = Art(Key(selected-1));
            if (selected<Titles.Length) next.sprite = Art(Key(selected+1));
            padlock.gameObject.SetActive(selected>data.Tier || (selected==data.Tier && selected<Titles.Length));
            padlock.rectTransform.anchoredPosition = selected>data.Tier ? new Vector2(288,-274) : new Vector2(484,-322);
            padlock.transform.SetAsLastSibling();
            ring.gameObject.SetActive(selected==data.Tier);
        }

        public void ApplyTheme(BoardVisualTheme theme) { }

        public void Show(RankSnapshot snap)
        {
            if (snap == null) return;
            bool opening = !root.gameObject.activeSelf;
            data = snap;
            root.gameObject.SetActive(true);
            Layout();
            SelectTier(opening ? snap.Tier : selected);
            expired = snap.SeasonFinished;
            lastSecond = -1;
            if (titleLabel) titleLabel.text = GodotLocalization.Tr("RANK_LEADERBOARD_TITLE", "Leaderboard");
            actionLabel.text = snap.CanClaimSeasonReward
                ? GodotLocalization.Tr("SPECIAL_CHALLENGE_CLAIM", "Claim")
                : GodotLocalization.Tr("RANK_NEW_SEASON_GO", "GO!");
            timer.text = snap.CountdownText;
            foreach (Transform old in content)
            {
                old.gameObject.SetActive(false);
                Destroy(old.gameObject);
            }
            content.sizeDelta = new Vector2(585,8+snap.Rows.Count*108.5f);
            foreach (var row in snap.Rows) BuildRow(row);
            if (opening)
            {
                scroll.StopMovement();
                content.anchoredPosition = Vector2.zero;
            }
        }

        public void Hide()
        {
            if (root) root.gameObject.SetActive(false);
        }

        void UpdateClock()
        {
            if (data.EndsAtMs<=0) { timer.text = data.CountdownText; return; }
            long seconds = Math.Max(0,data.EndsAtMs-DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()+999)/1000;
            if (lastSecond == seconds) return;
            lastSecond = seconds;
            timer.text = $"{seconds/3600:00}:{seconds/60%60:00}:{seconds%60:00}";
            hand.localRotation = Quaternion.Euler(0,0,seconds%60*6);
            if (seconds==0 && !expired)
            {
                expired = true;
                OnSeasonExpired?.Invoke();
            }
        }

        void LateUpdate()
        {
            if (!root || !root.gameObject.activeInHierarchy || data==null) return;
            if (lastSize!=root.rect.size || safe!=Screen.safeArea || lastBannerSlot!=UiViewportMetrics.BannerSlot) Layout();
            UpdateClock();
            float t = Time.unscaledTime;
            ring.GetComponent<Image>().color = new Color(1,1,1,.22f+.09f*Mathf.Sin(t*2));
            for (int i=0;i<petals.Length;i++)
            {
                float u = Mathf.Repeat(t*.14f+i*.33f,1);
                petals[i].anchoredPosition = new Vector2(94+i*185+25*Mathf.Sin(t+i),-u*455);
                petals[i].localRotation = Quaternion.Euler(0,0,t*62+i*117);
            }
        }

        // Keep the saved roster intact. Shorten only the label, without splitting accents.
        static string BotLabel(string fullName, TMP_Text label, float width)
        {
            string value = (fullName ?? "").Trim();
            int split = value.IndexOfAny(new[] { ' ', '_', '-' });
            if (split >= 3) value = value.Substring(0, split);
            for (int i = 4; i < value.Length; i++)
            {
                if (char.IsUpper(value[i]) && char.IsLower(value[i-1]))
                {
                    value = value.Substring(0,i);
                    break;
                }
            }
            var starts = System.Globalization.StringInfo.ParseCombiningCharacters(value);
            // Allow TMP to reduce 25pt to 20pt before shortening a single long name.
            for (int count = Mathf.Min(9, starts.Length); count > 0; count--)
            {
                string part = count == starts.Length ? value : value.Substring(0, starts[count]);
                if (label.GetPreferredValues(part).x <= (width-3)*1.25f) return part;
            }
            return value;
        }

        void BuildRow(RankRowSnapshot row)
        {
            bool top = row.Rank<=3;
            string suffix = row.IsPlayer ? "_me_bg" : "_bg";
            const string line = "ranks_detailpage_singleline_";
            var r = Box(content,"RankRow_"+row.Rank,0,8+(row.Rank-1)*108.5f,585,108);
            Pic(r,line+(top ? "top"+row.Rank : "normal")+suffix,16,-7,553,121);
            if (top)
            {
                Pic(r,"ranks_detailpage_icon_top"+row.Rank,44,28,51,51,true);
                Pic(r,"ranks_gift_icon_"+row.Rank,362,28.5f,50,51,true);
            }
            else Label(r,row.Rank.ToString(),32,25,74,54,32,Color.white,Ink);
            var portrait = Pic(r,row.Portrait ?? "avatar_animal_01",116,15,78,78,true);
            Pic(r,row.IsPlayer ? "avatar_frame_current" : "avatar_frame_list",111,10,88,89,true);
            Pic(r,row.Online ? "country_online_dot" : "country_offline_dot",175,76,24,24,true);
            float nameWidth = top ? 102 : 145;
            var name = Label(r,row.Name,207,33,nameWidth,42,25,Ink);
            name.alignment = TextAlignmentOptions.MidlineLeft;
            if (!row.IsPlayer) name.text = BotLabel(row.Name,name,nameWidth);
            name.fontSizeMin = 20;
            name.fontSizeMax = 25;
            name.enableAutoSizing = true;
            if (!string.IsNullOrEmpty(row.CountryCode))
                Pic(r,"country_pic_"+row.CountryCode.ToLowerInvariant(),top ? 313 : 357,39,43,30,true);
            Pic(r,line+"number"+suffix,434,32,97,44);
            Pic(r,data.CollectIcon=="collect_item" ? "elk" : data.CollectIcon,411,27,54,54,true);
            var score = Label(r,row.Score.ToString(),453,31,65,46,25,Ink);
            score.enableAutoSizing = true;
            score.fontSizeMin = 14;
            score.fontSizeMax = 27;
            if (row.LikedByPlayer) Label(r,"+"+row.Likes,207,69,88,26,17,new Color32(181,69,75,255));
            else if (!row.IsPlayer) Click(portrait,()=>{
                if (row.LikedByPlayer) return;
                row.LikedByPlayer = true;
                OnLikeRowClicked?.Invoke(row.MemberId);
                AudioService.Instance.PlaySfx("rank_like_vote");
                HapticService.Instance.Trigger(HapticEvent.Button);
                Label(r,"+"+(++row.Likes),207,69,88,26,17,new Color32(181,69,75,255));
                var fx = GodotSpineHelper.SpawnUI("effect_like",r,new Vector2(155,-52),.45f,"like",false);
                if (fx!=null) Destroy(fx.gameObject,1.4f);
            }, animate: false);
        }
    }
}
