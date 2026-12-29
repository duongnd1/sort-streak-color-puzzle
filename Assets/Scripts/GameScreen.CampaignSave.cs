using System;
using UnityEngine;

namespace SortStreak
{
    public sealed partial class GameScreen
    {
        CampaignLedger ledger;
        CampaignLedger.Snapshot stagedBooster;
        bool saveFault,wasDead;
        double skillStart=-1;
        const string GiftKey="SortStreak.EventGifts";

        void ResumeCampaignStorage()
        {
            try
            {
                if(ledger==null) ledger=CampaignLedger.Open();
                else ledger.Flush();
                Experiments.Publish(ledger.Current.skill);
                InvalidateProgressCache();
                saveFault=false;
            }
            catch(Exception e) { SaveFailed(e); }
        }

        void SaveFailed(Exception e)
        {
            saveFault=true;
            Debug.LogError("Campaign storage: "+e.Message);
        }

        void Persist(CampaignLedger.Snapshot snapshot)
        {
            try { ledger.Commit(snapshot); Experiments.Publish(snapshot.skill); }
            catch(Exception e) { SaveFailed(e); }
        }

        bool TracksSkill => ledger!=null && !saveFault && AllowRewards && InCampaign &&
            CurrentLevelId==NextUnifiedLevelIndex()+1 && !verifiedPreview.Won;

        void EnterSkillRound()
        {
            wasDead=false;
            skillStart=TracksSkill ? Time.unscaledTimeAsDouble : -1;
            resumeRound=null;
            if(!TracksSkill) return;
            var saved=ledger.Current.round;
            var data=PlayingLevel.board;
            boardStamp=CampaignRound.Stamp(data);
            if(saved.id==CurrentLevelId && saved.stamp==boardStamp) resumeRound=saved;
        }

        void AccountTime(PlayerSkill skill)
        {
            double now=Time.unscaledTimeAsDouble;
            if(skillStart>=0) skill.elapsedMs+=Math.Max(0L,(long)Math.Round(1000*(now-skillStart)));
            skillStart=now;
        }

        void TrackSkill(Action<PlayerSkill> record)
        {
            if(SpecialPlaying && !saveFault && !verifiedPreview.Won)
            {
                var tx=stagedBooster ?? ledger.Begin();
                stagedBooster=null;
                tx.special.round=CaptureRound();
                Persist(tx);
                return;
            }
            if(!TracksSkill) return;
            var next=stagedBooster ?? ledger.Begin();
            stagedBooster=null;
            next.skill.Enter(CurrentLevelId);
            AccountTime(next.skill);
            record?.Invoke(next.skill);
            next.round=CaptureRound();
            Persist(next);
        }

        void OnApplicationPause(bool paused)
        {
            if(paused)
            {
                if(skillStart>=0) TrackSkill(null);
                skillStart=-1;
            }
            else if(TracksSkill) skillStart=Time.unscaledTimeAsDouble;
        }

        static void AwardEventGift(CampaignLedger.Snapshot next)
        {
            int count=next.Read(GiftKey)+1;
            int bonus=count>=12 ? 120 : count==6 ? 60 : count==3 ? 30 : 0;
            next.Put(GiftKey,count>=12 ? 0 : count);
            if(bonus>0) next.Put(RewardKey,next.Read(RewardKey)+bonus);
        }

        void CommitCampaignWin(bool gift)
        {
            var next=stagedBooster ?? ledger.Begin();
            stagedBooster=null;
            int id=CurrentLevelId;
            int cleared=Progress.Cleared;
            int wins=next.Read(WinStreakKey)+1;
            next.Put(WinStreakKey,wins);
            next.Put(RecordKey,Mathf.Max(wins,next.Read(RecordKey)));
            CommitRankWin(false);
            if(rankAward>0) next.seasonJson=JsonUtility.ToJson(season);
            var staged=new RewardEconomy(next.Read,next.Put,()=>{});
            bool doubled=next.bonus.last.level==id && next.bonus.last.doubleCoins;
            finishCoins=staged.Finish(id,cleared,out chapterCompleted,out worldPrizePending,
                verifiedPreview.Cups,doubled, deferSceneGift: IsModernBackendActive && id <= CampaignGenerator.LastAuthored);
            verifiedLastWinWasFirstClear=finishCoins>0;
            if(verifiedLastWinWasFirstClear)
            {
                if (roundIq.goal > 0)
                {
                    int since = next.Read(IqRound.GuaranteeCounter);
                    bool grant = !roundIq.usedProp && roundIq.Score < IqRound.Genius &&
                        (DisplayDifficulty > 0 || since >= 4) &&
                        Polish.GodotFinishRatings.TimePercentile(iqItemCount, RoundSeconds, roundIq.goal) >= 60f;
                    if (grant) guaranteedIq = UnityEngine.Random.Range(IqRound.Genius, 161);
                    next.Put(IqRound.GuaranteeCounter, grant ? 0 : Mathf.Min(4, since + 1));
                }
                // Seed the presentation cursor before the first win, including a direct Level 1 launch.
                if (IsModernBackendActive && !PlayerPrefs.HasKey(StoryProgress.ShownPiecesKey))
                    next.Put(StoryProgress.ShownPiecesKey, cleared);
                newPiece=id>200?-1:cleared;
                if(id==NextUnifiedLevelIndex()+1)
                {
                    if(id>200) next.Put(CampaignGenerator.Frontier,id);
                    next.bonus.Day(CoinDay);
                    next.bonus.Complete(id,true);
                    next.round=new CampaignRound();
                    Experiments.Expose("special_timing");
                    next.special.offer=SpecialChallenge.Anchor(id,Experiments.Read("special_timing"),
                        Application.platform==RuntimePlatform.IPhonePlayer) ? id : 0;
                    var skill=next.skill;
                    skill.Enter(id);
                    AccountTime(skill);
                    var boardData=PlayingLevel.board;
                    int flowers=0;
                    foreach(var group in new[]{boardData.Ropes,boardData.Queue})
                        if(group!=null) foreach(var rope in group)
                            if(rope?.Flowers!=null) flowers+=rope.Flowers.Length;
                    skill.Win(id,flowers);
                }
            }
            skillStart=-1;
            if(gift) AwardEventGift(next);
            Persist(next);
            SortStreak.Shop.ShopManager.Instance.RecordLevelWinForPiggy();
        }
    }
}
