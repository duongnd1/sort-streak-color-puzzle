using System;
using System.Collections.Generic;
using System.Text;

namespace SortStreak
{
    public sealed partial class VerifiedBoard
    {
        internal sealed class FillPlan
        {
            internal int slot,seed;
            internal bool reveal;
            internal VerifiedBoard result;
            internal MoveEffects effects;
            internal List<Transfer> transfers=new List<Transfer>();
        }
        internal struct Transfer
        {
            internal int source,index,destination,position,color;
        }

        // Godot JuiceRules.state_key and String.hash, for the seeded placement shuffle.
        internal int FillSeed(bool variableCaps,bool sunlight)
        {
            var key=new StringBuilder();
            var locks=new List<string>();
            int parks=0;
            for(int i=state.Next;i<incoming.Length;i++)
                if(incoming[i]!=Rope.Retire && incoming[i].Target<0) parks++;
            for(int i=0;i<Count;i++)
            {
                if(i>0) key.Append('|');
                var r=Get(i);
                for(int j=0;j<(r?.Count??0);j++)
                {
                    if(j>0) key.Append(',');
                    key.Append(r.ConfiguredColor(j)+(r.IsCovered(j)?1000:r.IsIceCube(j)?3000:0));
                }
                key.Append('#').Append(r?.Target??-1);
                locks.Add(r==null || r.Condition==LockCondition.None ? "-" :
                    r.Condition==LockCondition.CollectType ? "t"+r.LockValue+":"+r.Threshold : "c:"+r.Threshold);
            }
            key.Append('@').Append(Cups).Append('/').Append(parks);
            if(variableCaps) key.Append('~').Append(string.Join(",",Array.ConvertAll(state.Ropes,r=>r?.Capacity??0)));
            if(locks.Exists(x=>x!="-")) key.Append('!').Append(string.Join(",",locks));
            if(sunlight)
            {
                key.Append('^');
                foreach(var r in state.Ropes) key.Append(r?.FrozenPot==true?'1':'0');
            }
            int hash=5381;
            foreach(char c in key.ToString()) hash=unchecked(hash*33+c);
            return hash&int.MaxValue;
        }

        struct Cell
        {
            internal int color,source,index;
            internal bool ice,hidden;
        }

        internal FillPlan BuildFill(int slot,bool reveal,int seed)
        {
            if(Won || slot<0 || slot>=Count) return null;
            var pot=Get(slot);
            if(pot==null || pot.Target<0 || pot.FrozenPot || pot.Condition!=LockCondition.None) return null;
            int color=pot.Target,needed=pot.Capacity;
            var cols=new List<Cell>[Count];
            var displaced=new List<Cell>();
            int revealed=0;
            for(int i=0;i<Count;i++)
            {
                var r=Get(i);
                var cells=cols[i]=new List<Cell>();
                if(r==null) continue;
                for(int j=0;j<r.Count;j++)
                {
                    var c=new Cell{color=r.ConfiguredColor(j),source=i,index=j,ice=r.IsIceCube(j),hidden=r.IsCovered(j)};
                    if(i!=slot) {cells.Add(c);continue;}
                    if(c.color==color && (!c.hidden || reveal))
                    {
                        if(c.hidden) revealed++;
                        c.hidden=false;
                        cells.Add(c);
                        needed--;
                    }
                    else {c.ice=false;displaced.Add(c);}
                }
            }
            // Prefer visible fruit, then ice, and only then matching mysteries.
            for(int pass=0;pass<(reveal?3:2) && needed>0;pass++)
                for(int i=0;i<Count && needed>0;i++)
                {
                    if(i==slot || Get(i)?.Condition!=LockCondition.None) continue;
                    var cells=cols[i];
                    for(int j=0;j<cells.Count && needed>0;j++)
                    {
                        var c=cells[j];
                        if(c.color!=color || (c.hidden?2:c.ice?1:0)!=pass) continue;
                        if(c.hidden) revealed++;
                        c.hidden=c.ice=false;
                        cols[slot].Add(c);
                        cells.RemoveAt(j--);
                        needed--;
                    }
                }
            if(needed>0 || (reveal && revealed==0)) return null;
            var free=new List<int>();
            for(int i=0;i<Count;i++)
                if(i!=slot && Get(i)?.Condition==LockCondition.None)
                    for(int k=cols[i].Count;k<Get(i).Capacity;k++) free.Add(i);
            if(free.Count<displaced.Count) return null;
            int rng=seed;
            for(int i=free.Count-1;i>0;i--)
            {
                rng=unchecked(rng*1664525+1013904223)&int.MaxValue;
                int j=rng%(i+1),tmp=free[i];free[i]=free[j];free[j]=tmp;
            }
            int cursor=free.Count;
            foreach(var c in displaced) cols[free[--cursor]].Add(c);
            var plan=new FillPlan{slot=slot,seed=seed,reveal=reveal};
            var next=new State{Ropes=(Rope[])state.Ropes.Clone(),Next=state.Next,Cups=Cups,
                AddedRopes=AddedRopes,ColorCollections=state.ColorCollections};
            for(int i=0;i<Count;i++)
            {
                var r=Get(i);
                if(r==null || r.Condition!=LockCondition.None) continue;
                var hidden=new List<int>();
                var ice=new List<int>();
                var flowers=new int[cols[i].Count];
                for(int j=0;j<flowers.Length;j++)
                {
                    var c=cols[i][j];
                    flowers[j]=c.color;
                    if(c.hidden) hidden.Add(j);
                    if(c.ice) ice.Add(j);
                    if(c.source!=i || c.index!=j)
                        plan.transfers.Add(new Transfer{source=c.source,index=c.index,destination=i,position=j,color=c.hidden?-1:c.color});
                }
                next.Ropes[i]=new Rope(r.Capacity,r.Target,flowers,hidden.ToArray(),iceIndices:ice.ToArray(),
                    frozenPot:r.FrozenPot,sunPot:r.SunPot);
            }
            var deposits=new List<CollectionStep>();
            if(Settle(next,deposits,out int unlocked,out int tails)!=VerifiedDependency.None || deposits.Count==0) return null;
            var arrivals=SettledArrivals(deposits);
            plan.effects=new MoveEffects{CupsCollected=deposits.Count,LocksOpened=unlocked,FlowersRevealed=revealed+tails,
                FlowerRevealed=revealed+tails>0,Collections=deposits.ToArray(),ArrivalSlots=arrivals,ArrivalSlot=arrivals.Length>0?arrivals[0]:-1};
            plan.result=new VerifiedBoard(this){state=next};
            return plan;
        }

        internal FillPlan ChooseFill(List<int> order,bool variableCaps,bool sunlight)
        {
            int seed=FillSeed(variableCaps,sunlight);
            var clock=System.Diagnostics.Stopwatch.StartNew();
            FillPlan fallback=null;
            foreach(bool reveal in new[]{false,true})
                foreach(int slot in order)
                    for(int attempt=0;attempt<64;attempt++)
                    {
                        var plan=BuildFill(slot,reveal,unchecked(seed+attempt*7919)&int.MaxValue);
                        if(plan==null) break;
                        var candidate=plan.result;
                        if(candidate.Won) return plan;
                        if(candidate.GetPositionStatus()!=VerifiedPositionStatus.NoLegalMove &&
                            (clock.ElapsedMilliseconds>=60 || !candidate.IsClosedDeadLoop(64,10))) return plan;
                        if(fallback==null) fallback=plan;
                        if(clock.ElapsedMilliseconds>=60) return fallback;
                    }
            return fallback;
        }
    }
}
