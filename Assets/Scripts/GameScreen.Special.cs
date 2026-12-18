using UnityEngine;
using Phase=SortStreak.SpecialChallenge.Phase;

namespace SortStreak
{
    public sealed partial class GameScreen
    {
        bool specialMode;
        string specialAd;
        bool SpecialPlaying => specialMode && mainExpansionIndex>=0 && verifiedPreview!=null;
        bool PaidBoard => InCampaign || SpecialPlaying;
        bool RecordsBoard => TracksSkill || (SpecialPlaying && !saveFault && !verifiedPreview.Won);
        int BoosterId => SpecialPlaying ? int.MaxValue : CurrentLevelId;
        static string SpecialTitle => UiText.Pick("Special Challenge","Thử thách đặc biệt");

        bool HasSpecial(int id) => AllowRewards && ledger!=null && !saveFault &&
            ledger.Current.special.Available(id,ledger.Current.round.id==id);

        void PlayNext(int index)
        {
            if(mainExpansionSource==0 && AllowRewards && ledger!=null && !saveFault && index==NextUnifiedLevelIndex())
            {
                var state=ledger.Current.special;
                if(state.offer>0 && state.phase==Phase.Idle)
                {
                    var tx=ledger.Begin();
                    if(state.nextSlot==1 && HasSpecial(index+1)) Experiments.Expose("special_level2.0");
                    tx.special.Resolve(index+1,tx.round.id==index+1,Experiments.Read("special_level2.0")=="yes");
                    Persist(tx);
                    if(saveFault) return;
                }
                if(ledger.Current.special.phase!=Phase.Idle) { LoadSpecial(false); return; }
            }
            LoadMainExpansion(index);
        }

        void LoadSpecial(bool restart)
        {
            var s=ledger.Current.special;
            var item=SkillBoardCatalog.SpecialBank(s.bank)[s.number-1];
            ResetVerifiedNavigation();
            specialMode=true;
            mainExpansionIndex=NextUnifiedLevelIndex();
            var tx=ledger.Begin();
            PrepareProps(tx,!restart && s.round.id>0 ? s.round : null);
            if(tx.writes.Count>0) Persist(tx);
            activeLevel=new VerifiedLevel{id=CurrentLevelId,target="Normal",board=item.board,guide=item.guide};
            activeUid=item.uid;
            coinRound=default;
            boardStamp=CampaignRound.Stamp(item.board);
            skillStart=-1;
            wasDead=false;
            verifiedPreview=VerifiedBoard.FromSnapshot(item.board);
            resumeRound=(!restart || s.phase!=Phase.Playing) && s.round.stamp==boardStamp ? s.round : null;
            ResetVerifiedView();
            if(s.phase==Phase.Playing && (restart || s.round.id==0)) TrackSkill(null);
        }

        void WinSpecial(int from,int cut,int to)
        {
            var tx=stagedBooster ?? ledger.Begin();
            stagedBooster=null;
            var s=tx.special;
            if(s.phase!=Phase.Playing) return;
            if(from>=0) accepted.Add(new CampaignRound.Action{source=from,cut=cut,target=to});
            s.round=CaptureRound();
            Experiments.Expose("special_reward");
            s.prize=SpecialChallenge.Roll(Random.Range(0,100),Experiments.Read("special_reward")=="new");
            s.prize.Replace(replacedProp);
            s.phase=Phase.WinPending;
            int streak=tx.Read(WinStreakKey)+1;
            tx.Put(WinStreakKey,streak);
            tx.Put(RecordKey,Mathf.Max(streak,tx.Read(RecordKey)));
            Persist(tx);
        }

        void FinalizeSpecial()
        {
            if(saveFault || ledger.Current.special.phase!=Phase.WinPending) return;
            var tx=ledger.Begin();
            tx.special.phase=Phase.RewardPending;
            Persist(tx);
        }

        void ClaimSpecial(string id,int multiplier)
        {
            if(saveFault || !SpecialPlaying) return;
            var tx=ledger.Begin();
            if(!tx.special.Claim(id,multiplier,tx,Economy.Hints)) return;
            tx.Put(RewardEconomy.RibbonKey(BoosterId),0);
            Persist(tx);
            if(!saveFault) LoadMainExpansion(NextUnifiedLevelIndex());
        }

        void FinishSpecialAd(string id,bool earned)
        {
            if(specialAd!=id || id==null) return;
            specialAd=null;
            if(earned) ClaimSpecial(id,2);
        }

        void DrawSpecialPrize()
        {
            FinalizeSpecial();
            if(saveFault) return;
            var s=ledger.Current.special;
            if(s.phase==Phase.Idle) { LoadMainExpansion(NextUnifiedLevelIndex()); return; }
            var p=s.prize;
            var gifts=new System.Collections.Generic.List<string>();
            if(p.coins>0) gifts.Add(Coins(p.coins));
            if(p.undo>0) gifts.Add(UiText.Undo+" ×"+p.undo);
            if(p.hint>0) gifts.Add(UiText.Hint+" ×"+p.hint);
            if(p.rope>0) gifts.Add(UiText.AddVine+" ×"+p.rope);
            if(p.fill>0) gifts.Add(UiText.Pick("Fill Pot","Đầy giỏ")+" ×"+p.fill);
            Fill(new Rect(0,0,canvasWidth,canvasHeight),new Color32(18,28,42,178),0);
            float w=Mathf.Min(352,canvasWidth-28);
            var r=new Rect((canvasWidth-w)/2,(canvasHeight-276)/2,w,276);
            Surface(r,new Color32(236,162,62,255),new Color32(255,246,218,255),22);
            if(fsVictoryStars) GUI.DrawTexture(new Rect(r.center.x-84,r.y-51,168,66),fsVictoryStars,ScaleMode.ScaleToFit);
            Text(new Rect(r.x,r.y+22,w,36),SpecialTitle,21,BarkInk,true,TextAnchor.MiddleCenter);
            Text(new Rect(r.x+10,r.y+65,w-20,70),string.Join("\n",gifts),16,Leaf,true,TextAnchor.MiddleCenter);
            if(specialAd!=null) return;
            bool video=RewardedVideoReady;
            if(RewardButton(new Rect(r.x+25,r.y+(video?207:166),w-50,48),UiText.Pick("Claim","Nhận thưởng"),video))
            { ClaimSpecial(s.instance,1); return; }
            if(!video || !RewardButton(new Rect(r.x+25,r.y+148,w-50,50),UiText.Pick("Watch video ×2","Xem video ×2"))) return;
            string id=specialAd=s.instance;
#if UNITY_EDITOR
            overlay=Overlay.TestRewardedVideo;
#else
            try { rewardedVideo.Show(earned=>{if(this!=null) FinishSpecialAd(id,earned);}); }
            catch(System.Exception ex) {Debug.LogException(ex);FinishSpecialAd(id,false);}
#endif
        }
    }
}
