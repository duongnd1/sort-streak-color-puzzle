using System;
using System.Collections.Generic;
using UnityEngine;

namespace SortStreak.Polish
{
    public enum FinishBadgeKind
    {
        None = 0,
        B = 1,
        A = 2,
        S = 3,
        Rise = 4
    }

    public struct FinishAdRewardEntry
    {
        public string Kind;   // "coins", "undo", "hint", "rope"
        public int Count;
        public int Weight;
        public string Tier;   // "normal", "nice", "great", "lucky"
    }

    public struct FinishEvaluation
    {
        public string PraiseTitle;
        public string EncouragementRichText;
        public bool ReplaceStepsWithIq;
        public FinishBadgeKind TimeBadge;
        public FinishBadgeKind SecondBadge; // Steps or IQ
        public FinishBadgeKind StreakBadge;
        public float TimePct;
        public float StepsPct;
        public float StreakPct;
    }

    /// <summary>
    /// 1:1 port of Godot result_percentile_bank.gd + complete_encourage_text_picker.gd + finish_ad_reward_table.gd.
    /// Reads Resources/Finish/result_percentile_bank_2_0.json when present and persists personal bests for Rise badges.
    /// </summary>
    public static class GodotFinishRatings
    {
        // Exact Godot reward_layer.gd TITLE_PRAISE_KEYS (12 praise keys in translations.*.translation)
        public static readonly string[] PraiseKeys =
        {
            "FINISH_PRAISE_EXCELLENT", "FINISH_PRAISE_AMAZING", "FINISH_PRAISE_FANTASTIC", "FINISH_PRAISE_BRILLIANT",
            "FINISH_PRAISE_PERFECT", "FINISH_PRAISE_FLAWLESS", "FINISH_PRAISE_OUTSTANDING", "FINISH_PRAISE_SUPERB",
            "FINISH_PRAISE_AWESOME", "FINISH_PRAISE_IMPRESSIVE", "FINISH_PRAISE_UNSTOPPABLE", "FINISH_PRAISE_ON_FIRE"
        };

        public static readonly string[] PraiseTitles =
        {
            "EXCELLENT!", "AMAZING!", "FANTASTIC!", "BRILLIANT!",
            "PERFECT!", "FLAWLESS!", "OUTSTANDING!", "SUPERB!",
            "AWESOME!", "IMPRESSIVE!", "UNSTOPPABLE!", "ON FIRE!"
        };

        // Exact Godot reward_layer.gd 3-tier difficulty color themes
        public static readonly Color NormalTop = Color.white;
        public static readonly Color NormalBot = new Color(0.68f, 0.88f, 1.00f, 1f);
        public static readonly Color NormalOutline = new Color(0.04f, 0.32f, 0.80f, 1f);

        public static readonly Color HardTop = new Color(1.00f, 0.96f, 0.47f, 1f);
        public static readonly Color HardBot = new Color(1.00f, 0.64f, 0.36f, 1f);
        public static readonly Color HardOutline = new Color(0.76f, 0.22f, 0.20f, 1f);

        public static readonly Color SuperHardTop = new Color(0.96f, 0.87f, 1.00f, 1f);
        public static readonly Color SuperHardBot = new Color(0.77f, 0.54f, 0.96f, 1f);
        public static readonly Color SuperHardOutline = new Color(0.38f, 0.16f, 0.66f, 1f);

        // Exact Godot finish_ad_reward_table.gd weighted entries
        public static readonly FinishAdRewardEntry[] AdRewardEntries =
        {
            new FinishAdRewardEntry { Kind = "coins", Count = 1200, Weight = 10, Tier = "normal" },
            new FinishAdRewardEntry { Kind = "coins", Count = 1500, Weight = 10, Tier = "nice" },
            new FinishAdRewardEntry { Kind = "coins", Count = 2000, Weight = 10, Tier = "lucky" },
            new FinishAdRewardEntry { Kind = "undo",  Count = 2,    Weight = 5,  Tier = "normal" },
            new FinishAdRewardEntry { Kind = "undo",  Count = 2,    Weight = 10, Tier = "nice" },
            new FinishAdRewardEntry { Kind = "undo",  Count = 2,    Weight = 10, Tier = "lucky" },
            new FinishAdRewardEntry { Kind = "hint",  Count = 2,    Weight = 5,  Tier = "normal" },
            new FinishAdRewardEntry { Kind = "hint",  Count = 2,    Weight = 10, Tier = "nice" },
            new FinishAdRewardEntry { Kind = "hint",  Count = 2,    Weight = 10, Tier = "lucky" },
            new FinishAdRewardEntry { Kind = "rope",  Count = 2,    Weight = 5,  Tier = "nice" },
            new FinishAdRewardEntry { Kind = "rope",  Count = 2,    Weight = 15, Tier = "lucky" },
        };

