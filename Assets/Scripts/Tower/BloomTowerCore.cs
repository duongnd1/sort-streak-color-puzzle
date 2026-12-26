using System;
using System.Collections.Generic;
using UnityEngine;

namespace SortStreak.Tower
{
    public enum TowerAbGroup
    {
        No = 0,
        Yes = 1,
        YesKeepStage = 2
    }

    public enum TowerRewardState
    {
        Locked = 0,
        Available = 1,
        Claimed = 2
    }

    [Serializable]
    public struct BloomTowerTier
    {
        public int Threshold;
        public int Coins;
        public int Hint;
        public int Undo;
        public int FillPot;

        public string Id => Threshold.ToString();

        public BloomTowerTier(int threshold, int coins, int hint, int undo, int fillPot = 0)
        {
            Threshold = threshold;
            Coins = coins;
            Hint = hint;
            Undo = undo;
            FillPot = fillPot;
        }
    }

    [Serializable]
    public sealed class BloomTowerState
    {
        public int AnchorDay;
        public int PeriodDay;
        public int Progress;
        public List<string> Claimed = new List<string>();
        public bool HasCheatDeadline;
        public long CheatDeadline;
        public int CheatRevision;
        public bool HasCheatRevision;

        public bool IsEmpty => AnchorDay <= 0 && PeriodDay <= 0 && !HasCheatDeadline;

        public bool HasClaimed(string rewardId)
        {
            return !string.IsNullOrEmpty(rewardId) && Claimed != null && Claimed.Contains(rewardId);
        }

        public void MarkClaimed(string rewardId)
        {
            if (string.IsNullOrEmpty(rewardId)) return;
            if (Claimed == null) Claimed = new List<string>();
            if (!Claimed.Contains(rewardId)) Claimed.Add(rewardId);
        }

        public BloomTowerState Clone()
        {
            return new BloomTowerState
            {
                AnchorDay = AnchorDay,
                PeriodDay = PeriodDay,
                Progress = Progress,
                Claimed = Claimed != null ? new List<string>(Claimed) : new List<string>(),
                HasCheatDeadline = HasCheatDeadline,
                CheatDeadline = CheatDeadline,
                CheatRevision = CheatRevision,
                HasCheatRevision = HasCheatRevision
            };
        }

        public bool ClaimedEquals(BloomTowerState other)
        {
            if (other == null) return false;
            int a = Claimed != null ? Claimed.Count : 0;
            int b = other.Claimed != null ? other.Claimed.Count : 0;
            if (a != b) return false;
            for (int i = 0; i < a; i++)
                if (!other.Claimed.Contains(Claimed[i])) return false;
            return true;
        }
    }

    /// <summary>
    /// 1:1 port of Godot BloomTowerRules (bloom_tower_rules.gd, Sort Streak 1.0.11).
    /// 10 tiers up to threshold 60; totals: 9,000 coins, 7 Hint, 8 Undo.
    /// 3-day local calendar period with clock-rollback immunity.
    /// </summary>
    public static class BloomTowerRules
    {
        public const int UnlockAfterLevel = 20;
        public const int PeriodDays = 3;
        public const int MaxThreshold = 60;

        public static readonly BloomTowerTier[] Tiers =
        {
            new BloomTowerTier(2,  200,  1, 0),
            new BloomTowerTier(5,  300,  0, 1),
            new BloomTowerTier(8,  600,  1, 0),
            new BloomTowerTier(11, 600,  0, 1),
            new BloomTowerTier(16, 800,  1, 0),
            new BloomTowerTier(22, 1000, 0, 1),
            new BloomTowerTier(28, 1000, 2, 0),
            new BloomTowerTier(34, 1000, 0, 2),
            new BloomTowerTier(42, 1500, 2, 0),
            new BloomTowerTier(60, 2000, 0, 3),
        };

        /// <summary>Local calendar unix-style seconds matching Godot Time.get_unix_time_from_datetime_dict(local).</summary>
        public static long LocalSeconds(DateTime localNow)
        {
            var epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);
            var localUnsp = DateTime.SpecifyKind(localNow, DateTimeKind.Unspecified);
            return (long)(localUnsp - epoch).TotalSeconds;
        }

        public static long NowLocalSeconds() => LocalSeconds(DateTime.Now);

        public static bool Eligible(int currentLevel) => currentLevel > UnlockAfterLevel;

        public static bool IsCompleted(BloomTowerState state)
        {
            if (state == null || state.IsEmpty) return false;
            int top = Tiers[Tiers.Length - 1].Threshold;
            return state.Progress >= top || state.HasClaimed(top.ToString());
        }

