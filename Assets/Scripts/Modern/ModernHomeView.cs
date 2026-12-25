using System;
using System.Collections.Generic;
using SortStreak.Polish;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SortStreak.Modern
{
    public sealed class ModernHomeView : MonoBehaviour
    {
        public event Action OnPlayClicked;
        public event Action OnRankClicked;
        public event Action OnSpecialClicked;
        public event Action OnSettingsClicked;
        public event Action OnShopClicked;
#if UNITY_EDITOR || SORTSTREAK_QA_TEST
        public event Action OnQaPickerClicked;
#endif
#pragma warning disable CS0067
        public event Action OnStoryAlbumClicked;
        public event Action OnThemeToggleClicked;
#pragma warning restore CS0067

        const string Path = "FruitSwipeArt/Sprites/UI/FruitHome/";
        const string Ui = "FruitSwipeArt/Sprites/UI/";
        static readonly Color Ink = new Color32(33,46,60,255);
        static readonly Color Blue = new Color32(22,69,124,255);
        RectTransform root, page, header, logo, streak, rankRoot, tower, board, playButton;
        float lastBannerSlot;
        TMP_Text coins, level, chapter, progress, wins, position, rankClock, towerClock, profileTitle, profileOk, shopLabel;
        Image trophy, rankBadge, collectible, avatar, reward, sparkle, coinShopDot, shopBtnDot;
        RectTransform picker;
        Image selection;
        const string AvatarPref = "SortStreak.Home.ApkAvatar";
        internal static int SelectedIndex => Mathf.Clamp(PlayerPrefs.GetInt(AvatarPref,0),0,11);
        internal static string Portrait(int i) => $"avatar_animal_{Mathf.Clamp(i,0,11)+1:00}";
        HomeSnapshot model;
        Vector2 lastSize;
        Rect safe;
        Image[] covers = new Image[25];
        float[] reveal = new float[25];
        int lastChapter = -1, lastCount;
        long lastTick;
        RawImage painting;
        Transform effects;
        BoardVisualTheme theme;
        float elapsed;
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

        static Sprite Art(string key) => key.Contains("/") || key=="game_logo"
            ? GodotThemeCatalog.LoadResourceSprite(Ui+key)
            : Resources.Load<Sprite>(Path+key);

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

        static void Click(Image im, Action action)
        {
            im.raycastTarget = true;
            var b = im.gameObject.AddComponent<Button>();
            b.targetGraphic = im;
            im.gameObject.AddComponent<CommonButtonMotion>();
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
                    material.SetFloat(ShaderUtilities.ID_OutlineWidth, edge.Value == Blue ? .29f : .2f);
                    material.SetFloat(ShaderUtilities.ID_FaceDilate, .10f);
                    outlines.Add(edge.Value,material);
                }
                t.fontSharedMaterial = material;
            }
            return t;
        }

        public void Build(Transform canvasParent, Transform worldFxParent)
        {
            if (root) return;
            effects = worldFxParent;
            root = Box(canvasParent,"ModernHomeView",0,0,0,0);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            var sky = Box(root,"HomeBackground",0,0,0,0);
            sky.pivot = new Vector2(.5f,.5f);
            var art = sky.gameObject.AddComponent<Image>();
            art.sprite = GodotThemeCatalog.GetHomeBackgroundSprite();
            art.raycastTarget = false;
            var fitter = sky.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = art.sprite ? art.sprite.rect.width / art.sprite.rect.height : 9f / 16f;
            page = Box(root,"HomePage",0,0,585,1135);
            page.anchorMin = page.anchorMax = page.pivot = new Vector2(.5f,1);

            // Keep the header in HUD canvas units while the chapter page scales independently.
            header = Box(root, "HomeHeader", 0, 0, 0, 0);
            header.anchorMax = Vector2.one;
            var pill = ModernHudView.CreateCoinPill(header, () => OnShopClicked?.Invoke(),
                out var background, out var icon, out coins);
            ModernHudView.ApplyCoinArt(background, icon, BoardVisualTheme.FruitSwipeArt);
            coinShopDot = Pic(pill, "common_reddot", pill.sizeDelta.x - 33f, -10f, 38f, 38f, true);
            coinShopDot.gameObject.SetActive(false);

            float centerY = -pill.anchoredPosition.y + pill.sizeDelta.y * 0.5f;
            avatar = Pic(header, "common_rank_avatar_animal_06", 34, centerY - 50, 100, 100, true);
            avatar.gameObject.AddComponent<IconEntrance>();
            var frame = Pic(header, "common_rank_avatar_frame_current", 26, centerY - 58, 116, 116, true);
            Click(frame,OpenAvatars);
            var settings = Pic(header, "common_nav_round_bg", 0, 0, 134, 134, true);
            settings.rectTransform.anchorMin = settings.rectTransform.anchorMax = Vector2.one;
            settings.rectTransform.anchoredPosition = new Vector2(pill.anchoredPosition.x - pill.sizeDelta.x - 76f, -centerY);
            Pic(settings.transform, "common_setting", 30, 30, 74, 74, true);
            Click(settings, () => OnSettingsClicked?.Invoke());
#if UNITY_EDITOR || SORTSTREAK_QA_TEST
            // QA Test Mode level picker pill tucked cleanly in top bar between Avatar and Settings
            var qaBtnGo = Box(header, "BtnQaHomeLevel", 230, centerY - 44, 286, 88).gameObject;
            var qaBtnImg = qaBtnGo.AddComponent<Image>();
            qaBtnImg.color = new Color32(36, 134, 224, 238);
            Click(qaBtnImg, () => OnQaPickerClicked?.Invoke());
            Label(qaBtnGo.transform, "QA: CHON LV", 0, 0, 286, 88, 34, Color.white, Blue);
#endif

            var brand = Pic(page,"game_logo",125.5f,124f,342f,194f,true);
            logo = brand.rectTransform;
            brand.gameObject.AddComponent<IconEntrance>();
            BuildBoard();
            BuildEvents();

            var play = Pic(page,"common_btn_bg_secondary",75,1004,435,120);
            playButton = play.rectTransform;
            play.rectTransform.pivot = new Vector2(.5f,.5f);
            play.rectTransform.anchoredPosition = new Vector2(292.5f,-1064);
            Click(play,()=>OnPlayClicked?.Invoke());
            level = Label(play.transform,"",72,1,289,108,52,Color.white,Blue);
            Fit(level,31);
            streak = Box(play.transform,"Streak",358,5,54,58);
            streak.pivot = new Vector2(.5f,1);
            streak.gameObject.AddComponent<HomeStreakPennant>().raycastTarget = false;
            wins = Label(streak,"",3,0,48,44,36,Color.white,new Color32(156,43,37,255));
            Fit(wins,13);
            sparkle = Pic(play.transform,"star1_white",0,0,28,28,true);
            sparkle.color = Color.clear;
            SetVisible(false);
        }

        const string NamePref = "SortStreak.Profile.Name";
        const string CountryPref = "SortStreak.Rank.Country";
        internal static string ProfileName => PlayerPrefs.GetString(NamePref, GodotLocalization.IsVietnamese ? "Bạn" : "You");
        internal static string ProfileCountry(string fallback) => PlayerPrefs.GetString(CountryPref,
            string.IsNullOrEmpty(fallback) ? "VN" : fallback);
        static readonly int[] Choices = {0,1,2,3,4,5,6,7,8,9,10,11};
        Image preview, flag, toggle;
        TMP_InputField nickname;
        TMP_Text countryName;
        ScrollRect portraits, countries;
        int pendingAvatar;
        string pendingCountry, defaultName;
        readonly List<string> codes = new List<string>();
        readonly Dictionary<string,string> countryNames = new Dictionary<string,string>();
        readonly List<Image> countryFlags = new List<Image>();
        readonly List<TMP_Text> countryLabels = new List<TMP_Text>();
        int firstCountry = -1;

        void OpenAvatars()
        {
            if (!picker) BuildProfile();
            picker.gameObject.SetActive(true);
            picker.GetChild(0).localScale = page.localScale;
            if (profileTitle) profileTitle.text = UiText.Profile;
            if (profileOk) profileOk.text = GodotLocalization.Tr("RANK_AVATAR_CONFIRM", "Confirm");
            RefreshCountryCatalog();
            if (defaultName == null) defaultName = "Player_"+Guid.NewGuid().ToString("N").Substring(0,6).ToUpperInvariant();
            nickname.text = PlayerPrefs.GetString(NamePref,defaultName);
            SelectAvatar(SelectedIndex);
            int row = Array.IndexOf(Choices,pendingAvatar)/4;
            portraits.StopMovement();
            portraits.content.anchoredPosition = new Vector2(0,119*Mathf.Max(0,row-2));
            string code = ProfileCountry(model?.ProfileCountry).ToUpperInvariant();
            SelectCountry(countryNames.ContainsKey(code) ? code : "VN");
        }

        void RefreshCountryCatalog()
        {
            codes.Clear();
            countryNames.Clear();
            var catalog = GodotLocalization.CountryCodes;
            if (catalog != null && catalog.Count > 0)
            {
                for (int i = 0; i < catalog.Count; i++)
                {
                    string c = catalog[i];
                    codes.Add(c);
                    countryNames[c] = GodotLocalization.CountryName(c);
                }
            }
            else
            {
                var fallback = Resources.Load<TextAsset>(Path + "countries_vi");
                if (fallback != null)
                {
                    foreach (string line in fallback.text.Split('\n'))
                    {
                        var pair = line.Trim().Split('|');
                        if (pair.Length != 2) continue;
                        codes.Add(pair[0]);
                        countryNames[pair[0]] = pair[1];
                    }
                }
            }
            firstCountry = -1;
        }

        void BuildProfile()
        {
            picker = Box(root,"AvatarPicker",0,0,0,0);
            picker.anchorMin = Vector2.zero;
            picker.anchorMax = Vector2.one;
            picker.gameObject.AddComponent<Image>().color = new Color(0,0,0,.8f);
            picker.gameObject.AddComponent<Button>().onClick.AddListener(CloseAvatars);
            var panel = Box(picker,"AvatarPanel",0,17,530,866);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f,.5f);
            var bg = Pic(panel,"common_dialog_bg",-10,-4,550,892);
            bg.pixelsPerUnitMultiplier = 1.87f;
            bg.raycastTarget = true;
            profileTitle = Label(panel,UiText.Profile,90,10,350,80,60,Color.white,Blue);
            Fit(profileTitle,32);
            Click(Pic(panel,"common_btn_close_red",451,14,72,72,true),CloseAvatars);

            preview = Pic(panel,"FruitRank/avatar_animal_01",63,133,111,111,true);
            Pic(panel,"common_rank_avatar_frame_current",54,124,130,130,true);
            var field = Pic(panel,"avatar_select_name_bg",201,144,268,87);
            field.raycastTarget = true;
            var area = Box(field.transform,"NameViewport",10,6,248,75);
            area.gameObject.AddComponent<RectMask2D>();
            var text = Label(area,"",0,0,248,75,33,Ink);
            text.overflowMode = TextOverflowModes.Overflow;
            Fit(text,17);
            nickname = field.gameObject.AddComponent<TMP_InputField>();
            nickname.textViewport = area;
            nickname.textComponent = text;
            nickname.targetGraphic = field;
            nickname.characterLimit = 16;
            nickname.lineType = TMP_InputField.LineType.SingleLine;
            nickname.richText = false;

            portraits = ProfileScroll(panel,"Portraits",119*((Choices.Length+3)/4)+2);
            for (int i=0;i<Choices.Length;i++)
            {
                int index = Choices[i];
                var icon = Pic(portraits.content,"FruitRank/"+Portrait(index),15+i%4*119,12+i/4*119,98,98,true);
                Click(icon,()=>SelectAvatar(index));
            }
            selection = Pic(portraits.content,"avatar_select_frame_selected",0,0,139,128,true);

            RefreshCountryCatalog();
            countries = ProfileScroll(panel,"Countries",codes.Count*72);
            // Reuse the visible rows so opening the picker doesn't load 249 flag textures.
            for (int i=0;i<7;i++)
            {
                int slot=i;
                var cell=Pic(countries.content,"avatar_select_name_bg",8,0,465,69);
                countryFlags.Add(Pic(cell.transform,"FruitRank/country_pic_vn",16,13,60,42,true));
                var title=Label(cell.transform,"",90,2,360,64,26,Ink);
                title.alignment=TextAlignmentOptions.MidlineLeft;
                Fit(title,15);
                countryLabels.Add(title);
                Click(cell,()=>SelectCountry(codes[firstCountry+slot]));
            }
            countries.onValueChanged.AddListener(_=>RefreshCountries());
            var bar=Pic(panel,"avatar_select_country_bg",37,625,456,87);
            Click(bar,()=>ShowCountries(!countries.gameObject.activeSelf));
            flag=Pic(bar.transform,"FruitRank/country_pic_vn",30,18,69,49,true);
            countryName=Label(bar.transform,"",114,5,225,76,39,Ink);
            countryName.alignment=TextAlignmentOptions.MidlineLeft;
            Fit(countryName,15);
            toggle=Pic(bar.transform,"avatar_select_country_toggle_expand",340,-1,109,88,true);
            var ok=Pic(panel,"common_btn_bg_primary",52,733,426,117);
            ok.pixelsPerUnitMultiplier=1.85f;
            Click(ok,SaveProfile);
            profileOk = Label(ok.transform,GodotLocalization.Tr("RANK_AVATAR_CONFIRM","Confirm"),0,0,426,100,54,Color.white,new Color32(10,115,20,255));
            Fit(profileOk,26);
        }

        static ScrollRect ProfileScroll(RectTransform panel,string name,float height)
        {
            var view=Box(panel,name,23,264,499,364);
            view.gameObject.AddComponent<Image>().color=Color.clear;
            view.gameObject.AddComponent<RectMask2D>();
            var list=view.gameObject.AddComponent<ScrollRect>();
            list.content=Box(view,"Content",0,0,499,height);
            list.viewport=view;
            list.horizontal=false;
            list.scrollSensitivity=48;
            list.movementType=ScrollRect.MovementType.Clamped;
            return list;
        }

        void SelectAvatar(int index)
        {
            pendingAvatar=index;
            preview.sprite=Art("FruitRank/"+Portrait(index));
            int i=Array.IndexOf(Choices,index);
            selection.rectTransform.anchoredPosition=new Vector2(70+i%4*119,-64-i/4*119);
        }

        void SelectCountry(string code)
        {
            pendingCountry=code;
            flag.sprite=Art("FruitRank/country_pic_"+code.ToLowerInvariant());
            countryName.text=countryNames[code];
            ShowCountries(false);
        }

        void ShowCountries(bool show)
        {
            portraits.gameObject.SetActive(!show);
            countries.gameObject.SetActive(show);
            toggle.sprite=Art("avatar_select_country_toggle_"+(show ? "collapse" : "expand"));
            if (!show) return;
            countries.StopMovement();
            countries.content.anchoredPosition=new Vector2(0,72*Mathf.Clamp(codes.IndexOf(pendingCountry)-2,0,codes.Count-5));
            RefreshCountries();
        }

        void RefreshCountries()
        {
            int start=Mathf.Clamp(Mathf.FloorToInt(countries.content.anchoredPosition.y/72),0,codes.Count-countryFlags.Count);
            if (firstCountry==start) return;
            firstCountry=start;
            for (int i=0;i<countryFlags.Count;i++)
            {
                string code=codes[start+i];
                countryFlags[i].transform.parent.GetComponent<RectTransform>().anchoredPosition=new Vector2(8,-72*(start+i));
                countryFlags[i].sprite=Art("FruitRank/country_pic_"+code.ToLowerInvariant());
                countryLabels[i].text=countryNames[code];
            }
        }

        void SaveProfile()
        {
            string name=nickname.text.Trim();
            if (name.Length==0) { nickname.ActivateInputField(); return; }
            PlayerPrefs.SetString(NamePref,name);
            PlayerPrefs.SetString(CountryPref,pendingCountry);
            PlayerPrefs.SetInt(AvatarPref,pendingAvatar);
            PlayerPrefs.Save();
            avatar.sprite=preview.sprite;
            CloseAvatars();
        }

        void CloseAvatars()
        {
            if (picker) picker.gameObject.SetActive(false);
        }


        static void Fit(TMP_Text label,float min)
        {
            label.fontSizeMax = label.fontSize;
            label.fontSizeMin = min;
            label.enableAutoSizing = true;
        }

        void BuildBoard()
        {
            // Keep the native frame and mask in one coordinate system.
            board = Box(page,"Chapter",15,343,1024,1120);
            board.localScale = Vector3.one*(555f/1024);
            var frame = Pic(board,"home_hex_hex_frame",0,0,1024,1120,true);
            // Colorful Pictures (StoryAlbum) popup temporarily hidden per UX request
            // Click(frame,()=>OnStoryAlbumClicked?.Invoke());
            var mask = Pic(frame.transform,"home_hex_hex_mask",48,173,928,856);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            painting = Box(mask.transform,"Painting",0,0,928,856).gameObject.AddComponent<RawImage>();
            painting.raycastTarget = false;

            // Six identical sectors around the centre. The trapezoids touch the circular tile.
            for (int sector=0;sector<6;sector++)
            {
                var part = Box(mask.transform,"Sector"+sector,0,0,928,856);
                part.pivot = new Vector2(.5f,.5f);
                part.anchoredPosition = new Vector2(464,-428);
                part.localRotation = Quaternion.Euler(0,0,60*sector);
                void Cover(int index,string kind,float x,float y,float w,float h,bool flip=false)
                {
                    var im = Pic(part,"home_hex_cover_"+kind,x-w/2,y-h/2,w,h,true);
                    if (flip) im.rectTransform.localRotation = Quaternion.Euler(0,0,180);
                    covers[index] = im;
                }
                Cover(sector,"trapezoid",464,292,210,124,true);
                Cover(6+sector,"triangle_out",464,137,203,187);
                Cover(12+sector,"triangle",351,128,213,187);
                Cover(18+sector,"triangle",577,128,213,187);
            }
            covers[24] = Pic(mask.transform,"home_hex_cover_circle",386,350,156,156,true);
            Pic(frame.transform,"home_hex_hex_grid_shadow",48,173,928,856);
            chapter = Label(frame.transform,"",236,62,552,125,94,Color.white,Blue);
            chapter.richText = true;
            Fit(chapter,64);
            progress = Label(frame.transform,"",377,1014,270,72,50,Color.white);
        }

        void BuildEvents()
        {
            var rank = Pic(page,"common_rank_home_ranks_icon_bg",16,204,116,116,true);
            rankRoot = rank.rectTransform;
            Click(rank,()=>OnRankClicked?.Invoke());
            trophy = Pic(rank.transform,"FruitRank/trophy_1",16,-7,80,88,true);
            collectible = Pic(rank.transform,"FruitRank/elk",0,42,43,43,true);
            rankBadge = Pic(rank.transform,"common_rank_home_rank_subscript_level_1",61,-10,51,51,true);
            position = Label(rankBadge.transform,"",9,8,33,25,16,Color.white,new Color32(36,98,18,255));
            Fit(position,11);
            Pic(rank.transform,"common_rank_home_ranks_countdown_bg",0,68,116,62);
            rankClock = Label(rank.transform,"",9,81,98,33,20,Color.white,Blue);

            var bird = Pic(page,"common_rank_home_ranks_icon_bg",16,340,116,116,true);
            tower = bird.rectTransform;
            Click(bird,()=>OnSpecialClicked?.Invoke());
            Pic(tower,"tower_entry_icon",12,-4,91,105,true);
            Pic(tower,"common_rank_home_ranks_countdown_bg",0,68,116,62);
            towerClock = Label(tower,"",9,81,98,33,20,Color.white,Blue);
            reward = Pic(page,"chest",479,211,89,86,true);
            Click(reward,()=>OnSpecialClicked?.Invoke());

            // Right-edge Market Stall Shop shortcut button (balanced symmetrically with Rank/Tower on left)
            var shopBg = Pic(page, "common_rank_home_ranks_icon_bg", 464, 326, 106, 106, true);
            Click(shopBg, () => OnShopClicked?.Invoke());
            Pic(shopBg.transform, "Shop/shop_stall_icon", 10, 2, 86, 86, true);
            Pic(shopBg.transform, "common_rank_home_ranks_countdown_bg", -3, 62, 112, 54);
            shopLabel = Label(shopBg.transform, "SHOP", 4, 73, 98, 30, 19, Color.white, Blue);
            shopBtnDot = Pic(shopBg.transform, "common_reddot", 78, -2, 26, 26, true);
            shopBtnDot.gameObject.SetActive(false);
        }

        public void ApplyTheme(BoardVisualTheme value) => theme = value;
        public void SetVisible(bool visible) { if (!visible) CloseAvatars(); if (root) root.gameObject.SetActive(visible); }

        void Layout()
        {
            lastSize = root.rect.size;
            safe = Screen.safeArea;
            if (lastSize.x<=0 || lastSize.y<=0) return;
            UiViewportMetrics.GetSafeInsets(null, out _, out _, out float top, out _, out _, out _);
            header.anchoredPosition = new Vector2(0, -top);
            lastBannerSlot = UiViewportMetrics.BannerSlot;
            float height = Mathf.Max(1f, lastSize.y - top - UiViewportMetrics.BottomActionCenter);
            float scale = Mathf.Min(lastSize.x/585,height/1064f);
            page.localScale = Vector3.one*scale;
            if (picker) picker.GetChild(0).localScale = page.localScale;
            float extra = Mathf.Max(0f, height - 1064f * scale) * .5f;
            page.anchoredPosition = new Vector2(0,-top - extra);
            playButton.anchoredPosition = new Vector2(292.5f, -(height-extra)/scale);
        }

        public void Sync(HomeSnapshot snap)
        {
            if (!root || snap==null) return;
            model = snap;
            Layout();
            coins.text = snap.Coins.ToString();
            level.text = GodotLocalization.TrFmt("LEVEL_NUM", snap.CurrentLevel);
            chapter.text = GodotLocalization.TrFmt("OUTER_LOOP_SCENE", $"<color=#FFDA43>{snap.ChapterIndex+1}</color>");
            progress.text = $"{snap.RevealedHexCount}/{snap.TotalHexCount}";
            wins.text = snap.WinStreak.ToString();
            streak.gameObject.SetActive(snap.WinStreak>0);
            position.text = snap.RankPosition.ToString();
            int badge = snap.RankPosition<=3 ? 6-Mathf.Max(1,snap.RankPosition) : snap.RankPosition<=10 ? 2 : 1;
            rankBadge.sprite = Art("common_rank_home_rank_subscript_level_"+badge);
            trophy.sprite = Art("FruitRank/trophy_"+Mathf.Clamp(snap.RankTier,1,7));
            collectible.sprite = Art("FruitRank/"+snap.RankItem) ?? Art("FruitRank/elk");
            reward.gameObject.SetActive(snap.TowerUnlocked && snap.SpecialCanClaimReward);
            if (rankRoot) rankRoot.gameObject.SetActive(snap.RankUnlocked);
            if (tower)
            {
                tower.gameObject.SetActive(snap.TowerUnlocked);
                tower.anchoredPosition = new Vector2(74f, snap.RankUnlocked ? -398f : -262f);
            }
            avatar.sprite = Art("FruitRank/"+Portrait(SelectedIndex));
            bool shopNotify = SortStreak.Shop.ShopManager.Instance.HasAnyBadgeNotification;
            if (coinShopDot) coinShopDot.gameObject.SetActive(shopNotify);
            if (shopBtnDot) shopBtnDot.gameObject.SetActive(shopNotify);
            if (shopLabel) shopLabel.text = GodotLocalization.IsVietnamese ? "SHOP" : "SHOP";
            UpdateClocks();
            RefreshPainting(snap);
        }

        void RefreshPainting(HomeSnapshot snap)
        {
            if (!painting || covers==null) return;
            int scene = snap.ChapterIndex;
            if (lastChapter!=scene)
            {
                var tex = scene%8==0 ? Art("orchard")?.texture : GodotThemeCatalog.GetChapterPaintingSprite(scene,theme)?.texture;
                painting.texture = tex;
                if (tex)
                {
                    float span = Mathf.Min(1,856f*tex.width/(928f*tex.height));
                    painting.uvRect = new Rect(0,(1-span)/2,1,span);
                }
            }
            int count = Mathf.Clamp(snap.RevealedHexCount,0,25);
            painting.enabled = count>0;
            for (int i=0;i<25;i++)
            {
                int index = i==24 ? 24 : StoryProgress.PieceAt(scene,24,i);
                if (index<0 || index>=covers.Length) continue;
                var tile = covers[index];
                if (!tile) continue;
                bool animate = scene==lastChapter && i>=lastCount && i<count;
                tile.gameObject.SetActive(i>=count || animate);
                tile.color = Color.white;
                tile.rectTransform.localScale = Vector3.one*1.07f;
                if (reveal!=null && index<reveal.Length) reveal[index] = animate ? .32f : 0;
                if (animate && effects)
                    GodotVfxLibrary.SpawnHexCellReveal(effects,effects.InverseTransformPoint(tile.transform.position),96);
            }
            lastCount=count;
            lastChapter=scene;
        }

        static string TimeLeft(long seconds) => $"{seconds/3600:00}:{seconds/60%60:00}:{seconds%60:00}";

        void UpdateClocks()
        {
            lastTick = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            long remaining = model.RankEndsAtMs/1000-lastTick;
            string joinTxt = GodotLocalization.Tr("RANK_NEW_SEASON_GO", "GO!");
            string endedTxt = GodotLocalization.IsVietnamese ? "Kết thúc" : "Ended";
            string challengeTxt = GodotLocalization.Tr("SPECIAL_CHALLENGE_TITLE", "Special");
            rankClock.text = model.RankEndsAtMs<=0 ? joinTxt : remaining<=0 ? endedTxt : TimeLeft(remaining);
            var local = DateTime.Now;
            int today = (int)(local.Ticks/TimeSpan.TicksPerDay);
            int days = 3-Mathf.Max(0,today-model.TowerAnchorDay)%3;
            towerClock.text = model.TowerAnchorDay<=0 ? challengeTxt : TimeLeft(days*86400-(int)local.TimeOfDay.TotalSeconds);
        }

        void Update()
        {
            if (!root || !root.gameObject.activeInHierarchy || model==null) return;
            if (root.rect.size!=lastSize || Screen.safeArea!=safe || lastBannerSlot != UiViewportMetrics.BannerSlot) Layout();
            if (lastTick!=DateTimeOffset.UtcNow.ToUnixTimeSeconds()) UpdateClocks();
            float dt = Time.unscaledDeltaTime;
            elapsed+=dt;
            logo.anchoredPosition = new Vector2(296.5f,-220.5f+3*Mathf.Sin(elapsed*1.6f));
            streak.localRotation = Quaternion.Euler(0,0,3*Mathf.Sin(elapsed*3));
            float u = Mathf.Repeat(elapsed*.28f,1);
            sparkle.rectTransform.anchoredPosition = new Vector2(34+365*u,-13);
            sparkle.color = new Color(1,1,1,Mathf.Pow(Mathf.Sin(u*Mathf.PI),4));
            if (covers!=null && reveal!=null)
            {
                int len = Mathf.Min(25, Mathf.Min(covers.Length, reveal.Length));
                for (int i=0;i<len;i++)
                {
                    if (reveal[i]<=0 || !covers[i]) continue;
                    reveal[i] = Mathf.Max(0,reveal[i]-dt);
                    float a = reveal[i]/.32f;
                    covers[i].rectTransform.localScale = Vector3.one*(1.07f*Mathf.Sqrt(a));
                    covers[i].color = new Color(1,1,1,a);
                    if (a<=0) covers[i].gameObject.SetActive(false);
                }
            }
        }
    }

    // Draw the streak ribbon independently of its changing number.
    [ExecuteAlways, RequireComponent(typeof(CanvasRenderer))]
    public sealed class HomeStreakPennant : MaskableGraphic
    {
        public override Texture mainTexture => Texture2D.whiteTexture;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            void Layer(float w,float y,float h,Color32 tint)
            {
                int i = mesh.currentVertCount;
                mesh.AddVert(new Vector3(-w,y),tint,Vector2.zero);
                mesh.AddVert(new Vector3(w,y),tint,Vector2.zero);
                mesh.AddVert(new Vector3(w,y-h+14),tint,Vector2.zero);
                mesh.AddVert(new Vector3(0,y-h),tint,Vector2.zero);
                mesh.AddVert(new Vector3(-w,y-h+14),tint,Vector2.zero);
                for(int j=1;j<4;j++) mesh.AddTriangle(i,i+j,i+j+1);
            }
            Layer(28,-2,58,new Color32(122,51,42,175));
            Layer(27,0,57,new Color32(255,224,131,255));
            Layer(24,0,53,new Color32(231,58,66,255));
        }
    }
}