        private static bool _bankLoaded;
        private static float[] _percentiles;
        private static readonly Dictionary<int, float[]> TimeTable = new Dictionary<int, float[]>();
        private static readonly Dictionary<int, float[]> StepTable = new Dictionary<int, float[]>();
        private static float[] _streakTable;

        private const string BestTimeKeyPrefix = "SortStreak.FinishBestTime.";
        private const string BestMovesKeyPrefix = "SortStreak.FinishBestMoves.";
        private const string BestStreakKey = "SortStreak.FinishBestStreak";

        public static FinishAdRewardEntry DrawAdReward() => DrawAdReward(999);

        /// <summary>
        /// Exact 1:1 Godot finish_ad_reward_table.gd: filters out booster types whose unlock level
        /// has not been reached yet (undo=2, hint=3, rope=5) and re-normalizes remaining weights.
        /// </summary>
        public static FinishAdRewardEntry DrawAdReward(int currentLevel)
        {
            int total = 0;
            for (int i = 0; i < AdRewardEntries.Length; i++)
            {
                if (IsAdRewardEntryUnlocked(AdRewardEntries[i].Kind, currentLevel))
                    total += AdRewardEntries[i].Weight;
            }
            if (total <= 0) return AdRewardEntries[0];

            int ticket = UnityEngine.Random.Range(0, total);
            int acc = 0;
            for (int i = 0; i < AdRewardEntries.Length; i++)
            {
                if (!IsAdRewardEntryUnlocked(AdRewardEntries[i].Kind, currentLevel)) continue;
                acc += AdRewardEntries[i].Weight;
                if (ticket < acc)
                {
                    var e = AdRewardEntries[i];
                    if (e.Tier == "nice" && UnityEngine.Random.value > 0.5f)
                        e.Tier = "great";
                    return e;
                }
            }
            return AdRewardEntries[0];
        }

        private static bool IsAdRewardEntryUnlocked(string kind, int currentLevel)
        {
            switch (kind)
            {
                case "undo": return currentLevel >= 2;
                case "hint": return currentLevel >= 3;
                case "rope": return currentLevel >= 5;
                default: return true; // coins always unlocked
            }
        }

        internal static float TimePercentile(int itemCount, float seconds, int baskets)
        {
            EnsureBankLoaded();
            float result = LookupTable(TimeTable, itemCount, seconds, true);
            if (result >= 0f) return result;
            float par = Mathf.Max(22f, baskets * 9.5f);
            return Mathf.Clamp(Mathf.Round(96f - Mathf.Max(0f, (seconds - par * 0.55f) / par) * 65f), 25f, 99f);
        }

        public static FinishEvaluation Evaluate(int levelId, int targetBaskets, int seconds, int moves, int streak, int iqScore, BoardVisualTheme theme, bool previewMode = false, bool forceRiseBadge = false, int itemCount = 0)
        {
            EnsureBankLoaded();
            int keyCount = Mathf.Clamp(targetBaskets > 0 ? targetBaskets : 8, 3, 24);
            int safeSeconds = Mathf.Max(5, seconds);
            int safeMoves = Mathf.Max(1, moves);
            int safeStreak = Mathf.Max(1, streak);

            float timePct = TimePercentile(itemCount > 0 ? itemCount : keyCount, safeSeconds, keyCount);
            float stepsPct = LookupTable(StepTable, keyCount, safeMoves, true);
            float streakPct = LookupThresholds(_streakTable, safeStreak, false);

            // Graceful heuristic fallback when a target basket count is outside the Godot bank
            if (stepsPct < 0f)
            {
                float parMoves = Mathf.Max(8f, keyCount * 3.8f);
                stepsPct = Mathf.Clamp(Mathf.Round(96f - Mathf.Max(0f, (safeMoves - parMoves * 0.6f) / parMoves) * 65f), 25f, 99f);
            }
            if (streakPct < 0f)
            {
                streakPct = safeStreak >= 10 ? 95f : (safeStreak >= 5 ? 82f : (safeStreak >= 3 ? 68f : (safeStreak >= 2 ? 52f : 40f)));
            }

            // Personal-best improvement check -> triggers genuine Godot animated "Rise" badge
            // In previewMode, never mutate real player PlayerPrefs records!
            bool timeImproved = false;
            bool movesImproved = false;
            bool streakImproved = false;
            if (previewMode)
            {
                streakImproved = forceRiseBadge;
            }
            else
            {
                string tKey = BestTimeKeyPrefix + keyCount;
                string mKey = BestMovesKeyPrefix + keyCount;
                int prevBestTime = PlayerPrefs.GetInt(tKey, 0);
                int prevBestMoves = PlayerPrefs.GetInt(mKey, 0);
                int prevBestStreak = PlayerPrefs.GetInt(BestStreakKey, 0);

                timeImproved = prevBestTime > 0 && safeSeconds < prevBestTime;
                movesImproved = prevBestMoves > 0 && safeMoves < prevBestMoves;
                streakImproved = prevBestStreak > 0 && safeStreak > prevBestStreak;

                if (prevBestTime == 0 || safeSeconds < prevBestTime) PlayerPrefs.SetInt(tKey, safeSeconds);
                if (prevBestMoves == 0 || safeMoves < prevBestMoves) PlayerPrefs.SetInt(mKey, safeMoves);
                if (safeStreak > prevBestStreak) PlayerPrefs.SetInt(BestStreakKey, safeStreak);
            }

            bool replaceWithIq = iqScore >= IqRound.Genius;

            FinishBadgeKind timeBadge = ComputeBadge(timePct, timeImproved);
            FinishBadgeKind secondBadge = replaceWithIq
                ? ComputeIqBadge(iqScore)
                : ComputeBadge(stepsPct, movesImproved);
            FinishBadgeKind streakBadge = ComputeBadge(streakPct, streakImproved);

            int pIdx = Mathf.Abs(levelId * 7 + safeMoves * 3 + UnityEngine.Random.Range(0, PraiseKeys.Length)) % PraiseKeys.Length;
            string praise = GodotLocalization.Tr(PraiseKeys[pIdx], PraiseTitles[pIdx]).ToUpperInvariant();
            string encourage = PickEncouragement(timePct, stepsPct, streakPct, replaceWithIq, iqScore, theme);

            return new FinishEvaluation
            {
                PraiseTitle = praise,
                EncouragementRichText = encourage,
                ReplaceStepsWithIq = replaceWithIq,
                TimeBadge = timeBadge,
                SecondBadge = secondBadge,
                StreakBadge = streakBadge,
                TimePct = timePct,
                StepsPct = stepsPct,
                StreakPct = streakPct
            };
        }

