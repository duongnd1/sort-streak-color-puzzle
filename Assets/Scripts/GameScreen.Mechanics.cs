using System;
using System.Collections.Generic;
using UnityEngine;

namespace SortStreak
{
    public sealed partial class GameScreen
    {
        string selectedTags,variantUid,replacedProp;
        int sunColor=-1;
        Texture2D sunFruit,sunIce,sunGlow,sunBasket,fillActive,fillDisabled;
        Texture2D fillBack,fillBackDisabled,fillLocked,sunParticle;
        VerifiedBoard fillingBoard;
        List<int> fillingOrder;
        readonly HashSet<int> fillingSources=new HashSet<int>();
        readonly Dictionary<string,Board.SegmentMove> afterFillHints=new Dictionary<string,Board.SegmentMove>();
        bool fillHintsLoaded;

        internal static bool ReadFillHints(string uid,VerifiedBoard.BoardSnapshot board,Dictionary<string,Board.SegmentMove> hints)
        {
            hints.Clear();
            if(string.IsNullOrEmpty(uid)) return false;
            var file=Resources.Load<TextAsset>("SkillBoards/AfterFill");
            if(!file) return false;
            string data=file.text;
            int start=data.IndexOf(uid+"\t",StringComparison.Ordinal);
            if(start<0) return false;
            int end=data.IndexOf('\n',start);
            string[] fields=data.Substring(start,(end<0?data.Length:end)-start).TrimEnd('\r').Split('\t');
            if(fields.Length!=5 || !int.TryParse(fields[1],out var slot) || !int.TryParse(fields[2],out var seed) ||
                !bool.TryParse(fields[3],out var reveal)) return false;
            var probe=VerifiedBoard.FromSnapshot(board).BuildFill(slot,reveal,seed)?.result;
            if(probe==null) return false;
            foreach(string step in fields[4].Split(';'))
            {
                var p=step.Split(',');
                if(p.Length!=3 || !int.TryParse(p[0],out int a) || !int.TryParse(p[1],out int cut) ||
                    !int.TryParse(p[2],out int b)) return false;
                string key=probe.StateKey();
                var move=new Board.SegmentMove(a,cut,b);
                if(probe.Execute(move)!=VerifiedMoveStatus.Applied) return false;
                hints[key]=move;
            }
            return probe.Won;
        }
        string mechanicGuide;
        float guideStart,guideClose;
        readonly List<Rect> guideHighlights=new List<Rect>();
        readonly List<Vector2> meltingPots=new List<Vector2>();
        float meltStart=-10;
        struct FillFlight { public Rect from,to; public int color; }
        readonly List<FillFlight> fillFlights=new List<FillFlight>();
        float fillStart=-10;
        static readonly int[] SunLevels={41,42,43,45,47,49,53,60,62,69,75,80,84,87,94,98,101,109,
            113,117,121,126,135,137,142,146,155,159,161,167,174,178,183,186,195,200};

        void ResetMechanics()
        {
            modernTutorialActive=false;
            sunColor=-1;
            selectedTags=variantUid=replacedProp=null;
            fillFlights.Clear();
            fillingBoard=null;
            fillingOrder=null;
            fillHintsLoaded=false;
            afterFillHints.Clear();
            mechanicGuide=null;
            meltingPots.Clear();
            fillStart=-10;
        }

        static Texture2D MechanicArt(string key) => Resources.Load<Texture2D>("SkillBoards/"+key);

        void PrepareProps(CampaignLedger.Snapshot tx,CampaignRound saved)
        {
            if(CurrentLevelId<2) return;
            Experiments.Expose("prop_replace");
            string group=saved?.replacement ?? Experiments.Read("prop_replace","no");
            replacedProp=group=="undo" || group=="hint" ? group : "no";
            if(replacedProp=="no") return;
            LoadFillArt();
            if(tx.Read(RewardEconomy.FillGranted)==0)
            {
                tx.Put(RewardEconomy.FillGranted,1);
                tx.Put(RewardEconomy.FillStock,tx.Read(RewardEconomy.FillStock)+1);
            }
        }

        void LoadFillArt()
        {
            if(!fillActive) fillActive=MechanicArt("prop_btn_fill_pot");
            if(!fillDisabled) fillDisabled=MechanicArt("prop_btn_fill_pot_disabled");
            if(!fillBack) fillBack=MechanicArt("prop_btn_bg");
            if(!fillBackDisabled) fillBackDisabled=MechanicArt("prop_btn_bg_disabled");
            if(!fillLocked) fillLocked=MechanicArt("prop_btn_locked");
        }

