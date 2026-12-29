using System.Collections.Generic;
using UnityEngine;

namespace SortStreak
{
    public sealed partial class GameScreen
    {
        static readonly string[] RankItems = {RankSeason.ParrotIcon,"tree","snow","gingerbread","bell"};
        static readonly string[] RankTrophies = {"bronze","silver","gold","platinum","amethyst","diamond","glory"};
        readonly Dictionary<string,Texture2D> rankTextures = new Dictionary<string,Texture2D>();
        bool draggingRank;
        float rankPointer;
        int browseTier;

        void RankImage(Rect r, string name, bool stretch=false)
        {
            if (!rankTextures.TryGetValue(name,out var tex))
                rankTextures[name] = tex = Resources.Load<Texture2D>("Rank/"+name);
            if (tex != null) GUI.DrawTexture(r,tex,stretch ? ScaleMode.StretchToFill : ScaleMode.ScaleToFit,true);
        }

        string RankIcon => season.item < 0 ? "collect_item" : RankItems[season.item];
        string RankTime()
        {
            var left = System.TimeSpan.FromMilliseconds(System.Math.Max(0,season.end-RankNow));
            return ((int)left.TotalHours).ToString("00")+":"+left.Minutes.ToString("00")+":"+left.Seconds.ToString("00");
        }

        bool DrawRankEntry(Rect r)
        {
            if (!EnsureSeason()) return false;
            RankImage(r,"home_ranks_icon_bg");
            RankImage(new Rect(r.x+10,r.y-2,50,50),"trophy_"+RankTrophies[season.tier-1]);
            Rect tag = new Rect(r.x,r.yMax-21,r.width,21);
            RankImage(tag,"home_ranks_countdown_bg",true);
            Text(tag,season.finalPosition>0 ? UiText.Pick("Results","Kết quả") :
                !season.guided ? UiText.Pick("Join","Tham gia") : RankTime(),11,Color.white,true,TextAnchor.MiddleCenter);
            if (!GUI.Button(r,GUIContent.none,GUIStyle.none)) return false;
            rankScroll = 0;
            browseTier = 0;
            flow.OpenRank();
            return true;
        }

        float rankFlightStart = -1;
        int rankArrivals;
        AudioClip rankCollectSound;

        bool DrawRankFlight(ScreenLayout.PlayfieldMetrics pf,float now)
        {
            if (rankFlightStart < 0)
            {
                rankFlightStart = now;
                if (!rankCollectSound) rankCollectSound = Resources.Load<AudioClip>("Rank/rank_collect");
            }
            bool fast=rankAnimation!=0;
            float slide=fast ? .12f : .3f;
            float interval=fast ? Mathf.Min(.06f,.66f/Mathf.Max(1,rankBase-1)) : .08f;
            float flight=fast ? .8f/1.6f : .6f;
            float floating=fast ? .24f : .65f;
            float hideDelay=fast ? .08f : floating;
            float hideDuration=fast ? .18f : .3f;
            float t=now-rankFlightStart;
            float last=slide+(rankBase-1)*interval+flight;
            float finish=t-last;
            if (finish>=hideDelay+hideDuration) return false;
            float enter=Mathf.Clamp01(t/slide)-Mathf.Clamp01((finish-hideDelay)/hideDuration);
            var bar=new Rect(canvasWidth-125*EaseOutCubic(enter),pf.QuotaShelf.y-5,151,45);
            Fill(bar,new Color32(255,238,183,255),22);
            var dst=new Vector2(bar.x+21,bar.center.y);
            int source=rankColor<0 ? -1 : quotaColors.IndexOf(rankColor);
            int arrivals=0;
            for(int i=0;i<rankBase;i++)
            {
                float u=(t-slide-i*interval)/flight;
                if (u<0) break;
                if (u>=1) { arrivals++; continue; }
                var from=QuotaTarget(pf,verifiedPreview.Goal,source<0 ? i : source);
                var ctrl=(from+dst)*.5f+new Vector2((i%3-1)*29,42+11*(i%4));
                for (int k=5;k>=0;k--)
                {
                    float p=Mathf.Max(0,u-.027f*k);
                    var at=EvalQuadraticBezier(from,ctrl,dst,p*p);
                    float d=k==0 ? 30 : 14-2*k;
                    RankImage(new Rect(at.x-d/2,at.y-d/2,d,d),k==0 ? RankIcon : "collect_dot");
                }
            }
            if (arrivals>rankArrivals && Event.current.type==EventType.Repaint)
            {
                rankArrivals=arrivals;
                if (rankCollectSound && (!fast || arrivals==rankBase)) PlaySfx(rankCollectSound,.85f);
                vfx.SpawnLocalBurst(dst,4,new Color(1,.65f,.84f),true);
            }
            float sinceHit=t-slide-flight-(arrivals-1)*interval;
            bool punch=arrivals>0 && (!fast || arrivals==1 || arrivals==rankBase);
            float radius=19*(1+(punch ? .16f*Mathf.Sin(Mathf.PI*Mathf.Clamp01(sinceHit/.16f)) : 0));
            RankImage(new Rect(dst.x-radius,dst.y-radius,radius*2,radius*2),RankIcon);
            Text(new Rect(bar.x+43,bar.y,75,45),(season.score-rankAward+arrivals).ToString(),19,Ink,true);
            if (finish>=0 && finish<floating)
            {
                Color old=GUI.color;
                if (fast) GUI.color=new Color(1,1,1,1-Mathf.Clamp01((finish-.08f)/.16f));
                OutlinedText(new Rect(bar.x,bar.y-25-30*finish/floating,115,32),"+"+rankBase,21,Color.white,Ink);
                GUI.color=old;
            }
            vfx.Draw(fsConfettiParticles,null,null);
            return true;
        }

