#if SORTSTREAK_QA && UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;
namespace SortStreak
{
    internal static class RankCollectStart
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Prepare()
        {
            const string key="SortStreak.QA.RankCollect.Seeded";
            if(Application.identifier!="com.DefaultCompany.SortStreakColorPuzzle.rankcollectqa" ||
                PlayerPrefs.HasKey(key)) return;
            for(int id=1;id<=20;id++) PlayerPrefs.SetInt(CampaignProgress.ClearKey(id),1);
            PlayerPrefs.SetInt("SortStreak.Rank.Collect",(int)RankSeason.Collect.ColumnCount);
            PlayerPrefs.SetInt("SortStreak.Rank.Match",0);
            PlayerPrefs.SetInt(key,1);
            PlayerPrefs.Save();
        }
    }
}
#endif