        static int UnlockProp(string key) => key == "undo" ? RewardEconomy.UndoUnlockLevel :
            key == "hint" ? RewardEconomy.HintUnlockLevel : RewardEconomy.RopeUnlockLevel;

        // Special challenges and standalone previews have no campaign level gate.
        int BoosterLevel => SpecialPlaying || mainExpansionIndex < 0 ? int.MaxValue : CurrentLevelId;
        bool UndoLocked => BoosterLevel < RewardEconomy.UndoUnlockLevel;
        bool HintLocked => BoosterLevel < RewardEconomy.HintUnlockLevel;
        bool RopeLocked => BoosterLevel < RewardEconomy.RopeUnlockLevel;

        void PrepareMechanics(CampaignLedger.Snapshot tx,bool restore)
        {
            PrepareProps(tx,restore?tx.round:null);
            int id=CurrentLevelId;
            SkillBoardCatalog.Item pick=null;
            if(restore)
            {
                if(string.IsNullOrEmpty(tx.round.variant)) return;
                pick=Array.Find(SkillCatalog.Mechanics,x=>x.level==id && x.uid==tx.round.variant);
            }
            else
            {
                if(Array.IndexOf(SunLevels,id)>=0 && !HasPriorityBonus(id))
                {
                    Experiments.Expose("sunlight_gameplay");
                    if(Experiments.Read("sunlight_gameplay")=="yes" && !string.IsNullOrEmpty(activeUid))
                    {
                        pick=Array.Find(SkillCatalog.Mechanics,x=>x.level==id && x.source==activeUid && x.tags==selectedTags);
                        // Level 41 has no sunlight variant for the lower skill groups.
                        if(id==41 && pick==null)
                            pick=Array.Find(SkillCatalog.Mechanics,x=>x.level==41 && x.tags=="user_level_v1:lv3");
                    }
                }
                if(pick==null && id>=26 && (id-26)%5==0)
                {
                    Experiments.Expose("frozen_gameplay");
                    if(Experiments.Read("frozen_gameplay")=="yes")
                        pick=Array.Find(SkillCatalog.Mechanics,x=>x.level==id && string.IsNullOrEmpty(x.source));
                }
            }
            if(pick==null) return;
            ApplyVariant(pick,restore);
        }

        void ApplyVariant(SkillBoardCatalog.Item pick,bool restore)
        {
            int id=CurrentLevelId;
            variantUid=pick.uid;
            activeLevel=new VerifiedLevel{id=id,chapter=activeLevel.chapter,numberInChapter=activeLevel.numberInChapter,
                difficulty=activeLevel.difficulty,target=activeLevel.target,board=pick.board,guide=pick.guide,
                addRopeCapacity=activeLevel.addRopeCapacity};
            foreach(var r in pick.board.Ropes)
                if(r.SunPot)
                {
                    sunColor=r.Target;
                    if(!sunFruit) sunFruit=MechanicArt("sunlight_sunlight");
                    if(!sunIce) sunIce=MechanicArt("sunlight_pot_ice");
                    if(!sunBasket) sunBasket=MechanicArt("sunlight_collector_body");
                    if(!sunGlow) sunGlow=MechanicArt("sunlight_collector_sun_glow");
                    if(!sunParticle) sunParticle=MechanicArt("sunlight_sunlight_particle");
                }
            string guideKey="SortStreak.Guide."+(sunColor>=0?"Sunlight":"Frozen");
            if(!IsModernBackendActive && !restore && PlayerPrefs.GetInt(guideKey)==0 &&
                (sunColor>=0 || Array.Exists(pick.board.Ropes,r=>r.Ice!=null && r.Ice.Length>0)))
            {
                mechanicGuide=guideKey;
                guideStart=guideClose=-1;
            }
        }

        bool HasPriorityBonus(int level)
        {
            if(level<13 || (level-13)%10!=0 || CoinRule.Parse(Experiments.Read("coin_bonus_level_rule")).every>0) return false;
            var counts=new Dictionary<int,int>();
            foreach(var group in new[]{activeLevel.board.Ropes,activeLevel.board.Queue})
                foreach(var r in group)
                    if(r!=null && r.Target>=0) counts[r.Target]=counts.TryGetValue(r.Target,out var n)?n+1:1;
            return counts.ContainsValue(1);
        }

