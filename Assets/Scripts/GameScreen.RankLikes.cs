using UnityEngine;

namespace SortStreak
{
    public sealed partial class GameScreen
    {
        bool showRankLikes;
        int[] cheeringBots;
        int pendingHearts, pulseMember;
        float pulseTime=-1;
        Vector2 playerHeart;
        float finishScroll, finishPointer;
        bool finishDragging;
        AudioClip voteClip;

        void PrepareRankLikes()
        {
            showRankLikes=PlayerPrefs.GetInt("SortStreak.Rank.Like")==1 && rankAward>0 &&
                rankEvent==season.id && !string.IsNullOrEmpty(rankRound) && rankRound==season.lastRound;
            finishDragging=false;
            pulseTime=-1;
            if (!showRankLikes) return;
            if (season.likes==null) season.likes=new RankLikes();
            cheeringBots=season.likes.Begin(rankEvent,rankRound,rankOrder);
            pendingHearts=cheeringBots.Length;
            if (!voteClip) voteClip=Resources.Load<AudioClip>("Rank/rank_like_vote");
            StoreSeason();
        }

        bool VoteRank(int member)
        {
            if (!showRankLikes || !rankLanded || rankFinishClosed || rankClosingAt>=0 ||
                rankEvent!=season.id || rankRound!=season.lastRound || !season.Active(RankNow) ||
                !season.likes.Toggle(rankRound,member)) return false;
            StoreSeason();
            pulseTime=Time.unscaledTime;
            pulseMember=member;
            if (season.likes.votes[member+1]) PlaySfx(voteClip);
            return true;
        }

        void DrawRankHeart(Rect rect,int member)
        {
            int slot=member+1;
            bool voted=season.likes.votes[slot];
            long count=season.likes.counts[slot];
            float d=Mathf.Min(26,rect.height);
            var icon=new Rect(rect.x,rect.center.y-d/2,d,d);
            if (member==-1)
            {
                count=System.Math.Max(0,count-pendingHearts);
                playerHeart=GUIUtility.GUIToScreenPoint(icon.center);
            }
            float age=Time.unscaledTime-pulseTime;
            float pop=pulseTime>=0 && member==pulseMember && age<.47f ? Mathf.Sin(Mathf.PI*age/.47f) : 0;
            float r=d*(1+.2f*pop);
            var old=GUI.color;
            bool lit=voted || (member==-1 && pendingHearts<cheeringBots.Length);
            GUI.color=new Color(old.r,old.g,old.b,old.a*(lit ? 1 : .3f));
            RankImage(new Rect(icon.center.x-r/2,icon.center.y-r/2,r,r),lit ? "like_heart_active" : "like_heart_inactive");
            GUI.color=old;
            Text(new Rect(icon.xMax,rect.y,rect.width-d,rect.height),count.ToString(),count>=100 ? 9 : 12,Ink,true);
            if (rankLanded && rankClosingAt<0 && GUI.Button(rect,GUIContent.none,GUIStyle.none))
                VoteRank(member);
        }

        void DrawHeartMessages(float elapsed)
        {
            if (!showRankLikes || !rankLanded || cheeringBots.Length==0) return;
            float scale=canvasWidth/1080f;
            int remaining=0;
            for(int i=0;i<cheeringBots.Length;i++)
            {
                float start=i==2 ? (916.21f+32)/360 : .5f*i;
                float age=elapsed-start;
                float trigger=(1080+52-(.4f+.35f*(cheeringBots[i]%13)/12)*1080)/360;
                float u=age-trigger;
                if (u<.88f) remaining++;
                if (age<0 || age>5.56f) continue;
                float y=(i==1 ? 306 : 172)*scale;
                float x=canvasWidth-360*scale*age;
                Rect strip=new Rect(x,y,916.21f*scale,100*scale);
                Fill(strip,new Color32(255,249,227,240),strip.height/2);
                RankImage(new Rect(strip.xMax-42,y-4,48,48),"like_banner_right");
                GUI.BeginGroup(new Rect(x+42,y,strip.width-84,strip.height));
                Text(new Rect(0,0,strip.width-84,strip.height),RankName(cheeringBots[i])+
                    UiText.Pick(" liked you!"," đã thích bạn!"),13,RewardInk,true,TextAnchor.MiddleCenter);
                GUI.EndGroup();
                if (u>=.88f) continue;
                float radius=36*scale;
                Vector2 p=new Vector2(x+52*scale,strip.center.y);
                if (u>=0)
                {
                    p.x=canvasWidth+(52-360*trigger)*scale;
                    float f=Mathf.Clamp01((u-.28f)/.6f);
                    var dst=GUIUtility.ScreenToGUIPoint(playerHeart);
                    var bend=(dst+p)*.5f+new Vector2(i%2==0 ? 240 : -240,360)*scale;
                    p=EvalQuadraticBezier(p,bend,dst,Mathf.SmoothStep(0,1,f));
                    radius*=1+.3f*Mathf.Sin(Mathf.PI*Mathf.Clamp01(u/.28f));
                }
                RankImage(new Rect(p.x-radius,p.y-radius,radius*2,radius*2),"like_heart_active");
            }
            if (remaining<pendingHearts)
            {
                pendingHearts=remaining;
                pulseMember=-1;
                pulseTime=Time.unscaledTime;
                vfx.SpawnLocalBurst(GUIUtility.ScreenToGUIPoint(playerHeart),5,new Color(1,.4f,.66f),true);
            }
        }

        void ScrollFinish(Rect area,float row)
        {
            var e=Event.current;
            if (e.type==EventType.MouseDown && area.Contains(e.mousePosition))
            {
                finishPointer=e.mousePosition.y;
                finishDragging=true;
            }
            if (e.type==EventType.MouseDrag && finishDragging)
            {
                finishScroll+=finishPointer-e.mousePosition.y;
                finishPointer=e.mousePosition.y;
                e.Use();
            }
            if (e.rawType==EventType.MouseUp) finishDragging=false;
            if (e.type==EventType.ScrollWheel && area.Contains(e.mousePosition))
            {
                finishScroll+=e.delta.y*21;
                e.Use();
            }
            finishScroll=Mathf.Clamp(finishScroll,0,41*row);
        }
    }
}
