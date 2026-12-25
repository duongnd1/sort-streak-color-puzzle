using SortStreak.Polish;
using UnityEngine;

namespace SortStreak
{
    /// <summary>
    /// Unified UI localization facade routed through GodotLocalization (44 official Godot locales).
    /// Preserves all legacy EN/VI helpers so both Modern uGUI and LegacyOnGUI backends stay in sync.
    /// </summary>
    public static class UiText
    {
#if UNITY_EDITOR
        public static bool? PreviewVietnamese;
#endif
        public static string Locale => GodotLocalization.CurrentLocale;

        public static bool IsVi
        {
            get
            {
#if UNITY_EDITOR
                if (PreviewVietnamese.HasValue) return PreviewVietnamese.Value;
#endif
                return GodotLocalization.IsVietnamese;
            }
            set
            {
                GodotLocalization.SetLocale(value ? "vi" : "en");
            }
        }

        public static string Tr(string godotKey, string fallback = null) =>
            GodotLocalization.Tr(godotKey, fallback);

        public static string TrFmt(string godotKey, params object[] args) =>
            GodotLocalization.TrFmt(godotKey, args);

        public static string Pick(string en, string vi)
        {
            return IsVi ? vi : en;
        }

        public static string LangBadge => GodotLocalization.CurrentLocale.ToUpperInvariant();
        public static string DifficultyLabel(int tier) => tier switch
        {
            1 => Tr("HOME_HARD_BADGE", "Hard"),
            2 => Tr("GAME_SUPER_HARD_BANNER_TITLE", "Super Hard"),
            _ => ""
        };
        public static string LanguageLabel => GodotLocalization.LanguageLabel;
        public static string Settings => Tr("SETTINGS", "Settings");
        public static string Sound => Tr("SETTINGS_SOUND", "Sound");
        public static string Music => Tr("SETTINGS_MUSIC", "Music");
        public static string Haptics => Tr("SETTINGS_VIBRATION", "Vibration");
        public static string HowToPlay => Pick("How to Play", "Cách chơi");
        public static string Privacy => Tr("PRIVACY_POLICY", "Privacy Policy");
        public static string Done => Tr("DAILY_CHECKIN_OK", "OK");
        public static string Home => Pick("Home", "Trang chủ");
        public static string Chapters => Pick("Chapters", "Chọn màn");
        public static string Resume => Pick("Resume", "Tiếp tục");
        public static string Restart => Tr("JUICE_RESET_BADGE", "Reset");
        public static string Undo => Tr("JUICE_UNLOCK_UNDO_TITLE", "UNDO");
        public static string Hint => Tr("JUICE_UNLOCK_HINT_TITLE", "HINT");
        public static string AddVine => Tr("JUICE_UNLOCK_ROPE_TITLE", "ROPE");
        public static string NextLevel => Tr("NEXT", "Next");
        public static string Confirm => Tr("RANK_AVATAR_CONFIRM", "Confirm");
        public static string Cancel => Tr("COMMON_CANCEL", "Cancel");
        public static string Profile => Pick("Profile", "Hồ sơ");

        public static string RopeSkinLabel(int skinMode)
        {
            if (skinMode == 1)
                return Pick("Rope Style: Candy Cord", "Kiểu dây: Thừng kẹo xoắn");
            if (skinMode == 2)
                return Pick("Rope Style: Cream Minimal", "Kiểu dây: Lụa kem tối giản");
            return Pick("Rope Style: Satin Ribbon", "Kiểu dây: Ruy-băng đuôi én");
        }

        public static string LevelTitle(int id)
        {
            return TrFmt("LEVEL_NUM", id);
        }

        public static string ChapterTitle(int ch)
        {
            return TrFmt("OUTER_LOOP_SCENE", ch);
        }

        public static string SceneTitle(int sc)
        {
            return TrFmt("OUTER_LOOP_SCENE", sc);
        }

        public static string RestartConfirmTitle => Tr("JUICE_RESET_DIALOG_TITLE", "Level Reset");

        public const string RestartArt = "FruitSwipeArt/Sprites/UI/Restart/";

        public static string RestartWarning(int streak)
        {
            if (streak > 0)
                return Tr("JUICE_RESET_DIALOG_BODY_STREAK", "You're on a {N}-win streak. Restarting will end it!")
                    .Replace("{N}", streak.ToString());
            return Tr("JUICE_RESET_DIALOG_BODY", "Restarting will reset your level progress. Restart anyway?")
                .Replace("{N}/{M}.\n", "")
                .Replace("Level progress: ", "")
                .Replace("Tiến độ màn chơi: ", "");
        }

        public static string RestartConfirmBody(int streak)
        {
            return RestartWarning(streak);
        }

        public static string VictoryTitle => Tr("FINISH_TITLE_PERFECT", "PERFECT");

        public static string VictorySubtitle => Tr("FINISH_ENCOURAGEMENT_NORMAL_1", "Level Complete! Keep pushing!");

        public static string OutOfMovesTitle(bool isDeadLoop)
        {
            return Tr("TIMED_CHALLENGE_DEAD_END", "No Moves Left");
        }

        public static string OutOfMovesHint(bool canAddVine)
        {
            string raw = Tr("JUICE_DEAD_BOOSTER_HINT", "Use a booster to continue or reset");
            return raw.Replace("%1", "").Replace("%2", "");
        }
    }
}
