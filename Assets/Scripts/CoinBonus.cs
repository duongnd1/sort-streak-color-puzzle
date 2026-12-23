using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace SortStreak
{
    [Serializable]
    internal struct CoinRule
    {
        public string mode;
        public long every,maxPerDay;
        internal static readonly CoinRule All=new CoinRule{mode="all",every=3,maxPerDay=4};
        internal static readonly CoinRule Hard=new CoinRule{mode="hard",every=2,maxPerDay=3};

        internal bool Candidate(int index,int rewarded)
        {
            return (mode=="all" || mode=="hard") && index>0 && rewarded<maxPerDay &&
                (index-1)%(every+1)==0;
        }

        static readonly Regex Field=new Regex(
            "\\G\\s*\"(mode|every|max_per_day)\"\\s*:\\s*(\"(?:all|hard)\"|(?:0|[1-9][0-9]*)(?:\\.[0-9]+)?(?:[Ee][+-]?[0-9]+)?)\\s*([,}])");
        internal static CoinRule Parse(string raw)
        {
            var result=new CoinRule();
            if(string.IsNullOrWhiteSpace(raw)) return result;
            string text=raw.Trim();
            if(text[0]!='{') return result;
            int pos=1;
            for(int i=0;i<3;i++)
            {
                var match=Field.Match(text,pos);
                if(!match.Success || match.Groups[3].Value!=(i==2 ? "}" : ",")) return default(CoinRule);
                pos+=match.Length;
                string name=match.Groups[1].Value,value=match.Groups[2].Value;
                if(name=="mode")
                {
                    if(value[0]!='"') return default(CoinRule);
                    result.mode=value.Trim('"');
                }
                else
                {
                    if(!double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out double n) ||
                        n<1 || n>9007199254740990d || n!=Math.Floor(n)) return default(CoinRule);
                    if(name=="every") result.every=(long)n;
                    else result.maxPerDay=(long)n;
                }
            }
            return pos==text.Length && result.mode!=null && result.every>0 && result.maxPerDay>0 ?
                result : default(CoinRule);
        }
    }

    [Serializable]
    internal struct CoinAssignment
    {
        public string date;
        public int level,allIndex,hardIndex;
        public bool doubleCoins,expose,allCandidate,hardCandidate;
        public CoinRule rule;
    }

    [Serializable]
    internal struct CoinBonus
    {
        public string date;
        public int allCount,hardCount,rewarded,controlAll,controlHard,lastClaimed;
        public CoinAssignment last;
        internal void Day(string today)
        {
            if(date==today) return;
            date=today;
            allCount=hardCount=rewarded=controlAll=controlHard=0;
        }

        internal CoinAssignment Preview(string today,int level,string difficulty,CoinRule rule,bool control=false)
        {
            if(last.level==level) return last;
            var state=this;
            state.Day(today);
            bool eligible=level>=13;
            bool hard=string.Equals(difficulty?.Trim(),"hard",StringComparison.OrdinalIgnoreCase);
            int all=state.allCount+(eligible?1:0),specific=state.hardCount+(eligible && hard?1:0);
            bool a=eligible && CoinRule.All.Candidate(all,state.controlAll);
            bool h=eligible && hard && CoinRule.Hard.Candidate(specific,state.controlHard);
            bool twice=eligible && (rule.mode=="all" || hard) &&
                rule.Candidate(rule.mode=="all"?all:specific,state.rewarded);
            return new CoinAssignment{date=today,level=level,allIndex=all,hardIndex=specific,
                rule=rule,doubleCoins=twice,expose=twice || (control && (a || h)),allCandidate=a,hardCandidate=h};
        }

        internal void Enter(CoinAssignment a)
        {
            if(last.level==a.level) return;
            Day(a.date);
            last=a;
            allCount=a.allIndex;
            hardCount=a.hardIndex;
        }

        internal void Complete(int level,bool paid)
        {
            if(last.level!=level || level<=lastClaimed) return;
            lastClaimed=level;
            if(last.date!=date) return;
            if(paid && last.doubleCoins) rewarded++;
            if(last.allCandidate) controlAll++;
            if(last.hardCandidate) controlHard++;
        }
    }
}
