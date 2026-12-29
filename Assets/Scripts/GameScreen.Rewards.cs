using System;
using UnityEngine;

namespace SortStreak
{
    public sealed partial class GameScreen
    {
        private RewardEconomy economy;
        private RewardEconomy Economy => economy ?? (economy =
            new RewardEconomy(key => PlayerPrefs.GetInt(key, RewardEconomy.InitialStock(key)),
                PlayerPrefs.SetInt, PlayerPrefs.Save));

        private static void InitializeBoosterStock()
        {
            bool changed = false;
            foreach (var key in new[] { RewardEconomy.UndoStock, RewardEconomy.HintStock, RewardEconomy.Tickets })
            {
                // A saved zero means the player has already spent their free uses.
                if (PlayerPrefs.HasKey(key)) continue;
                PlayerPrefs.SetInt(key, RewardEconomy.InitialStock(key));
                changed = true;
            }
            if (changed) Security.SecureSaveGuard.CheckpointEconomy();
        }
        private bool InCampaign => !TestingLevel && !specialMode && mainExpansionIndex >= 0 && mainExpansionSource == 0 && verifiedPreview != null;
        private int CurrentLevelId => mainExpansionSource==0 ? mainExpansionIndex+1 : mainExpansion.levels[mainExpansionIndex].id;
        private int offerLevel, finishCoins;
        private bool CanAddLevelRope => verifiedPreview != null && !verifiedPreview.Won && !RopeLocked
            && verifiedPreview.AddedRopes == 0 && verifiedPreview.Count < 10;
        private bool chapterCompleted, worldPrizePending;
        private float prizeStart, coinFlight = -10f, pieceStart = -10f;
        private int newPiece = -1, revealedPiece = -1;
        private string RibbonPrice => RewardEconomy.RopePrice.ToString("N0", System.Globalization.CultureInfo.InvariantCulture).Replace(",",UiText.IsVi ? "." : ",");
        private static string Coins(int amount) => amount + UiText.Pick(" coins", " xu");
        private static readonly Color RewardInk = new Color32(111,55,23,255);
        private static readonly Color Leaf = new Color32(44,131,53,255);

        private bool RewardButton(Rect r, string title, bool secondary = false)
        {
            return DrawCandyPillButton(r,title,secondary ? apkBtnSecondary : apkBtnPrimary,
                secondary ? new Color32(14,64,148,230) : new Color32(155,54,16,255),16);
        }

        private void OpenRibbonOffer()
        {
            CancelPointer();
            offerLevel = BoosterId;
            overlay = Overlay.RibbonOffer;
        }

        private bool TryAddLevelRope()
        {
            if (!CanAddLevelRope) return false;
            var rule = new VerifiedBoard.AddRopeSettings { UnlockLevel = 1, UsageLimit = 1 };
            int capacity = mainExpansionIndex >= 0 && PlayingLevel != null && PlayingLevel.addRopeCapacity > 0
                ? PlayingLevel.addRopeCapacity : Mathf.Max(4, GetMaxBoardCapacity());
            return verifiedPreview.AddRope(rule, capacity, 1) == VerifiedMoveStatus.Applied;
        }

        private void BuyRibbon(bool useVoucher)
        {
            if (overlay != Overlay.RibbonOffer || !PaidBoard || BoosterId != offerLevel ||
                !CanAddLevelRope || pendingAction || Time.unscaledTime < verifiedFlightEnd) return;
            overlay = Overlay.None;
            if (!StageBooster().Purchase(offerLevel, 0, useVoucher, TryAddLevelRope)) return;
            ShowVerifiedExtraRope();
            InvalidateProgressCache();
        }

