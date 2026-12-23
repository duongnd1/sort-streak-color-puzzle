#if UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;
namespace SortStreak
{
    public sealed partial class GameScreen
    {
        static void CheckCampaignStorage()
        {
            if(Application.productName!="RankProbe" || Application.companyName!="SortStreakQA")
                throw new Exception("Isolated QA only");
            var stats=new PlayerSkill();
            int[] levels={0,0,0,0,2,2,3,3,2};
            for(int i=1;i<=9;i++)
            {
                stats.Enter(i);
                stats.dirty=i>=8;
                stats.Win(i,24);
                AssertRank(stats.level==levels[i-1],"skill "+i);
            }
            AssertRank(stats.reached3 && !stats.reached4 && stats.recentDirty.Length==0,"skill history");
            stats.Enter(10);stats.dailyDowngrade=10;stats.Win(10,24);
            AssertRank(stats.cleanStreak==0 && stats.dailyDowngrade==0,"daily clean");
            stats.Enter(11);stats.dailyDowngrade=11;stats.dirty=true;stats.Win(11,24);
            AssertRank(stats.recentDirty.Length==1 && stats.recentDirty[0],"daily dirty");
            stats.level=4;stats.recentDirty=new bool[0];stats.Normalize();
            for(int i=12;i<=14;i++)
            {
                stats.Enter(i);stats.dirty=true;stats.Win(i,1);
                AssertRank(stats.level==(i==14?3:4),"fixed denominator");
            }
            AssertRank(stats.reached4 && stats.reached3,"high water marks");
            for(int i=15;i<=34;i++) {stats.Enter(i);stats.Win(i,20);}
            AssertRank(stats.level==5 && stats.cleanStreak==5 && stats.recentDirty.Length==5,"skill capped");
            AssertRank(PlayerSkill.Bucket(120000,1,2,1,1,12)==5 && PlayerSkill.Bucket(120000,1,2,1,1,95)==2 &&
                PlayerSkill.Bucket(4001,0,0,0,0,1)==5 && PlayerSkill.Bucket(4000,0,0,0,0,1)==4 &&
                PlayerSkill.Bucket(10,1,1,1,1,0)==0 && PlayerSkill.Bucket(-100,0,0,0,0,1)==0,"Ztime");
            Debug.Log("SKILL_PASS timeline=34 migration caps daily dirty Ztime");

            string path=Path.Combine(Application.temporaryCachePath,"qa-"+Guid.NewGuid().ToString("N")+".sav");
            var key=new byte[64];
            string prior=PlayerPrefs.GetString("SortStreak.Save.Applied.1","");
            string priorSeason=PlayerPrefs.GetString(SeasonKey,"");
            try
            {
                var store=new CampaignLedger(path,key);
                var first=store.Begin();
                first.Put("qa.balance",60);
                first.skill=stats.Copy();
                store.Commit(first);
                foreach(var stage in new[]{"before-replace","after-replace","write:qa.balance","write:qa.level","before-marker"})
                {
                    var next=store.Begin();
                    int old=next.Read("qa.balance");
                    next.Put("qa.balance",old+10);
                    next.Put("qa.level",old);
                    next.seasonJson="season-"+old;
                    next.skill.Enter(old);
                    next.skill.dirty=true;
                    bool interrupted=false;
                    store.checkpoint=point=>{if(point==stage) throw new IOException("injected");};
                    try {store.Commit(next);} catch(IOException) {interrupted=true;}
                    AssertRank(interrupted,"fault reached "+stage);
                    store=new CampaignLedger(path,key);
                    int expected=stage=="before-replace"?old:old+10;
                    AssertRank(PlayerPrefs.GetInt("qa.balance")==expected,"recovery "+stage);
                    if(expected==old) AssertRank(!store.Current.skill.dirty,"failed commit rolled back");
                    else AssertRank(store.Current.skill.dirty && store.Current.skill.reached4 &&
                        PlayerPrefs.GetInt("qa.level")==old && PlayerPrefs.GetString(SeasonKey)=="season-"+old,"all fields "+stage);
                    PlayerPrefs.SetInt("qa.balance",expected+1);
                    store=new CampaignLedger(path,key);
                    AssertRank(PlayerPrefs.GetInt("qa.balance")==expected+1,"replay overwrote later earnings");
                }
                var retry=store.Begin();
                retry.Put("qa.balance",501);
                store.checkpoint=point=>{if(point=="before-replace") throw new IOException("retry");};
                try {store.Commit(retry);} catch(IOException) {}
                store.checkpoint=null;
                store.Flush();
                AssertRank(PlayerPrefs.GetInt("qa.balance")==501 && store.Pending==null,"retry");
                byte[] data=File.ReadAllBytes(path);
                data[17]^=1;
                File.WriteAllBytes(path,data);
                bool rejected=false;
                try {new CampaignLedger(path,key);} catch(InvalidDataException) {rejected=true;}
                AssertRank(rejected,"tamper rejected");
                Debug.Log("SAVE_PASS crash=5 retry replay tamper");
            }
            finally
            {
                PlayerPrefs.SetString("SortStreak.Save.Applied.1",prior);
                PlayerPrefs.SetString(SeasonKey,priorSeason);
                PlayerPrefs.DeleteKey("qa.balance");
                PlayerPrefs.DeleteKey("qa.level");
                PlayerPrefs.Save();
                File.Delete(path);
                File.Delete(path+".tmp");
            }
        }
    }
}
#endif
