using System;
using UnityEngine;

namespace SortStreak
{
    public sealed partial class GameScreen
    {
        const int TestMax=999999;
        bool testPicker,testBoard,testError;
        int testId=26,testGroup,testProp;
        GUIStyle testInputStyle;
        bool TestingLevel => testBoard && mainExpansionIndex>=0 && verifiedPreview!=null;

        void OpenTestPicker()
        {
            ResetVerifiedNavigation();
            OpenExpansionSource(0);
            testPicker=true;
            testError=false;
            mainExpansionPage=(testId-1)/MainExpansionPageSize;
            levelJumpInput=testId.ToString();
            overlay=Overlay.None;
        }

        SkillBoardCatalog.Item TestVariant(int id)
        {
            if(id>200 || testGroup==1) return null;
            var items=SkillCatalog.Mechanics;
            SkillBoardCatalog.Item frozen=null,sun=null;
            foreach(var item in items)
            {
                if(item.level!=id) continue;
                if(string.IsNullOrEmpty(item.source)) frozen=item;
                else if(sun==null || item.tags=="user_level_v1:lv3") sun=item;
            }
            return testGroup==2 ? frozen??sun : sun??frozen;
        }

        bool LoadTestLevel(int id)
        {
            if(mainExpansion==null || id<1 || id>TestMax) {testError=true;return false;}
            var pick=TestVariant(id);
            ResetVerifiedNavigation();
            testBoard=true;
            testId=id;
            mainExpansionIndex=id-1;
            activeLevel=CampaignEntry(id-1,true);
            activeUid=null;
            coinRound=default;
            resumeRound=null;
            skillStart=-1;
            wasDead=false;
            if(id>200) InitGenerated(true);
            else if(pick!=null) ApplyVariant(pick,true);
            replacedProp=testProp==0?"undo":testProp==1?"hint":"no";
            if(testProp!=2) LoadFillArt();
            verifiedPreview=VerifiedBoard.FromSnapshot(activeLevel.board);
            ResetVerifiedView();
            return true;
        }