        void DrawRankWin(Rect r)
        {
            Fill(r,new Color32(91,54,156,255),14);
            RankImage(new Rect(r.x+5,r.y+1,36,36),RankIcon);
            Text(new Rect(r.x+43,r.y,r.width-48,r.height),
                "+"+rankAward+(season.multiplier>1 ? "  ×"+season.multiplier : "")+"      #"+rankBefore+"  →  #"+rankAfter,
                17,Color.white,true,TextAnchor.MiddleCenter);
        }

        void DrawSeasonPage(bool beforePlay=false)
        {
            EnsureApkArt();
            float w = canvasWidth, h = canvasHeight;
            Fill(new Rect(0,0,w,h),new Color32(69,40,136,255),0);
            RankImage(new Rect(0,0,w,w*1.009f),"rank_header_bg",true);
            if (radarStart>=0) { DrawRadar(beforePlay); return; }
            if (!EnsureSeason())
            {
                if (!beforePlay && DrawApkBackButton(new Rect(12,14,46,46))) flow.Back();
                Text(new Rect(0,h/2-32,w,64),UiText.Pick("Check device time","Kiểm tra giờ thiết bị"),18,Color.white,true,TextAnchor.MiddleCenter);
                return;
            }
            if (season.finalPosition>0)
            {
                rankAnnouncement=rankIntroduction=false;
                DrawTierChange();
                return;
            }
            OpenSeason();
            if (rankIntroduction) { DrawRankIntroduction(); return; }
            if (radarStart>=0) { DrawRadar(beforePlay); return; }
            if (!rankAnnouncement && !beforePlay && DrawApkBackButton(new Rect(12,14,46,46))) { flow.Back(); return; }
            int tier = browseTier==0 ? season.tier : browseTier;
            OutlinedText(new Rect(52,12,w-104,42),UiText.Pick("Leaderboard","Bảng xếp hạng"),23,Color.white,Ink);
            RankImage(new Rect(w/2-48,53,96,90),"trophy_"+RankTrophies[tier-1]);
            OutlinedText(new Rect(0,142,w,29),UiText.Pick("Tier ","Bậc ")+tier+"   ·   "+
                RankTime(),16,Color.white,Ink);
            if (rankAnnouncement)
            {
                Rect card = new Rect(24,190,w-48,Mathf.Min(330,h-228));
                Surface(card,Biscuit,Cream,22);
                RankImage(new Rect(card.x+14,card.y+8,card.width-28,98),"rank_new_season_illustration");
                RankImage(new Rect(card.center.x-37,card.y+17,74,74),RankIcon);
                Rect close=new Rect(card.xMax-44,card.y+4,40,40);
                RankImage(close,"rank_new_season_close");
                if (ClickButton(close)) { CloseAnnouncement(beforePlay,false); return; }
                Text(new Rect(card.x,card.y+100,card.width,42),
                    UiText.Pick("New season","Mùa giải mới"),20,Ink,true,TextAnchor.MiddleCenter);
                Text(new Rect(card.x+6,card.y+142,card.width-12,70),
                    UiText.Pick("Win levels to earn points.\nTop 15 advance. Top 3 win prizes.",
                        "Thắng màn để tích điểm.\nTop 15 lên bậc. Top 3 nhận thưởng."),15,Ink,true,TextAnchor.MiddleCenter);
                if (RewardButton(new Rect(card.x+22,card.yMax-76,card.width-44,52),
                    UiText.Pick("Continue","Tiếp tục")))
                {
                    CloseAnnouncement(beforePlay,true);
                }
                return;
            }
            if (tier>1 && RewardButton(new Rect(w/2-122,76,44,44),"<",true)) browseTier=tier-1;
            if (tier<7 && RewardButton(new Rect(w/2+78,76,44,44),">",true)) browseTier=tier+1;
            for (int i=1;i<=3;i++)
            {
                var prize=RankRules.Settle(i,tier,50);
                float x=(i-1)*w/3;
                Fill(new Rect(x+5,176,w/3-10,42),new Color32(40,39,100,192),16);
                RankImage(new Rect(x+9,178,37,37),"ranks_gift_icon_"+i);
                Text(new Rect(x+49,174,w/3-53,46),Coins(prize.coins)+"\n"+RankPropText(prize.hints),11,Color.white,true);
            }
            if (tier!=season.tier)
            {
                if (RewardButton(new Rect(38,h/2,w-76,54),UiText.Pick("My tier","Bậc của tôi"))) browseTier=0;
                return;
            }
            RefreshScores(RankNow);
            RefreshDisplayStreaks();
            Rect list = new Rect(10,226,w-20,h-304);
            RankImage(new Rect(0,220,w,h-220),"rank_list_bg",true);
            RankImage(new Rect(0,h-80,w,80),"rank_bottom_bg",true);
            var e = Event.current;
            if (e.type==EventType.MouseDown && list.Contains(e.mousePosition))
            { draggingRank=true; rankPointer=e.mousePosition.y; e.Use(); }
            else if (e.type==EventType.MouseDrag && draggingRank)
            { rankScroll+=rankPointer-e.mousePosition.y; rankPointer=e.mousePosition.y; e.Use(); }
            else if (e.rawType==EventType.MouseUp) draggingRank=false;
            else if (e.type==EventType.ScrollWheel && list.Contains(e.mousePosition))
            { rankScroll+=e.delta.y*21; e.Use(); }
            rankScroll=Mathf.Clamp(rankScroll,0,rankOrder.Length*56+60-list.height);
            GUI.BeginGroup(list);
            float y=-rankScroll;
            for(int i=0;i<rankOrder.Length;i++)
            {
                if (i==15 || i==40)
                {
                    Text(new Rect(0,y,list.width,30),i==15 ? UiText.Pick("↑ Promotion","↑ Thăng hạng") :
                        UiText.Pick("↓ Relegation","↓ Xuống hạng"),14,Color.white,true,TextAnchor.MiddleCenter);
                    y+=30;
                }
                if (y>-56 && y<list.height) DrawSeasonRow(new Rect(0,y,list.width,54),i);
                y+=56;
            }
            GUI.EndGroup();
            DrawSeasonRow(new Rect(10,h-67,w-20,56),System.Array.IndexOf(rankOrder,-1));
        }

