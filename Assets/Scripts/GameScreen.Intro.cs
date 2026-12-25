using UnityEngine;

namespace SortStreak
{
    public sealed partial class GameScreen
    {
        private int introStreak;
        private bool hardIntroPending;
        private float introUntil;

        private bool IsHardLevel
        {
            get { return LevelIntro.HasHardTag(flow.CurrentMode, flow.Index); }
        }

        private void StartEntryNotices()
        {
            if (flow.CurrentMode == Mode.Timed || CurrentStats.IntroSeen)
                return;

            CurrentStats.IntroSeen = true;
            introStreak = flow.CurrentMode == Mode.Main ? PlayerPrefs.GetInt(WinStreakKey, 0) : 0;
            hardIntroPending = IsHardLevel;
            if (introStreak > 0)
            {
                overlay = Overlay.EntryStreak;
                introUntil = Time.unscaledTime + 1.8f;
            }
            else
                AdvanceEntryNotice();
        }

        private void AdvanceEntryNotice()
        {
            if (hardIntroPending)
            {
                hardIntroPending = false;
                overlay = Overlay.EntryHard;
                introUntil = Time.unscaledTime + 3f;
            }
            else
                overlay = Overlay.None;
        }

        private string AttemptKey()
        {
            return CompletionKey(flow.Index) + ".Attempts";
        }

        private void RecordHardAttempt(bool won)
        {
            if (!IsHardLevel || CurrentStats.AttemptCounted)
                return;

            CurrentStats.AttemptCounted = true;
            string key = AttemptKey();
            PlayerPrefs.SetInt(key, PlayerPrefs.GetInt(key, 0) + 1);
            if (won)
                PlayerPrefs.SetInt(key + ".Wins", PlayerPrefs.GetInt(key + ".Wins", 0) + 1);
        }

        private void DrawEntryStreak()
        {
            var amber = new Color32(188, 97, 44, 255);
            var peach = new Color32(255, 211, 159, 255);
            Surface(new Rect(26, 192, 368, 350), amber, Cream, 25);
            Surface(new Rect(144, 220, 132, 128), amber, peach, 26);
            Flower(new Rect(109, 260, 44, 44), 3);
            Flower(new Rect(267, 260, 44, 44), 1);
            Text(new Rect(144, 220, 132, 128), introStreak.ToString(), 56, amber, true, TextAnchor.MiddleCenter);
            Text(new Rect(39, 365, 342, 63), "Chuỗi " + introStreak + " trận thắng!", 28, amber,
                true, TextAnchor.MiddleCenter);
            if (Button(new Rect(84, 466, 252, 52), "Tiếp tục", true, true))
                AdvanceEntryNotice();
        }

        private void DrawEntryHard()
        {
            var red = new Color32(174, 44, 67, 255);
            var wine = new Color32(128, 32, 56, 255);
            Surface(new Rect(24, 204, 372, 330), wine, Cream, 24);
            Surface(new Rect(24, 204, 372, 102), wine, red, 24);
            Flower(new Rect(185, 178, 50, 50), 3);
            int tier = flow.CurrentMode == Mode.Main ? LevelIntro.CampaignTier(flow.Index + 1) : 1;
            Text(new Rect(46, 229, 328, 58), UiText.DifficultyLabel(tier), 32, Color.white, true, TextAnchor.MiddleCenter);

            string key = AttemptKey();
            int attempts = PlayerPrefs.GetInt(key, 0);
            int wins = PlayerPrefs.GetInt(key + ".Wins", 0);
            string rate = LevelIntro.FormatRate(wins, attempts);
            string detail = rate == null
                ? "Bạn vượt qua được không?"
                : rate + " lượt chơi đã thắng trên thiết bị này (" + wins + "/" + attempts + ").";
            Text(new Rect(51, 324, 318, 95), detail, 20, Ink, true, TextAnchor.MiddleCenter);
            if (Button(new Rect(84, 458, 252, 52), "Bắt đầu", true, true))
                AdvanceEntryNotice();
        }
    }
}