        private void DrawRibbonOffer()
        {
            DrawFruitSwipePopup(new Rect(29,157,362,432),UiText.AddVine,out var close);
            if (ClickButton(close)) { overlay = Overlay.None; return; }
            if (apkBtnRope != null) GUI.DrawTexture(new Rect(173,220,74,74),apkBtnRope,ScaleMode.ScaleToFit);
            Text(new Rect(45,297,330,30),RibbonPrice + UiText.Pick(" coins"," xu"),23,RewardInk,true,TextAnchor.MiddleCenter);
            int balance = Economy.Balance;
            int missing = RewardEconomy.RopePrice - balance;
            Text(new Rect(40,333,340,26),UiText.Pick("Balance  ","Số dư  ") + Coins(balance),16,BarkInk,true,TextAnchor.MiddleCenter);
            Text(new Rect(42,366,336,46),UiText.Pick("Use it on this level until you win.\nRestart and Undo keep your purchase.",
                "Dùng đến khi thắng màn này.\nChơi lại hoặc hoàn tác vẫn giữ dây."),14,BarkInk,true,TextAnchor.MiddleCenter);
            if (missing > 0)
                Text(new Rect(45,424,330,42),UiText.Pick("Need " + missing + " more coins","Còn thiếu " + missing + " xu"),16,Terracotta,true,TextAnchor.MiddleCenter);
            else if (RewardButton(new Rect(64,419,292,51),UiText.Pick("Buy · ","Mua · ") + RibbonPrice + UiText.Pick(" coins"," xu")))
            { BuyRibbon(false); return; }
            if (Economy.Vouchers > 0 && RewardButton(new Rect(64,480,292,49),
                UiText.Pick("Use a voucher","Dùng phiếu dây") + " (" + Economy.Vouchers + ")",true))
            { BuyRibbon(true); return; }
            if (Economy.Vouchers == 0)
            {
                if (RewardButton(new Rect(64,489,292,50),UiText.Cancel,true)) overlay = Overlay.None;
            }
            else
            {
                if (ClickButton(new Rect(118,535,184,40))) overlay = Overlay.None;
                Text(new Rect(118,535,184,40),UiText.Cancel,16,RewardInk,true,TextAnchor.MiddleCenter);
            }
        }

        private DateTime calendarDate;
        private bool claimReady;
        private void UpdateCalendar()
        {
            var today = DateTime.Today;
            if (calendarDate == today) return;
            calendarDate = today;
            claimReady = Economy.CanClaim(today);
        }

        private void DrawDailyButton(Rect r)
        {
            UpdateCalendar();
            var icon = PressVisualRect(r);
            Surface(icon,new Color32(181,91,22,255),new Color32(255,221,127,255),13);
            Fill(new Rect(icon.x+3,icon.y+3,icon.width-6,icon.height-7),Cream,10);
            Rect banner=new Rect(icon.x+2,icon.y+2,icon.width-4,20);
            Fill(banner,new Color32(208,62,24,255),9);
            Fill(new Rect(banner.x+1,banner.y+1,banner.width-2,16),Terracotta,8);
            ShadowText(banner,UiText.Pick("DAILY","ĐIỂM DANH"),UiText.IsVi ? 10 : 12,Color.white);
            if (fsCoinStack) GUI.DrawTexture(new Rect(icon.center.x-16,icon.y+23,32,32),fsCoinStack,ScaleMode.ScaleToFit);
            if (claimReady) Surface(new Rect(icon.xMax-8,icon.y-6,14,14),Color.white,Color.red,7);
            if (ClickButton(r))
            {
                overlay = Overlay.DailyCalendar;
                PlaySfx(Polish.PolishMaterialRegistry.Instance?.GetAudio("daily_win_checkin_appear"));
            }
        }

