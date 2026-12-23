using System;
using UnityEngine;

namespace SortStreak
{
    public sealed partial class GameScreen
    {
        const string CoinRuleKey="SortStreak.AB.coin_bonus_level_rule";
        static string CoinDay => DateTime.Today.ToString("yyyyMMdd",System.Globalization.CultureInfo.InvariantCulture);
        CoinAssignment coinRound;
        Texture2D coinBadge,coinTag;
        readonly float[] coinDurations=new float[5];
        readonly Vector2[] coinScatter=new Vector2[5];
        readonly float[] coinArc=new float[5];
        float coinWinStart=-10f;
        static readonly float[] GleamDelays={.32f,.94f,1.24f};
        string lastCoinRule;
        CoinRule parsedCoinRule;
        CoinAssignment PreviewCoins(int id,string difficulty)
        {
            string raw=Experiments.Read("coin_bonus_level_rule");
            if(raw!=lastCoinRule)
            {
                lastCoinRule=raw;
                parsedCoinRule=CoinRule.Parse(raw);
            }
            return ledger.Current.bonus.Preview(CoinDay,id,difficulty,parsedCoinRule,raw=="default");
        }

        void DrawDoubleTag(Rect button)
        {
            if(!coinTag) coinTag=Resources.Load<Texture2D>("SkillBoards/btn_double_badge_bg");
            if(!coinTag) return;
            float side=button.height*1.20f;
            Rect tag=new Rect(button.xMax-side*.72f,button.y-side*.32f,side,side);
            var before=GUI.matrix;
            float age=Time.unscaledTime;
            Vector2 hinge=new Vector2(tag.x+side*.45454545f,tag.y+side*.28181818f);
            GUIUtility.RotateAroundPivot(Mathf.Sin((age+.21204f)*2*Mathf.PI/7.2f)*15,hinge);
            GUI.DrawTextureWithTexCoords(tag,coinTag,new Rect(0,.5f,1,.5f),true);
            if(fsConfettiParticles!=null && fsConfettiParticles.Length>5 && fsConfettiParticles[5])
            {
                Color saved=GUI.color;
                for(int i=0;i<3;i++)
                {
                    float t=Mathf.Clamp01((age%3.2f-GleamDelays[i])/.46f);
                    float glow=Mathf.Pow(Mathf.Sin(t*Mathf.PI),2);
                    if(glow<.005f) continue;
                    GUI.color=new Color(1,1,1,.9f*glow);
                    float d=side*.32f*(.28f+.62f*glow);
                    float x=tag.x+side*(i==0?.48f:i==1?.82f:.33f);
                    float y=tag.y+side*(i==0?.18f:i==1?.52f:.69f);
                    GUI.DrawTexture(new Rect(x-d/2,y-d/2,d,d),fsConfettiParticles[5]);
                }
                GUI.color=saved;
            }
            GUI.matrix=before;
            GUI.DrawTextureWithTexCoords(tag,coinTag,new Rect(0,0,1,.5f),true);
        }

        void BeginCoinWin(float now)
        {
            if(!InCampaign || !verifiedLastWinWasFirstClear) return;
            coinWinStart=now;
            for(int i=0;i<5;i++)
            {
                float angle=UnityEngine.Random.Range(0f,2*Mathf.PI);
                coinScatter[i]=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*UnityEngine.Random.Range(80f,200f);
                coinArc[i]=180*UnityEngine.Random.Range(.61f,1.39f);
                coinDurations[i]=.55f*UnityEngine.Random.Range(.7f,1.3f);
            }
        }

        bool DrawCoinWin(Rect wallet,float age)
        {
            if(age<0 || age>2.1f || !InCampaign || !verifiedPreview.Won || !verifiedLastWinWasFirstClear) return false;
            int count=Mathf.Clamp(verifiedPreview.Cups*(coinRound.doubleCoins?2:1),1,5);
            Vector2 dst=new Vector2(wallet.x+wallet.height*.50f,wallet.center.y);
            bool running=false;
            for(int i=0;i<count;i++)
            {
                float elapsed=age-i*.1f;
                float duration=coinDurations[i];
                float landed=elapsed-.45f-duration;
                if(landed>=(coinRound.doubleCoins?.48f:0)) continue;
                running=true;
                if(elapsed<0) continue;
                if(landed>=0)
                {
                    float scale=landed<.045f ? Mathf.Lerp(.82f,1.24f,landed/.045f) :
                        1+.24f*Mathf.Pow(1-Mathf.Clamp01((landed-.045f)/.085f),2);
                    float w=Mathf.Min(canvasWidth*.1f,wallet.height*.85f)*scale;
                    Color prev=GUI.color;
                    GUI.color=new Color(1,1,1,1-Mathf.Pow(landed/.48f,2));
                    float y=wallet.yMax+canvasWidth*.1111f*Mathf.Max(0,1-landed/.36f);
                    DrawCoinBadge(new Rect(dst.x-w/2,y,w,w*.8f));
                    GUI.color=prev;
                    continue;
                }
                float spread=i-(count-1)*.5f;
                Vector2 start=new Vector2(canvasWidth*.5f,canvasHeight*.45f);
                float pop=Mathf.Clamp01(elapsed/.45f);
                Vector2 p=start+coinScatter[i]*(canvasWidth/1080f)*(1-Mathf.Pow(1-pop,6));
                float u=Mathf.Clamp01((elapsed-.45f)/duration);
                float t=u<.5f?2*u*u:1-2*(1-u)*(1-u);
                Vector2 control=(p+dst)*.5f+new Vector2(spread*25,coinArc[i])*(canvasWidth/1080f);
                Vector2 center=Vector2.Lerp(Vector2.Lerp(p,control,t),Vector2.Lerp(control,dst,t),t);
                float size=canvasWidth*.0652f*Mathf.Lerp(1.25f,.85f,t)*Mathf.Clamp01(pop*4);
                if(apkCoinIcon && size>0) GUI.DrawTexture(new Rect(center.x-size/2,center.y-size/2,size,size),apkCoinIcon);
            }
            return running;
        }

        void DrawCoinBadge(Rect r)
        {
            if(!coinBadge) coinBadge=Resources.Load<Texture2D>("SkillBoards/double_coins_x2_text");
            if(coinBadge) GUI.DrawTexture(r,coinBadge,ScaleMode.ScaleToFit,true);
            else CrispStrokeText(r,"×2",16,Color.white,BarkInk);
        }
    }
}
