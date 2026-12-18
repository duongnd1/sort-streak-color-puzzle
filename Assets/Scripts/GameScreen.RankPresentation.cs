using UnityEngine;

namespace SortStreak
{
    public sealed partial class GameScreen
    {
        float radarStart=-1, finishStart=-1, changeStart=-1;
        bool rankFinishClosed, rankLanded, changeBurst, changeSound;
        int[] rolledOrder;
        int finishFrom, finishTo;
        string changeEvent;
        Texture2D radarAtlas;
        readonly int[] rivalSlots=new int[8];

        void DrawRankIntroduction()
        {
            float w=canvasWidth,h=canvasHeight;
            float t=Time.unscaledTime-introShownAt;
            Color old=GUI.color;
            float fade=introClosingAt<0 ? 1 : 1-Mathf.Pow(Mathf.Clamp01((Time.unscaledTime-introClosingAt)/.2f),3);
            Fill(new Rect(0,0,w,h),new Color(.06f,.04f,.15f,.84f*Mathf.Clamp01(t/.25f)*fade),0);
            float scale=Mathf.Min(w/420f,h/730f);
            var matrix=GUI.matrix;
            GUI.matrix=matrix*Matrix4x4.TRS(new Vector3((w-420*scale)/2,(h-730*scale)/2,0),
                Quaternion.identity,Vector3.one*scale);
            float Stage(int group)
            {
                float a=introClosingAt<0 ? EaseOutCubic(Mathf.Clamp01((t-group*.11f)/.4f)) : 1;
                GUI.color=new Color(1,1,1,a*fade);
                return (1-a)*12.44f;
            }
            float y=Stage(0);
            Text(new Rect(0,12+y,420,56),UiText.Pick("Leaderboard","Bảng xếp hạng"),30,Color.white,true,TextAnchor.MiddleCenter);
            y=Stage(1);
            RankImage(new Rect(85,72+y,250,58),"rank_introduction_flowers");
            Text(new Rect(0,131+y,420,36),UiText.Pick("Win levels to collect flowers","Thắng màn để thu thập hoa"),17,Color.white,true,TextAnchor.MiddleCenter);
            RankImage(new Rect(190,168+y,40,31),"rank_introduction_arrow_down");
            for(int i=0;i<3;i++)
            {
                y=Stage(2+i);
                RankImage(new Rect(70,202+y+65*i,280,64),"rank_introduction_row_"+(i+1));
            }
            y=Stage(5);
            Text(new Rect(0,400+y,420,55),UiText.Pick("The top 3 earn prizes!","Top 3 nhận phần thưởng!"),18,Color.white,true,TextAnchor.MiddleCenter);
            y=Stage(6);
            for(int i=0;i<3;i++) RankImage(new Rect(42+116*i,465+y,100,110),"trophy_"+RankTrophies[2-i]);
            RankImage(new Rect(126,490+y,43,32),"rank_introduction_arrow_left");
            y=Stage(7);
            Text(new Rect(0,572+y,420,65),UiText.Pick("Finish in the top 15 to advance","Vào Top 15 để thăng hạng"),17,Color.white,true,TextAnchor.MiddleCenter);
            y=Stage(8);
            Text(new Rect(0,659+y,420,45),UiText.Pick("Tap to continue","Chạm để tiếp tục"),16,new Color32(255,233,146,255),true,TextAnchor.MiddleCenter);
            GUI.color=old;
            GUI.matrix=matrix;
            if (introClosingAt<0 && ClickButton(new Rect(0,0,w,h))) introClosingAt=Time.unscaledTime;
            if (fade<=0) CompleteIntroduction();
        }