        void DrawMechanicGuide(float now)
        {
            if(guideStart<0) guideStart=now;
            float alpha=guideClose<0?Mathf.Clamp01((now-guideStart)/.25f):Mathf.Clamp01(1-(now-guideClose)/.18f);
            if(guideClose>=0 && alpha<=0)
            {
                if(!TestingLevel)
                {
                    PlayerPrefs.SetInt(mechanicGuide,1);
                    PlayerPrefs.Save();
                }
                mechanicGuide=null;
                return;
            }
            var full=new Rect(0,0,canvasWidth,canvasHeight);
            Color old=GUI.color;
            GUI.color=new Color(1,1,1,alpha);
            Fill(full,new Color32(12,19,43,(byte)(180*alpha)),0);
            foreach(var rect in guideHighlights)
                GUI.DrawTexture(rect,sunColor>=0?sunBasket:apkIceCube,ScaleMode.ScaleToFit,true);
            float y=canvasHeight*.62f;
            string desc=sunColor>=0?UiText.Pick("Fill the sun basket to thaw all the frozen baskets.",
                "Lấp đầy giỏ mặt trời để làm tan băng trên tất cả các giỏ.") :
                UiText.Pick("Match fruit of the same color to break the ice.",
                "Ghép hai trái cùng màu để phá lớp băng.");
            bool wrap=label.wordWrap;
            label.wordWrap=true;
            Text(new Rect(30,y,canvasWidth-60,105),desc,19,Color.white,true,TextAnchor.MiddleCenter);
            label.wordWrap=wrap;
            Text(new Rect(0,canvasHeight*.84f,canvasWidth,44),UiText.Pick("Tap to continue","Chạm để tiếp tục"),
                16,new Color32(255,232,141,255),true,TextAnchor.MiddleCenter);
            GUI.color=old;
            if(alpha>=1 && guideClose<0 && ClickButton(full)) guideClose=now;
            GUI.changed=true;
        }

        void DrawPotIce(Rect seat)
        {
            float w=seat.width*1.12f;
            Rect r=new Rect(seat.center.x-w*.5f,seat.yMax-139*w/164,w,162*w/164);
            GUI.DrawTextureWithTexCoords(r,sunIce,new Rect(18f/sunIce.width,1-178f/sunIce.height,164f/sunIce.width,162f/sunIce.height),true);
        }

        void StartThaw(VerifiedBoard.MoveEffects fx,float when,ScreenLayout.PlayfieldMetrics pf)
        {
            if(sunColor<0 || !Array.Exists(fx.Collections,c=>c.Color==sunColor)) return;
            meltingPots.Clear();
            for(int pos=0;pos<verifiedOrder.Count;pos++)
            {
                int i=verifiedOrder[pos];
                if(i<PlayingLevel.board.Ropes.Length && PlayingLevel.board.Ropes[i].FrozenPot)
                    meltingPots.Add(new Vector2(VerifiedColumn(pos,pf).center.x,pf.CanopyBar.y-15));
            }
            meltStart=when;
        }

        void DrawThaw(float now)
        {
            float t=(now-meltStart)/.58f;
            if(t<0 || t>1 || !sunParticle) return;
            Color old=GUI.color;
            GUI.color=new Color(1,1,1,1-t);
            foreach(var p in meltingPots)
                for(int k=0;k<9;k++)
                {
                    var pt=p+new Vector2(Mathf.Cos(k*2.4f),Mathf.Sin(k*2.4f))*(8+42*t)+Vector2.up*(38*t*t);
                    GUI.DrawTexture(new Rect(pt.x-5,pt.y-5,10,10),sunParticle);
                }
            GUI.color=old;
            GUI.changed=true;
        }

        void DrawFillButton(Rect rect,bool animating)
        {
            bool locked=!TestingLevel && CurrentLevelId<UnlockProp(replacedProp);
            bool rescue=verifiedPosition==VerifiedPositionStatus.NoLegalMove || cachedDeadLoop;
            int stock=Economy.Fills;
            if(ToolButton(rect,"fill",UiText.Pick("Fill Pot","Đầy giỏ"),
                !locked && !animating && !verifiedPreview.Won && deliveries.Count==0 && !pendingAction,
                rescue,TestingLevel?-2:locked?-1:stock>0?stock:-5)) UseFill();
        }

