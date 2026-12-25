using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SortStreak
{
    [InitializeOnLoad]
    public static class GameplayCapture
    {
        const string Key = "SortStreak.MotionCapture";
        const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Instance;
        static MediaEncoder encoder;
        static GameScreen screen;
        static GameScreen.VerifiedLevel level;
        static int frame, next, previousFrame = -1;
        static EditorWindow owner;
        static void Render()
        {
            if (owner == null) owner = ScriptableObject.CreateInstance<EditorWindow>();
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            var utility = typeof(GUIUtility);
            var prev = RenderTexture.active;
            RenderTexture.active = GameScreen.CaptureRenderTarget;
            GL.Viewport(GameScreen.OverrideViewport);
            GL.Clear(true,true,Color.white);
            utility.GetMethod("BeginContainerFromOwner",flags).Invoke(null,new object[]{owner});
            utility.GetMethod("BeginGUI",flags,null,new[]{typeof(int),typeof(int),typeof(int)},null)
                .Invoke(null,new object[]{(int)EventType.Repaint,owner.GetInstanceID(),0});
            GL.PushMatrix();
            try
            {
                Event.current = new Event { type=EventType.Repaint, mousePosition=new Vector2(-100,-100) };
                GL.LoadPixelMatrix(0,GameScreen.OverrideViewport.width,GameScreen.OverrideViewport.height,0);
                GUI.matrix=Matrix4x4.identity;
                GUI.color=Color.white;
                Call("OnGUI");
            }
            finally
            {
                GL.PopMatrix();
                try { utility.GetMethod("EndGUI",flags).Invoke(null,new object[]{0}); } catch (TargetInvocationException) {}
                utility.GetMethod("EndContainer",flags).Invoke(null,null);
                RenderTexture.active=prev;
            }
        }
        static string output;
        static double deadline;
        static float began = -1f;
        static GameplayCapture()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
                SessionState.SetBool(Key, false);
                deadline = EditorApplication.timeSinceStartup + 90;
                EditorApplication.update += Tick;
            };
        }

        static void CheckScreens()
        {
            int[] widths = {432,432,432,432,540,576,864,960};
            int[] heights = {1008,960,936,768,810,768,540,540};
            for (int i = 0; i < widths.Length; ++i)
            {
                GameScreen.CaptureRenderTarget.Release();
                UnityEngine.Object.DestroyImmediate(GameScreen.CaptureRenderTarget);
                GameScreen.CaptureRenderTarget = new RenderTexture(widths[i],heights[i],24,RenderTextureFormat.ARGB32);
                GameScreen.CaptureRenderTarget.Create();
                GameScreen.OverrideViewport = GameScreen.OverrideSafeArea = new Rect(0,0,widths[i],heights[i]);
                typeof(GameScreen).GetField("reserveGameplayBanner",Flags).SetValue(screen,i == 2);
                UiText.PreviewVietnamese = i % 2 == 0;
                screen.PreviewSkin = i % 3;
                Call("LoadMainExpansion", new[]{7,25,27,29,75,149,198,199}[i]);
                var springs = (RopeSpringSystem)typeof(GameScreen).GetField("ropeSprings",Flags).GetValue(screen);
                springs.ResetAll(16,false);
                Render();
                Call("TriggerVerifiedHint");
                string file = output + "/layout-" + widths[i] + "x" + heights[i] + ".png";
                GameScreen.OnCaptureFrameReady = tex => File.WriteAllBytes(file,tex.EncodeToPNG());
                Render();
            }
            UiText.PreviewVietnamese = null;
            screen.PreviewSkin = -1;
        }

        static void CaptureRewards()
        {
            void Set(string key, object value) => typeof(GameScreen).GetField(key,Flags).SetValue(screen,value);
            void Snap(string name,string overlay)
            {
                Set("overlay",Enum.Parse(typeof(GameScreen).GetNestedType("Overlay",Flags),overlay));
                Render();
                GameScreen.OnCaptureFrameReady = t => File.WriteAllBytes(output+"/"+name+".png",t.EncodeToPNG());
                Render();
            }
            UiText.PreviewVietnamese = true;
            Set("economy", new RewardEconomy(k => k==RewardEconomy.Wallet ? 2400 : 0,(k,v)=>{},()=>{}));
            Call("EnsureUnifiedCampaignLoaded");
            Set("campaignProgress", new CampaignProgress(200,k=>int.Parse(k.Substring(k.LastIndexOf('.')+1))<=157 ? 1 : 0));
            Snap("home","None");
            Snap("calendar","DailyCalendar");
            Set("galleryScene",-1);
            Snap("album","StoryAlbum");
            Set("galleryScene",6);
            Snap("piece","StoryAlbum");
            Set("prizeStart",Time.unscaledTime-1f);
            Set("campaignProgress",new CampaignProgress(200,k=>1));
            Snap("prize","WorldPrize");
            Set("galleryScene",7);
            Snap("world8","StoryAlbum");
            UiText.PreviewVietnamese = null;
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            SessionState.SetBool(Key, true);
            EditorApplication.isPlaying = true;
        }

        static object Call(string name, params object[] args) =>
            typeof(GameScreen).GetMethod(name, Flags).Invoke(screen, args);

        static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Capture timeout");
                EditorApplication.QueuePlayerLoopUpdate();
                if (GameScreen.OnCaptureFrameReady != null || Time.frameCount == previousFrame) return;
                if (frame == 1 && began < 0f) began = Time.unscaledTime;
                if (frame > 1 && Time.unscaledTime - began < (frame - 1) / 30f) return;
                previousFrame = Time.frameCount;
                if (frame % 30 == 0) Debug.Log("[Motion] frame=" + frame + " time=" + Time.unscaledTime);
                if (screen == null)
                {
                    screen = UnityEngine.Object.FindFirstObjectByType<GameScreen>();
                    if (screen == null) return;
                    screen.PreviewWithoutRewards = true;
                    output = "Builds/QA140/" + Application.version;
                    Directory.CreateDirectory(output);

                    GameScreen.CaptureRenderTarget = new RenderTexture(432,768,24,RenderTextureFormat.ARGB32);
                    GameScreen.CaptureRenderTarget.Create();
                    GameScreen.OverrideViewport = GameScreen.OverrideSafeArea = new Rect(0,0,432,768);
                    typeof(GameScreen).GetField("startupDone", Flags).SetValue(screen,true);
                    typeof(GameScreen).GetField("reserveGameplayBanner", Flags).SetValue(screen,false);
                    CaptureRewards();
                    typeof(GameScreen).GetField("overlay",Flags).SetValue(screen,Enum.Parse(typeof(GameScreen).GetNestedType("Overlay",Flags),"None"));
                    var flow = typeof(GameScreen).GetField("flow", Flags).GetValue(screen);
                    flow.GetType().GetMethod("OpenMode", Flags | BindingFlags.Public).Invoke(flow,
                        new[] { Enum.Parse(flow.GetType().Assembly.GetType("SortStreak.Mode"),"Main") });
                    Call("OpenExpansionSource",0);
                    Call("LoadMainExpansion",0);
                    Call("OpenRibbonOffer");
                    UiText.PreviewVietnamese = true;
                    GameScreen.OnCaptureFrameReady = t => File.WriteAllBytes(output+"/offer.png",t.EncodeToPNG());
                    Render();
                    Call("LeaveOverlay");
                    typeof(GameScreen).GetField("economy",Flags).SetValue(screen,
                        new RewardEconomy(k=>k==RewardEconomy.Wallet?1199:0,(k,v)=>{},()=>{}));
                    Call("OpenRibbonOffer");
                    GameScreen.OnCaptureFrameReady = t => File.WriteAllBytes(output+"/insufficient.png",t.EncodeToPNG());
                    Render();
                    Call("LeaveOverlay");
                    UiText.PreviewVietnamese = null;
                    level = ((GameScreen.MainExpansionBank)typeof(GameScreen).GetField("mainExpansion", Flags).GetValue(screen)).levels[0];
                    encoder = new MediaEncoder(output + "/gameplay.mp4", new VideoTrackAttributes {
                        frameRate = new MediaRational(30), width=432, height=768, includeAlpha=false });
                }
                if (frame >= 165)
                {
                    encoder.Dispose();
                    CheckScreens();
                    EditorApplication.update -= Tick;
                    Debug.Log("[Motion] Recorded 165 frames");
                    EditorApplication.Exit(0);
                    return;
                }
                if (frame == 14) Call("AttemptVerified",0,0,1);
                if (next < level.guide.Length && frame == 30 + next * 14)
                {
                    var step = level.guide[next++];
                    Call("AttemptVerified",step.source,step.cut,step.destination);
                }
                GameScreen.OnCaptureFrameReady = tex =>
                {
                    if (frame % 10 == 0) File.WriteAllBytes(output + "/" + frame + ".png",tex.EncodeToPNG());
                    if (!encoder.AddFrame(tex)) throw new IOException("Encoder rejected frame " + frame);
                    frame++;
                };
                Render();
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
