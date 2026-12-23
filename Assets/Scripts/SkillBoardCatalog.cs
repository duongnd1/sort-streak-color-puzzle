using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace SortStreak
{
    internal sealed class SkillBoardCatalog
    {
        [Serializable] internal sealed class Entry
        {
            public int level,difficulty;
            public string tags="",uid="",kind="";
        }
        [Serializable] sealed class Catalog { public Entry[] entries=Array.Empty<Entry>(); }
        [Serializable] internal sealed class Item
        {
            public string uid="";
            public int level;
            public string source="",tags="";
            public VerifiedBoard.BoardSnapshot board=null;
            public GameScreen.PilotGuideStep[] guide=null;
        }
        [Serializable] sealed class Chapter { public Item[] items=Array.Empty<Item>(); }
        Item[] mechanics;
        internal Item[] Mechanics => mechanics ?? (mechanics=JsonUtility.FromJson<Chapter>(
            Resources.Load<TextAsset>("SkillBoards/mechanics").text).items);

        internal static Item[] SpecialBank(int bank)
        {
            if(bank!=0 && bank!=1) throw new ArgumentOutOfRangeException(nameof(bank));
            var file=Resources.Load<TextAsset>("SkillBoards/special_v"+(bank+1));
            var items=file ? JsonUtility.FromJson<Chapter>(file.text)?.items : null;
            if(items==null || items.Length!=(bank==0?200:158))
                throw new InvalidOperationException("Invalid Special Challenge bank");
            return items;
        }

        readonly Dictionary<int,List<Entry>> rows=new Dictionary<int,List<Entry>>();
        readonly Dictionary<string,Item> current=new Dictionary<string,Item>();
        int chapter;
        readonly CampaignExperiments experiments;
        internal SkillBoardCatalog(CampaignExperiments experiments=null)
        {
            this.experiments=experiments;
            var file=Resources.Load<TextAsset>("SkillBoards/catalog");
            if(!file) return;
            foreach(var e in JsonUtility.FromJson<Catalog>(file.text).entries)
            {
                if(!rows.TryGetValue(e.level,out var values)) rows.Add(e.level,values=new List<Entry>());
                values.Add(e);
            }
        }

        internal VerifiedBoard.BoardSnapshot BoardFor(Entry e)
        {
            if(e==null) return null;
            int ch=(e.level-1)/25+1;
            if(ch!=chapter)
            {
                var file=Resources.Load<TextAsset>("SkillBoards/chapter_"+ch);
                if(!file) return null;
                var data=JsonUtility.FromJson<Chapter>(file.text);
                current.Clear();
                foreach(var item in data.items) current.Add(item.uid,item);
                chapter=ch;
            }
            return current.TryGetValue(e.uid,out var found) ? found.board : null;
        }

        internal Entry Find(int level,string uid)
        {
            if(!rows.TryGetValue(level,out var items)) return null;
            return items.Find(x=>x.uid==uid);
        }

        internal GameScreen.VerifiedLevel Materialize(Entry e,GameScreen.VerifiedLevel original)
        {
            var board=BoardFor(e);
            if(board==null) return null;
            var guide=current[e.uid].guide;
            if(guide==null || guide.Length==0) return null;
            return new GameScreen.VerifiedLevel {
                id=original.id,chapter=original.chapter,numberInChapter=original.numberInChapter,
                board=board,guide=guide,difficulty=e.difficulty,addRopeCapacity=original.addRopeCapacity,
                target=e.kind=="hard" ? "Hard" : "Normal"
            };
        }

        internal static bool ParseKey(string key,out int first,out int last)
        {
            const string prefix="content_sg||level||";
            first=last=0;
            if(key==null || !key.StartsWith(prefix,StringComparison.Ordinal)) return false;
            var parts=key.Substring(prefix.Length).Split('_');
            if(parts.Length!=2 ||
                !int.TryParse(parts[0],NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out int a) ||
                !int.TryParse(parts[1],NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out int b) ||
                a<1 || b<a) return false;
            first=a;last=b;return true;
        }

        internal static bool NeedsFetch(string group) =>
            !string.IsNullOrWhiteSpace(group) && !string.Equals(group.Trim(),"default",StringComparison.OrdinalIgnoreCase);

        internal static Entry Pick(List<Entry> candidates,int skill,bool explicitOnly=false)
        {
            if(candidates==null) return null;
            Entry fallback=null;
            foreach(var e in candidates)
            {
                if(string.IsNullOrEmpty(e.tags) || e.tags=="default")
                {
                    if(!explicitOnly && fallback==null) fallback=e;
                    continue;
                }
                const string prefix="user_level_v1:";
                if(skill<1 || skill>5 || !e.tags.StartsWith(prefix,StringComparison.Ordinal)) continue;
                if(Array.IndexOf(e.tags.Substring(prefix.Length).Split(','),"lv"+skill)>=0) return e;
            }
            return fallback;
        }

        internal Entry Resolve(int id,int skill,bool explicitOnly=false)
        {
            if(!rows.TryGetValue(id,out var items)) return null;
            var basis=Pick(items,skill,explicitOnly);
            if(basis==null || experiments==null || !experiments.patches.TryGetValue(id,out var candidates))
                return basis;
            // Strict matching applies only to the base. Patch lookup allows a default.
            CampaignExperiments.Patch patch=null;
            foreach(var p in candidates)
            {
                if(string.IsNullOrEmpty(p.levelUserTags) || p.levelUserTags=="default")
                {
                    if(patch==null) patch=p;
                }
                else if(skill>0 && p.levelUserTags.StartsWith("user_level_v1:",StringComparison.Ordinal) &&
                    Array.IndexOf(p.levelUserTags.Substring("user_level_v1:".Length).Split(','),"lv"+skill)>=0)
                {
                    patch=p;
                    break;
                }
            }
            if(patch==null) return basis;
            // A local patch must refer to a board with a verified guide for this level.
            if(!string.IsNullOrEmpty(patch.levelUniqueId) && Find(id,patch.levelUniqueId)==null) return basis;
            return new Entry{level=id,tags=patch.levelUserTags,
                uid=string.IsNullOrEmpty(patch.levelUniqueId) ? basis.uid : patch.levelUniqueId,
                kind=string.IsNullOrEmpty(patch.difficultyType) ? basis.kind : patch.difficultyType.ToLowerInvariant(),
                difficulty=int.TryParse(patch.difficulty,out int difficulty) ? difficulty : basis.difficulty};
        }

        internal Entry Downgrade(int id,int skill)
        {
            var basis=Resolve(id,skill);
            if(basis==null) return null;
            for(int i=skill-1;i>=0;i--)
            {
                var lower=Resolve(id,i);
                if(lower!=null && lower.uid!=basis.uid) return lower;
            }
            return null;
        }

        internal Entry Upgrade(int id,int skill,int delta)
        {
            if(skill<1 || skill>=5 || delta<=0) return null;
            var basis=Resolve(id,skill);
            var higher=Resolve(id,Math.Min(5,skill+delta),true);
            return basis!=null && higher!=null && higher.uid!=basis.uid ? higher : null;
        }
    }
}
