using System;

namespace SortStreak
{
    [Serializable]
    internal sealed class PlayerSkill
    {
        static readonly int[] Window={0,2,2,3,5,5};
        public int level,cleanStreak,round,dailyDowngrade,lastWon,restarts;
        public string dailyDate;
        public int dailyRounds,lastProp;
        public bool reached3,reached4,dirty;
        public bool[] recentDirty=new bool[0];
        public int hints,undos,ropes,deaths,fills;
        public long elapsedMs;
        public int ztime=-1;
        public string Tag { get { return level>0 && level<=5 ? "lv"+level : ""; } }

        internal PlayerSkill Copy()
        {
            var copy=(PlayerSkill)MemberwiseClone();
            copy.recentDirty=(bool[])recentDirty.Clone();
            return copy;
        }

        internal void Normalize()
        {
            level=Math.Max(0,Math.Min(5,level));
            reached4|=level>=4;
            reached3|=level>=3 || reached4;
            cleanStreak=Math.Max(0,Math.Min(Window[level],cleanStreak));
            if(recentDirty==null) recentDirty=new bool[0];
            if(recentDirty.Length>5)
            {
                var tail=new bool[5];
                Array.Copy(recentDirty,recentDirty.Length-5,tail,0,5);
                recentDirty=tail;
            }
        }

        internal static int Bucket(long ms,int hint,int undo,int rope,int dead,int normalizer)
        {
            if(normalizer<=0) return 0;
            double seconds=ms/1000.0+10.0*hint+5.0*undo+20.0*rope+30.0*dead;
            return (int)Math.Max(0,Math.Min(5,Math.Ceiling(seconds/normalizer)));
        }

        internal void Enter(int id)
        {
            if(round==id) return;
            round=id;
            dirty=false;
            dailyDowngrade=restarts=hints=undos=ropes=deaths=fills=0;
            elapsedMs=0;
        }

        internal void Win(int id,int flowers)
        {
            if(id<=lastWon || id!=round) return;
            if(id>=2) ztime=Bucket(elapsedMs,hints,undos,ropes,deaths,flowers);
            if(dirty || dailyDowngrade!=id)
            {
                if(level==0)
                {
                    if(id>=5) level=2;
                    cleanStreak=0;
                    recentDirty=new bool[0];
                }
                else Settle();
            }
            lastWon=id;
            if(hints+undos+ropes+fills>0) lastProp=id;
            Enter(0);
            Normalize();
        }

        void Settle()
        {
            int n=Window[level];
            int keep=Math.Min(4,recentDirty.Length);
            var history=new bool[keep+1];
            Array.Copy(recentDirty,recentDirty.Length-keep,history,0,keep);
            history[keep]=dirty;
            recentDirty=history;
            cleanStreak=dirty ? 0 : Math.Min(n,cleanStreak+1);
            int losses=0;
            for(int i=Math.Max(0,history.Length-n);i<history.Length;i++) if(history[i]) losses++;
            int before=level;
            if(cleanStreak>=n && level<5) level++;
            else if(losses*2>n && level>1) level--;
            if(level==before) return;
            cleanStreak=0;
            recentDirty=new bool[0];
        }
    }
}