        private void DrawCalendar()
        {
            UpdateCalendar();
            DrawFruitSwipePopup(new Rect(22,92,376,550),UiText.Pick("Daily gifts","Điểm danh"),out var close);
            if (ClickButton(close)) { overlay = Overlay.None; return; }
            int day = Economy.Day;
            int marked = !claimReady && day == 0 ? 7 : day;
            Text(new Rect(36,168,348,24),UiText.Pick("Miss a day? Keep your progress.","Nghỉ một ngày vẫn giữ tiến độ."),14,BarkInk,true,TextAnchor.MiddleCenter);
            for (int i=0; i<7; i++)
            {
                bool today = i == day && claimReady;
                bool claimed = i < marked;
                var tile = i == 6 ? new Rect(47,424,326,84) :
                    new Rect(47 + (i%3)*111,199+(i/3)*111,104,104);
                Surface(tile,today ? GoldEdge : claimed ? Leaf : Biscuit,
                    today ? new Color32(255,231,155,255) : claimed ? new Color32(216,242,194,255) : Cream,15);
                float center = tile.center.x;
                Text(new Rect(tile.x,tile.y+5,tile.width,21),UiText.Pick("Day ","Ngày ")+(i+1),14,claimed ? Leaf : RewardInk,true,TextAnchor.MiddleCenter);
                var art = i == 4 ? apkBtnRope : fsCoinStack;
                if (art != null) GUI.DrawTexture(new Rect(center-(i==6 ? 76 : 25),tile.y+25,50,47),art,ScaleMode.ScaleToFit);
                if (claimed && apkColMarkTick != null) GUI.DrawTexture(new Rect(tile.xMax-25,tile.y+4,22,22),apkColMarkTick,ScaleMode.ScaleToFit);
                string label = i == 4 ? UiText.Pick("1 voucher","1 phiếu dây") : "+"+RewardEconomy.Prize(i);
                Text(i == 6 ? new Rect(center-15,tile.y+25,85,46) : new Rect(tile.x,tile.y+74,tile.width,24),
                    label,i==6 ? 21 : 15,RewardInk,true,TextAnchor.MiddleCenter);
            }
            Text(new Rect(40,512,340,27),UiText.Pick("Ribbon vouchers: ","Phiếu dây: ") + Economy.Vouchers,14,BarkInk,true,TextAnchor.MiddleCenter);
            if (RewardButton(new Rect(69,550,282,55),claimReady ? UiText.Pick("Claim","Nhận quà") : UiText.Pick("Claimed · Done","Đã nhận · Đóng"),!claimReady))
            {
                if (claimReady && Economy.Claim(calendarDate))
                {
                    claimReady = false;
                    InvalidateProgressCache();
                    if (RewardEconomy.Prize(day) > 0) coinFlight = Time.unscaledTime;
                    PlaySfx(Polish.PolishMaterialRegistry.Instance?.GetAudio("daily_win_checkin_chest_open") ?? collectTone);
                }
                overlay = Overlay.None;
            }
        }

        private void DrawRewardFlight(Vector2 target)
        {
            if (fsCoinStack == null || Time.unscaledTime - coinFlight > 0.85f) return;
            for (int i=0;i<6;i++)
            {
                float t=(Time.unscaledTime-coinFlight-i*0.05f)/0.55f;
                if (t<0 || t>1) continue;
                var pos=Vector2.Lerp(new Vector2(canvasWidth/2,canvasHeight*0.72f),target,t*t);
                pos.x += Mathf.Sin(t*Mathf.PI)*(i-2.5f)*19;
                GUI.DrawTexture(new Rect(pos.x-14,pos.y-14,28,28),fsCoinStack,ScaleMode.ScaleToFit);
            }
        }

        private void AnimatePiece(ref Rect tile,int scene,int piece,int unlocked,int count)
        {
            if (newPiece < 0 || scene != newPiece/25 || unlocked == 0 ||
                piece != StoryProgress.PieceAt(scene,count,unlocked-1)) return;
            if (revealedPiece != newPiece) { revealedPiece = newPiece; pieceStart = Time.unscaledTime; }
            float t = Mathf.Clamp01((Time.unscaledTime-pieceStart)/0.45f);
            if (t>=1) return;
            float scale = 0.22f+0.78f*EaseOutCubic(t);
            Vector2 center = tile.center;
            tile.size *= scale;
            tile.center = center;
        }

        private void CloseAlbumPage()
        {
            if (galleryScene >= 0) galleryScene = -1;
            else overlay = Overlay.None;
        }