        void DrawTestPicker()
        {
            float w=Mathf.Min(canvasWidth-24,436),x=(canvasWidth-w)*.5f;
            int total=TestMax;
            int pages=(total+MainExpansionPageSize-1)/MainExpansionPageSize;
            float h=canvasHeight;
            Surface(new Rect(x-6,9,w+12,h-18),GoldEdge,Cream,22);
            if(DrawApkBackButton(new Rect(x+4,18,44,44)))
            {
                testPicker=mainExpansionPicker=false;
                while(flow.CurrentPage!=Page.Home) flow.Back();
                return;
            }
            Text(new Rect(x+54,16,w-62,46),UiText.Pick("Test level","Chọn màn thử")+"  1–"+total,20,BarkInk,true,TextAnchor.MiddleCenter);
            if(testInputStyle==null)
            {
                testInputStyle=new GUIStyle{alignment=TextAnchor.MiddleCenter,fontSize=21,fontStyle=FontStyle.Bold,font=botanicalFont};
                testInputStyle.normal.textColor=testInputStyle.focused.textColor=BarkInk;
                testInputStyle.hover.textColor=testInputStyle.active.textColor=BarkInk;
            }
            float row=(w-20)/3;
            Rect input=new Rect(x+4,70,row,44);
            Surface(input,Biscuit,Color.white,12);
            bool enter=Event.current.type==EventType.KeyDown && (Event.current.keyCode==KeyCode.Return || Event.current.keyCode==KeyCode.KeypadEnter);
            string typed=GUI.TextField(input,levelJumpInput,6,testInputStyle);
            if(typed!=levelJumpInput) testError=false;
            levelJumpInput=typed;
            if(Button(new Rect(input.xMax+6,70,row,44),UiText.Pick("Play","Chơi"),true,true) || enter)
            {
                if(int.TryParse(typed,out int id) && LoadTestLevel(id)) return;
                testError=true;
            }
            if(Button(new Rect(input.xMax+12+row,70,row,44),testGroup==0?"Auto":testGroup==1?UiText.Pick("Base","Gốc"):"Frozen",true))
                testGroup=(testGroup+1)%3;
            float half=(w-14)*.5f;
            if(Button(new Rect(x+4,122,half,42),testProp==0?"Fill + Hint":testProp==1?"Undo + Fill":"Undo + Hint",true))
                testProp=(testProp+1)%3;
            Text(new Rect(x+half+10,120,half,46),testError?UiText.Pick("Enter 1–","Nhập 1–")+total:UiText.Pick("No progress saved","Không lưu tiến độ"),
                13,testError?Color.red:BarkInk,true,TextAnchor.MiddleCenter);
            for(int k=0;k<3;k++)
            {
                int id=k==0?26:k==1?41:42;
                if(Button(new Rect(x+4+k*(row+6),174,row,42),k==0?"Ice 26":"Sun "+id,true,true))
                {
                    testGroup=0;
                    LoadTestLevel(id);
                    return;
                }
            }
            float pitch=(h-306)/5;
            float cell=(w-8)/4;
            for(int n=0;n<20;n++)
            {
                int id=mainExpansionPage*20+n+1;
                if(id>total) break;
                var r=new Rect(x+7+n%4*cell,228+n/4*pitch,cell-6,Mathf.Min(78,pitch-5));
                var variant=TestVariant(id);
                bool ice=variant!=null && string.IsNullOrEmpty(variant.source);
                string tag=variant!=null?(ice?"Frozen":"Sunlight"):"";
                if(id>200)
                {
                    int k=CampaignGenerator.Kind(id);
                    tag=id%20==9?"Sunlight":k==2?"Frozen":k==1?"Mystery":"";
                    ice=k==2;
                }
                if (tag=="") tag=UiText.DifficultyLabel(LevelIntro.CampaignTier(id));
                var face=tag==""?new Color32(255,255,255,255):ice?new Color32(187,235,255,255):new Color32(255,227,137,255);
                Surface(r,id==testId?Leaf:Biscuit,face,12);
                Text(new Rect(r.x,r.y,r.width,r.height-(tag==""?0:12)),id.ToString(),20,BarkInk,true,TextAnchor.MiddleCenter);
                if(tag!="") Text(new Rect(r.x,r.yMax-21,r.width,17),tag,11,BarkInk,true,TextAnchor.MiddleCenter);
                if(ClickButton(r)) {LoadTestLevel(id);return;}
            }
            if(Button(new Rect(x+4,h-72,row,46),UiText.Pick("Prev","Trước"),mainExpansionPage>0)) mainExpansionPage--;
            Text(new Rect(x+row+8,h-72,row,46),(mainExpansionPage+1)+" / "+pages,14,BarkInk,true,TextAnchor.MiddleCenter);
            if(Button(new Rect(x+w-row-4,h-72,row,46),UiText.Pick("Next","Sau"),mainExpansionPage+1<pages)) mainExpansionPage++;
        }

        void DrawTestVictory()
        {
            Fill(new Rect(0,0,canvasWidth,canvasHeight),new Color32(18,28,42,168),0);
            float w=Mathf.Min(350,canvasWidth-28),x=(canvasWidth-w)*.5f,y=canvasHeight*.5f-102;
            Surface(new Rect(x,y,w,204),GoldEdge,Cream,20);
            Text(new Rect(x,y+12,w,42),UiText.Pick("Test complete","Đã thử xong màn")+" "+testId,20,BarkInk,true,TextAnchor.MiddleCenter);
            if(Button(new Rect(x+20,y+62,w-40,52),UiText.Pick("Next level","Màn tiếp theo"),testId<TestMax,true))
            { LoadTestLevel(testId+1); return; }
            if(Button(new Rect(x+20,y+128,w-40,50),UiText.Pick("Select level","Chọn màn"),true)) OpenTestPicker();
        }
    }
}