        public static BloomTowerState Start(long nowLocalSec)
        {
            int day = (int)Math.Floor(nowLocalSec / 86400.0);
            return new BloomTowerState
            {
                AnchorDay = day,
                PeriodDay = day,
                Progress = 0,
                Claimed = new List<string>()
            };
        }

        public static BloomTowerState Advance(BloomTowerState state, long nowLocalSec)
        {
            if (state == null || state.IsEmpty) return null;
            var result = state.Clone();
            if (result.HasCheatDeadline)
            {
                if (nowLocalSec < result.CheatDeadline)
                    return result;
                result = Start(nowLocalSec);
                result.HasCheatRevision = true;
                result.CheatRevision = state.CheatRevision + 1;
                return result;
            }

            int anchor = result.AnchorDay;
            int today = (int)Math.Floor(nowLocalSec / 86400.0);
            int deltaDays = Math.Max(0, today - anchor);
            int period = anchor + (deltaDays / PeriodDays) * PeriodDays;

            // Never roll backward if device clock moved back
            if (period > result.PeriodDay)
            {
                result.PeriodDay = period;
                result.Progress = 0;
                result.Claimed.Clear();
            }
            return result;
        }

        /// <summary>
        /// Exact Godot reset_progress(progress, keep_stage):
        /// - keep_stage == false (group "yes") -> 0
        /// - keep_stage == true (group "yes_keep_stage") -> max({0} U {m in TIERS | m < progress})
        /// </summary>
        public static int ResetProgress(int progress, bool keepStage)
        {
            if (!keepStage) return 0;
            int result = 0;
            for (int i = 0; i < Tiers.Length; i++)
            {
                int threshold = Tiers[i].Threshold;
                if (threshold >= progress) break;
                result = threshold;
            }
            return result;
        }

        public static string PeriodId(BloomTowerState state)
        {
            if (state == null || state.IsEmpty) return "";
            string id = $"bloom:{state.AnchorDay}:{state.PeriodDay}";
            return state.HasCheatRevision ? $"{id}:{state.CheatRevision}" : id;
        }

        public static long RemainingSeconds(BloomTowerState state, long nowLocalSec)
        {
            if (state == null || state.IsEmpty) return 0;
            if (state.HasCheatDeadline)
                return Math.Max(0L, state.CheatDeadline - nowLocalSec);
            return Math.Max(0L, (long)(state.PeriodDay + PeriodDays) * 86400L - nowLocalSec);
        }

        public static bool TryGetReward(string rewardId, out BloomTowerTier tier)
        {
            for (int i = 0; i < Tiers.Length; i++)
            {
                if (Tiers[i].Id == rewardId)
                {
                    tier = Tiers[i];
                    return true;
                }
            }
            tier = default;
            return false;
        }

        public static bool TryReachedReward(BloomTowerState before, BloomTowerState after, long nowLocalSec, out BloomTowerTier tier)
        {
            tier = default;
            if (before == null || before.IsEmpty || after == null || after.IsEmpty) return false;
            if (RemainingSeconds(before, nowLocalSec) <= 0) return false;
            if (PeriodId(before) != PeriodId(after) || after.Progress != before.Progress + 1) return false;
            string rewardId = after.Progress.ToString();
            if (before.HasClaimed(rewardId)) return false;
            return TryGetReward(rewardId, out tier);
        }

        public static bool CanClaim(BloomTowerState state, string activityId, string rewardId)
        {
            if (state == null || state.IsEmpty || PeriodId(state) != activityId) return false;
            if (!TryGetReward(rewardId, out var tier)) return false;
            return !state.HasClaimed(rewardId) && state.Progress >= tier.Threshold;
        }

        public static TowerRewardState StateFor(BloomTowerState state, BloomTowerTier tier)
        {
            if (state == null || state.IsEmpty) return TowerRewardState.Locked;
            if (state.HasClaimed(tier.Id)) return TowerRewardState.Claimed;
            return state.Progress >= tier.Threshold ? TowerRewardState.Available : TowerRewardState.Locked;
        }

        /// <summary>
        /// Exact Godot tower_pass_preview_visuals.tres chest_skin_by_threshold:
        /// 2,5 -> blue | 8,11,16 -> purple | 22,28,34 -> red | 42,60 -> yellow
        /// </summary>
        public static string ChestSkinFor(int threshold)
        {
            if (threshold >= 42) return "yellow";
            if (threshold >= 22) return "red";
            if (threshold >= 8) return "purple";
            return "blue";
        }