        public static FinishBadgeKind ComputeBadge(float pct, bool improved)
        {
            if (improved) return FinishBadgeKind.Rise;
            if (pct >= 80f) return FinishBadgeKind.S;
            if (pct >= 60f) return FinishBadgeKind.A;
            if (pct >= 40f) return FinishBadgeKind.B;
            return FinishBadgeKind.None;
        }

        public static FinishBadgeKind ComputeIqBadge(float iq)
        {
            if (iq >= IqRound.Genius) return FinishBadgeKind.S;
            if (iq > 130f) return FinishBadgeKind.A;
            if (iq > 115f) return FinishBadgeKind.B;
            return FinishBadgeKind.None;
        }

        private static string PickEncouragement(float timePct, float stepsPct, float streakPct, bool replaceWithIq, int iqScore, BoardVisualTheme theme)
        {
            const string Gold = "#F19E15";
            if (replaceWithIq && iqScore >= 135)
            {
                string[] iqKeys = { "FINISH_ENCOURAGEMENT_IQ_1", "FINISH_ENCOURAGEMENT_IQ_2", "FINISH_ENCOURAGEMENT_IQ_4", "FINISH_ENCOURAGEMENT_IQ_5" };
                string raw = GodotLocalization.TrFmt(iqKeys[iqScore % iqKeys.Length], iqScore);
                return HighlightToken(raw, iqScore.ToString(), Gold);
            }

            float best = 40f;
            int bestKind = -1; // 0=time, 1=steps, 2=streak
            if (timePct >= best) { best = timePct; bestKind = 0; }
            if (!replaceWithIq && stepsPct > best) { best = stepsPct; bestKind = 1; }
            if (streakPct > best) { best = streakPct; bestKind = 2; }

            int pctInt = Mathf.Clamp(Mathf.RoundToInt(best), 40, 99);
            if (bestKind == 2)
            {
                string lead = GodotLocalization.Tr("GAME_STREAK_FLOW", "You've found your flow!");
                string line = GodotLocalization.TrFmt("GAME_STREAK_RANK_BEATS", pctInt);
                return $"{lead}\n{HighlightToken(line, pctInt + "%", Gold)}";
            }
            if (bestKind == 0 || bestKind == 1)
            {
                string lead = GodotLocalization.Tr(bestKind == 0 ? "GAME_STREAK_RHYTHM" : "GAME_STREAK_BRILLIANT", "Brilliant sorting!");
                string line = GodotLocalization.TrFmt("GAME_STREAK_AHEAD", pctInt);
                return $"{lead}\n{HighlightToken(line, pctInt + "%", Gold)}";
            }
            if (replaceWithIq)
            {
                string raw = GodotLocalization.TrFmt("FINISH_ENCOURAGEMENT_IQ_1", iqScore);
                return HighlightToken(raw, iqScore.ToString(), Gold);
            }

            return GodotLocalization.Tr("FINISH_ENCOURAGEMENT_NORMAL_1", "Level Complete! Keep pushing!");
        }

