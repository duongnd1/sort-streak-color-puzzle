using System;
using System.Collections.Generic;
using UnityEngine;

namespace SortStreak
{
    public sealed partial class GameScreen
    {
        const string SeasonKey = "SortStreak.Rank.Season";
        const string RankHints = RewardEconomy.HintStock;
        const string RankEverPlayed = "SortStreak.Rank.EverPlayed";
        bool rankIntroduction, rankAnnouncement, rankFirstSeason, rankMatchRequested;
        float introShownAt, introClosingAt;
        bool RankSessionPending => rankIntroduction || rankAnnouncement || radarStart>=0 ||
            (season!=null && (!season.guided || season.finalPosition>0));
        RankSeason season;
        RankBot[] opponents;
        int[] rankOrder, rankScores;
        readonly int[] rankMinutes = new int[RankRules.BotCount];
        const string RecordKey="SortStreak.MainBestWinStreak";
        readonly int[] displayWins=new int[RankRules.BotCount+1];
        bool showOpponentWins;
        int shownAtSecond=-1;
        string rankRound, rankEvent;
        int rankBase, rankAward, rankBefore, rankAfter, rankColor = -1;
        int rankAnimation;
        float rankClosingAt=-1;
        int rankSecond = -1;
        float rankScroll;
        bool rankLoaded;
        static long RankNow => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        // The campaign index is zero-based. Clearing 15 opens level 16.
        bool RankUnlocked => AllowRewards && NextUnifiedLevelIndex() + 1 >= RankUnlockConfig.Level;

        void StoreSeason()
        {
            PlayerPrefs.SetString(SeasonKey,JsonUtility.ToJson(season));
            PlayerPrefs.Save();
        }

        bool EnsureSeason()
        {
            if (!RankUnlocked) return false;
            if (!rankLoaded)
            {
                rankLoaded = true;
                string json = PlayerPrefs.GetString(SeasonKey,"");
                if (json.Length > 0) season = JsonUtility.FromJson<RankSeason>(json);
                // JsonUtility turns a null array into [] on a save/load round trip.
                if (season != null && season.streakScores != null && season.streakScores.Length != RankRules.BotCount)
                    season.streakScores = null;
            }
            long now = RankNow;
            if (season != null && !season.ClockValid(now)) return false;
            if (IsModernBackendActive && season != null && !season.claimed)
            {
                // Preserve existing points when migrating from a multi-day event.
                long midnight = RankSeason.NextMidnight(DateTimeOffset.Now);
                if (season.end > midnight)
                {
                    season.end = midnight;
                    StoreSeason();
                }
                if (now >= season.end)
                {
                    if (season.finalPosition == 0)
                    {
                        RefreshScores(now,true);
                        if (!season.FreezeResult(now,rankScores)) return false;
                    }
                    ClaimSeason(false);
                    if (!season.claimed) return false;
                }
            }
            if (season == null || season.claimed)
            {
                var timing = (RankSeason.Timing)Mathf.Clamp(PlayerPrefs.GetInt("SortStreak.Rank.Timing"),0,2);
                season = IsModernBackendActive
                    ? RankSeason.CreateDaily(DateTimeOffset.Now, season)
                    : RankSeason.Create(DateTimeOffset.Now,timing,season);
                opponents = null;
                rankSecond = -1;
                StoreSeason();
            }
            if (!season.pending && now >= season.end && season.finalPosition == 0)
            {
                RefreshScores(now,true);
                if (season.FreezeResult(now,rankScores)) StoreSeason();
            }
            return true;
        }

        void OpenSeason()
        {
            if (season.guided || rankIntroduction || rankAnnouncement || season.finalPosition!=0) return;
            rankFirstSeason=PlayerPrefs.GetInt(RankEverPlayed)==0;
            rankMatchRequested=PlayerPrefs.GetInt("SortStreak.Rank.Match")==1;
            rankIntroduction=rankFirstSeason;
            introShownAt=Time.unscaledTime;
            introClosingAt=-1;
            if (!rankIntroduction || !rankMatchRequested) ActivateSeason();
        }

        void ActivateSeason()
        {
            var mode=(RankSeason.Collect)Mathf.Clamp(PlayerPrefs.GetInt("SortStreak.Rank.Collect"),0,2);
            if (!season.Begin(RankNow,mode,rankMatchRequested)) return;
            string country=PlayerCountry();
            if (SelectCountryRoster(season,country)) PlayerPrefs.SetString(CountrySetting,country);
            PlayerPrefs.SetInt(RankEverPlayed,1);
            StoreSeason();
            if (season.matched) StartRadar();
            else rankAnnouncement=true;
        }

        void CompleteIntroduction()
        {
            rankIntroduction=false;
            if (rankMatchRequested && !season.guided) ActivateSeason();
        }

