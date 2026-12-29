using System;
using System.Collections.Generic;
using UnityEngine;

namespace SortStreak.Modern
{
    public enum RenderBackendMode
    {
        LegacyOnGUI = 0,
        ModernUGUI = 1
    }

    public enum ModernScreenKind
    {
        Splash,
        Home,
        Board,
        Finish,
        Rank,
        StoryAlbum
    }

    public enum ModernPopupKind
    {
        None,
        Settings,
        ConfirmRestart,
        KeepStreak = 4,
        PropUnlock,
        SpecialChallenge,
        DailyCheckIn,
        StoryAlbum,
        RankSeasonResult,
        SceneComplete,
        RateUs
    }

    public sealed class ColumnSnapshot
    {
        public int SlotId;
        public int DisplayIndex;
        public int Capacity;
        public int TargetColor; // -1 = neutral/empty pot
        public int[] Flowers = Array.Empty<int>();
        public bool[] Covered = Array.Empty<bool>();
        public bool[] Ice = Array.Empty<bool>();
        public bool IsLocked;
        public int LockRemaining;
        public int LockTargetColor; // -1 if count-based
        public bool IsFrozenPot;
        public bool IsSunPot;
        public bool JustArrived;
    }

    internal enum BoosterLesson { None, Hint, AddRope }

    public sealed class BoardViewSnapshot
    {
        public bool ShowFruitTreeStreak;
        public int BoardVersion;
        public int LevelId;
        public int Difficulty; // 0=Normal, 1=Hard, 2=SuperHard
        public int CupsCollected;
        public int CupsGoal;
        public int Moves;
        public int Coins;
        public int WinStreak;
        public int ComboStreak;
        public int IqScore;
        public bool IsWon;
        public bool IsDead;
        public bool UndoLocked, HintLocked, RopeLocked;
        public bool CanUndo;
        public bool CanAddRope;
        public int UndoCount;
        public int HintCount;
        public int AddRopeCount;
        public int SelectedSlot = -1;
        public int SelectedCut = -1;
        public int HintFromSlot = -1;
        public int HintCut = -1;
        public int HintToSlot = -1;
        public string HeaderTitle = "";
        public string ToastMessage = "";
        public bool IsTutorialLevel;
        internal BoosterLesson GuidedBooster;
        public bool ShowTutorialIntro;
        public string TutorialText = "";
        public int SunColor = -1;
        public int RankCollectColor = -1;
        public string RankCollectIcon = "";
        public int RankGiftSlotIndex = -1;
        public int RankSeasonScore;
        public int RankRoundCollected;
        public int RankBasePoints;
        public int[] HarvestedBasketColors;
        public readonly List<ColumnSnapshot> Columns = new List<ColumnSnapshot>();
    }

    public struct MoveFxEvent
    {
        public bool Rejected;
        public int FromSlot;
        public int CutIndex;
        public int ToSlot;
        public int DestinationStartIndex;
        public int[] MovedColors;
        public bool[] MovedCovered;
        public int CupsCollected;
        public int TotalCupsAfterMove;
        public int ComboStreak;
        public int LocksOpened;
        public bool IceShattered;
        public bool MysteryRevealed;
        public bool SunlightTriggered;
        public bool LastPotCompleted;
        public bool CreatedEmptyRope;
        public bool WonLevel;
        public bool CollectedRankItem;
        public int RankItemsBurstCount;
        public string RankItemIcon;
        public int[] ArrivalSlots;
    }

    public sealed class StoryChapterSnapshot
    {
        public int Index;
        public string Title = "";
        public int UnlockedPieces;
        public int TotalPieces = 25;
        public bool IsUnlocked;
        public bool IsCurrent;
    }

    public sealed class HomeSnapshot
    {
        public int CurrentLevel;
        public int Coins;
        public int WinStreak;
        public int StreakMultiplier; // 1 or 2
        public int ChapterIndex;
        public bool SceneGiftReady;
        public string ChapterTitle = "";
        public int RevealedHexCount; // 0..25
        public int TotalHexCount = 25;
        public bool HasDailyCheckInReady;
        public int DailyDay;
        public int DailyVouchers;
        public bool HasSpecialChallenge;
        public int SpecialProgress;
        public int SpecialGoal;
        public int SpecialCompleted;
        public bool SpecialCanClaimReward;
        public string SpecialPrizeSummary = "";
        public bool RankUnlocked;
        public bool TowerUnlocked;
        public int RankPosition;
        public int RankTier = 1;
        public long RankEndsAtMs;
        public string RankItem = RankSeason.ParrotIcon;
        public int TowerAnchorDay;
        public string ProfileCountry;
        public string RankTierName = "Bronze League";
        public int TotalLevels;
        public int ClearedLevels;
        public bool SoundEnabled = true;
        public bool MusicEnabled = true;
        public bool HapticsEnabled = true;
        public readonly List<StoryChapterSnapshot> Chapters = new List<StoryChapterSnapshot>();
    }

    public sealed class FinishSnapshot
    {
        public bool FirstWinToday;
        public SortStreak.Tower.BloomTowerTier FruitTreeReward;
        public int FruitTreeProgress;
        public int LevelId;
        public int Difficulty;
        public int TargetBaskets;
        public int TotalCoins;
        public int BaseCoins;
        public int StreakBonusCoins;
        public int AdBonusCoins;
        public int Moves;
        public int Seconds;
        public int StreakCount;
        public int IqScore;
        public int ClearProgressCurrent;
        public int InitialItemCount;
        public int ClearProgressMax;
        public bool CanClaimAdReward;
        public bool AdRewardClaimed;
        public bool IsCoinBonusLevel;
        public int RankAward;
        public RankSnapshot Standings;
        public int RankBefore;
        public int RankAfter;
        public int RankMultiplier = 1;
        public string RankCollectIcon = "";
        public bool IsPreviewMode;
        public string PreviewLabel = "";
        public bool ForceRiseBadge;
    }

    public sealed class RankRowSnapshot
    {
        public int MemberId;
        public int Rank;
        public string Name;
        public int Score;
        public bool IsPlayer;
        public int Likes;
        public bool LikedByPlayer;
        public string CountryCode;
        public string Portrait;
        public bool Online;
    }

    public sealed class RankSnapshot
    {
        public int Tier = 1;
        public long EndsAtMs;
        public string CollectIcon = RankSeason.ParrotIcon;
        public int PlayerRank = 1;
        public int PreviousPlayerRank = 1;
        public int PlayerScore;
        public int SeasonDaysLeft = 2;
        public string CountdownText = "";
        public bool PromoteReady;
        public bool SeasonFinished;
        public bool CanClaimSeasonReward;
        public readonly List<RankRowSnapshot> Rows = new List<RankRowSnapshot>();
    }
}
