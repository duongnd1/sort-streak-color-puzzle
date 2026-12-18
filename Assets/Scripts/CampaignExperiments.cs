using System;
using System.Collections.Generic;
using UnityEngine;

namespace SortStreak
{
    // Activated values are injected by the host. A read for Home never records an exposure.
    [Serializable]
    internal sealed class CampaignExperiments
    {
        [Serializable] internal sealed class Group
        {
            public string key="",value="";
            public Patch[] candidates=Array.Empty<Patch>();
        }
        [Serializable] internal sealed class Patch
        {
            public int chapterIndex,levelIndex;
            public string levelUserTags="",levelUniqueId="",difficultyType="",difficulty="";
        }

        public Group[] groups=Array.Empty<Group>();
        readonly Dictionary<string,string> values=new Dictionary<string,string>();
        readonly HashSet<string> exposed=new HashSet<string>();
        readonly List<Group> content=new List<Group>();
        internal readonly Dictionary<int,List<Patch>> patches=new Dictionary<int,List<Patch>>();
        internal event Action<string,string> OnExposure;
        internal event Action<string,string> OnTag;
        readonly Dictionary<string,string> tags=new Dictionary<string,string>();
        internal int Revision { get; private set; }
        internal string Tag(string key) => tags.TryGetValue(key,out var value) ? value : "";

        internal static CampaignExperiments Load()
        {
            var file=Resources.Load<TextAsset>("SkillBoards/experiments");
            var result=new CampaignExperiments();
            if(file)
            {
                try {JsonUtility.FromJsonOverwrite(file.text,result);}
                catch(ArgumentException) {result.groups=Array.Empty<Group>();}
            }
            result.Activate(result.groups);
            return result;
        }

        internal void Activate(Group[] next)
        {
            groups=next ?? Array.Empty<Group>();
            values.Clear();
            content.Clear();
            patches.Clear();
            foreach(var g in groups)
            {
                if(g==null || string.IsNullOrWhiteSpace(g.key)) continue;
                values[g.key]=g.value ?? "";
                if(SkillBoardCatalog.ParseKey(g.key,out _,out _)) content.Add(g);
            }
            content.Sort((a,b)=>{
                SkillBoardCatalog.ParseKey(a.key,out int x,out _);
                SkillBoardCatalog.ParseKey(b.key,out int y,out _);
                return x!=y ? x.CompareTo(y) : string.CompareOrdinal(a.key,b.key);
            });
            foreach(var g in content)
            {
                if(!SkillBoardCatalog.NeedsFetch(g.value) || g.candidates==null) continue;
                SkillBoardCatalog.ParseKey(g.key,out int start,out int end);
                var pool=new Dictionary<int,List<Patch>>();
                foreach(var patch in g.candidates)
                {
                    if(patch==null || patch.chapterIndex<start || patch.chapterIndex>end ||
                        patch.levelIndex<1 || patch.levelIndex>25) continue;
                    long actual=25L*(patch.chapterIndex-1)+patch.levelIndex;
                    if(actual>int.MaxValue) continue;
                    int id=(int)actual;
                    if(!pool.TryGetValue(id,out var list)) pool[id]=list=new List<Patch>();
                    list.Add(patch);
                }
                foreach(var pair in pool) patches[pair.Key]=pair.Value;
            }
            Revision++;
        }

        internal string Read(string key,string fallback="")
        {
            string local="SortStreak.AB."+key;
            return PlayerPrefs.GetString(local,values.TryGetValue(key,out var v)?v:fallback);
        }

        internal void Expose(string key)
        {
            string value=Read(key);
            if(value.Length>0 && exposed.Add(key)) OnExposure?.Invoke(key,value);
        }

        internal void EnterChapter(int chapter)
        {
            foreach(var g in content)
                if(SkillBoardCatalog.ParseKey(g.key,out var start,out var end) && start<=chapter && chapter<=end)
                    Expose(g.key);
        }

        void Publish(string key,string value)
        {
            if(string.IsNullOrEmpty(value) || Tag(key)==value) return;
            tags[key]=value;
            OnTag?.Invoke(key,value);
        }

        internal void Publish(PlayerSkill skill)
        {
            Publish("user_level_v1",skill.Tag);
            if(skill.ztime>=0) Publish("ztime_v1",skill.ztime.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
    }
}