        void CloseAnnouncement(bool beforePlay,bool open)
        {
            rankAnnouncement=false;
            if (beforePlay) { BeginRankRound(); return; }
            if (!open)
            {
                if (flow.CurrentPage==Page.Rank) flow.Back();
                return;
            }
            if (!rankFirstSeason && season.timing!=RankSeason.Timing.Local48)
            {
                flow.OpenMode(Mode.Main);
                OpenExpansionSource(0);
                PlayNext(NextUnifiedLevelIndex());
                return;
            }
            rankScroll=0;
            browseTier=0;
            flow.OpenRank();
        }

        bool HandleRankBack()
        {
            if (rankIntroduction) { CompleteIntroduction(); return true; }
            if (radarStart>=0) { FinishRadar(InCampaign); return true; }
            if (rankAnnouncement) { CloseAnnouncement(InCampaign,false); return true; }
            return season!=null && season.finalPosition>0 && (flow.CurrentPage==Page.Home || flow.CurrentPage==Page.Rank);
        }

        void RefreshScores(long now, bool force = false)
        {
            int seconds = season.BotSeconds(now);
            if (!force && seconds == rankSecond) return;
            rankSecond = seconds;
            shownAtSecond=-1;
            if (opponents == null)
            {
                opponents = RankBot.Generate(season.id,season.tier);
                season.RestoreBots(opponents);
                RestoreCountryRoster();
            }
            if (rankScores == null || rankScores.Length != opponents.Length)
                rankScores = new int[opponents.Length];
            bool hasStreakScores = season.streakScores != null && season.streakScores.Length >= opponents.Length;
            for (int i=0;i<opponents.Length;i++)
                rankScores[i] = !hasStreakScores ?
                    opponents[i].Score(seconds,season.collect == RankSeason.Collect.ColumnCount) : season.streakScores[i];
            rankOrder = RankRules.Order(season.score,rankScores);
            season.OnlineStatus(opponents,rankOrder,seconds,rankMinutes);
        }

        void RefreshDisplayStreaks()
        {
            if (shownAtSecond==rankSecond) return;
            shownAtSecond=rankSecond;
            showOpponentWins=PlayerPrefs.GetInt("SortStreak.Rank.OpponentStreak")==1;
            if (!showOpponentWins) return;
            if (season.streakDisplay==null) season.streakDisplay=new RankStreakDisplay();
            displayWins[0]=PlayerPrefs.GetInt(WinStreakKey);
            if (season.streakDisplay.Prepare(opponents,rankSecond,displayWins[0],PlayerPrefs.GetInt(RecordKey)))
                StoreSeason();
            for (int i=0;i<opponents.Length;i++)
                displayWins[i+1]=season.streakDisplay.Read(opponents[i],i,rankSecond);
        }

        bool ReplaceRankHint => Experiments.Read("prop_replace")=="hint" && NextUnifiedLevelIndex()>=1;
        string RankPropText(int amount) => ReplaceRankHint && amount>0 ? UiText.Pick("1 Fill Pot","1 Đầy giỏ") : amount+" "+UiText.Hint;
        void ClaimSeason(bool startNext = true)
        {
            if (season == null || season.claimed || season.finalPosition < 1 ||
                !season.ClockValid(RankNow) || RankNow < season.end) return;
            var prize = season.Reward();
            PlayerPrefs.SetInt(RewardKey,Economy.Balance + prize.coins);
            if(ReplaceRankHint && prize.hints>0) PlayerPrefs.SetInt(RewardEconomy.FillStock,Economy.Fills+1);
            else PlayerPrefs.SetInt(RankHints,Economy.Hints+prize.hints);
            season.claimed = true;
            StoreSeason();
            if (startNext) EnsureSeason();
        }