        void DrawTierChange()
        {
            var result=season.Reward();
            int direction=result.nextTier-result.tier;
            if (changeEvent!=season.id)
            {
                changeEvent=season.id;
                changeStart=Time.unscaledTime;
                changeBurst=changeSound=false;
            }
            float t=Time.unscaledTime-changeStart;
            float w=canvasWidth,h=canvasHeight;
            float size=Mathf.Min(.51f*w,.29f*h);
            float cy=h*.33f;
            if (direction>0 && t<6.55f)
            {
                if (t>=1.1f && !changeBurst)
                {
                    changeBurst=true;
                    vfx.SpawnConfettiShower(w,h*.4f,90);
                    HapticFeedback.HeavyTick();
                }
                Color saved=GUI.color;
                GUI.color=new Color(1,1,1,1-Mathf.Clamp01((t-5.7f)/.45f));
                float d=size*EaseOutCubic(Mathf.Clamp01(t/.55f));
                Matrix4x4 old=GUI.matrix;
                GUIUtility.RotateAroundPivot(t*12,new Vector2(w/2,cy));
                RankImage(new Rect(w/2-d,cy-d,d*2,d*2),"rank_game_finish_crown_glow");
                GUI.matrix=old;
                RankImage(new Rect(w/2-d/2,cy-d/2,d,d),"trophy_"+RankTrophies[result.nextTier-1]);
                Text(new Rect(0,h*.51f,w,52),UiText.Pick("Promoted!","Thăng hạng!"),31,Color.white,true,TextAnchor.MiddleCenter);
                DrawPicnicAvatar(new Rect(w/2-40,h*.61f,80,80),SelectedAvatar);
                Text(new Rect(0,h*.61f+82,w,34),"#"+result.position,21,Color.white,true,TextAnchor.MiddleCenter);
                vfx.Draw(fsConfettiParticles,null,null);
                GUI.color=saved;
                return;
            }
            if (direction>0) t-=6.55f;
            if (!changeSound)
            {
                changeSound=true;
                PlaySfx(Resources.Load<AudioClip>("Rank/rank_level_"+(direction>0 ? "up" : direction<0 ? "down" : "unchange")));
            }
            float tier=result.tier+direction*Mathf.SmoothStep(0,1,t/.5f);
            for(int i=1;i<=7;i++)
            {
                float delta=i-tier;
                if (Mathf.Abs(delta)>1.6f) continue;
                float x=w/2+delta*size*540/560;
                float d=size*Mathf.Lerp(1,.6f,Mathf.Abs(delta));
                Color old=GUI.color;
                GUI.color=new Color(1,1,1,Mathf.Lerp(1,.4f,Mathf.Abs(delta)));
                RankImage(new Rect(x-d/2,cy-d/2,d,d),"trophy_"+RankTrophies[i-1]);
                GUI.color=old;
            }
            Text(new Rect(0,h*.09f,w,52),UiText.Pick("Season results","Kết quả mùa giải"),26,Color.white,true,TextAnchor.MiddleCenter);
            Text(new Rect(0,h*.5f,w,38),"#"+result.position+"   ·   "+UiText.Pick("Tier ","Bậc ")+result.nextTier,22,Color.white,true,TextAnchor.MiddleCenter);
            string status=direction==0 ? UiText.Pick("Tier maintained","Giữ hạng") :
                direction>0 ? UiText.Pick("Promoted","Thăng hạng") : UiText.Pick("Relegated","Xuống hạng");
            Text(new Rect(0,h*.5f+38,w,36),status,17,new Color32(255,240,145,255),true,TextAnchor.MiddleCenter);
            if (t<.5f) return;
            bool reward=result.coins>0 || result.hints>0;
            if (reward)
            {
                var panel=new Rect(w*.1f,h*.66f,w*.8f,66);
                Surface(panel,Biscuit,Cream,18);
                RankImage(new Rect(panel.x+8,panel.y+4,58,58),"ranks_gift_icon_"+result.position);
                Text(new Rect(panel.x+65,panel.y,panel.width-70,66),Coins(result.coins)+"  +  "+RankPropText(result.hints),16,Ink,true,TextAnchor.MiddleCenter);
            }
            if (RewardButton(new Rect(w*.17f,h*.82f,w*.66f,54),reward ? UiText.Pick("Claim","Nhận thưởng") : UiText.Pick("Got it","Đã hiểu")))
            {
                ClaimSeason();
                browseTier=0;
                changeEvent=null;
            }
        }

