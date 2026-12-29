using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace SortStreak
{
    // Rebuild the engine's private undo stack by re-executing accepted commands.
    // Never dispatch UI, economy or reward events during restore.
    [Serializable]
    internal sealed class CampaignRound
    {
        [Serializable]
        internal struct Action
        {
            public int source,cut,target;
        }
        public int id,rankBase,rankColor,iq;
        public IqRound.Progress iqProgress;
        public string stamp,rankEvent,rankRound,uid;
        public string kind,variant,replacement,propUnlock;
        public int difficulty;
        public bool dead;
        public List<Action> actions=new List<Action>();

        internal static string Stamp(VerifiedBoard.BoardSnapshot board)
        {
            using(var hash=SHA256.Create())
                return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(JsonUtility.ToJson(board).Replace(",\"FrozenPot\":false,\"SunPot\":false",""))));
        }

        internal CampaignRound Copy()
        {
            var result=(CampaignRound)MemberwiseClone();
            result.actions=new List<Action>(actions);
            result.iqProgress=iqProgress?.Copy();
            return result;
        }
    }

    public sealed partial class GameScreen
    {
        CampaignRound resumeRound;
        string boardStamp;
        readonly List<CampaignRound.Action> accepted=new List<CampaignRound.Action>();

        CampaignRound CaptureRound()
        {
            roundIq.elapsedMs = RoundElapsedMs;
            return new CampaignRound
            {
                id=CurrentLevelId,stamp=boardStamp,rankEvent=rankEvent,rankRound=rankRound,uid=activeUid,
                variant=variantUid,replacement=replacedProp,
                kind=PlayingLevel.target.ToLowerInvariant(),difficulty=PlayingLevel.difficulty,
                rankBase=rankBase,rankColor=rankColor,iq=verifiedRoundScoreIq,dead=wasDead,
                iqProgress=roundIq.Copy(),
                actions=new List<CampaignRound.Action>(accepted)
            };
        }

        void ResumeVerifiedBoard()
        {
            accepted.Clear();
            if(!RecordsBoard || resumeRound==null) return;
            var saved=resumeRound;
            resumeRound=null;
            foreach(var step in saved.actions)
            {
                if(step.source==-2 || step.source==-3)
                {
                    var fill=verifiedPreview.BuildFill(step.cut,step.source==-3,step.target);
                    if(fill==null) throw new InvalidOperationException("Invalid saved Fill Pot");
                    ApplyFillBoard(fill);
                    foreach(var c in fill.effects.Collections) quotaColors.Add(c.Color);
                    accepted.Add(step);
                    continue;
                }
                if(step.source<0)
                {
                    if(step.source != -1 || !verifiedPreview.RestoreRecordedRope(step.cut))
                        throw new InvalidOperationException("Invalid saved rope");
                    verifiedOrder.Add(verifiedPreview.Count-1);
                }
                else
                {
                    var move=new Board.SegmentMove(step.source,step.cut,step.target);
                    if(verifiedPreview.ExecuteTracked(move,out var effects)!=VerifiedMoveStatus.Applied)
                        throw new InvalidOperationException("Invalid saved move");
                    verifiedOrderHistory.Push(verifiedOrder.ToArray());
                    verifiedOrder.RemoveAll(i=>verifiedPreview.Get(i)==null || Array.IndexOf(effects.ArrivalSlots,i)>=0);
                    verifiedOrder.AddRange(effects.ArrivalSlots);
                    foreach(var c in effects.Collections) quotaColors.Add(c.Color);
                }
                accepted.Add(step);
            }
            if (saved.iqProgress != null && saved.iqProgress.goal == roundIq.goal && roundIq.goal > 0)
                roundIq = saved.iqProgress.Copy();
            else
            {
                // Legacy saves used a different scale. Rebuild from actual progress.
                roundIq.steps = verifiedPreview.Moves;
                roundIq.usedProp = saved.actions.Exists(a => a.source < 0);
            }
            roundIq.highWater = Mathf.Max(roundIq.highWater, verifiedPreview.Cups);
            verifiedStartedAt = Time.unscaledTime - roundIq.elapsedMs / 1000f;
            verifiedComboStreak = roundIq.streak;
            verifiedCombo.Restore(roundIq.steps, verifiedPreview.Cups, roundIq.streak, roundIq.lastCupStep, roundIq.lastCupMs);
            wasDead=saved.dead;
            ResetMotion(false);
        }

        RewardEconomy StageBooster()
        {
            if(!RecordsBoard) return Economy;
            var next=ledger.Begin();
            return new RewardEconomy(next.Read, next.Put, () => stagedBooster = next);
        }
    }
}
