using System;
using System.Collections.Generic;

namespace SortStreak
{
    // rank_like_state.gd indexes the player at slot zero and bots at index + 1.
    [Serializable]
    internal sealed class RankLikes
    {
        public string round, firstRound;
        public int finishes;
        public bool evenPlayer;
        public long[] counts;
        public bool[] votes;

        // Godot 4.6 Array::recursive_hash, Variant::recursive_hash and hashfuncs.h.
        // Event and round IDs, and all suffixes here, are ASCII.
        static uint StringHash(string value)
        {
            uint h=5381;
            foreach (char c in value) h=unchecked(h*33+c);
            return h;
        }

        internal static uint Mix(uint hash,uint input)
        {
            unchecked
            {
                uint k=input*0xcc9e2d51u;
                hash^=((k<<15)|(k>>17))*0x1b873593u;
                return ((hash<<13)|(hash>>19))*5+0xe6546b64u;
            }
        }

        static uint Seed(string season,string id,int bot)
        {
            unchecked
            {
                uint h=Mix(0x07f07c65u,28); // Variant.ARRAY
                h=Mix(Mix(h,StringHash(season)),StringHash(id));
                if (bot>=0)
                {
                    ulong n=(ulong)bot;
                    n=(n<<18)-n-1;
                    n=(n^(n>>31))*21;
                    n=(n^(n>>11))*65;
                    h=Mix(h,(uint)(n^(n>>22)));
                }
                h=Mix(h,StringHash(bot<0 ? "rank_like_player_pair" : "rank_like_bot"));
                return FinalizeHash(h);
            }
        }

        internal static uint FinalizeHash(uint h)
        {
            unchecked
            {
                h=(h^(h>>16))*0x85ebca6bu;
                h=(h^(h>>13))*0xc2b2ae35u;
                return h^(h>>16);
            }
        }

        internal int[] Begin(string season,string id,int[] order)
        {
            if (string.IsNullOrEmpty(id) || round==id || order==null || order.Length==0)
                return new int[0];
            round=id;
            Array.Resize(ref counts,order.Length);
            votes=new bool[order.Length];
            bool even=++finishes%2==0;
            if (!even)
            {
                firstRound=id;
                evenPlayer=new RankRandom(Seed(season,id,-1)).Next(0,2)==1;
            }
            var player=new RankRandom(StringHash(season+":"+id+":rank_like"));
            var senders=new List<int>();
            int received=0;
            for (int i=0;i<order.Length;i++)
            {
                int bot=order[i];
                bool up=i+1<=RankRules.PromoteThrough(order.Length);
                bool down=i+1>=RankRules.DemoteFrom(order.Length);
                if (bot==-1)
                {
                    if (down) received=player.Next(0,2);
                    else if (evenPlayer==even) received=player.Next(1,up ? 4 : 3);
                    counts[0]+=received;
                    continue;
                }
                senders.Add(bot);
                bool paired=!string.IsNullOrEmpty(firstRound);
                var rng=new RankRandom(Seed(season,paired ? firstRound : id,bot));
                if (paired && (rng.Next(0,2)==1)!=even) continue;
                counts[bot+1]+=rng.Next(up ? 1 : 0,down ? 2 : 3);
            }
            if (even) firstRound="";
            int[] messages=new int[senders.Count==0 ? 0 : received];
            for (int i=0;i<messages.Length;i++)
            {
                int pick=player.Next(0,senders.Count);
                messages[i]=senders[pick];
                if (senders.Count>1) senders.RemoveAt(pick);
            }
            return messages;
        }

        internal bool Toggle(string id,int bot)
        {
            int slot=bot+1;
            if (string.IsNullOrEmpty(id) || id!=round || slot<0 || counts==null || votes==null ||
                slot>=votes.Length || slot>=counts.Length) return false;
            counts[slot]+=votes[slot] ? -1 : 1;
            votes[slot]=!votes[slot];
            return true;
        }
    }
}
