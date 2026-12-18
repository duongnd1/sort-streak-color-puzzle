#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using R=SortStreak.VerifiedBoard.RopeSnapshot;
using B=SortStreak.VerifiedBoard.BoardSnapshot;
using Step=SortStreak.GameScreen.PilotGuideStep;

namespace SortStreak
{
    public static class BuildWaveBank
    {
        [Serializable] class Bank { public int version=1;public List<Wave> waves=new List<Wave>(); }
        [Serializable] class Wave {public int kind; public R[] columns;public Step[] guide;}
        public static void Generate()
        {
            if(Application.productName!="SaveProbe" || Application.companyName!="SortStreakQA") throw new Exception("QA only");
            var bank=new Bank();
            var seeds=new HashSet<string>();
            for(int k=0;k<8;k++)
            {
                var rng=new System.Random(9973*(201+k)+17);
                bool late=k>=5;
                int n=new[]{5,5,5,5,6,3,4,5}[k], cap=new[]{5,5,5,6,6,5,6,6}[k];
                int minimum=new[]{17,17,17,24,32,8,15,21}[k], maximum=new[]{27,27,27,34,52,15,25,39}[k];
                int need=k==0?80:40,accepted=0;
                for(int attempt=0;attempt<4000 && accepted<need;attempt++)
                {
                    int parked=!late && attempt%3!=0 ? rng.Next(1,4):0;
                    int parkCap=late || attempt%4==0 ? cap:cap-1;
                    var colors=new List<int>();
                    for(int i=0;i<n;i++) for(int j=0;j<cap;j++) colors.Add(i);
                    for(int i=colors.Count-1;i>0;i--){int j=rng.Next(i+1),v=colors[i];colors[i]=colors[j];colors[j]=v;}
                    var cols=new R[n+2];
                    int at=0;
                    bool mixed=true;
                    var cells=new List<(int col,int pos)>();
                    for(int i=0;i<cols.Length;i++)
                    {
                        int count=i==0?parked:i==1?0:cap-(i<parked+2?1:0);
                        var a=colors.GetRange(at,count).ToArray();
                        at+=count;
                        if(i>=2 && new HashSet<int>(a).Count<2) mixed=false;
                        cols[i]=new R{Capacity=i<2?parkCap:cap,Target=i-2<0?-1:i-2,Flowers=a,Covered=Array.Empty<int>(),Ice=Array.Empty<int>()};
                        for(int j=0;j<count-1;j++) cells.Add((i,j));
                    }
                    if(!mixed || at!=n*cap) continue;
                    int hidden=k==1 || k==4?Math.Max(1,n*cap/7):0;
                    int ice=k==2 || k==4?2:0;
                    while(hidden+ice>0 && cells.Count>0)
                    {
                        int j=rng.Next(cells.Count);
                        var cell=cells[j];cells.RemoveAt(j);
                        var c=cols[cell.col];
                        if(hidden>0){Array.Resize(ref c.Covered,c.Covered.Length+1);c.Covered[c.Covered.Length-1]=cell.pos;hidden--;}
                        else if(c.Flowers[cell.pos]!=c.Flowers[cell.pos+1])
                        {Array.Resize(ref c.Ice,c.Ice.Length+1);c.Ice[c.Ice.Length-1]=cell.pos;ice--;}
                    }
                    if(hidden+ice>0) continue;
                    if(!late && k==0 && accepted%5==2)
                    {
                        var c=cols[rng.Next(2,cols.Length)];
                        c.Condition=VerifiedBoard.LockCondition.CollectCount;c.Threshold=1;
                    }
                    var board=VerifiedBoard.FromSnapshot(new B{Goal=n,Ropes=cols,Queue=Array.Empty<R>()});
                    if(!seeds.Add(board.StateKey())) continue;
                    if(board.Solve(5500,250,out var path,out _)!=VerifiedSearchStatus.Solved ||
                        path.Count<minimum || path.Count>maximum) continue;
                    bool clean=true;
                    var steps=new List<Step>();
                    foreach(var m in path)
                    {
                        if(board.ExecuteTracked(m,out var effects)!=VerifiedMoveStatus.Applied || effects.CupsCollected>1){clean=false;break;}
                        steps.Add(new Step{source=m.Source,cut=m.StartIndex,destination=m.Destination});
                    }
                    if(!clean || !board.Won) continue;
                    bank.waves.Add(new Wave{kind=k,columns=cols,guide=steps.ToArray()});
                    accepted++;
                    if(accepted%10==0) Debug.Log("WAVE_POOL group="+k+" accepted="+accepted+" attempts="+(attempt+1));
                }
                File.WriteAllText("waves.json",JsonUtility.ToJson(bank));
                if(accepted!=need) throw new Exception("short pool "+k+" count "+accepted);
            }
            Debug.Log("WAVE_BANK_PASS waves="+bank.waves.Count);
        }
    }
}
#endif