        void ApplyFillBoard(VerifiedBoard.FillPlan plan)
        {
            verifiedPreview=plan.result;
            verifiedOrderHistory.Clear();
            verifiedOrder.RemoveAll(i=>verifiedPreview.Get(i)==null);
            for(int ai=0;ai<plan.effects.ArrivalSlots.Length;ai++)
            {
                int arrId=plan.effects.ArrivalSlots[ai];
                if(verifiedPreview.Get(arrId)!=null && !verifiedOrder.Contains(arrId))
                    verifiedOrder.Add(arrId);
            }
        }

        bool UseFill()
        {
            if((!TestingLevel && (!RecordsBoard || CurrentLevelId<UnlockProp(replacedProp))) ||
                verifiedPreview.Won || (replacedProp!="undo" && replacedProp!="hint") ||
                pendingAction || Time.unscaledTime<verifiedFlightEnd || deliveries.Count>0 || overlay!=Overlay.None ||
                verifiedPressed>=0 || returning) return false;
            messageUntil=Time.unscaledTime+2;
            if(!TestingLevel && Economy.Fills==0 && Economy.Balance<RewardEconomy.FillPrice)
            {
                verifiedMessage=UiText.Pick("Fill Pot","Đầy giỏ")+" · "+Coins(RewardEconomy.FillPrice);
                return false;
            }
            var plan=verifiedPreview.ChooseFill(verifiedOrder,SpecialPlaying && ledger.Current.special.bank==1,sunColor>=0);
            if(plan==null)
            {
                verifiedMessage=UiText.Pick("No basket can be filled","Chưa có giỏ phù hợp");
                return false;
            }
            if(!TestingLevel && !StageBooster().ChargeFill()) return false;
            var pf=CurrentPlayfield();
            fillFlights.Clear();
            fillingBoard=verifiedPreview;
            fillingOrder=new List<int>(verifiedOrder);
            fillingSources.Clear();
            foreach(var t in plan.transfers)
            {
                fillingSources.Add(t.source*1024+t.index);
                var from=VerifiedFlower(VerifiedColumn(verifiedOrder.IndexOf(t.source),pf),t.index,pf);
                var to=VerifiedFlower(VerifiedColumn(verifiedOrder.IndexOf(t.destination),pf),t.position,pf);
                fillFlights.Add(new FillFlight{from=from,to=to,color=t.color});
            }
            fillStart=verifiedFlightStart=Time.unscaledTime;
            verifiedFlightDuration=.42f;
            verifiedFlightEnd=fillStart+verifiedFlightDuration;
            verifiedFlightFlowers=null;
            verifiedFlightLandingPending=false;
            verifiedArrival=-1;
            var cmd=new CampaignRound.Action{source=plan.reveal?-3:-2,cut=plan.slot,target=plan.seed};
            accepted.Add(cmd);
            verifiedPreview=plan.result;
            StartThaw(plan.effects,verifiedFlightEnd,pf);
            ScheduleCollections(plan.effects,pf,verifiedFlightEnd);
            ApplyFillBoard(plan);
            roundIq.usedProp = true;
            roundIq.elapsedMs = RoundElapsedMs;
            roundIq.highWater = Mathf.Max(roundIq.highWater, verifiedPreview.Cups);
            verifiedCombo?.SyncProgress(roundIq.steps, verifiedPreview.Cups);
            victoryPending=verifiedPreview.Won;
            bool gift=verifiedEventColor>=0 && Array.Exists(plan.effects.Collections,c=>c.Color==verifiedEventColor);
            if(InCampaign)
            {
                stagedBooster.skill.dirty=true;
                stagedBooster.skill.fills++;
                if(gift && !victoryPending) AwardEventGift(stagedBooster);
            }
            if(victoryPending && !TestingLevel)
            {
                if(SpecialPlaying) WinSpecial(cmd.source,cmd.cut,cmd.target);
                else CommitCampaignWin(gift);
            }
            else TrackSkill(null);
            InvalidateProgressCache();
            ClearVerifiedSelection();
            RefreshVerifiedStateCache();
            verifiedMessage="";
            PlaySfx(collectTone,.85f);
            HapticFeedback.MediumTick();
            return true;
        }

        void DrawFillFlights(float now)
        {
            if(fillFlights.Count==0) return;
            float t=Mathf.Clamp01((now-fillStart)/.42f);
            if(t>=1) {fillFlights.Clear();return;}
            foreach(var f in fillFlights)
            {
                var rect=f.from;
                rect.position=Vector2.Lerp(f.from.position,f.to.position,Mathf.SmoothStep(0,1,t));
                rect.y-=Mathf.Sin(t*Mathf.PI)*42;
                DrawVerifiedFlower(rect,f.color);
            }
        }
    }
}