        void StartRadar()
        {
            RefreshScores(RankNow,true);
            radarStart=Time.unscaledTime;
            if (!radarAtlas) radarAtlas=Resources.Load<Texture2D>("Rank/effect_radar_search");
            int[] slots=new int[opponents.Length];
            for (int i=0;i<slots.Length;i++) slots[i]=i;
            new RankRandom(season.start).Shuffle(slots);
            System.Array.Copy(slots,rivalSlots,rivalSlots.Length);
        }

        string RankPortrait(int index)
        {
            int avatar=opponents[index].Avatar;
            return "avatar_animal_"+avatar.ToString("00");
        }

        void DrawRadar(bool beforePlay,float sampleTime=-1)
        {
            float t=sampleTime>=0 ? sampleTime : Time.unscaledTime-radarStart;
            float progress=Mathf.Clamp01((t-.5f)/4);
            float w=canvasWidth,h=canvasHeight;
            float d=Mathf.Min(w*.91f,h*.58f)*Mathf.Lerp(.7f,1,EaseOutCubic(Mathf.Clamp01(t/.5f)));
            Vector2 center=new Vector2(w/2,h*.43f);
            Rect circle=new Rect(center.x-d/2,center.y-d/2,d,d);
            Color saved=GUI.color;
            GUI.color=new Color(1,1,1,Mathf.Clamp01(t/.5f));
            if (radarAtlas)
            {
                GUI.DrawTextureWithTexCoords(circle,radarAtlas,new Rect(2/1024f,20/1024f,848/1024f,848/1024f));
                Matrix4x4 old=GUI.matrix;
                GUIUtility.RotateAroundPivot(t*180,center);
                GUI.DrawTextureWithTexCoords(new Rect(center.x,center.y-d*.18f,d*.39f,d*.18f),
                    radarAtlas,new Rect(2/1024f,870/1024f,333/1024f,152/1024f));
                GUI.matrix=old;
            }
            DrawRankAvatar(new Rect(center.x-d*.1f,center.y-d*.1f,d*.2f,d*.2f),-1);
            for(int i=0;i<8;i++)
            {
                float age=t-.5f-(i+1)*.5f;
                if (age<0 || age>=1.2f) continue;
                float angle=(i+1)*Mathf.PI/2-.18f;
                float radius=d*(i<4 ? .26f : .41f);
                float size=d*(.095f+.045f*(rivalSlots[i]%7)/6);
                Vector2 p=center+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius;
                GUI.color=new Color(1,1,1,Mathf.Clamp01(Mathf.Min(age/.2f,(1.2f-age)/.5f)));
                DrawRankAvatar(new Rect(p.x-size/2,p.y-size/2,size,size),rivalSlots[i]);
            }
            GUI.color=saved;
            Text(new Rect(0,h*.08f,w,44),UiText.Pick("Finding opponents","Đang tìm đối thủ"),23,Color.white,true,TextAnchor.MiddleCenter);
            Rect bar=new Rect(w*.14f,h*.76f,w*.72f,17);
            Fill(bar,new Color32(42,22,92,255),8);
            if (progress>0) Fill(new Rect(bar.x,bar.y,bar.width*progress,17),new Color32(255,228,65,255),8);
            Text(new Rect(0,bar.yMax+5,w,32),Mathf.RoundToInt(49*progress)+" / 49",18,Color.white,true,TextAnchor.MiddleCenter);
            if (progress>=1 || RewardButton(new Rect(w*.28f,h*.88f,w*.44f,44),UiText.Pick("Skip","Bỏ qua"),true))
            {
                FinishRadar(beforePlay);
            }
        }

        void FinishRadar(bool beforePlay)
        {
            radarStart=-1;
            if (beforePlay) BeginRankRound();
            else { rankScroll=0; browseTier=0; flow.OpenRank(); }
        }

