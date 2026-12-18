using System;
using System.Globalization;

namespace SortStreak
{
    [Serializable]
    internal sealed class SpecialChallenge
    {
        public int offer,completed,nextSlot,controlTurns,newTurns,bank,number;
        public bool seeded;
        public string instance;
        public enum Phase { Idle,Playing,WinPending,RewardPending }
        public Phase phase;
        public CampaignRound round=new CampaignRound();
        [Serializable] public struct Prize
        {
            public int coins,undo,hint,rope,fill;
            internal void Replace(string key)
            {
                if(key=="undo" && undo>0) {undo=0;fill=1;}
                if(key=="hint" && hint>0) {hint=0;fill=1;}
            }
        }
        public Prize prize;

        internal SpecialChallenge Copy()
        {
            var result=(SpecialChallenge)MemberwiseClone();
            result.round=round.Copy();
            return result;
        }

        internal static bool Anchor(int level,string timing,bool ios)
        {
            var parts=(timing??"").Trim().Split('_');
            bool Positive(string s,out long n) => long.TryParse(s,NumberStyles.None,CultureInfo.InvariantCulture,out n) && n>0;
            if(parts.Length!=2 || !Positive(parts[0],out long first) || !Positive(parts[1],out long interval))
            {
                first=17;
                interval=ios?10:5;
            }
            return level>=first && (level-first)%interval==0;
        }

        internal bool Available(int current,bool hasResume) => phase!=Phase.Idle ||
            (offer>0 && offer+1==current && !hasResume);

        internal void Resolve(int current,bool hasResume,bool alternate)
        {
            if(phase!=Phase.Idle) return;
            bool enabled=Available(current,hasResume);
            int anchor=offer;
            offer=0;
            if(!enabled) return;
            instance="special:"+anchor+":"+(completed+1);
            phase=Phase.Playing;
            bank=alternate ? nextSlot : 0;
            nextSlot=1-nextSlot;
            number=completed%200+1;
            if(!alternate) return;
            if(!seeded) {controlTurns=completed%200;newTurns=0;seeded=true;}
            number=bank==1 ? newTurns++%158+1 : controlTurns++%200+1;
        }

        internal static Prize Roll(int value,bool reduced)
        {
            if(value<0 || value>=100) throw new ArgumentOutOfRangeException(nameof(value));
            if(reduced) return value<50 ? new Prize{coins=300,hint=1} :
                value<55 ? new Prize{rope=1} : new Prize{coins=600,undo=1};
            return value<40 ? new Prize{coins=300,undo=1,hint=1} :
                value<60 ? new Prize{rope=1} : new Prize{undo=2,hint=1};
        }

        internal bool Claim(string id,int multiplier,CampaignLedger.Snapshot tx,int hints)
        {
            if(phase!=Phase.RewardPending || instance!=id || (multiplier!=1 && multiplier!=2)) return false;
            checked
            {
                tx.Put(RewardEconomy.Wallet,tx.Read(RewardEconomy.Wallet)+prize.coins*multiplier);
                tx.Put(RewardEconomy.HintStock,hints+prize.hint*multiplier);
                tx.Put(RewardEconomy.UndoStock,tx.Read(RewardEconomy.UndoStock)+prize.undo*multiplier);
                tx.Put(RewardEconomy.Tickets,tx.Read(RewardEconomy.Tickets)+prize.rope*multiplier);
                tx.Put(RewardEconomy.FillStock,tx.Read(RewardEconomy.FillStock)+prize.fill*multiplier);
                completed++;
            }
            phase=Phase.Idle;
            instance="";
            prize=default;
            round=new CampaignRound();
            return true;
        }
    }
}
