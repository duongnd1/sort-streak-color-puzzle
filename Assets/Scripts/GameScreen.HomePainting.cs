using UnityEngine;

namespace SortStreak
{
    public sealed partial class GameScreen
    {
        static readonly string[] HomeNames = {
            "Đảo Dừa Picnic", "Thung Lũng Dâu Tây", "Vườn Táo Mùa Thu", "Hồ Bánh Kẹo Quả Mọng",
            "Đỉnh Núi Nho Tím", "Làng Cam Quýt Mùa Đông", "Đảo Mây Khinh Khí Cầu", "Rừng Trái Cây Kỳ Diệu"
        };
        static readonly string[] HomeEnglish = {
            "Tropical Coconut Picnic", "Strawberry Windmill Valley", "Autumn Apple Harvest", "Sweet Berry & Candy Lake",
            "Grape Vineyard Peaks", "Winter Citrus Village", "Floating Cloud & Balloon Islands", "Enchanted Fairy Fruit Forest"
        };
        int homeScene = -1;
        Texture2D painting;

        // Pixel coordinates refer to the original 2720 x 1530 sheet, from its top left.
        void HomeSlice(Rect dst,float x,float y,float w,float h)
        {
            GUI.DrawTextureWithTexCoords(dst,homeSheet,new Rect(x/2720f,1-(y+h)/1530f,w/2720f,h/1530f),true);
        }

        Rect DrawHomePainting(int scene,int unlocked,float top,float available)
        {
            if (homeScene != scene)
            {
                homeScene = scene;
                painting = LoadFruitSwipeTex("UI/home_painting_"+scene);
            }
            float s = Mathf.Min(canvasWidth*.88f/864f,(available+22)/970f);
            float left = canvasWidth*.5f-476*s;
            float y = top-22+(available+22-970*s)*.35f-60*s;
            // Snap shared edges together so Unity cannot round adjacent slices apart.
            Rect At(float x,float t,float w,float h) => Rect.MinMaxRect(
                Mathf.Round(left+x*s),Mathf.Round(y+t*s),
                Mathf.Round(left+(x+w)*s),Mathf.Round(y+(t+h)*s));
            Rect frame = At(44,60,864,970);
            string title=UiText.Pick(HomeEnglish[scene],HomeNames[scene]);
            int size=Mathf.RoundToInt(48*s);
            label.fontSize=size;
            float width=label.CalcSize(new GUIContent(title)).x;
            // Keep the curved top rim continuous across the whole title.
            float extra=Mathf.Clamp(width/s-398,0,68);
            float span=398+extra;
            float edge=277-extra*.5f;
            HomeSlice(At(44,194,864,836),44,194,864,836);
            HomeSlice(At(44,60,113,134),44,60,113,134);
            HomeSlice(At(795,60,113,134),795,60,113,134);
            float sourceWidth=638*398/span;
            HomeSlice(At(157,60,638,134),476-sourceWidth*.5f,60,sourceWidth,134);
            HomeSlice(At(edge,101,span,61),273,101,6,61);
            if (width>span*s) size=Mathf.FloorToInt(size*span*s/width);
            CrispStrokeText(At(edge-5,89,span+10,86),title,size,Color.white,new Color32(135,54,9,255));

            // Center crop the portrait paintings to a square, preserving the original proportions.
            if (painting)
            {
                float h=(float)painting.width/painting.height;
                for(int i=0;i<unlocked;i++)
                {
                    int piece=StoryProgress.PieceAt(scene,25,i);
                    int col=piece%5,row=piece/5;
                    Rect tile=At(123+142*col,205+142*row,138,138);
                    Rect uv=new Rect(col*.2f,(1-h)*.5f+(4-row)*h*.2f,.2f,h*.2f);
                    AnimatePiece(ref tile,scene,piece,unlocked,25);
                    GUI.DrawTextureWithTexCoords(tile,painting,uv,false);
                }
            }
            Color outline=new Color32(120,67,28,255);
            if(unlocked==0)
                HomeSlice(At(414,942,123,59),394,942,12,59);
            else if(unlocked<25)
            {
                HomeSlice(At(299,914,354,113),1162,1083,390,130);
                HomeSlice(At(410,939,132,64),1268,1112,12,74);
                outline=new Color32(18,82,5,255);
            }
            else
            {
                HomeSlice(At(257,907,438,125),1666,1083,404,130);
                HomeSlice(At(314,946,324,50),1717,1124,4,52);
            }
            string progress=unlocked==25 ? UiText.Pick("25/25 Complete!","25/25 Hoàn Thành!") : cachedSceneCountLabel;
            CrispStrokeText(At(264,925,424,90),progress,Mathf.RoundToInt((unlocked==25?33:48)*s),Color.white,outline);
            return frame;
        }
    }
}
