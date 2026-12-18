using UnityEngine;

namespace SortStreak
{
    /// <summary>
    /// Unified bilingual UI localization for the Fruit Swipe Picnic Saga theme (EN / VI live switch).
    /// </summary>
    public static class UiText
    {
        private const string LangKey = "SortStreak.LangVi";

#if UNITY_EDITOR
        public static bool? PreviewVietnamese;
#endif
        public static bool IsVi
        {
            get
            {
#if UNITY_EDITOR
                if (PreviewVietnamese.HasValue) return PreviewVietnamese.Value;
#endif
                return PlayerPrefs.GetInt(LangKey, 0) != 0;
            }
            set
            {
                PlayerPrefs.SetInt(LangKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public static string Pick(string en, string vi)
        {
            return IsVi ? vi : en;
        }

        public static string LangBadge { get { return IsVi ? "VI" : "EN"; } }
        public static string LanguageLabel { get { return Pick("Language", "Ngôn ngữ"); } }
        public static string Settings { get { return Pick("Settings", "Cài đặt"); } }
        public static string Sound { get { return Pick("Sound", "Âm thanh"); } }
        public static string Music { get { return Pick("Music", "Nhạc nền"); } }
        public static string Haptics { get { return Pick("Haptics", "Rung"); } }
        public static string HowToPlay { get { return Pick("How to Play", "Cách chơi"); } }
        public static string Privacy { get { return Pick("Privacy", "Bảo mật"); } }
        public static string Done { get { return Pick("Done", "Xong"); } }
        public static string Home { get { return Pick("Home", "Trang chủ"); } }
        public static string Chapters { get { return Pick("Chapters", "Chọn màn"); } }
        public static string Resume { get { return Pick("Resume", "Tiếp tục"); } }
        public static string Restart { get { return Pick("Restart", "Chơi lại"); } }
        public static string Undo { get { return Pick("Undo", "Đi lại"); } }
        public static string Hint { get { return Pick("Hint", "Gợi ý"); } }
        public static string AddVine { get { return Pick("+1 Ribbon", "+1 Dây"); } }
        public static string NextLevel { get { return Pick("Next Level", "Màn tiếp"); } }
        public static string Confirm { get { return Pick("Confirm", "Xác nhận"); } }
        public static string Cancel { get { return Pick("Cancel", "Hủy"); } }
        public static string Profile { get { return Pick("Picnic Profile", "Hồ sơ người chơi"); } }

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
            return Pick("Level ", "Màn ") + id;
        }

        public static string ChapterTitle(int ch)
        {
            return Pick("World ", "Vùng đất ") + ch;
        }

        public static string SceneTitle(int sc)
        {
            return Pick("World ", "Cảnh ") + sc;
        }

        public static string RestartConfirmTitle
        {
            get { return Pick("Restart Level?", "Chơi lại màn này?"); }
        }

        public static string RestartConfirmBody(int streak)
        {
            if (streak > 0)
                return Pick(
                    "You have a " + streak + "-win streak! Restarting will reset your streak.",
                    "Bạn đang có chuỗi " + streak + " trận thắng! Chơi lại sẽ làm mất chuỗi.");
            return Pick(
                "Reset all ribbons and start this puzzle from the beginning?",
                "Đặt lại toàn bộ kệ giỏ và bắt đầu lại từ đầu?");
        }

        public static string VictoryTitle
        {
            get { return Pick("COMPLETED!", "HOÀN THÀNH!"); }
        }

        public static string VictorySubtitle
        {
            get { return Pick("All picnic baskets harvested!", "Toàn bộ giỏ trái cây đã thu hoạch đầy ắp!"); }
        }

        public static string OutOfMovesTitle(bool isDeadLoop)
        {
            return isDeadLoop
                ? Pick("Closed Loop!", "Vòng lặp bế tắc!")
                : Pick("Out of Moves!", "Hết nước di chuyển!");
        }

        public static string OutOfMovesHint(bool canAddVine)
        {
            return canAddVine
                ? Pick("Undo a move, add +1 Ribbon, or Restart", "Đi lại 1 bước, Thêm +1 Dây hoặc Chơi lại")
                : Pick("Undo a move or Restart to try a new path", "Đi lại bước trước hoặc Chơi lại hướng khác");
        }
    }
}