        void DrawFinishPodium(int[] order,float y,float width,float time,int displayedScore)
        {
            float pitch=width/3;
            float cx=canvasWidth/2;
            for(int i=2;i>=0;i--)
            {
                int bot=order[i];
                string suffix=(i+1).ToString();
                float x=cx+(i==0 ? 0 : i==1 ? -pitch : pitch);
                float t=Mathf.Max(0,time-(i==0 ? .06f : 0));
                float size=pitch*.96f;
                float offset=(i==0 ? 80 : 60)*width/1080*(1-EaseOutCubic(Mathf.Clamp01(t/.3f)));
                float scale=t<.3f ? Mathf.Lerp(.95f,1.02f,t/.3f) : Mathf.Lerp(1.02f,1,(t-.3f)/.12f);
                float top=y+offset+(i==0 ? 0 : pitch*.22f);
                Matrix4x4 saved=GUI.matrix;
                GUIUtility.ScaleAroundPivot(Vector2.one*scale,new Vector2(x,top+size));
                RankImage(new Rect(x-size/2,top,size,pitch*(i==0 ? 1.64f : 1.42f)),"rank_game_finish_podium_"+suffix,true);
                if (i==0)
                {
                    Matrix4x4 transformBeforeGlow=GUI.matrix;
                    GUIUtility.RotateAroundPivot(time*12,new Vector2(x,top));
                    RankImage(new Rect(x-size*.58f,top-size*.58f,size*1.16f,size*1.16f),"rank_game_finish_crown_glow");
                    GUI.matrix=transformBeforeGlow;
                }
                bool streak=showOpponentWins && displayWins[bot+1]>0;
                bool compact=i!=0 && (showRankLikes || streak);
                float radius=size*(compact ? .27f : .31f);
                DrawRankAvatar(new Rect(x-radius,top+size*(compact ? .09f : .12f),2*radius,2*radius),bot);
                RankImage(new Rect(x-size*.21f,top-size*.14f,size*.42f,size*.32f),"rank_game_finish_crown_"+suffix);
                Rect name=new Rect(x-size*.45f,top+size*(compact ? .63f : .76f),size*.9f,size*.27f);
                GUI.BeginGroup(name);
                Text(new Rect(0,0,name.width,name.height),RankName(bot),
                    12,Ink,true,TextAnchor.MiddleCenter);
                GUI.EndGroup();
                Rect points=new Rect(x-size*.35f,top+size*(compact ? .86f : showRankLikes ? .98f : 1.06f),size*.7f,size*.29f);
                RankImage(points,"rank_game_finish_score_"+suffix,true);
                RankImage(new Rect(points.x+2,points.y+2,points.height-4,points.height-4),RankIcon);
                Text(new Rect(points.x+points.height,points.y,points.width-points.height,points.height),
                    (bot<0 ? displayedScore : rankScores[bot]).ToString(),13,Color.white,true,TextAnchor.MiddleCenter);
                float badgeY=top+size*(compact ? 1.14f : 1.25f);
                if (showRankLikes)
                    DrawRankHeart(new Rect(x-size*(streak ? .37f : .23f),badgeY,size*.46f,size*.2f),bot);
                if (streak)
                {
                    Rect tag=new Rect(x+size*(showRankLikes ? .04f : -.2f),badgeY,size*.4f,size*.17f);
                    Fill(tag,new Color32(92,47,25,185),8);
                    Text(tag,"×"+displayWins[bot+1],11,Color.white,true,TextAnchor.MiddleCenter);
                }
                GUI.matrix=saved;
            }
        }

