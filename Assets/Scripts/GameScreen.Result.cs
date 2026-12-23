using System;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace SortStreak
{
    public sealed partial class GameScreen
    {
        private sealed class RunStats
        {
            internal float Seconds;
            internal int Moves;
            internal bool IntroSeen;
            internal bool AttemptCounted;
        }

        private const string WinStreakKey = "SortStreak.MainWinStreak";
        private const int GiftInterval = 10;
        private const int GiftCoins = 10;
        private readonly ConditionalWeakTable<Board, RunStats> runStats = new ConditionalWeakTable<Board, RunStats>();
        private RunStats CurrentStats { get { return runStats.GetValue(board, key => new RunStats()); } }
        private Texture2D finishCart;
        private float resultOpenedAt = -1;
        private bool milestoneThisRound;
        private RoundRanks resultRanks;

        private void RecordRoundRanking()
        {
            string key = flow.CurrentMode == Mode.Daily ? "SortStreak.Ranking.Daily." + flow.Level.Name
                : CompletionKey(flow.Index) + ".Ranking";
            int streak = flow.CurrentMode == Mode.Main ? PlayerPrefs.GetInt(WinStreakKey, 0) : 0;
            int seconds = Mathf.Max(0, Mathf.FloorToInt(CurrentStats.Seconds));
            PlayerPrefs.SetString(key, RoundRanking.Record(PlayerPrefs.GetString(key, ""), seconds,
                CurrentStats.Moves, streak, out resultRanks));
        }

        private string RankLabel(int rank)
        {
            return resultRanks.Samples > 1 ? "#" + rank + "/" + resultRanks.Samples : "";
        }

        private void OnMainClear()
        {
            PlayerPrefs.SetInt(WinStreakKey, PlayerPrefs.GetInt(WinStreakKey, 0) + 1);
            mainClears = -1;
            milestoneThisRound = MainClears > 0 && MainClears % GiftInterval == 0;
            if (milestoneThisRound)
                PlayerPrefs.SetInt(RewardKey, PlayerPrefs.GetInt(RewardKey, 0) + GiftCoins);
        }

        private void DrawResult()
        {
            bool timed = flow.CurrentMode == Mode.Timed;
            bool main = flow.CurrentMode == Mode.Main;
            bool hasNext = !timed && flow.Index + 1 < flow.Count;
            if (resultOpenedAt < 0)
                resultOpenedAt = Time.unscaledTime;

            DrawResultConfetti(Time.unscaledTime - resultOpenedAt);
            var heading = new Rect(24, 38, 372, 76);
            Text(new Rect(heading.x, heading.y + 4, heading.width, heading.height),
                timed ? "Run complete!" : "Brilliant bloom!", 39, PlayBlue, true, TextAnchor.MiddleCenter);
            Text(heading, timed ? "Run complete!" : "Brilliant bloom!", 39, Color.white, true, TextAnchor.MiddleCenter);

            if (finishCart == null)
            {
                EnsureApkArt();
                finishCart = fsVictoryCart != null ? fsVictoryCart : Resources.Load<Texture2D>("Art/FinishFlowerCart");
            }
            if (finishCart != null)
                GUI.DrawTexture(new Rect(20, 108, 380, 236), finishCart, ScaleMode.ScaleToFit, true);

            DrawResultStat(new Rect(25, 347, 116, 85), "Thời gian",
                FormatRoundTime(timed ? TimedDuration - timeLeft : CurrentStats.Seconds),
                timed ? "" : RankLabel(resultRanks.Time));
            DrawResultStat(new Rect(152, 347, 116, 85), timed ? "Số chậu" : "Số bước",
                (timed ? resultCups : CurrentStats.Moves).ToString(), timed ? "" : RankLabel(resultRanks.Moves));
            DrawResultStat(new Rect(279, 347, 116, 85), timed ? "Kỷ lục" : main ? "Chuỗi thắng" : "Số chậu",
                (timed ? PlayerPrefs.GetInt(BestKey, 0) : main ? PlayerPrefs.GetInt(WinStreakKey, 0) : resultCups).ToString(),
                main ? RankLabel(resultRanks.Streak) : "");

            string feedback;
            if (timed)
                feedback = "Timed Endless";
            else if (resultRanks.Samples > 1)
                feedback = "Xếp hạng cá nhân · " + resultRanks.Samples + " lượt thắng của màn này";
            else
                feedback = "Đã ghi kết quả đầu tiên. Chơi lại để so sánh.";
            if (ShowsIq)
                feedback += "   ·   IQ " + CurrentIq.Score;
            Text(new Rect(33, 437, 354, 55), feedback, 17, Color.white, true, TextAnchor.MiddleCenter);

            if (main)
                DrawGiftProgress();

            DrawVictoryAd();
            bool canContinue = rewardedSpin == null || !rewardedSpin.Waiting;
            if (Button(new Rect(51, 633, 318, 53), timed ? "Play again" : hasNext ? "Next level" : "Done", canContinue, true))
            {
                ContinueAfterResult(true);
                return;
            }

            if (Button(new Rect(114, 691, 192, 37), flow.BoardReturn == Page.Home ? "Home" : ModeName(flow.CurrentMode), canContinue))
                ContinueAfterResult(false);
        }

        private static string FormatRoundTime(float elapsed)
        {
            int seconds = Mathf.Max(0, Mathf.FloorToInt(elapsed));
            return (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00");
        }

        private void DrawResultStat(Rect rect, string title, string value, string rank)
        {
            Surface(rect, PlayBlue, SkyBlue, 15);
            Text(new Rect(rect.x + 3, rect.y + 3, rect.width - 6, 27), title, 15,
                Color.white, true, TextAnchor.MiddleCenter);
            Rect body = new Rect(rect.x + 4, rect.y + 32, rect.width - 8, 52);
            Fill(body, Cream, 11);
            if (rank.Length == 0)
                Text(body, value, 25, Ink, true, TextAnchor.MiddleCenter);
            else
            {
                Text(new Rect(body.x, body.y, body.width, 31), value, 24, Ink, true, TextAnchor.MiddleCenter);
                Text(new Rect(body.x, body.y + 29, body.width, 20), rank, 13, PlayBlue, true, TextAnchor.MiddleCenter);
            }
        }

        private void DrawGiftProgress()
        {
            int remainingLevels = flow.MainCount - MainClears;
            int progress = milestoneThisRound ? GiftInterval : MainClears % GiftInterval;
            int toGift = GiftInterval - progress;
            Surface(new Rect(39, 502, 306, 28), PlayBlue, new Color32(39, 63, 88, 255), 8);
            for (int i = 0; i < GiftInterval; i++)
                Fill(new Rect(45 + i * 30, 508, 26, 16), i < progress ? Honey : (Color)new Color32(20, 35, 49, 255), 4);
            Surface(new Rect(352, 496, 30, 34), GoldEdge, new Color32(235, 97, 99, 255), 7);
            Fill(new Rect(363, 496, 8, 34), Honey, 3);
            Fill(new Rect(351, 501, 32, 7), Honey, 3);

            string detail = milestoneThisRound ? "Đạt mốc quà   ·   +" + GiftCoins + " xu"
                : remainingLevels == 0 ? "Đã hoàn thành Main Level"
                : toGift > remainingLevels ? "Còn " + remainingLevels + " màn để hoàn thành"
                : "Hoàn thành thêm " + toGift + " màn để nhận quà";
            Text(new Rect(29, 537, 362, 29), detail, 15, Color.white, true, TextAnchor.MiddleCenter);
        }

        private void DrawResultConfetti(float elapsed)
        {
            if (elapsed > 2.4f)
                return;
            for (int i = 0; i < 22; i++)
            {
                float x = 14 + (i * 97 % 389) + Mathf.Sin(i + elapsed * 4) * 10;
                float y = -36 - i * 7 + elapsed * (91 + i % 5 * 14);
                if (y < 0 || x < 0 || x + 7 > Width)
                    continue;
                Color dot = Colors[i % Colors.Length];
                dot.a = Mathf.Clamp01((2.4f - elapsed) * 2);
                Fill(new Rect(x, y, 5 + i % 3, 9), dot, 3);
            }
        }
    }
}