        private static string HighlightToken(string text, string token, string hexColor)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(token)) return text;
            int idx = text.IndexOf(token, StringComparison.Ordinal);
            if (idx < 0) return text;
            return text.Substring(0, idx) + $"<color={hexColor}>{token}</color>" + text.Substring(idx + token.Length);
        }

        private static float LookupTable(Dictionary<int, float[]> table, int count, float value, bool lowerIsBetter)
        {
            if (table.TryGetValue(count, out var arr))
                return LookupThresholds(arr, value, lowerIsBetter);
            // Nearest available key in Godot's bank
            int nearestKey = -1;
            int bestDiff = int.MaxValue;
            foreach (var kv in table)
            {
                int diff = Mathf.Abs(kv.Key - count);
                if (diff < bestDiff) { bestDiff = diff; nearestKey = kv.Key; }
            }
            if (nearestKey >= 0 && bestDiff <= 3 && table.TryGetValue(nearestKey, out var nearArr))
                return LookupThresholds(nearArr, value, lowerIsBetter);
            return -1f;
        }

        private static float LookupThresholds(float[] thresholds, float value, bool lowerIsBetter)
        {
            if (thresholds == null || _percentiles == null) return -1f;
            int len = Mathf.Min(thresholds.Length, _percentiles.Length);
            for (int i = 0; i < len; i++)
            {
                float t = thresholds[i];
                if (float.IsNaN(t)) continue;
                if (lowerIsBetter ? value <= t : value >= t)
                    return _percentiles[i];
            }
            return -1f;
        }

        private static void EnsureBankLoaded()
        {
            if (_bankLoaded) return;
            _bankLoaded = true;
            var ta = Resources.Load<TextAsset>("Finish/result_percentile_bank_2_0");
            if (ta == null || string.IsNullOrEmpty(ta.text)) return;

            try
            {
                ParseBankJson(ta.text);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[GodotFinishRatings] Bank parse skipped: " + ex.Message);
            }
        }

        // Lightweight zero-dependency parser tailored for Godot result_percentile_bank_2_0.json
        private static void ParseBankJson(string json)
        {
            _percentiles = ExtractFloatArray(json, "\"percentiles\"");
            _streakTable = ExtractFloatArray(json, "\"streak\"");
            ExtractBucketMap(json, "\"time\"", TimeTable);
            ExtractBucketMap(json, "\"step\"", StepTable);
        }

        private static float[] ExtractFloatArray(string json, string key)
        {
            int idx = json.IndexOf(key, StringComparison.Ordinal);
            if (idx < 0) return null;
            int open = json.IndexOf('[', idx);
            if (open < 0) return null;
            int close = json.IndexOf(']', open);
            if (close < 0) return null;
            return ParseNumberList(json, open + 1, close);
        }

        private static void ExtractBucketMap(string json, string sectionKey, Dictionary<int, float[]> target)
        {
            int idx = json.IndexOf(sectionKey, StringComparison.Ordinal);
            if (idx < 0) return;
            int objOpen = json.IndexOf('{', idx);
            if (objOpen < 0) return;
            int pos = objOpen + 1;
            int len = json.Length;
            while (pos < len)
            {
                while (pos < len && char.IsWhiteSpace(json[pos])) pos++;
                if (pos >= len || json[pos] == '}') break;
                if (json[pos] == ',') { pos++; continue; }
                if (json[pos] != '"') break;
                int qEnd = json.IndexOf('"', pos + 1);
                if (qEnd < 0) break;
                string kStr = json.Substring(pos + 1, qEnd - pos - 1);
                int arrOpen = json.IndexOf('[', qEnd);
                if (arrOpen < 0) break;
                int arrClose = json.IndexOf(']', arrOpen);
                if (arrClose < 0) break;
                if (int.TryParse(kStr, out int bucket))
                    target[bucket] = ParseNumberList(json, arrOpen + 1, arrClose);
                pos = arrClose + 1;
            }
        }

        private static float[] ParseNumberList(string s, int start, int end)
        {
            var list = new List<float>(64);
            int i = start;
            while (i < end)
            {
                while (i < end && (char.IsWhiteSpace(s[i]) || s[i] == ',')) i++;
                if (i >= end) break;
                int tokStart = i;
                while (i < end && s[i] != ',' && !char.IsWhiteSpace(s[i])) i++;
                string tok = s.Substring(tokStart, i - tokStart);
                if (tok == "null") list.Add(float.NaN);
                else if (float.TryParse(tok, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v))
                    list.Add(v);
            }
            return list.ToArray();
        }
    }
}
