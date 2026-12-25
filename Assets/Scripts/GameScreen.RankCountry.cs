using System;
using System.Globalization;
using UnityEngine;

namespace SortStreak
{
    public sealed partial class GameScreen
    {
        [Serializable]
        sealed class NamePool
        {
            public string code="";
            public string[] names=Array.Empty<string>();
            [NonSerialized] public int available;

            public string Take(RankRandom rng)
            {
                int index=rng.Next(0,available);
                string value=names[index];
                names[index]=names[--available];
                return value;
            }
        }

        [Serializable]
        sealed class CountryPools
        {
            public NamePool[] groups=Array.Empty<NamePool>();
        }

        [Serializable]
        sealed class LegacyNames
        {
            public string[] names=Array.Empty<string>(), codes=Array.Empty<string>();
        }

        const string CountrySetting="SortStreak.Rank.Country";
        const string CountryGroup="SortStreak.Rank.CountryDisplay";

        static string NormalizeCountry(string code)
        {
            string result=(code ?? "").Trim().ToUpperInvariant();
            return result=="XC" ? "CG" : result;
        }

        static string PlayerCountry()
        {
            if (PlayerPrefs.GetInt(CountryGroup)!=1) return "";
            string device="";
            try { device=RegionInfo.CurrentRegion.TwoLetterISORegionName; }
            catch (ArgumentException) { }
            device=NormalizeCountry(PlayerPrefs.GetString("SortStreak.Rank.DeviceCountry",device));
            switch (device)
            {
                case "TW": case "XK": case "CP": case "DG": case "EA": case "UN": return "";
            }
            string saved=NormalizeCountry(PlayerPrefs.GetString(CountrySetting,""));
            if (saved.Length==2 && Resources.Load<Texture2D>("Rank/Country/"+saved)) return saved;
            if (device.Length==2 && Resources.Load<Texture2D>("Rank/Country/"+device)) return device;
            foreach (string part in CultureInfo.CurrentCulture.Name.Split('-'))
                if (part.Length==2 && part==part.ToUpperInvariant() && Resources.Load<Texture2D>("Rank/Country/"+part))
                    return part;
            return "US";
        }

        // The selected names are presentation data. Score, identity, votes and avatar stay tied to the bot index.
        static bool SelectCountryRoster(RankSeason data,string player)
        {
            if (string.IsNullOrEmpty(player)) return false;
            var asset=Resources.Load<TextAsset>("Rank/Country/bots_"+data.tier);
            if (!asset) return false;
            var pools=JsonUtility.FromJson<CountryPools>(asset.text).groups;
            var other=new System.Collections.Generic.List<NamePool>();
            NamePool own=null;
            foreach (var group in pools)
            {
                group.available=group.names.Length;
                if (group.code==player) own=group;
                else other.Add(group);
            }
            uint seed=5381;
            foreach (char c in data.id+":"+data.tier+":rank_country_roster") seed=unchecked(seed*33+c);
            var rng=new RankRandom(seed);
            int n=RankRules.BotCount;
            int same=Math.Min(own==null ? 0 : own.available,rng.Next((n+1)/2,n*65/100+1));
            var names=new string[n];
            var codes=new string[n];
            for(int i=0;i<n;i++)
            {
                if (i>=same && other.Count==0) return false;
                int index=i<same ? -1 : rng.Next(0,other.Count);
                var pool=index<0 ? own : other[index];
                if (pool.available>0)
                {
                    names[i]=pool.Take(rng);
                    codes[i]=pool.code;
                }
                else i--;
                if (index>=0 && pool.available==0) other.RemoveAt(index);
            }
            for (int i=n-1;i>0;i--)
            {
                int j=rng.Next(0,i+1);
                string name=names[i]; names[i]=names[j]; names[j]=name;
                string code=codes[i]; codes[i]=codes[j]; codes[j]=code;
            }
            data.country=player;
            data.profileNames=names;
            data.profileCodes=codes;
            return true;
        }

        void RestoreCountryRoster()
        {
            if (season.profileCodes!=null && season.profileCodes.Length==RankRules.BotCount) return;
            string country=PlayerCountry();
            if (country.Length==0 || !season.guided) return;
            var asset=Resources.Load<TextAsset>("Rank/Country/legacy");
            if (!asset) return;
            var legacy=JsonUtility.FromJson<LegacyNames>(asset.text);
            season.country=country;
            season.profileCodes=new string[opponents.Length];
            for (int i=0;i<opponents.Length;i++)
            {
                int at=Array.IndexOf(legacy.names,opponents[i].Name);
                if (at>=0) season.profileCodes[i]=legacy.codes[at];
            }
            StoreSeason();
        }

        string RankName(int bot)
        {
            if (bot<0) return Modern.ModernHomeView.ProfileName;
            return season.profileNames!=null && season.profileNames.Length==RankRules.BotCount ?
                season.profileNames[bot] : opponents[bot].Name;
        }

        void DrawRankAvatar(Rect r,int member)
        {
            if (member<0) DrawPicnicAvatar(r,SelectedAvatar);
            else RankImage(r,RankPortrait(member));
            if (string.IsNullOrEmpty(season.country)) return;
            string country=member<0 ? season.country :
                season.profileCodes!=null && member<season.profileCodes.Length ? season.profileCodes[member] : "";
            if (string.IsNullOrEmpty(country)) return;
            float d=r.width*.42f;
            RankImage(new Rect(r.xMax-d*.86f,r.yMax-d*.9f,d,d),"Country/"+country);
        }
    }
}
