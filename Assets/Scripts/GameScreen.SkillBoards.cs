using System;
using UnityEngine;

namespace SortStreak
{
    public sealed partial class GameScreen
    {
        SkillBoardCatalog skillCatalog;
        CampaignExperiments experiments;
        CampaignExperiments Experiments => experiments ?? (experiments=CampaignExperiments.Load());
        SkillBoardCatalog SkillCatalog => skillCatalog ?? (skillCatalog=new SkillBoardCatalog(Experiments));
        VerifiedLevel activeLevel;
        string activeUid;
        VerifiedLevel PlayingLevel => activeLevel ?? mainExpansion.levels[mainExpansionIndex];
        const string DailyEaseKey="SortStreak.AB.daily_first_round_downgrade";

        static int HardDelta(string group,int level,int wins,int lastProp)
        {
            if(level<=5) return 0;
            switch(group.Trim().ToLowerInvariant())
            {
                case "new3": return wins>=10 ? 2 : 0;
                case "new1": case "new2":
                    if(lastProp>=level-5 && lastProp<level) return 0;
                    return group.Trim().ToLowerInvariant()=="new1" ? 1 : 2;
                default: return 0;
            }
        }

        VerifiedLevel ChooseSkillBoard(VerifiedLevel original,PlayerSkill skill,bool restart,bool restore)
        {
            int id=original.id;
            var stored=ledger.Current.round;
            string oldUid=activeUid;
            activeUid=null;
            var choice=SkillCatalog.Resolve(id,skill.level);
            Experiments.EnterChapter(1+(id-1)/25);
            if(restore)
            {
                choice=SkillCatalog.Find(id,stored.uid);
                if(choice!=null && !string.IsNullOrEmpty(stored.kind))
                    choice=new SkillBoardCatalog.Entry{level=id,uid=choice.uid,kind=stored.kind,difficulty=stored.difficulty};
            }
            else if(restart)
            {
                choice=SkillCatalog.Find(id,oldUid);
                if(skill.restarts>=4) choice=SkillCatalog.Downgrade(id,skill.level) ?? choice;
            }
            else
            {
                var today=DateTime.Today.ToString("yyyyMMdd",System.Globalization.CultureInfo.InvariantCulture);
                if(skill.dailyDate!=today) {skill.dailyDate=today;skill.dailyRounds=0;}
                skill.dailyRounds++;
                skill.dailyDowngrade=0;
                if(skill.dailyRounds==1) Experiments.Expose("daily_first_round_downgrade");
                int.TryParse(Experiments.Read("daily_first_round_downgrade"),out int configured);
                int rounds=PlayerPrefs.GetInt(DailyEaseKey,configured);
                var lower=rounds<=3 && skill.dailyRounds<=rounds && skill.level>1 ?
                    SkillCatalog.Downgrade(id,skill.level) : null;
                if(lower!=null)
                {
                    choice=lower;
                    skill.dailyDowngrade=id;
                }
                else if(choice!=null && (choice.kind=="hard" || choice.kind=="super_hard"))
                {
                    int wins=PlayerPrefs.GetInt(WinStreakKey);
                    if(id>5 && skill.level>0 && (wins>=10 || skill.lastProp<id-5)) Experiments.Expose("hard_up");
                    int delta=HardDelta(Experiments.Read("hard_up","no"),id,wins,skill.lastProp);
                    choice=SkillCatalog.Upgrade(id,skill.level,delta) ?? choice;
                }
            }
            selectedTags=choice?.tags;
            var result=SkillCatalog.Materialize(choice,original);
            if(result==null)
            {
                skill.dailyDowngrade=0;
                return original;
            }
            activeUid=choice.uid;
            return result;
        }

        string HomeDifficulty(VerifiedLevel original)
        {
            if(original==null) return "";
            if(!AllowRewards || ledger==null || original.id>125 || original.id!=Progress.NextIndex+1) return original.target;
            var row=SkillCatalog.Resolve(original.id,ledger.Current.skill.level);
            if(ledger.Current.round.id==original.id && !string.IsNullOrEmpty(ledger.Current.round.kind))
                return ledger.Current.round.kind=="hard" ? "Hard" : "Normal";
            return row==null ? original.target : row.kind=="hard" ? "Hard" : "Normal";
        }
    }
}