        private void DrawStoryAlbum()
        {
            int count = StoryProgress.SceneCount(Progress.Count);
            if (count == 0) { overlay = Overlay.None; return; }
            int active = StoryProgress.CurrentScene(Progress.Count,Progress.Cleared);
            if (galleryScene >= 0 && galleryScene <= active)
            {
                int n = StoryProgress.Unlocked(Progress.Count,Progress.Cleared,galleryScene);
                Text(new Rect(10,69,400,50),StoryTitle(galleryScene),23,Color.white,true,TextAnchor.MiddleCenter);
                var art = new Rect(6,144,408,408);
                if (n == 25) GUI.DrawTexture(art,GetSagaWorldTexture(galleryScene),ScaleMode.ScaleToFit);
                else DrawStoryMosaic(art,galleryScene);
                Text(new Rect(10,561,400,36),n + " / 25",20,Color.white,true,TextAnchor.MiddleCenter);
                if (RewardButton(new Rect(87,608,246,54),UiText.Pick("Album","Bộ sưu tập"))) CloseAlbumPage();
                return;
            }
            DrawFruitSwipePopup(new Rect(22,51,376,636),UiText.Pick("World Album","Bộ sưu tập"),out var close);
            if (ClickButton(close)) { CloseAlbumPage(); return; }
            Text(new Rect(44,124,332,22),Progress.Cleared/25 + " / " + count +
                UiText.Pick(" completed"," tranh hoàn thành"),16,BarkInk,true,TextAnchor.MiddleCenter);
            for (int i=0; i<count; ++i)
            {
                int n = StoryProgress.Unlocked(Progress.Count,Progress.Cleared,i);
                var r = new Rect(43 + 170*(i%2),150 + 126*(i/2),164,119);
                var preview = new Rect(r.center.x-42,r.y+6,84,84);
                bool locked = i > active;
                Surface(r,i == active ? GoldEdge : Biscuit,locked ? new Color32(235,222,206,255) : Cream,15);
                if (n == 25) GUI.DrawTexture(preview,GetSagaWorldTexture(i),ScaleMode.ScaleToFit);
                else if (!locked) DrawStoryMosaic(preview,i);
                else
                {
                    if (fsStarSilver != null) GUI.DrawTexture(new Rect(r.center.x-21,r.y+12,42,42),fsStarSilver,ScaleMode.ScaleToFit);
                    Text(new Rect(r.x,r.y+57,r.width,26),UiText.Pick("Locked","Chưa mở"),14,Muted,true,TextAnchor.MiddleCenter);
                }
                Text(new Rect(r.x,r.y+89,r.width,23),UiText.SceneTitle(i+1)+"  ·  "+n+"/25",13,
                    n == 25 ? Leaf : BarkInk,true,TextAnchor.MiddleCenter);
                if (ClickButton(r,!locked)) galleryScene = i;
            }
        }

        private void DrawWorldPrize()
        {
            int world = Mathf.Clamp(Progress.Cleared/25 - 1,0,StoryProgress.SceneCount(Progress.Count)-1);
            DrawFruitSwipePopup(new Rect(22,85,376,574),UiText.Pick("World complete","Hoàn thành"),out var close);
            Text(new Rect(38,158,344,29),StoryTitle(world),18,BarkInk,true,TextAnchor.MiddleCenter);
            float size = 292f * (0.75f + 0.25f * EaseOutCubic(Mathf.Clamp01((Time.unscaledTime - prizeStart)/0.36f)));
            var art = new Rect(210-size/2,336-size/2,size,size);
            GUI.DrawTexture(art,GetSagaWorldTexture(world),ScaleMode.ScaleToFit);
            if (fsCoinStack != null) GUI.DrawTexture(new Rect(108,495,56,49),fsCoinStack,ScaleMode.ScaleToFit);
            Text(new Rect(165,497,156,45),"+"+Coins(RewardEconomy.WorldBonus),22,RewardInk,true,TextAnchor.MiddleCenter);
            if (ClickButton(close) || RewardButton(new Rect(76,565,268,55),UiText.Pick("Continue","Tiếp tục")))
                overlay = Overlay.None;
        }
    }
}
