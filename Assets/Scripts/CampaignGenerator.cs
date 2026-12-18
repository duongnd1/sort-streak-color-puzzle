using System;
using System.Collections.Generic;
using UnityEngine;
using R=SortStreak.VerifiedBoard.RopeSnapshot;
using B=SortStreak.VerifiedBoard.BoardSnapshot;
using Step=SortStreak.GameScreen.PilotGuideStep;
using LevelData=SortStreak.GameScreen.VerifiedLevel;

namespace SortStreak
{
    // v1. Wave indices and RNG are part of the save format. Never reorder a published bank.
    internal sealed class CampaignGenerator
    {
        internal const int LastAuthored=200;
        internal const string Frontier="SortStreak.Generated.v1.LastCompleted";
        [Serializable] sealed class Wave
        {
            public int kind=0;
            public R[] columns=null;
            public Step[] guide=null;
        }
        [Serializable] sealed class Bank {public int version=0;public Wave[] waves=null;}
        readonly List<Wave>[] groups=new List<Wave>[8];
        internal CampaignGenerator()
        {
            var file=Resources.Load<TextAsset>("SkillBoards/waves");
            if(!file) throw new InvalidOperationException("Missing campaign wave library");
            var data=JsonUtility.FromJson<Bank>(file.text);
            if(data.version!=1) throw new InvalidOperationException("Unsupported campaign generator");
            for(int i=0;i<8;i++) groups[i]=new List<Wave>();
            foreach(var wave in data.waves) groups[wave.kind].Add(wave);
            for(int i=0;i<8;i++)
                if(groups[i].Count!=(i==0?80:40)) throw new InvalidOperationException("Incomplete wave library");
        }

        struct Seed
        {
            uint value;
            internal Seed(int id){ value=unchecked((uint)id*9973u+17u); }
            internal int Next(int count)
            {
                value=unchecked(value+0x9e3779b9u);
                uint n=value;
                n=unchecked((n^(n>>16))*0x85ebca6bu);
                n=unchecked((n^(n>>13))*0xc2b2ae35u);
                return (int)((n^(n>>16))%(uint)count);
            }
            internal int[] Permute(int n,int start=0)
            {
                var p=new int[n];
                for(int i=0;i<n;i++) p[i]=i;
                for(int i=n-1;i>start;i--) {int j=start+Next(i-start+1),a=p[i];p[i]=p[j];p[j]=a;}
                return p;
            }
        }

        internal static int Kind(int id)
        {
            switch(id%10)
            {
                case 0:return 4;
                case 5:case 8:return 3;
                case 6:return 2;
                case 4:case 7:return 1;
                default:return 0;
            }
        }
        internal static LevelData Describe(int id)
        {
            int kind=Kind(id);
            return new LevelData{id=id,chapter=(id-1)/10+1,numberInChapter=(id-1)%10+1,
                difficulty=kind==4?5:kind==3?4:2,target=kind==4?"Boss":kind==3?"Hard":"Normal",
                addRopeCapacity=kind>=3?6:5};
        }

        static R Copy(R r,int[] palette)
        {
            return new R{Capacity=r.Capacity,Target=r.Target<0?-1:palette[r.Target],
                Flowers=Array.ConvertAll(r.Flowers,v=>palette[v]),Ice=(int[])r.Ice.Clone(),Covered=(int[])r.Covered.Clone(),
                Condition=r.Condition,LockValue=r.LockValue,Threshold=r.Threshold};
        }

        static int[] ParkSpace(Wave b)
        {
            var size=Array.ConvertAll(b.columns,r=>r.Flowers.Length);
            var max=new int[2];
            foreach(var s in b.guide)
            {
                int count=size[s.source]-s.cut;
                size[s.source]=s.cut;size[s.destination]+=count;
                if(s.destination<2) max[s.destination]=Math.Max(max[s.destination],size[s.destination]);
            }
            return max;
        }

        internal LevelData Generate(int id)
        {
            if(id<=LastAuthored) throw new ArgumentOutOfRangeException(nameof(id));
            var level=Describe(id);
            var rng=new Seed(id);
            int k=Kind(id);
            var left=groups[k];
            var right=groups[k==4?7:k==3?6:5];
            var a=left[rng.Next(left.Count)];
            int pick=rng.Next(right.Count);
            var b=right[pick];
            if(k==3)
                for(int i=0;i<right.Count && a.guide.Length+b.guide.Length>55;i++)
                    b=right[(pick+i+1)%right.Count];
            var palette=rng.Permute(9);
            var second=rng.Permute(9);
            if(id%20==9) Array.Copy(palette,5,second,0,3);
            int[] map=rng.Permute(a.columns.Length,2);
            var ropes=new R[map.Length];
            for(int i=0;i<map.Length;i++) ropes[map[i]]=Copy(a.columns[i],palette);
            var space=ParkSpace(b);
            for(int i=0;i<2;i++) ropes[i].Capacity=Math.Max(ropes[i].Capacity,space[i]);
            int goal=a.columns.Length+b.columns.Length-4;
            var queue=new R[goal-1];
            for(int i=0;i<queue.Length;i++)
                queue[i]=i+2<b.columns.Length ? Copy(b.columns[i+2],second) :
                    new R{Retire=true,Target=-1,Flowers=Array.Empty<int>(),Covered=Array.Empty<int>(),Ice=Array.Empty<int>()};
            var board=level.board=new B{Goal=goal,Ropes=ropes,Queue=queue};
            var steps=new List<Step>(a.guide.Length+b.guide.Length);
            var play=VerifiedBoard.FromSnapshot(board);
            var nextMap=new int[b.columns.Length];
            nextMap[1]=1;
            int arrivals=2,first=-1;
            // Arrival slots depend on actual deposits, not the destination of the drag.
            foreach(var wave in new[]{a,b})
            {
                var slots=wave==a ? map : nextMap;
                foreach(var move in wave.guide)
                {
                    var s=new Step{source=slots[move.source],cut=move.cut,destination=slots[move.destination]};
                    if(play.ExecuteTracked(s.Move,out var fx)!=VerifiedMoveStatus.Applied || fx.CupsCollected>1)
                        throw new InvalidOperationException("Generated move failed at "+id+"/"+steps.Count);
                    if(first<0 && fx.CupsCollected>0) first=fx.Collections[0].Slot;
                    foreach(int slot in fx.ArrivalSlots) nextMap[arrivals++]=slot;
                    steps.Add(s);
                }
                if(arrivals!=nextMap.Length) throw new InvalidOperationException("Incomplete refill at "+id);
            }
            if(!play.Won) throw new InvalidOperationException("Unfinished board "+id);
            level.guide=steps.ToArray();
            if(id%20==9)
            {
                for(int i=2;i<ropes.Length;i++)
                {
                    ropes[i].SunPot=i==first;
                    ropes[i].FrozenPot=i!=first;
                }
                if(CampaignCatalog.Replay(level,new Dictionary<string,Board.SegmentMove>())!="PASS")
                    throw new InvalidOperationException("Invalid sun guide "+id);
            }
            return level;
        }
    }
}
