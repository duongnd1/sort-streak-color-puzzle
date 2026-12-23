using System;
using UnityEngine;

namespace SortStreak
{
    public sealed partial class GameScreen
    {
        [SerializeField] private RewardedVideoSource rewardedVideo;
        private RewardedSpin rewardedSpin;
        private string rewardedKey;
        private int editorRewardTicket;
        private string adNotice;

        private bool RewardedVideoReady
        {
            get
            {
#if UNITY_EDITOR
                return true;
#else
                return rewardedVideo != null && rewardedVideo.IsReady;
#endif
            }
        }

        private void PrepareVictoryAd(bool eligible)
        {
            rewardedKey = eligible ? CompletionKey(flow.Index) + ".AdCoins" : null;
            rewardedSpin = eligible && !PlayerPrefs.HasKey(rewardedKey) ? new RewardedSpin(UnityEngine.Random.Range(0, 100)) : null;
            adNotice = "";
        }

        private void DrawVictoryAd()
        {
            if (rewardedSpin == null) return;

            Rect button = new Rect(51, 573, 318, 49);
            int coins = rewardedSpin.OfferedCoins;
            if (rewardedSpin.Claimed)
            {
                Surface(button, GoldEdge, Honey, 15);
                Text(button, "+" + coins + " xu   ·   Đã nhận", 21, Ink, true, TextAnchor.MiddleCenter);
                return;
            }

            bool ready = RewardedVideoReady && !rewardedSpin.Waiting;
            bool great = coins == 25;
            var face = great ? new Color32(170, 33, 149, 255) : new Color32(113, 54, 173, 255);
            Surface(button, great ? Honey : Cream, ready ? (Color)face : Cocoa, 15);
            string prize = (great ? "GREAT  ·  " : "") + "+" + coins + " xu";
            Text(new Rect(button.x + 4, button.y + 1, button.width - 8, 24), prize, 19,
                great ? Honey : Color.white, true, TextAnchor.MiddleCenter);

#if UNITY_EDITOR
            string label = "Xem quảng cáo thử để nhận";
#else
            string label = "Xem quảng cáo để nhận";
#endif
            if (!ready)
                label = rewardedSpin.Waiting ? "Đang xem quảng cáo…" : "Quảng cáo chưa sẵn sàng";
            else if (!string.IsNullOrEmpty(adNotice))
                label = adNotice;

            Text(new Rect(button.x + 4, button.y + 25, button.width - 8, 20), label, 13,
                Color.white, false, TextAnchor.MiddleCenter);
            if (ready && GUI.Button(button, GUIContent.none, GUIStyle.none))
                StartVictoryAd();
        }

        private void StartVictoryAd()
        {
            RewardedSpin spin = rewardedSpin;
            string key = rewardedKey;
            int ticket;
            if (!RewardedVideoReady || !spin.TryBegin(out ticket))
                return;

            adNotice = "";
#if UNITY_EDITOR
            editorRewardTicket = ticket;
            overlay = Overlay.TestRewardedVideo;
#else
            try
            {
                rewardedVideo.Show(earned => { if (this != null) FinishVictoryAd(spin, key, ticket, earned); });
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                FinishVictoryAd(spin, key, ticket, false);
            }
#endif
        }

        private void FinishVictoryAd(RewardedSpin spin, string key, int ticket, bool earned)
        {
            if (!spin.Complete(ticket, earned))
                return;

            if (earned && !PlayerPrefs.HasKey(key))
            {
                PlayerPrefs.SetInt(key, spin.OfferedCoins);
                PlayerPrefs.SetInt(RewardKey, PlayerPrefs.GetInt(RewardKey, 0) + spin.OfferedCoins);
                PlayerPrefs.Save();
            }

            if (spin != rewardedSpin)
                return;

            if (!earned)
                adNotice = "Chưa xem xong. Bạn có thể thử lại.";
        }

        private void DrawTestRewardedVideo()
        {
            PanelTitle("Quảng cáo thử", "Mô phỏng trong Unity Editor");
            Text(new Rect(44, 306, 332, 55), "Quà đã mở: +" + rewardedSpin.OfferedCoins + " xu",
                24, Ink, true, TextAnchor.MiddleCenter);
            if (Primary("Xem xong video"))
                CloseTestRewardedVideo(true);
            else if (Secondary("Đóng video"))
                CloseTestRewardedVideo(false);
        }

        private void CloseTestRewardedVideo(bool earned)
        {
            if(specialAd!=null) { overlay=Overlay.None; FinishSpecialAd(specialAd,earned); return; }
            FinishVictoryAd(rewardedSpin, rewardedKey, editorRewardTicket, earned);
            overlay = Overlay.Result;
        }
    }
}
