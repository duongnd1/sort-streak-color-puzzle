using System;
using SortStreak.Polish;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SortStreak.Modern
{
    public sealed partial class ModernHudView
    {
        internal event Action OnTutorialAccepted;
        private RectTransform _lessonOverlay, _lessonCard;
        private int _lessonLevel;
        private float _lessonStart;
        private float _firstLessonVisibleAt;
        private RectTransform _boosterPointer;

        private void SyncBoosterPointer(BoosterLesson lesson)
        {
            if (lesson == BoosterLesson.None)
            {
                if (_boosterPointer) _boosterPointer.gameObject.SetActive(false);
                return;
            }
            var target = lesson == BoosterLesson.Hint ? _hintIcon.rectTransform : _addRopeIcon.rectTransform;
            if (!_boosterPointer)
            {
                var hand = CreateChildIcon("BoosterPointer", target, Vector2.zero, Vector2.one * 112f);
                hand.sprite = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/hand_pointer");
                hand.enabled = hand.sprite != null;
                _boosterPointer = hand.rectTransform;
            }
            _boosterPointer.SetParent(target, false);
            _boosterPointer.gameObject.SetActive(true);
            AnimateBoosterPointer();
        }

        private void AnimateBoosterPointer()
        {
            if (!_boosterPointer || !_boosterPointer.gameObject.activeSelf) return;
            float lift = .5f + .5f * Mathf.Cos(Time.unscaledTime * 7f);
            _boosterPointer.anchoredPosition = new Vector2(40f + 18f * lift, 36f + 18f * lift);
            _boosterPointer.localScale = new Vector3(1f, -1f, 1f) * (.92f + .08f * lift);
        }

        internal void TickFirstLesson(bool visible)
        {
            if (!_lessonOverlay || _lessonLevel != 1) return;
            if (!visible)
            {
                _firstLessonVisibleAt = -1f;
                return;
            }
            if (_firstLessonVisibleAt < 0f)
                _firstLessonVisibleAt = _lessonStart = Time.unscaledTime;
            if (Time.unscaledTime - _firstLessonVisibleAt >= 2f)
                AcceptLesson();
        }

        private void AcceptLesson()
        {
            if (!_lessonOverlay) return;
            ClearTutorialIntro();
            OnTutorialAccepted?.Invoke();
        }

        private void ClearTutorialIntro()
        {
            if (!_lessonOverlay) return;
            _lessonOverlay.gameObject.SetActive(false);
            Destroy(_lessonOverlay.gameObject);
            _lessonOverlay = _lessonCard = null;
        }

        private void FitTutorialIntro()
        {
            if (!_lessonCard) return;
            UiViewportMetrics.GetSafeInsets(_root, out float width, out float height, out float top,
                out _, out float left, out float right);
            float bottom = UiViewportMetrics.ComputeBottomDockPad(_root);
            float scale = Mathf.Min((width-left-right)/1000f, (height-top-bottom)/1030f);
            float u = Mathf.Clamp01((Time.unscaledTime-_lessonStart)/.26f);
            _lessonCard.localScale = Vector3.one * scale * (1-.14f*(1-u)*(1-u)+.035f*Mathf.Sin(u*Mathf.PI));
            _lessonCard.anchoredPosition = new Vector2((left-right)*.5f,(bottom-top)*.5f);
        }

        private void SyncTutorialIntro(BoardViewSnapshot snap)
        {
            if (!snap.ShowTutorialIntro)
            {
                ClearTutorialIntro();
                return;
            }
            if (_lessonOverlay && _lessonLevel == snap.LevelId) return;
            ClearTutorialIntro();
            _lessonLevel = snap.LevelId;
            _firstLessonVisibleAt = -1f;
            _lessonStart = Time.unscaledTime;
            const string path = "FruitSwipeArt/Sprites/";
            const BoardVisualTheme theme = BoardVisualTheme.FruitSwipeArt;
            bool vi = GodotLocalization.IsVietnamese;
            var shade = CreateChildIcon("TutorialIntro",_root,Vector2.zero,Vector2.zero);
            _lessonOverlay = shade.rectTransform;
            Stretch(_lessonOverlay);
            shade.color = new Color(.035f,.055f,.1f,.76f);
            shade.raycastTarget = true;
            var card = CreateChildIcon("Lesson",_lessonOverlay,Vector2.zero,new Vector2(936,954));
            card.sprite = GodotThemeCatalog.LoadResourceSprite(path+"UI/popup_card_cream_lime");
            card.preserveAspect = false;
            _lessonCard = card.rectTransform;
            FitTutorialIntro();

            Image Art(Sprite sprite,float x,float y,float size)
            {
                var image = CreateChildIcon("Example",_lessonCard,new Vector2(x,y),Vector2.one*size);
                image.sprite = sprite;
                image.enabled = sprite != null;
                return image;
            }
            TMP_Text Text(string value,float y,float w,float h,float size,Color color)
            {
                var label = CreateTmp("Rule",_lessonCard,new Vector2(0,y),new Vector2(w,h),
                    value,size,TextAlignmentOptions.Center,color);
                label.enableAutoSizing = true;
                label.fontSizeMin = size*.72f;
                label.fontSizeMax = size;
                label.textWrappingMode = TextWrappingModes.Normal;
                return label;
            }
            Sprite Fruit(int c) => GodotThemeCatalog.GetFlowerSprite(c,theme);
            Sprite Full(int c) => GodotThemeCatalog.GetHarvestSprite(c,theme);
            Sprite Basket(int c) => GodotThemeCatalog.GetPotSprite(c,false,theme);
            var arrow = Art(GodotThemeCatalog.LoadResourceSprite(path+"UI/ic_back_arrow"),0,128,122);
            arrow.rectTransform.localScale = new Vector3(-1,1,1);
            arrow.color = new Color32(67,160,57,255);
            string title, rule;
            switch (_lessonLevel)
            {
                case 1:
                    title = vi ? "Gom trái cây" : "Sort the fruit";
                    rule = vi ? "Kéo quả sang dây trống hoặc ghép với quả cùng loại. Lấp đầy dây bằng đúng loại quả để thu giỏ."
                        : "Drag fruit onto a matching fruit or an empty rope. Fill a rope with its basket’s fruit to collect it.";
                    Art(Basket(7),-201,217,124);
                    Art(Fruit(7),-201,118,94);
                    Art(Fruit(7),-201,30,94);
                    Art(Full(7),202,128,238);
                    break;
                case RewardEconomy.HintUnlockLevel:
                    title = vi ? "Gợi ý" : "Hint";
                    rule = vi ? "Chạm vào nút Gợi ý để xem một nước đi. Kéo quả theo bàn tay hướng dẫn."
                        : "Tap Hint to see a move. Follow the hand to drag the fruit to the right rope.";
                    Art(_hintIcon.sprite,-202,128,214);
                    Art(Fruit(7),190,185,124);
                    Art(Fruit(7),190,68,124);
                    Art(GodotThemeCatalog.LoadResourceSprite(path+"UI/hand_pointer"),252,58,121);
                    break;
                case RewardEconomy.RopeUnlockLevel:
                    title = vi ? "Thêm dây" : "+1 Rope";
                    rule = vi ? "Chạm vào nút + để thêm một dây trống. Mỗi màn chỉ được thêm một dây, kể cả khi chơi lại."
                        : "Tap + to add an empty rope. You can add one per level, and it stays when you restart.";
                    Art(_addRopeIcon.sprite,-202,128,214);
                    var strand = Art(GodotThemeCatalog.LoadResourceSprite(path+"Ropes/rope_park_mid"),202,67,120);
                    strand.preserveAspect = false;
                    strand.rectTransform.sizeDelta = new Vector2(13,122);
                    Art(GodotThemeCatalog.GetRopeBottomSprite(-1,theme),202,10,32);
                    Art(Basket(-1),202,200,151);
                    break;
                case 6:
                    title = vi ? "Quả bí ẩn" : "Hidden fruit";
                    rule = vi ? "Di chuyển hết các quả bên dưới hộp quà. Khi hộp ở cuối dây, quả ẩn sẽ hiện ra."
                        : "Move the fruit below the mystery box. When the box reaches the end of the rope, the hidden fruit appears.";
                    Art(GodotThemeCatalog.GetMysterySprite(theme),-202,185,164);
                    Art(Fruit(1),-202,38,127);
                    Art(Fruit(7),202,128,210);
                    break;
                case RankUnlockConfig.DefaultLevel:
                    title = vi ? "Mở bảng xếp hạng!" : "Leaderboard unlocked!";
                    rule = vi ? "Đưa vẹt về tổ. Thắng màn để cộng số vẹt đã gom vào điểm xếp hạng.\nTop 3 nhận quà vào ngày mai.\nTop 10 có thể thăng hạng!"
                        : "Bring the parrots to their nest. Win the level to add them to your score.\nTop 3 earn rewards tomorrow.\nTop 10 can move up a league!";
                    Art(GodotThemeCatalog.GetRankCollectSprite(RankSeason.ParrotIcon),-202,128,242);
                    Art(GodotThemeCatalog.GetRankGiftSprite(RankSeason.ParrotIcon),202,128,246);
                    break;
                case 11:
                case 21:
                    var locked = snap.Columns.Find(c => c.IsLocked && (c.LockTargetColor >= 0) == (_lessonLevel == 11));
                    int color = locked?.LockTargetColor ?? 0;
                    int count = locked?.LockRemaining ?? 2;
                    title = _lessonLevel == 11 ? (vi ? "Khóa trái cây" : "Fruit lock") : (vi ? "Khóa số" : "Number lock");
                    Art(GodotThemeCatalog.LoadResourceSprite(path+"Mechanics/gold_padlock"),202,128,236);
                    if (_lessonLevel == 11)
                    {
                        rule = vi ? "Thu giỏ có loại quả giống hình trên ổ khóa để mở dây bị khóa."
                            : "Collect a basket matching the fruit on the lock to open the rope.";
                        Art(Full(color),-202,128,230);
                        Art(Fruit(color),202,82,118);
                    }
                    else
                    {
                        rule = vi ? $"Thu đủ {count} giỏ bất kỳ để mở dây. Mỗi giỏ thu được sẽ giảm số trên khóa đi 1."
                            : $"Collect {count} baskets of any kind. Each basket lowers the number by one. The lock opens at zero.";
                        Art(Full(2),-264,162,170);
                        Art(Full(7),-159,91,170);
                        Text(count.ToString(),82,128,112,82,Color.white).rectTransform.anchoredPosition = new Vector2(202,82);
                    }
                    break;
                case 26:
                    title = vi ? "Phá băng" : "Break the ice";
                    rule = vi ? "Dọn các quả bên dưới khối băng, rồi ghép quả cùng loại vào quả bị đông để phá băng."
                        : "Clear the fruit below the frozen one. Then drag a matching fruit onto it to break the ice.";
                    Art(Fruit(0),-202,177,143);
                    Art(GodotThemeCatalog.GetIceOverlaySprite(),-202,177,172);
                    Art(Fruit(0),-202,31,126);
                    Art(Fruit(0),202,128,200);
                    break;
                default: // Level 41
                    title = vi ? "Giỏ mặt trời" : "Sun basket";
                    rule = vi ? "Hãy lấp đầy giỏ mặt trời để làm tan băng. Khi đó bạn mới thu được các giỏ khác."
                        : "Frozen baskets cannot be collected. Fill the sun basket with suns to thaw the other baskets.";
                    Art(Basket(2),-202,128,217);
                    Art(GodotThemeCatalog.GetPotIceSprite(),-202,128,233);
                    Art(GodotThemeCatalog.GetSunItemSprite(),0,234,108);
                    Art(Basket(2),202,128,217);
                    Art(GodotThemeCatalog.LoadResourceSprite(path+"UI/mark_tick"),284,50,98);
                    break;
            }
            Text(title,339,765,110,71,new Color32(46,125,39,255));
            Text(rule,-115,745,202,43,InkDeepCocoa);
            var ok = CreateChildIcon("AcceptLesson",_lessonCard,new Vector2(0,-308),new Vector2(588,155));
            ok.sprite = GodotThemeCatalog.LoadResourceSprite(path+"UI/Popups/settings_btn_blue");
            ok.preserveAspect = false;
            ok.raycastTarget = true;
            var button = ok.gameObject.AddComponent<Button>();
            button.targetGraphic = ok;
            CreateTmp("Label",ok.rectTransform,new Vector2(0,6),new Vector2(526,100),
                vi ? "Đã hiểu" : "Got it",57,TextAlignmentOptions.Center,Color.white,true);
            button.onClick.AddListener(() =>
            {
                if (!_lessonOverlay) return;
                AudioService.Instance.PlaySfx("button_click");
                AcceptLesson();
            });
        }
    }
}