        void DrawSeasonRow(Rect r,int index,int member=-2,int points=-1)
        {
            int bot=member==-2 ? rankOrder[index] : member;
            Matrix4x4 original=GUI.matrix;
            if (r.height<52)
            {
                GUIUtility.ScaleAroundPivot(new Vector2(1,r.height/54),r.position);
                r.height=54;
            }
            bool me=bot<0;
            string style=index<3 ? "top"+(index+1) : "normal";
            float pad=r.width*.085f;
            RankImage(new Rect(r.x-pad,r.y,r.width+2*pad,r.height),"ranks_detailpage_singleline_"+style+(me ? "_me_bg" : "_bg"),true);
            if (index<3) RankImage(new Rect(r.x+4,r.y+6,40,40),"ranks_detailpage_icon_top"+(index+1));
            else
            {
                RankImage(new Rect(r.x+5,r.y+13,40,28),"ranks_detailpage_singleline_number"+(me ? "_me_bg" : "_bg"),true);
                Text(new Rect(r.x,r.y,48,r.height),(index+1).ToString(),16,Ink,true,TextAnchor.MiddleCenter);
            }
            DrawRankAvatar(new Rect(r.x+47,r.y+5,43,43),bot);
            bool heart=member!=-2 && showRankLikes;
            GUI.BeginGroup(new Rect(r.x+96,r.y,r.width-(heart ? 232 : 178),r.height));
            int streak=showOpponentWins ? displayWins[bot+1] : 0;
            Text(new Rect(0,0,400,me && streak==0 ? r.height : 33),RankName(bot),14,Ink,true);
            if (streak>0)
            {
                if (!me && rankMinutes[bot]<30) Fill(new Rect(1,35,8,8),Leaf,4);
                Text(new Rect(13,28,180,19),UiText.Pick("Win streak ","Chuỗi thắng ")+streak,11,RewardInk,true);
            }
            else if (!me)
            {
                int minutes=rankMinutes[bot];
                bool online=minutes<30;
                Fill(new Rect(1,35,8,8),online ? Leaf : Muted,4);
                Text(new Rect(14,29,200,20),online ? UiText.Pick("Online","Trực tuyến") :
                    minutes+UiText.Pick(" min ago"," phút trước"),11,online ? Leaf : Muted,true);
            }
            GUI.EndGroup();
            if (heart) DrawRankHeart(new Rect(r.xMax-138,r.y+4,56,r.height-8),bot);
            RankImage(new Rect(r.xMax-80,r.y+14,26,26),RankIcon);
            Text(new Rect(r.xMax-54,r.y,38,r.height),(me ? (points<0 ? season.score : points) : rankScores[bot]).ToString(),15,Ink,true,TextAnchor.MiddleRight);
            GUI.matrix=original;
        }
    }
}