        bool DrawRoundStanding(float sampleTime=-1)
        {
            if (rankFinishClosed || rankEvent!=season.id || !season.Active(RankNow)) return false;
            if (finishStart<0)
            {
                RefreshScores(RankNow,true);
                RefreshDisplayStreaks();
                rolledOrder=RankRules.Order(season.score-rankAward,rankScores);
                finishFrom=System.Array.IndexOf(rolledOrder,-1)+1;
                finishTo=System.Array.IndexOf(rankOrder,-1)+1;
                PrepareRankLikes();
                finishStart=Time.unscaledTime;
                if (finishFrom>finishTo) PlaySfx(Resources.Load<AudioClip>("Rank/rankfinish_rise_begin"));
            }
            float w=canvasWidth,h=canvasHeight;
            float clock=Time.unscaledTime;
            float t=sampleTime>=0 ? sampleTime : (rankClosingAt>=0 ? rankClosingAt : clock)-finishStart;
            Color saved=GUI.color;
            if (rankClosingAt>=0)
            {
                float closing=(clock-rankClosingAt)/.12f;
                if (closing>=1) { rankFinishClosed=true; return false; }
                GUI.color=new Color(1,1,1,1-Mathf.Sin(closing*Mathf.PI*.5f));
            }
            int slots=finishFrom-Mathf.Max(4,finishTo);
            float rise=slots<=0 ? 0 : Mathf.Clamp(Mathf.Min(.15f*slots,1+.05f*slots),.3f,3f);
            float elapsed=(t-.48f)*(rankAnimation==0 ? 1 : 1.2f);
            float speed=slots>0 ? slots*200/rise : 200/.15f;
            float landing=finishFrom==finishTo ? .45f : finishFrom<=3 ? .867f :
                .53333f+rise+(finishTo<=3 ? 74/speed+.667f : 0);
            float blend=Mathf.Clamp01((elapsed-.53333f)/Mathf.Max(.01f,rise));
            int place=elapsed>=landing ? finishTo : Mathf.RoundToInt(Mathf.Lerp(finishFrom,Mathf.Min(finishFrom,Mathf.Max(4,finishTo)),blend));
            int points=season.score-rankAward+Mathf.RoundToInt(rankAward*Mathf.Clamp01(elapsed/.45f));
            float width=Mathf.Min(w*.92f,h*.51f);
            float y=83+width*.55f;
            float row=Mathf.Min(56,(h-y-88)/6);
            if (elapsed>=landing && !rankLanded)
            {
                rankLanded=true;
                finishScroll=Mathf.Clamp(finishTo-6,0,41)*row;
                if (finishFrom>finishTo)
                {
                    PlaySfx(Resources.Load<AudioClip>("Rank/rankfinish_rise_down"));
                    HapticFeedback.LightTick();
                    if (PlayerPrefs.GetInt("SortStreak.Rank.Confetti")==1)
                        vfx.SpawnConfettiShower(w,h*.36f,64);
                }
            }
            Fill(new Rect(0,0,w,h),new Color32(25,14,52,(byte)(220*Mathf.Clamp01(t/.22f))),0);
            Text(new Rect(0,12,w,44),UiText.Pick("Leaderboard","Bảng xếp hạng"),26,Color.white,true,TextAnchor.MiddleCenter);
            DrawFinishPodium(rankLanded ? rankOrder : rolledOrder,72,width,t,points);
            int first=Mathf.Clamp(place-2,4,45);
            Rect viewport=new Rect(0,y,w,row*6);
            if (rankLanded) ScrollFinish(viewport,row);
            else finishScroll=(first-4)*row;
            first=4+Mathf.FloorToInt(finishScroll/row);
            GUI.BeginGroup(viewport);
            for (int p=first;p<=Mathf.Min(50,first+6);p++)
            {
                int i=p-1;
                int bot=p==place ? -1 : p<place && p>=finishTo ? rankOrder[i+1] : rankOrder[i];
                DrawSeasonRow(new Rect(12,(p-4)*row-finishScroll,w-24,row-2),i,bot,points);
            }
            GUI.EndGroup();
            DrawHeartMessages((elapsed-landing)/(rankAnimation==0 ? 1 : 1.2f));
            vfx.Draw(fsConfettiParticles,null,null);
            if ((rankLanded || rankAnimation==2) && RewardButton(new Rect(w*.2f,h-68,w*.6f,50),
                UiText.Pick("Continue","Tiếp tục")) && rankClosingAt<0)
            {
                if (rankAnimation==2) rankClosingAt=clock;
                else rankFinishClosed=true;
            }
            GUI.color=saved;
            return true;
        }
    }
}