        public static float ChestSupportInsetFor(string skinName)
        {
            switch (skinName)
            {
                case "yellow": return 0.0404f;
                case "blue":   return 0.0077f;
                case "purple": return 0.0038f;
                case "red":    return 0.0038f;
                default:       return 0f;
            }
        }

        public static string FormatCountdown(long remainingSec)
        {
            long s = Math.Max(0L, remainingSec);
            long hours = s / 3600L;
            long mins = (s / 60L) % 60L;
            long secs = s % 60L;
            return $"{hours:00}:{mins:00}:{secs:00}";
        }
    }

    public sealed class BloomTowerReceipt
    {
        public string ActivityId;
        public string RewardId;
        public BloomTowerTier Reward;
        public BloomTowerState Before;
        public BloomTowerState After;
        public bool IsReset;
    }

    /// <summary>
    /// 1:1 port of Godot BloomTowerRound (bloom_tower_round.gd) for win-reward and streak-reset presentations.
    /// </summary>
    public sealed class BloomTowerRound
    {
        private bool _prepared;
        private bool _confirmed;
        private bool _enabled;
        private BloomTowerState _before;
        private BloomTowerReceipt _completion;
        private bool _presented;

        public void Reset()
        {
            _prepared = false;
            _confirmed = false;
            _enabled = false;
            _before = null;
            _completion = null;
            _presented = false;
        }

        public bool PrepareWin(bool towerEnabled, BloomTowerState currentState)
        {
            if (!_prepared)
            {
                _prepared = true;
                _enabled = towerEnabled;
                _before = currentState != null ? currentState.Clone() : null;
            }
            return _enabled;
        }

        public void ConfirmWin(BloomTowerState afterState, long nowLocalSec)
        {
            if (!_prepared || _confirmed) return;
            _confirmed = true;
            if (!_enabled || _before == null || afterState == null) return;
            if (!BloomTowerRules.TryReachedReward(_before, afterState, nowLocalSec, out var reward))
                return;
            if (!afterState.HasClaimed(reward.Id))
                return;

            _completion = new BloomTowerReceipt
            {
                ActivityId = BloomTowerRules.PeriodId(afterState),
                RewardId = reward.Id,
                Reward = reward,
                Before = _before.Clone(),
                After = afterState.Clone(),
                IsReset = false
            };
        }

        public BloomTowerReceipt GetCompletion(bool towerEnabled, BloomTowerState currentState, long nowLocalSec)
        {
            if (_presented || !IsCurrent(_completion, towerEnabled, currentState, nowLocalSec))
                return null;
            return _completion;
        }

        public void MarkPresented() => _presented = true;

        public static bool IsCurrent(BloomTowerReceipt receipt, bool towerEnabled, BloomTowerState currentState, long nowLocalSec)
        {
            if (receipt == null || receipt.IsReset || !towerEnabled || currentState == null || currentState.IsEmpty)
                return false;
            return BloomTowerRules.PeriodId(currentState) == receipt.ActivityId
                && BloomTowerRules.RemainingSeconds(currentState, nowLocalSec) > 0
                && currentState.HasClaimed(receipt.RewardId);
        }

        public static BloomTowerReceipt BuildResetReceipt(BloomTowerState before, BloomTowerState after, bool towerEnabled, long nowLocalSec)
        {
            if (before == null || before.IsEmpty || after == null || after.IsEmpty || !towerEnabled)
                return null;
            if (BloomTowerRules.RemainingSeconds(before, nowLocalSec) <= 0
                || BloomTowerRules.PeriodId(before) != BloomTowerRules.PeriodId(after))
                return null;
            if (after.Progress < 0 || after.Progress >= before.Progress || !before.ClaimedEquals(after))
                return null;

            return new BloomTowerReceipt
            {
                ActivityId = BloomTowerRules.PeriodId(after),
                Before = before.Clone(),
                After = after.Clone(),
                IsReset = true
            };
        }

        public static bool IsResetCurrent(BloomTowerReceipt receipt, bool towerEnabled, BloomTowerState currentState, long nowLocalSec)
        {
            if (receipt == null || !receipt.IsReset || !towerEnabled || currentState == null || currentState.IsEmpty)
                return false;
            return BloomTowerRules.PeriodId(currentState) == receipt.ActivityId
                && BloomTowerRules.RemainingSeconds(currentState, nowLocalSec) > 0
                && currentState.Progress == receipt.After.Progress;
        }
    }

    /// <summary>
    /// 1:1 port of Godot TowerPassLayout (tower_pass_layout.gd, 1080x2340 design space).
    /// Y increases downward from top of tower content (matching Godot coordinates for exact formula parity).
    /// </summary>
    public sealed class TowerPassLayoutMath
    {
        public float TopPadding = 1640f;
        public float BottomPadding = 650f;
        public float FloorPitch = 500f;

        public readonly BloomTowerTier[] Entries;
        public float ContentHeight { get; }

        public TowerPassLayoutMath(BloomTowerTier[] entries = null, float topPadding = 1640f, float bottomPadding = 650f, float floorPitch = 500f)
        {
            Entries = entries ?? BloomTowerRules.Tiers;
            TopPadding = topPadding;
            BottomPadding = bottomPadding;
            FloorPitch = floorPitch;
            ContentHeight = TopPadding + Entries.Length * FloorPitch + BottomPadding;
        }

        /// <summary>Y coordinate from top of content for tier index (0 = bottom tier 2, N-1 = top tier 60).</summary>
        public float FloorY(int index)
        {
            return TopPadding + (Entries.Length - index - 1) * FloorPitch;
        }

        public float OriginY() => ContentHeight - BottomPadding;

        /// <summary>Exact Godot piecewise linear interpolation between consecutive thresholds.</summary>
        public float ProgressY(float value)
        {
            if (Entries.Length == 0 || value <= 0f) return OriginY();
            int low = 0;
            int high = Entries.Length;
            while (low < high)
            {
                int mid = (low + high) / 2;
                if (Entries[mid].Threshold <= value) low = mid + 1;
                else high = mid;
            }
            if (low == Entries.Length) return FloorY(Entries.Length - 1);
            float prevThreshold = low == 0 ? 0f : Entries[low - 1].Threshold;
            float prevY = low == 0 ? OriginY() : FloorY(low - 1);
            float t = (value - prevThreshold) / Mathf.Max(1f, Entries[low].Threshold - prevThreshold);
            return Mathf.Lerp(prevY, FloorY(low), t);
        }

        public float CenteredScroll(float y, float viewportHeight)
        {
            return Mathf.Clamp(y - viewportHeight * 0.55f, 0f, Mathf.Max(0f, ContentHeight - viewportHeight));
        }

        public int GridCount(int index)
        {
            int lower = index == 0 ? 0 : Entries[index - 1].Threshold;
            int upper = Entries[index].Threshold;
            return Math.Max(0, upper - lower);
        }

        public float GridLineY(int index, int line)
        {
            int count = GridCount(index);
            if (count <= 0) return OriginY();
            float lowerY = index == 0 ? OriginY() : FloorY(index - 1);
            return lowerY - FloorPitch * ((float)line / count);
        }
    }

    /// <summary>
    /// Persistent PlayerPrefs-backed controller for Bloom Tower / Fruit Tower (1:1 Godot UserState + BloomTowerActivity).
    /// </summary>
    public sealed class BloomTowerStore
    {
        private const string StatePrefKey = "SortStreak.BloomTower.StateJson";
        private const string IntroPrefKey = "SortStreak.BloomTower.LastIntroPeriod";
        private const string AbGroupPrefKey = "SortStreak.BloomTower.AbGroup";

        private BloomTowerState _state;

        public TowerAbGroup AbGroup
        {
            get => (TowerAbGroup)Mathf.Clamp(PlayerPrefs.GetInt(AbGroupPrefKey, (int)TowerAbGroup.YesKeepStage), 0, 2);
            set
            {
                PlayerPrefs.SetInt(AbGroupPrefKey, (int)value);
                PlayerPrefs.Save();
            }
        }

        public bool IsEnabledForLevel(int currentLevel, bool unlockedForTesting = false)
        {
            if (AbGroup == TowerAbGroup.No) return false;
            return unlockedForTesting || BloomTowerRules.Eligible(currentLevel);
        }

        public bool ShouldKeepStageOnBreak => AbGroup == TowerAbGroup.YesKeepStage;

        public BloomTowerState LoadState()
        {
            if (_state != null) return _state.Clone();
            string json = PlayerPrefs.GetString(StatePrefKey, "");
            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    _state = JsonUtility.FromJson<BloomTowerState>(json);
                }
                catch
                {
                    _state = null;
                }
            }
            return _state != null ? _state.Clone() : null;
        }

        private void SaveState(BloomTowerState state)
        {
            _state = state != null ? state.Clone() : null;
            if (_state == null || _state.IsEmpty)
                PlayerPrefs.DeleteKey(StatePrefKey);
            else
                PlayerPrefs.SetString(StatePrefKey, JsonUtility.ToJson(_state));
            PlayerPrefs.Save();
        }

        public BloomTowerState ActivateOrRefresh(int currentLevel, bool unlockedForTesting = false)
        {
            if (!IsEnabledForLevel(currentLevel, unlockedForTesting)) return null;
            long now = BloomTowerRules.NowLocalSeconds();
            var cur = LoadState();
            if (cur == null || cur.IsEmpty)
            {
                cur = BloomTowerRules.Start(now);
                SaveState(cur);
                return cur.Clone();
            }
            var advanced = BloomTowerRules.Advance(cur, now);
            if (advanced.PeriodDay != cur.PeriodDay || advanced.Progress != cur.Progress || advanced.HasCheatRevision != cur.HasCheatRevision)
                SaveState(advanced);
            return advanced.Clone();
        }

        public string GetPendingIntroPeriod(int currentLevel, bool unlockedForTesting = false)
        {
            var st = ActivateOrRefresh(currentLevel, unlockedForTesting);
            if (st == null || st.IsEmpty || BloomTowerRules.IsCompleted(st)) return "";
            string pid = BloomTowerRules.PeriodId(st);
            return PlayerPrefs.GetString(IntroPrefKey, "") != pid ? pid : "";
        }

        public void MarkIntroShown(string periodId)
        {
            if (string.IsNullOrEmpty(periodId)) return;
            PlayerPrefs.SetString(IntroPrefKey, periodId);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Called atomically on Main / Special win: advances period if needed, increments progress by 1,
        /// and auto-claims the milestone reward if newly reached!
        /// </summary>
        public bool ApplyWin(int currentLevel, bool unlockedForTesting, Action<BloomTowerTier> grantReward, out BloomTowerState afterState, out BloomTowerTier autoClaimedReward, out bool didAutoClaim)
        {
            afterState = null;
            autoClaimedReward = default;
            didAutoClaim = false;
            var cur = ActivateOrRefresh(currentLevel, unlockedForTesting);
            if (cur == null || cur.IsEmpty) return false;

            long now = BloomTowerRules.NowLocalSeconds();
            var before = cur.Clone();
            var next = BloomTowerRules.Advance(cur, now);
            next.Progress += 1;

            if (BloomTowerRules.TryReachedReward(before, next, now, out var reached))
            {
                next.MarkClaimed(reached.Id);
                didAutoClaim = true;
                autoClaimedReward = reached;
                grantReward?.Invoke(reached);
            }

            SaveState(next);
            afterState = next.Clone();
            return true;
        }

        /// <summary>
        /// Called on streak break / restart: resets progress according to A/B group (0 or previous milestone).
        /// Preserves claimed rewards within the same period!
        /// </summary>
        public BloomTowerReceipt ApplyReset(int currentLevel, bool unlockedForTesting)
        {
            var cur = ActivateOrRefresh(currentLevel, unlockedForTesting);
            if (cur == null || cur.IsEmpty) return null;
            long now = BloomTowerRules.NowLocalSeconds();
            var before = cur.Clone();
            var next = BloomTowerRules.Advance(cur, now);
            int target = BloomTowerRules.ResetProgress(next.Progress, ShouldKeepStageOnBreak);
            if (target == next.Progress) return null;
            next.Progress = target;
            SaveState(next);
            return BloomTowerRound.BuildResetReceipt(before, next, true, now);
        }

        public bool TryClaimManual(string activityId, string rewardId, Action<BloomTowerTier> grantReward, out BloomTowerTier claimedTier)
        {
            claimedTier = default;
            long now = BloomTowerRules.NowLocalSeconds();
            var cur = LoadState();
            if (cur == null || cur.IsEmpty) return false;
            cur = BloomTowerRules.Advance(cur, now);
            if (!BloomTowerRules.CanClaim(cur, activityId, rewardId)) return false;
            if (!BloomTowerRules.TryGetReward(rewardId, out claimedTier)) return false;

            cur.MarkClaimed(rewardId);
            grantReward?.Invoke(claimedTier);
            SaveState(cur);
            return true;
        }

        public void CheatSetProgress(int progress)
        {
            long now = BloomTowerRules.NowLocalSeconds();
            var cur = LoadState() ?? BloomTowerRules.Start(now);
            cur.Progress = Mathf.Max(0, progress);
            SaveState(cur);
        }
    }
}