        void BeginRankRound()
        {
            rankAward = rankBase = 0;
            rankFlightStart = -1;
            rankClosingAt=-1;
            finishStart = -1;
            rankFinishClosed = rankLanded = false;
            rankArrivals = 0;
            rankColor = -1;
            rankEvent = rankRound = null;
            if (!InCampaign || CurrentLevelId < RankUnlockConfig.Level) return;
            if (IsModernBackendActive) EnsureModernRankSeasonReady();
            else if (!EnsureSeason()) return;
            if (season == null || !season.Active(RankNow)) return;
            rankEvent = season.id;
            rankRound = Guid.NewGuid().ToString("N");
            RefreshScores(RankNow,true);
            rankBefore = Array.IndexOf(rankOrder,-1)+1;
            if(resumeRound!=null && resumeRound.rankEvent==rankEvent && !string.IsNullOrEmpty(resumeRound.rankRound))
            {
                rankRound=resumeRound.rankRound;
                rankBase=resumeRound.rankBase;
                rankColor=resumeRound.rankColor;
                return;
            }
            int capacity = 0;
            if (season.item >= 0)
            {
                var data = PlayingLevel.board;
                var targets = new Dictionary<int,int>();
                var totals = new Dictionary<int,int>();
                foreach (var columns in new[]{data.Ropes,data.Queue})
                {
                    if (columns == null) continue;
                    foreach (var rope in columns)
                    {
                        if (rope == null) continue;
                        if (rope.Target >= 0)
                            targets[rope.Target] = targets.ContainsKey(rope.Target) ? -1 : rope.Capacity;
                        if (rope.Flowers != null)
                            foreach (int color in rope.Flowers)
                                totals[color] = totals.ContainsKey(color) ? totals[color]+1 : 1;
                    }
                }
                int eligible = 0;
                foreach (var pair in targets)
                    if (pair.Key != sunColor && pair.Key != verifiedEventColor && pair.Value > 0 &&
                        totals.TryGetValue(pair.Key,out int total) && total == pair.Value &&
                        UnityEngine.Random.Range(0,++eligible)==0)
                    {
                        rankColor = pair.Key;
                        capacity = pair.Value;
                    }

                // Prefer a visible box and reindeer for the lesson. Repeated targets
                // can have several boxes, so count the items across the whole board.
                if (IsModernBackendActive && (rankColor < 0 || CurrentLevelId == RankUnlockConfig.DefaultLevel))
                {
                    var visible = new HashSet<int>();
                    foreach (int slot in verifiedOrder)
                    {
                        var rope = verifiedPreview.Get(slot);
                        if (rope == null) continue;
                        for (int i = 0; i < rope.Count; i++)
                            if (!rope.IsCovered(i)) visible.Add(rope.At(i));
                    }
                    foreach (int slot in verifiedOrder)
                    {
                        var rope = verifiedPreview.Get(slot);
                        if (rope == null || rope.Target < 0 || rope.Target == sunColor || rope.Target == verifiedEventColor ||
                            !totals.TryGetValue(rope.Target,out int amount)) continue;
                        if (rankColor >= 0 && !visible.Contains(rope.Target)) continue;
                        rankColor = rope.Target;
                        capacity = amount;
                        if (visible.Contains(rankColor)) break;
                    }
                }
            }
            rankBase = IsModernBackendActive ? capacity : season.BasePoints(verifiedPreview.Goal,capacity);
            if (season.timing!=RankSeason.Timing.Local48)
            {
                season.PrepareCompetition(rankRound,rankBase,season.BotSeconds(RankNow),opponents,rankOrder,rankScores);
                StoreSeason();
            }
        }

        void CommitRankWin(bool persist=true)
        {
            if (rankEvent == null || season == null || rankAward > 0) return;
            if (IsModernBackendActive && (RankNow >= season.end || rankEvent != season.id))
            {
                // A level spanning midnight belongs to the day the player wins.
                EnsureModernRankSeasonReady();
                if (season == null || !season.Active(RankNow)) return;
                rankEvent = season.id;
                rankBefore = Array.IndexOf(rankOrder,-1)+1;
            }
            long now = RankNow;
            RefreshScores(now,true);
            var mode = IsModernBackendActive ? RankRules.BreakMode.Disabled : (RankRules.BreakMode)Mathf.Clamp(PlayerPrefs.GetInt("SortStreak.Rank.Streak"),0,2);
            uint seed = 5381;
            foreach (char ch in rankEvent + rankRound) seed = unchecked(seed*33 + ch);
            var rng = new RankRandom(seed);
            rankAward = season.Win(now,rankEvent,rankRound,rankBase,mode,rankScores,rng);
            if (rankAward <= 0) return;
            rankAnimation=Mathf.Clamp(PlayerPrefs.GetInt("SortStreak.Rank.Animation"),0,2);
            season.Materialize(season.BotSeconds(now),true);
            season.CatchUp(opponents,rankScores,rankBefore,rankAward,season.BotSeconds(now),rng);
            RefreshScores(now,true);
            rankAfter = Array.IndexOf(rankOrder,-1)+1;
            season.RecordFinish(rankBefore,rankAfter);
            if(persist) StoreSeason();
        }

        void BreakRankStreak()
        {
            if (AllowRewards && InCampaign && !verifiedPreview.Won && PlayerPrefs.GetInt(WinStreakKey)>0)
            {
                PlayerPrefs.SetInt(WinStreakKey,0);
                PlayerPrefs.Save();
            }
            if (rankEvent == null || season == null || rankAward != 0 || rankEvent != season.id ||
                !season.Active(RankNow) || season.wins == 0) return;
            season.wins = 0;
            StoreSeason();
        }
    }
}
