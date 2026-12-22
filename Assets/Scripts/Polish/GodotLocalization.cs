using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace SortStreak.Polish
{
    public readonly struct GodotLocaleInfo
    {
        public readonly string Code;
        public readonly string NativeName;
        public readonly string EnglishName;
        public readonly bool IsRtl;

        public GodotLocaleInfo(string code, string nativeName, string englishName, bool isRtl = false)
        {
            Code = code;
            NativeName = nativeName;
            EnglishName = englishName;
            IsRtl = isRtl;
        }
    }

    /// <summary>
    /// 1:1 Unity port of Godot 4 TranslationServer + OptimizedTranslation (.translation binary)
    /// + ApplySystemLocaleStep + RankCountryCatalog localized country names.
    /// Loads all 44 official Godot localization binaries directly from Resources/Localization/Godot/
    /// with O(1) FNV-1a hash lookup + SMAZ decompression and automatic fallback to "en".
    /// </summary>
    public static class GodotLocalization
    {
        private const string LocalePrefKey = "SortStreak.Locale";
        private const string LegacyViPrefKey = "SortStreak.LangVi";
        private const string GodotResPrefix = "Localization/Godot/translations.";
        private const string CountryCatalogRes = "Localization/Countries/rank_country_catalog";
        private const string CountryNamesPrefix = "Localization/Countries/names_";

        /// <summary>
        /// All 44 official locales shipped in the Godot APK (EN & VI pinned first for convenience,
        /// followed by popular global languages and the full European/Asian/RTL roster).
        /// </summary>
        public static readonly GodotLocaleInfo[] SupportedLocales =
        {
            new GodotLocaleInfo("en", "English", "English"),
            new GodotLocaleInfo("vi", "Tiếng Việt", "Vietnamese"),
            new GodotLocaleInfo("ja", "日本語", "Japanese"),
            new GodotLocaleInfo("ko", "한국어", "Korean"),
            new GodotLocaleInfo("zh_CN", "简体中文", "Chinese (Simplified)"),
            new GodotLocaleInfo("zh_TW", "繁體中文", "Chinese (Traditional)"),
            new GodotLocaleInfo("es", "Español", "Spanish"),
            new GodotLocaleInfo("fr", "Français", "French"),
            new GodotLocaleInfo("de", "Deutsch", "German"),
            new GodotLocaleInfo("pt_BR", "Português (Brasil)", "Portuguese (Brazil)"),
            new GodotLocaleInfo("pt_PT", "Português (Portugal)", "Portuguese (Portugal)"),
            new GodotLocaleInfo("it", "Italiano", "Italian"),
            new GodotLocaleInfo("ru", "Русский", "Russian"),
            new GodotLocaleInfo("th", "ไทย", "Thai"),
            new GodotLocaleInfo("id", "Bahasa Indonesia", "Indonesian"),
            new GodotLocaleInfo("ms", "Bahasa Melayu", "Malay"),
            new GodotLocaleInfo("fil", "Filipino", "Filipino"),
            new GodotLocaleInfo("tr", "Türkçe", "Turkish"),
            new GodotLocaleInfo("pl", "Polski", "Polish"),
            new GodotLocaleInfo("nl", "Nederlands", "Dutch"),
            new GodotLocaleInfo("uk", "Українська", "Ukrainian"),
            new GodotLocaleInfo("sv", "Svenska", "Swedish"),
            new GodotLocaleInfo("nb", "Norsk Bokmål", "Norwegian"),
            new GodotLocaleInfo("da", "Dansk", "Danish"),
            new GodotLocaleInfo("fi", "Suomi", "Finnish"),
            new GodotLocaleInfo("cs", "Čeština", "Czech"),
            new GodotLocaleInfo("ro", "Română", "Romanian"),
            new GodotLocaleInfo("hu", "Magyar", "Hungarian"),
            new GodotLocaleInfo("el", "Ελληνικά", "Greek"),
            new GodotLocaleInfo("bg", "Български", "Bulgarian"),
            new GodotLocaleInfo("sk", "Slovenčina", "Slovak"),
            new GodotLocaleInfo("hr", "Hrvatski", "Croatian"),
            new GodotLocaleInfo("sr", "Српски", "Serbian"),
            new GodotLocaleInfo("sl", "Slovenščina", "Slovenian"),
            new GodotLocaleInfo("lt", "Lietuvių", "Lithuanian"),
            new GodotLocaleInfo("lv", "Latviešu", "Latvian"),
            new GodotLocaleInfo("et", "Eesti", "Estonian"),
            new GodotLocaleInfo("is", "Íslenska", "Icelandic"),
            new GodotLocaleInfo("mt", "Malti", "Maltese"),
            new GodotLocaleInfo("bn", "বাংলা", "Bengali"),
            new GodotLocaleInfo("ta", "தமிழ்", "Tamil"),
            new GodotLocaleInfo("ar", "العربية", "Arabic", true),
            new GodotLocaleInfo("ur", "اردو", "Urdu", true),
            new GodotLocaleInfo("he", "עברית", "Hebrew", true),
        };

        private static readonly Dictionary<string, GodotLocaleInfo> LocaleByCode = BuildLocaleMap();
        private static readonly GodotLocaleInfo[] LtrLocales = BuildLtrLocales();

        /// <summary>
        /// When false (default), hides the 3 RTL locales (ar, ur, he) from Settings and falls back
        /// to English until an RTL text shaper and NotoSansHebrew font are bundled.
        /// </summary>
        public static bool IncludeRtlInPicker = false;

        /// <summary>
        /// Locales presented in the Settings picker (41 verified LTR locales by default; all 44 if IncludeRtlInPicker is true).
        /// </summary>
        public static GodotLocaleInfo[] SelectableLocales => IncludeRtlInPicker ? SupportedLocales : LtrLocales;

        // Fruit-theme vocabulary overrides (EN & VI) replacing Godot Flower/Pot terms with Fruit/Basket terms
        private static readonly Dictionary<string, string> FruitOverridesEn = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "DAILY_CHECKIN_DAY_1_HINT", "You're off to a fresh fruity start!" },
            { "DAILY_CHECKIN_DAY_3_HINT", "Your daily harvest is growing strong!" },
            { "DAILY_CHECKIN_DAY_4_HINT", "Look at you go! Keep harvesting!" },
            { "DAILY_CHECKIN_DAY_6_HINT", "One more day to a full fruit basket!" },
            { "DAILY_CHECKIN_DAY_7_HINT", "Seven days, seven wins - a full sweet harvest!" },
            { "GAME_STREAK_BEST_BLOOM", "Your sweetest harvest yet!" },
            { "GAME_STREAK_BLOOMING", "Keep sorting sweet!" },
            { "GAME_STREAK_BRILLIANT", "Brilliant fruit sorting!" },
            { "GAME_STREAK_PETAL_POWER", "Fruit power!" },
            { "GAME_STREAK_RANK_BLOOM", "Shining in the top %d%%!" },
            { "GAME_STUCK_PRAISE_LATE_1", "You've filled %d baskets. Keep the momentum going!" },
            { "GAME_STUCK_PRAISE_LATE_2", "%d baskets filled! Bring the remaining fruits together." },
            { "GAME_STUCK_PRAISE_LATE_3", "You've filled %d baskets. Let's finish the rest!" },
            { "GUIDE_ROOT_SWAP", "Drag the top fruit to swap columns and match the basket." },
            { "JUICE_DEAD_CHEER_PLAIN_1", "More fruits are waiting to fill the remaining baskets." },
            { "JUICE_DEAD_CHEER_PROGRESS_1", "You've filled {ACCENT_OPEN}%d baskets{ACCENT_CLOSE}. Keep going for the rest!" },
            { "JUICE_DEAD_CHEER_PROGRESS_2", "You've filled {ACCENT_OPEN}%d baskets{ACCENT_CLOSE}. Don't let the rest stop you." },
            { "JUICE_DEAD_CHEER_PROGRESS_3", "That's {ACCENT_OPEN}%d baskets{ACCENT_CLOSE} filled. See this challenge through!" },
            { "JUICE_FIRST_LINK_FULL_BLOOM", "Sweet Harvest!" },
            { "JUICE_FROZEN_GUIDE_DESC", "Fruit chains with ice cubes cannot be moved." },
            { "JUICE_FROZEN_MOVE_BLOCKED", "Fruit chains with ice cubes cannot be moved." },
            { "JUICE_LOCK_GUIDE_DESC_COLOR", "Fill a basket of the marked fruit to unlock these fruits." },
            { "JUICE_LOCK_GUIDE_DESC_COUNT", "Fill {N} baskets of any fruit to unlock this crate." },
            { "JUICE_LOCK_GUIDE_DESC_COUNT_ONE", "Fill {N} basket of any fruit to unlock this crate." },
            { "JUICE_LOCK_GUIDE_TITLE", "Locked Crate" },
            { "JUICE_PROP_FILL_POT_EMPTY_TOAST", "No basket can be filled right now." },
            { "JUICE_ROPE_CAPACITY_MAX_FLOWERS", "Max %d fruits per rope" },
            { "JUICE_RULE_MAX_FLOWERS", "Max {n} fruits" },
            { "JUICE_SUNLIGHT_GUIDE_DESC", "Collect a full column of sunlight to melt the ice, then harvest the fruits." },
            { "JUICE_TOAST_LOCKED_GRAB", "Locked fruits can't move yet. Complete the crate goal to unlock them." },
            { "JUICE_TOAST_MYSTERY_EMPTY_ONLY", "Mystery gifts can only go on empty ropes." },
            { "JUICE_TOAST_ROPE_SPACE", "Room for {x} more fruits on this rope." },
            { "JUICE_TUTOR_CONNECT_FLOWERS", "Drag the fruit stack to connect matching fruits." },
            { "JUICE_TUTOR_DRAG_SAME_COLOR", "Connect fruits of the same kind." },
            { "JUICE_TUTOR_FREE", "Harvest the remaining baskets!" },
            { "JUICE_TUTOR_GRAB_GLOWING", "Start dragging from the glowing fruit." },
            { "JUICE_TUTOR_MYSTERY_REVEAL", "Move the fruits below the mystery gift to reveal what's inside!" },
            { "JUICE_TUTOR_STEP1", "Hold the glowing fruit and drag it with those below onto a matching fruit." },
            { "JUICE_TUTOR_STEP2", "Match fruits with the same-colored basket." },
            { "JUICE_TUTOR_STEP3", "Empty ropes accept any fruit." },
            { "JUICE_TUTOR_WHY_COLOR", "Match the bottom fruit to drop here!" },
            { "JUICE_TUTOR_WHY_FULL", "This rope can't hold that many fruits." },
            { "JUICE_UNLOCK_FILL_POT_DESC", "Instantly fill one basket with matching fruits." },
            { "JUICE_UNLOCK_FILL_POT_TITLE", "Fill a Basket" },
            { "TIMED_CHALLENGE_BANNER_DESCRIPTION", "Complete as many baskets as you can!" },
            { "TIMED_CHALLENGE_ENCOURAGEMENT_1", "Every basket counts!" },
            { "TIMED_CHALLENGE_ENCOURAGEMENT_4", "One more basket next time!" },
            { "TIMED_CHALLENGE_ENCOURAGEMENT_5", "Let your sweet skills shine!" },
            { "TIMED_CHALLENGE_ENCOURAGEMENT_9", "More harvests, more fun!" },
            { "TIMED_CHALLENGE_RESULT", "%d baskets completed! Ahead of %.1f%% of players!" },
        };

        private static readonly Dictionary<string, string> FruitOverridesVi = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "DAILY_CHECKIN_DAY_1_HINT", "Khởi đầu thật ngọt ngào cho mùa thu hoạch!" },
            { "DAILY_CHECKIN_DAY_3_HINT", "Chuỗi thắng mỗi ngày đang ngày càng đậm vị!" },
            { "DAILY_CHECKIN_DAY_4_HINT", "Bạn chơi hay quá! Tiếp tục thu hoạch nhé!" },
            { "DAILY_CHECKIN_DAY_6_HINT", "Chỉ một ngày nữa là đầy ắp giỏ quà!" },
            { "DAILY_CHECKIN_DAY_7_HINT", "Bảy ngày, bảy chiến thắng - một tuần bội thu!" },
            { "GAME_STREAK_BEST_BLOOM", "Mùa thu hoạch rực rỡ nhất của bạn!" },
            { "GAME_STREAK_BLOOMING", "Tiếp tục thu hoạch nhé!" },
            { "GAME_STREAK_BRILLIANT", "Xếp quả thật tuyệt vời!" },
            { "GAME_STREAK_PETAL_POWER", "Sức mạnh trái cây!" },
            { "GAME_STREAK_RANK_BLOOM", "Tỏa sáng trong top %d%%!" },
            { "GAME_STUCK_PRAISE_LATE_1", "Bạn đã lấp đầy %d giỏ quả. Cứ thế nhé!" },
            { "GAME_STUCK_PRAISE_LATE_2", "Đã lấp đầy %d giỏ quả! Hãy gom những màu còn lại." },
            { "GAME_STUCK_PRAISE_LATE_3", "Bạn đã lấp đầy %d giỏ quả. Cùng hoàn thành phần còn lại nào!" },
            { "GUIDE_ROOT_SWAP", "Kéo quả trên cùng để đổi chỗ hai cột và ghép với giỏ cùng loại." },
            { "JUICE_DEAD_CHEER_PLAIN_1", "Vẫn còn trái cây đang chờ lấp đầy những giỏ còn lại." },
            { "JUICE_DEAD_CHEER_PROGRESS_1", "Bạn đã đầy {ACCENT_OPEN}%d giỏ{ACCENT_CLOSE}. Tiếp tục với những giỏ còn lại nhé!" },
            { "JUICE_DEAD_CHEER_PROGRESS_2", "Bạn đã đầy {ACCENT_OPEN}%d giỏ{ACCENT_CLOSE}. Đừng để những giỏ còn lại làm bạn dừng bước." },
            { "JUICE_DEAD_CHEER_PROGRESS_3", "Đã đầy {ACCENT_OPEN}%d giỏ{ACCENT_CLOSE} rồi. Hoàn thành thử thách này nhé!" },
            { "JUICE_FIRST_LINK_FULL_BLOOM", "Thu hoạch đầy giỏ!" },
            { "JUICE_FROZEN_GUIDE_DESC", "Chuỗi quả có đá viên không thể di chuyển." },
            { "JUICE_FROZEN_MOVE_BLOCKED", "Chuỗi quả có đá viên không thể di chuyển." },
            { "JUICE_LOCK_GUIDE_DESC_COLOR", "Thu hoạch đầy một giỏ quả được đánh dấu để mở khóa." },
            { "JUICE_LOCK_GUIDE_DESC_COUNT", "Thu hoạch đầy {N} giỏ quả bất kỳ để mở khóa hộp gỗ này." },
            { "JUICE_LOCK_GUIDE_DESC_COUNT_ONE", "Thu hoạch đầy {N} giỏ quả bất kỳ để mở khóa hộp gỗ này." },
            { "JUICE_LOCK_GUIDE_TITLE", "Hộp gỗ bị khóa" },
            { "JUICE_PROP_FILL_POT_EMPTY_TOAST", "Hiện không có giỏ nào có thể lấp đầy." },
            { "JUICE_ROPE_CAPACITY_MAX_FLOWERS", "Tối đa %d quả trên mỗi dây" },
            { "JUICE_RULE_MAX_FLOWERS", "Tối đa {n} quả" },
            { "JUICE_SUNLIGHT_GUIDE_DESC", "Thu thập đầy một cột ánh nắng để làm tan băng, rồi thu hoạch quả." },
            { "JUICE_TOAST_LOCKED_GRAB", "Quả bị khóa chưa thể di chuyển. Hoàn thành mục tiêu trên bảng gỗ để mở khóa." },
            { "JUICE_TOAST_MYSTERY_EMPTY_ONLY", "Hộp quà bí ẩn chỉ đặt được lên dây trống." },
            { "JUICE_TOAST_ROPE_SPACE", "Dây này còn chỗ cho {x} quả." },
            { "JUICE_TUTOR_CONNECT_FLOWERS", "Kéo chuỗi quả để nối các trái cây cùng loại." },
            { "JUICE_TUTOR_DRAG_SAME_COLOR", "Nối những trái cây cùng loại." },
            { "JUICE_TUTOR_FREE", "Thu hoạch những giỏ quả còn lại!" },
            { "JUICE_TUTOR_GRAB_GLOWING", "Hãy kéo từ quả đang phát sáng." },
            { "JUICE_TUTOR_MYSTERY_REVEAL", "Di chuyển những quả bên dưới hộp bí ẩn để mở khóa nó!" },
            { "JUICE_TUTOR_STEP1", "Giữ quả phát sáng rồi kéo cùng những quả bên dưới đến quả cùng loại." },
            { "JUICE_TUTOR_STEP2", "Ghép trái cây vào giỏ cùng loại." },
            { "JUICE_TUTOR_STEP3", "Dây trống có thể nhận bất kỳ loại quả nào." },
            { "JUICE_TUTOR_WHY_COLOR", "Phải cùng loại với quả dưới cùng mới đặt được!" },
            { "JUICE_TUTOR_WHY_FULL", "Dây này không chứa nổi nhiều quả như vậy." },
            { "JUICE_UNLOCK_FILL_POT_DESC", "Lấp đầy một giỏ bằng trái cây cùng loại ngay lập tức." },
            { "JUICE_UNLOCK_FILL_POT_TITLE", "Làm đầy một giỏ" },
            { "TIMED_CHALLENGE_BANNER_DESCRIPTION", "Thu hoạch càng nhiều giỏ quả càng tốt!" },
            { "TIMED_CHALLENGE_ENCOURAGEMENT_1", "Mỗi giỏ quả đều đáng quý!" },
            { "TIMED_CHALLENGE_ENCOURAGEMENT_4", "Lần tới thêm một giỏ nữa!" },
            { "TIMED_CHALLENGE_ENCOURAGEMENT_5", "Để tài năng xếp quả tỏa sáng nhé!" },
            { "TIMED_CHALLENGE_ENCOURAGEMENT_9", "Nhiều giỏ quả hơn, nhiều niềm vui hơn!" },
            { "TIMED_CHALLENGE_RESULT", "Hoàn thành %d giỏ quả! Vượt qua %.1f%% người chơi!" },
        };
        private static readonly Dictionary<string, string> LanguageWordByLocale = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "en", "Language" }, { "vi", "Ngôn ngữ" }, { "ja", "言語" }, { "ko", "언어" },
            { "zh_CN", "语言" }, { "zh_TW", "語言" }, { "es", "Idioma" }, { "fr", "Langue" },
            { "de", "Sprache" }, { "pt_BR", "Idioma" }, { "pt_PT", "Idioma" }, { "it", "Lingua" },
            { "ru", "Язык" }, { "th", "ภาษา" }, { "id", "Bahasa" }, { "ms", "Bahasa" },
            { "fil", "Wika" }, { "tr", "Dil" }, { "pl", "Język" }, { "nl", "Taal" },
            { "uk", "Мова" }, { "sv", "Språk" }, { "nb", "Språk" }, { "da", "Sprog" },
            { "fi", "Kieli" }, { "cs", "Jazyk" }, { "ro", "Limbă" }, { "hu", "Nyelv" },
            { "el", "Γλώσσα" }, { "bg", "Език" }, { "sk", "Jazyk" }, { "hr", "Jezik" },
            { "sr", "Језик" }, { "sl", "Jezik" }, { "lt", "Kalba" }, { "lv", "Valoda" },
            { "et", "Keel" }, { "is", "Tungumál" }, { "mt", "Lingwa" }, { "bn", "ভাষা" },
            { "ta", "மொழி" }, { "ar", "اللغة" }, { "ur", "زبان" }, { "he", "שפה" }
        };

        private static readonly Dictionary<string, string> LoadingWordByLocale = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "en", "Loading..." }, { "vi", "Đang tải..." }, { "ja", "読み込み中..." }, { "ko", "로딩 중..." },
            { "zh_CN", "加载中..." }, { "zh_TW", "載入中..." }, { "es", "Cargando..." }, { "fr", "Chargement..." },
            { "de", "Wird geladen..." }, { "pt_BR", "Carregando..." }, { "pt_PT", "A carregar..." }, { "it", "Caricamento..." },
            { "ru", "Загрузка..." }, { "th", "กำลังโหลด..." }, { "id", "Memuat..." }, { "ms", "Memuatkan..." },
            { "fil", "Naglo-load..." }, { "tr", "Yükleniyor..." }, { "pl", "Ładowanie..." }, { "nl", "Laden..." },
            { "uk", "Завантаження..." }, { "sv", "Laddar..." }, { "nb", "Laster..." }, { "da", "Indlæser..." },
            { "fi", "Ladataan..." }, { "cs", "Načítání..." }, { "ro", "Se încarcă..." }, { "hu", "Betöltés..." },
            { "el", "Φόρτωση..." }, { "bg", "Зареждане..." }, { "sk", "Načítava sa..." }, { "hr", "Učitavanje..." },
            { "sr", "Учитавање..." }, { "sl", "Nalaganje..." }, { "lt", "Kraunama..." }, { "lv", "Ielādē..." },
            { "et", "Laadimine..." }, { "is", "Hleður..." }, { "mt", "Qed jillowdja..." }, { "bn", "লোড হচ্ছে..." },
            { "ta", "ஏற்றுகிறது..." }, { "ar", "جاري التحميل..." }, { "ur", "لوڈ ہو رہا ہے..." }, { "he", "טוען..." }
        };

        private static readonly Dictionary<string, string> ClaimedWordByLocale = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "en", "CLAIMED!" }, { "vi", "ĐÃ NHẬN!" }, { "ja", "受取済み!" }, { "ko", "수령 완료!" },
            { "zh_CN", "已领取!" }, { "zh_TW", "已領取!" }, { "es", "¡RECIBIDO!" }, { "fr", "REÇU !" },
            { "de", "ERHALTEN!" }, { "pt_BR", "RESGATADO!" }, { "pt_PT", "RESGATADO!" }, { "it", "RICEVUTO!" },
            { "ru", "ПОЛУЧЕНО!" }, { "th", "รับแล้ว!" }, { "id", "DIKLAIM!" }, { "ms", "DITUNTUT!" },
            { "fil", "NAKUHA NA!" }, { "tr", "ALINDI!" }, { "pl", "ODEBRANO!" }, { "nl", "ONTVANGEN!" },
            { "uk", "ОТРИМАНО!" }, { "sv", "HÄMTAD!" }, { "nb", "HENTET!" }, { "da", "HENTET!" },
            { "fi", "LUNASTETTU!" }, { "cs", "ZÍSKÁNO!" }, { "ro", "REVENDICAT!" }, { "hu", "ÁTÁTVE!" },
            { "el", "ΛΗΦΘΗΚΕ!" }, { "bg", "ПОЛУЧЕНО!" }, { "sk", "ZÍSKANÉ!" }, { "hr", "PREUZETO!" },
            { "sr", "ПРЕУЗЕТО!" }, { "sl", "PREVZETO!" }, { "lt", "GAUTA!" }, { "lv", "SAŅEMTS!" },
            { "et", "SAADUD!" }, { "is", "SÓTT!" }, { "mt", "MIKSEB!" }, { "bn", "সংগৃহীত!" },
            { "ta", "பெறப்பட்டது!" }, { "ar", "تم الاستلام!" }, { "ur", "حاصل کر لیا!" }, { "he", "נאסף!" }
        };

        private static readonly Dictionary<string, string> LoadingSleepTipByLocale = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "vi", "Dành 30 phút chơi mỗi ngày sẽ giúp bạn có giấc ngủ ngon và sâu hơn" },
            { "en", "Playing 30 minutes a day helps you enjoy a deeper, more restful sleep" },
            { "ja", "毎日30分プレイすると、より深く心地よい眠りにつながります" },
            { "ko", "매일 30분 플레이하면 더 깊고 편안한 숙면에 도움이 됩니다" },
            { "zh_CN", "每天游玩30分钟，助你享受更香甜深沉的睡眠" },
            { "zh_TW", "每天遊玩30分鐘，助你享受更香甜深沉的睡眠" },
            { "es", "Jugar 30 minutos al día te ayudará a dormir mejor y más profundamente" },
            { "fr", "Jouer 30 minutes par jour vous aide à profiter d'un sommeil plus profond et réparateur" },
            { "de", "30 Minuten Spielen am Tag hilft dir, besser und tiefer zu schlafen" },
            { "pt_BR", "Jogar 30 minutos por dia ajuda você a ter um sono mais tranquilo e profundo" },
            { "pt_PT", "Jogar 30 minutos por dia ajuda a ter um sono mais tranquilo e profundo" },
            { "it", "Giocare 30 minuti al giorno ti aiuta a dormire meglio e più profondamente" },
            { "ru", "30 минут игры в день помогут вам спать крепче и глубже" },
            { "th", "เล่นวันละ 30 นาที ช่วยให้คุณนอนหลับได้สนิทและลึกยิ่งขึ้น" },
            { "id", "Bermain 30 menit setiap hari membantu tidurmu lebih nyenyak dan pulas" },
            { "ms", "Bermain 30 minit setiap hari membantu anda tidur lebih lena dan nyenyak" },
            { "fil", "Ang paglalaro ng 30 minuto araw-araw ay makakatulong para mas mahimbing ang iyong tulog" },
            { "tr", "Günde 30 dakika oynamak daha rahat ve derin bir uyku uyumanıza yardımcı olur" },
            { "pl", "30 minut gry dziennie pomoże Ci spać spokojniej i głębiej" },
            { "nl", "30 minuten per dag spelen helpt je om beter en dieper te slapen" },
            { "uk", "30 хвилин гри щодня допоможуть вам спати міцніше та глибше" },
            { "sv", "Att spela 30 minuter om dagen hjälper dig att sova djupare och bättre" },
            { "nb", "Å spille 30 minutter om dagen hjelper deg å sove dypere og bedre" },
            { "da", "At spille 30 minutter om dagen hjælper dig med at sove dybere og bedre" },
            { "fi", "30 minuutin pelaaminen päivässä auttaa sinua nukkumaan syvemmin ja paremmin" },
            { "cs", "30 minut hraní denně vám pomůže spát klidněji a hlouběji" },
            { "ro", "30 de minute de joc pe zi te ajută să ai un somn mai odihnitor și mai profund" },
            { "hu", "Napi 30 perc játék segít abban, hogy pihentetőbben és mélyebben aludj" },
            { "el", "30 λεπτά παιχνιδιού την ημέρα σας βοηθούν να κοιμάστε πιο βαθιά και ξεκούραστα" },
            { "bg", "30 минути игра на ден ще ви помогнат да спите по-спокойно и дълбоко" },
            { "sk", "30 minút hrania denne vám pomôže spať pokojnejšie a hlbšie" },
            { "hr", "30 minuta igranja dnevno pomoći će vam da spavate mirnije i dublje" },
            { "sr", "30 минута играња дневно помоћи ће вам да спавате мирније и дубље" },
            { "sl", "30 minut igranja na dan vam bo pomagalo spati globlje in mirneje" },
            { "lt", "30 minučių žaidimo per dieną padės miegoti ramiau ir giliau" },
            { "lv", "30 minūtes spēles dienā palīdzēs gulēt mierīgāk un dziļāk" },
            { "et", "30 minutit mängimist päevas aitab sul sügavamalt ja rahulikumalt magada" },
            { "is", "Að spila í 30 mínútur á dag hjálpar þér að sofa dýpra og betur" },
            { "mt", "Li tilgħab 30 minuta kuljum jgħinek torqod aħjar u aktar fil-fond" },
            { "bn", "প্রতিদিন ৩০ মিনিট খেললে আপনার ঘুম আরও গভীর ও প্রশান্তিদায়ক হবে" },
            { "ta", "தினமும் 30 நிமிடம் விளையாடுவது உங்களுக்கு ஆழமான மற்றும் நிம்மதியான தூக்கத்திற்கு உதவும்" },
            { "ar", "اللعب لمدة 30 دقيقة يومياً يساعدك على نوم أعمق وأكثر راحة" },
            { "ur", "روزانہ 30 منٹ کھیلنا آپ کو گہری اور پرسکون نیند میں مدد دیتا ہے" },
            { "he", "משחק של 30 דקות ביום עוזר לישון עמוק וטוב יותר" }
        };

        /// <summary>
        /// Fired whenever the active locale changes (1:1 Godot NOTIFICATION_TRANSLATION_CHANGED).
        /// </summary>
        public static event Action<string> OnLocaleChanged;

        private static bool _initialized;
        private static string _currentLocale = "en";
        private static BoardVisualTheme _activeTheme = BoardVisualTheme.FruitSwipeArt;
        private static OptimizedTranslationTable _activeTable;
        private static OptimizedTranslationTable _fallbackEnTable;
        private static readonly Dictionary<string, string> _lookupCache = new Dictionary<string, string>(256, StringComparer.Ordinal);

        // Localized country names (1:1 RankCountryCatalog.gd)
        private static bool _countryCatalogLoaded;
        private static readonly List<string> _countryCodes = new List<string>(256);
        private static readonly Dictionary<string, string> _englishCountryNames = new Dictionary<string, string>(256, StringComparer.OrdinalIgnoreCase);
        private static string _loadedCountryNamesLocale = "";
        private static readonly Dictionary<string, string> _localizedCountryNames = new Dictionary<string, string>(256, StringComparer.OrdinalIgnoreCase);

        public static string CurrentLocale
        {
            get
            {
                EnsureInitialized();
                return _currentLocale;
            }
        }

        public static GodotLocaleInfo CurrentLocaleInfo
        {
            get
            {
                EnsureInitialized();
                return LocaleByCode.TryGetValue(_currentLocale, out var info) ? info : SupportedLocales[0];
            }
        }

        public static bool IsVietnamese => string.Equals(CurrentLocale, "vi", StringComparison.OrdinalIgnoreCase);
        public static bool IsRtl => CurrentLocaleInfo.IsRtl;
        public static BoardVisualTheme ActiveTheme => _activeTheme;

        public static void SetTheme(BoardVisualTheme theme)
        {
            if (_activeTheme == theme) return;
            _activeTheme = theme;
            _lookupCache.Clear();
            OnLocaleChanged?.Invoke(CurrentLocale);
        }

        public static string LanguageLabel =>
            LanguageWordByLocale.TryGetValue(CurrentLocale, out var word) ? word : "Language";

        public static string LoadingLabel =>
            LoadingWordByLocale.TryGetValue(CurrentLocale, out var word) ? word : "Loading...";

        public static string ClaimedLabel =>
            ClaimedWordByLocale.TryGetValue(CurrentLocale, out var word) ? word : "CLAIMED!";

        public static string LoadingSleepTip =>
            LoadingSleepTipByLocale.TryGetValue(CurrentLocale, out var tip)
                ? tip
                : LoadingSleepTipByLocale["en"];

        public static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            _fallbackEnTable = LoadTable("en");

            string saved = PlayerPrefs.GetString(LocalePrefKey, "");
            if (!string.IsNullOrEmpty(saved))
            {
                _currentLocale = ResolveSupportedLocale(saved);
            }
            else if (PlayerPrefs.HasKey(LegacyViPrefKey))
            {
                _currentLocale = PlayerPrefs.GetInt(LegacyViPrefKey, 0) != 0 ? "vi" : "en";
            }
            else
            {
                _currentLocale = ResolveSupportedLocale(DetectSystemLocale());
            }

            _activeTable = string.Equals(_currentLocale, "en", StringComparison.Ordinal)
                ? _fallbackEnTable
                : (LoadTable(_currentLocale) ?? _fallbackEnTable);
            _lookupCache.Clear();
        }

        /// <summary>
        /// Switches active locale at runtime (persisted across restarts) and broadcasts OnLocaleChanged.
        /// </summary>
        public static void SetLocale(string localeCode)
        {
            EnsureInitialized();
            string resolved = ResolveSupportedLocale(localeCode);
            bool changed = !string.Equals(_currentLocale, resolved, StringComparison.Ordinal);

            _currentLocale = resolved;
            PlayerPrefs.SetString(LocalePrefKey, resolved);
            PlayerPrefs.SetInt(LegacyViPrefKey, string.Equals(resolved, "vi", StringComparison.Ordinal) ? 1 : 0);
            PlayerPrefs.Save();

            if (!changed && _activeTable != null) return;

            _activeTable = string.Equals(resolved, "en", StringComparison.Ordinal)
                ? _fallbackEnTable
                : (LoadTable(resolved) ?? _fallbackEnTable);
            _lookupCache.Clear();
            _loadedCountryNamesLocale = "";

            OnLocaleChanged?.Invoke(_currentLocale);
        }

        /// <summary>
        /// Exact 1:1 port of Godot's ApplySystemLocaleStep.gd (OS.get_locale() -> 44 supported codes).
        /// </summary>
        public static string DetectSystemLocale()
        {
            try
            {
                string cultureName = CultureInfo.CurrentUICulture != null ? CultureInfo.CurrentUICulture.Name : "";
                if (!string.IsNullOrEmpty(cultureName))
                {
                    string mapped = MapSystemLocaleString(cultureName);
                    if (!string.IsNullOrEmpty(mapped)) return mapped;
                }
            }
            catch { /* fall through to Application.systemLanguage */ }

            switch (Application.systemLanguage)
            {
                case SystemLanguage.Vietnamese: return "vi";
                case SystemLanguage.Japanese: return "ja";
                case SystemLanguage.Korean: return "ko";
                case SystemLanguage.ChineseTraditional: return "zh_TW";
                case SystemLanguage.ChineseSimplified:
                case SystemLanguage.Chinese: return "zh_CN";
                case SystemLanguage.Spanish: return "es";
                case SystemLanguage.French: return "fr";
                case SystemLanguage.German: return "de";
                case SystemLanguage.Portuguese: return "pt_BR";
                case SystemLanguage.Italian: return "it";
                case SystemLanguage.Russian: return "ru";
                case SystemLanguage.Thai: return "th";
                case SystemLanguage.Indonesian: return "id";
                case SystemLanguage.Turkish: return "tr";
                case SystemLanguage.Polish: return "pl";
                case SystemLanguage.Dutch: return "nl";
                case SystemLanguage.Ukrainian: return "uk";
                case SystemLanguage.Swedish: return "sv";
                case SystemLanguage.Norwegian: return "nb";
                case SystemLanguage.Danish: return "da";
                case SystemLanguage.Finnish: return "fi";
                case SystemLanguage.Czech: return "cs";
                case SystemLanguage.Romanian: return "ro";
                case SystemLanguage.Hungarian: return "hu";
                case SystemLanguage.Greek: return "el";
                case SystemLanguage.Bulgarian: return "bg";
                case SystemLanguage.Slovak: return "sk";
                case SystemLanguage.SerboCroatian: return "hr";
                case SystemLanguage.Slovenian: return "sl";
                case SystemLanguage.Lithuanian: return "lt";
                case SystemLanguage.Latvian: return "lv";
                case SystemLanguage.Estonian: return "et";
                case SystemLanguage.Icelandic: return "is";
                case SystemLanguage.Arabic: return "ar";
                case SystemLanguage.Hebrew: return "he";
                default: return "en";
            }
        }

        public static string ResolveSupportedLocale(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "en";
            string normalized = raw.Trim().Replace('-', '_');
            string code = LocaleByCode.TryGetValue(normalized, out var exact)
                ? exact.Code
                : (MapSystemLocaleString(normalized) ?? "en");
            if (!IncludeRtlInPicker && LocaleByCode.TryGetValue(code, out var info) && info.IsRtl)
                return "en";
            return code;
        }

        private static string MapSystemLocaleString(string fullLocale)
        {
            if (string.IsNullOrWhiteSpace(fullLocale)) return "en";
            string norm = fullLocale.Trim().Replace('-', '_');
            string[] parts = norm.Split('_');
            string lang = parts[0].ToLowerInvariant();
            string upper = norm.ToUpperInvariant();

            if (lang == "zh")
            {
                bool trad = upper.Contains("TW") || upper.Contains("HK") || upper.Contains("MO") || upper.Contains("HANT");
                return trad ? "zh_TW" : "zh_CN";
            }
            if (lang == "pt")
                return upper.Contains("BR") ? "pt_BR" : "pt_PT";
            if (lang == "in") return "id";
            if (lang == "tl") return "fil";
            if (lang == "no") return "nb";
            if (lang == "iw") return "he";

            if (LocaleByCode.TryGetValue(lang, out var match))
                return match.Code;
            return "en";
        }

        /// <summary>
        /// Exact Godot tr(key): looks up active OptimizedTranslation table, then falls back to "en",
        /// then fallback parameter, then key itself.
        /// </summary>
        public static string Tr(string key, string fallback = null)
        {
            if (string.IsNullOrEmpty(key)) return fallback ?? "";
            EnsureInitialized();

            if (_lookupCache.TryGetValue(key, out string cached))
                return cached;

            // Fruit-theme vocabulary override for EN & VI (replaces flower/pot wording with fruit/basket)
            if (_activeTheme == BoardVisualTheme.FruitSwipeArt)
            {
                if (string.Equals(_currentLocale, "vi", StringComparison.OrdinalIgnoreCase) &&
                    FruitOverridesVi.TryGetValue(key, out string viFruit))
                {
                    _lookupCache[key] = viFruit;
                    return viFruit;
                }
                if (string.Equals(_currentLocale, "en", StringComparison.OrdinalIgnoreCase) &&
                    FruitOverridesEn.TryGetValue(key, out string enFruit))
                {
                    _lookupCache[key] = enFruit;
                    return enFruit;
                }
            }

            string result = _activeTable != null ? _activeTable.Lookup(key) : null;
            if (string.IsNullOrEmpty(result) && _fallbackEnTable != null && _activeTable != _fallbackEnTable)
                result = _fallbackEnTable.Lookup(key);

            if (!string.IsNullOrEmpty(result))
            {
                _lookupCache[key] = result;
                return result;
            }

            return fallback ?? key;
        }

        public static bool HasKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            EnsureInitialized();
            if (_activeTable != null && _activeTable.Lookup(key) != null) return true;
            if (_fallbackEnTable != null && _fallbackEnTable.Lookup(key) != null) return true;
            return false;
        }

        /// <summary>
        /// Godot printf-style formatting (%d, %s, %.1f, %%) for translated keys.
        /// </summary>
        public static string TrFmt(string key, params object[] args)
        {
            string raw = Tr(key);
            return FormatPrintf(raw, args);
        }

        public static string FormatPrintf(string template, params object[] args)
        {
            if (string.IsNullOrEmpty(template)) return "";
            if (args == null || args.Length == 0) return template.Replace("%%", "%");

            var sb = new StringBuilder(template.Length + 24);
            int argIndex = 0;
            for (int i = 0; i < template.Length; i++)
            {
                char c = template[i];
                if (c == '%' && i + 1 < template.Length)
                {
                    char next = template[i + 1];
                    if (next == '%')
                    {
                        sb.Append('%');
                        i++;
                        continue;
                    }
                    if (next == 'd' || next == 's' || next == 'f')
                    {
                        if (argIndex < args.Length)
                            sb.Append(FormatArg(args[argIndex++], next, -1));
                        else
                            sb.Append('%').Append(next);
                        i++;
                        continue;
                    }
                    if (next == '.' && i + 3 < template.Length && char.IsDigit(template[i + 2]) && template[i + 3] == 'f')
                    {
                        int decimals = template[i + 2] - '0';
                        if (argIndex < args.Length)
                            sb.Append(FormatArg(args[argIndex++], 'f', decimals));
                        i += 3;
                        continue;
                    }
                }
                sb.Append(c);
            }
            return sb.ToString();
        }

        private static string FormatArg(object value, char spec, int decimals)
        {
            if (value == null) return "";
            if (spec == 'f' && decimals >= 0)
            {
                if (value is float fv) return fv.ToString("F" + decimals, CultureInfo.InvariantCulture);
                if (value is double dv) return dv.ToString("F" + decimals, CultureInfo.InvariantCulture);
            }
            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
        }

        /// <summary>
        /// 1:1 Godot RankCountryCatalog.gd: returns the ordered ISO country code list (249 countries).
        /// </summary>
        public static IReadOnlyList<string> CountryCodes
        {
            get
            {
                EnsureCountryCatalogLoaded();
                return _countryCodes;
            }
        }

        /// <summary>
        /// 1:1 Godot RankCountryCatalog.country_name(code): returns localized country name in active locale!
        /// </summary>
        public static string CountryName(string isoCode)
        {
            if (string.IsNullOrWhiteSpace(isoCode)) return "";
            EnsureCountryCatalogLoaded();
            EnsureLocalizedCountryNamesLoaded();

            string code = isoCode.Trim().ToUpperInvariant();
            if (code == "XC") code = "CG";

            if (_localizedCountryNames.TryGetValue(code, out string localized) && !string.IsNullOrEmpty(localized))
                return localized;
            if (_englishCountryNames.TryGetValue(code, out string enName) && !string.IsNullOrEmpty(enName))
                return enName;
            return code;
        }

        private static void EnsureCountryCatalogLoaded()
        {
            if (_countryCatalogLoaded) return;
            _countryCatalogLoaded = true;
            _countryCodes.Clear();
            _englishCountryNames.Clear();

            var ta = Resources.Load<TextAsset>(CountryCatalogRes);
            if (ta == null || string.IsNullOrEmpty(ta.text)) return;

            // Parse {"countries":[{"code":"AF","name":"Afghanistan"}, ...]}
            string txt = ta.text;
            int idx = 0;
            while (idx < txt.Length)
            {
                int cPos = txt.IndexOf("\"code\"", idx, StringComparison.Ordinal);
                if (cPos < 0) break;
                string code = ReadJsonStringAfterColon(txt, cPos + 6, out int afterCode);
                int nPos = txt.IndexOf("\"name\"", afterCode, StringComparison.Ordinal);
                if (nPos < 0) break;
                string name = ReadJsonStringAfterColon(txt, nPos + 6, out int afterName);
                idx = afterName;
                if (!string.IsNullOrEmpty(code) && !_englishCountryNames.ContainsKey(code))
                {
                    _countryCodes.Add(code);
                    _englishCountryNames[code] = name ?? code;
                }
            }
        }

        private static void EnsureLocalizedCountryNamesLoaded()
        {
            string locale = CurrentLocale.Replace('-', '_').ToLowerInvariant();
            if (string.Equals(_loadedCountryNamesLocale, locale, StringComparison.Ordinal))
                return;

            _loadedCountryNamesLocale = locale;
            _localizedCountryNames.Clear();
            if (locale.StartsWith("en", StringComparison.Ordinal))
                return;

            var ta = Resources.Load<TextAsset>(CountryNamesPrefix + locale);
            if (ta == null)
            {
                int us = locale.IndexOf('_');
                if (us > 0) ta = Resources.Load<TextAsset>(CountryNamesPrefix + locale.Substring(0, us));
            }
            if (ta == null || string.IsNullOrEmpty(ta.text)) return;

            ParseFlatJsonStringMap(ta.text, _localizedCountryNames);
        }

        private static void ParseFlatJsonStringMap(string json, Dictionary<string, string> target)
        {
            int i = 0;
            int len = json.Length;
            while (i < len)
            {
                int q1 = json.IndexOf('"', i);
                if (q1 < 0) break;
                string key = ReadJsonString(json, q1, out int afterKey);
                int colon = json.IndexOf(':', afterKey);
                if (colon < 0) break;
                string val = ReadJsonStringAfterColon(json, colon, out int afterVal);
                i = afterVal;
                if (!string.IsNullOrEmpty(key) && val != null)
                    target[key] = val;
            }
        }

        private static string ReadJsonStringAfterColon(string json, int start, out int nextIndex)
        {
            int q = json.IndexOf('"', start);
            if (q < 0) { nextIndex = json.Length; return null; }
            return ReadJsonString(json, q, out nextIndex);
        }

        private static string ReadJsonString(string json, int openQuote, out int nextIndex)
        {
            var sb = new StringBuilder(32);
            int i = openQuote + 1;
            int len = json.Length;
            while (i < len)
            {
                char c = json[i++];
                if (c == '"')
                {
                    nextIndex = i;
                    return sb.ToString();
                }
                if (c == '\\' && i < len)
                {
                    char esc = json[i++];
                    switch (esc)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (i + 4 <= len && int.TryParse(json.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int cp))
                            {
                                sb.Append((char)cp);
                                i += 4;
                            }
                            break;
                        default: sb.Append(esc); break;
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }
            nextIndex = len;
            return sb.ToString();
        }

        private static Dictionary<string, GodotLocaleInfo> BuildLocaleMap()
        {
            var map = new Dictionary<string, GodotLocaleInfo>(SupportedLocales.Length, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < SupportedLocales.Length; i++)
                map[SupportedLocales[i].Code] = SupportedLocales[i];
            return map;
        }

        private static GodotLocaleInfo[] BuildLtrLocales()
        {
            var list = new List<GodotLocaleInfo>(SupportedLocales.Length);
            for (int i = 0; i < SupportedLocales.Length; i++)
                if (!SupportedLocales[i].IsRtl) list.Add(SupportedLocales[i]);
            return list.ToArray();
        }

        private static OptimizedTranslationTable LoadTable(string locale)
        {
            var ta = Resources.Load<TextAsset>(GodotResPrefix + locale);
            if (ta == null || ta.bytes == null || ta.bytes.Length < 32) return null;
            try
            {
                return OptimizedTranslationTable.Parse(ta.bytes);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[GodotLocalization] Failed to parse translations.{locale}.bytes: {ex.Message}");
                return null;
            }
        }

        // =========================================================================
        // Exact Godot 4 RSRC OptimizedTranslation Binary Parser + SMAZ Decompressor
        // =========================================================================
        private sealed class OptimizedTranslationTable
        {
            private int[] _hashTable;
            private int[] _bucketTable;
            private byte[] _strings;

            private static readonly string[] SmazCodebook =
            {
                " ", "the", "e", "t", "a", "of", "o", "and", "i", "n", "s", "e ", "r", " th",
                " t", "in", "he", "th", "h", "he ", "to", "\r\n", "l", "s ", "d", " a", "an",
                "er", "c", " o", "d ", "on", " of", "re", "of ", "t ", ", ", "is", "u", "at",
                "   ", "n ", "or", "which", "f", "m", "as", "it", "that", "\n", "was", "en",
                "  ", " w", "es", " an", " i", "\r", "f ", "g", "p", "nd", " s", "nd ", "ed ",
                "w", "ed", "http://", "for", "te", "ing", "y ", "The", " c", "ti", "r ", "his",
                "st", " in", "ar", "nt", ",", " to", "y", "ng", " h", "with", "le", "al", "to ",
                "b", "ou", "be", "were", " b", "se", "o ", "ent", "ha", "ng ", "their", "\"",
                "hi", "from", " f", "in ", "de", "ion", "me", "v", ".", "ve", "all", "re ",
                "ri", "ro", "is ", "co", "f t", "are", "ea", ". ", "her", " m", "er ", " p",
                "es ", "by", "they", "di", "ra", "ic", "not", "s, ", "d t", "at ", "ce", "la",
                "h ", "ne", "as ", "tio", "on ", "n t", "io", "we", " a ", "om", ", a", "s o",
                "ur", "li", "ll", "ch", "had", "this", "e t", "g ", "e\r\n", " wh", "ere",
                " co", "e o", "a ", "us", " d", "ss", "\n\r\n", "\r\n\r", "=\"", " be", " e",
                "s a", "ma", "one", "t t", "or ", "but", "el", "so", "l ", "e s", "s,", "no",
                "ter", " wa", "iv", "ho", "e a", " r", "hat", "s t", "ns", "ch ", "wh", "tr",
                "ut", "/", "have", "ly ", "ta", " ha", " on", "tha", "-", " l", "ati", "en ",
                "pe", " re", "there", "ass", "si", " fo", "wa", "ec", "our", "who", "its", "z",
                "fo", "rs", ">", "ot", "un", "<", "im", "th ", "nc", "ate", "><", "ver", "ad",
                " we", "ly", "ee", " n", "id", " cl", "ac", "il", "</", "rt", " wi", "div",
                "e, ", " it", "whi", " ma", "ge", "x", "e c", "men", ".com"
            };

            public static OptimizedTranslationTable Parse(byte[] data)
            {
                if (data.Length < 48 || data[0] != (byte)'R' || data[1] != (byte)'S' || data[2] != (byte)'R' || data[3] != (byte)'C')
                    return null;

                using (var ms = new MemoryStream(data, false))
                using (var br = new BinaryReader(ms, Encoding.UTF8))
                {
                    ms.Position = 4;
                    br.ReadUInt32(); // big endian flag
                    br.ReadUInt32(); // use real64
                    br.ReadUInt32(); // ver major
                    br.ReadUInt32(); // ver minor
                    br.ReadUInt32(); // format version

                    int typeLen = br.ReadInt32();
                    ms.Position += typeLen;
                    br.ReadInt64(); // import metadata offset
                    uint flags = br.ReadUInt32();
                    br.ReadInt64(); // uid
                    ms.Position += 11 * 4; // reserved

                    int stringCount = br.ReadInt32();
                    var snames = new string[stringCount];
                    for (int i = 0; i < stringCount; i++)
                    {
                        int sl = br.ReadInt32();
                        byte[] raw = br.ReadBytes(sl);
                        int trim = raw.Length;
                        while (trim > 0 && raw[trim - 1] == 0) trim--;
                        snames[i] = Encoding.UTF8.GetString(raw, 0, trim);
                    }

                    int extCount = br.ReadInt32();
                    for (int i = 0; i < extCount; i++)
                    {
                        int extTypeLen = br.ReadInt32();
                        ms.Position += extTypeLen;
                        int extPathLen = br.ReadInt32();
                        ms.Position += extPathLen;
                        if ((flags & 2u) != 0) ms.Position += 8;
                    }

                    int intCount = br.ReadInt32();
                    var intOffsets = new long[intCount];
                    for (int i = 0; i < intCount; i++)
                    {
                        int ipathLen = br.ReadInt32();
                        ms.Position += ipathLen;
                        intOffsets[i] = br.ReadInt64();
                    }

                    var table = new OptimizedTranslationTable();
                    for (int idx = 0; idx < intCount; idx++)
                    {
                        ms.Position = intOffsets[idx];
                        int cnameLen = br.ReadInt32();
                        ms.Position += cnameLen;
                        int propCount = br.ReadInt32();
                        for (int p = 0; p < propCount; p++)
                        {
                            int nameIdx = br.ReadInt32();
                            string pname = (nameIdx >= 0 && nameIdx < snames.Length) ? snames[nameIdx] : "";
                            uint vtype = br.ReadUInt32();

                            switch (vtype)
                            {
                                case 1: // NIL
                                    break;
                                case 2: // BOOL
                                case 3: // INT
                                case 4: // FLOAT
                                    ms.Position += 4;
                                    break;
                                case 5: // STRING (no 4-byte padding in Godot 4 binary variant)
                                {
                                    int sl = br.ReadInt32();
                                    ms.Position += sl;
                                    break;
                                }
                                case 24: // OBJECT
                                {
                                    uint otype = br.ReadUInt32();
                                    if (otype == 1)
                                    {
                                        int l1 = br.ReadInt32(); ms.Position += (l1 + 3) & ~3;
                                        int l2 = br.ReadInt32(); ms.Position += (l2 + 3) & ~3;
                                    }
                                    else if (otype == 2 || otype == 3)
                                    {
                                        ms.Position += 4;
                                    }
                                    break;
                                }
                                case 31: // PACKED_BYTE_ARRAY
                                {
                                    int bl = br.ReadInt32();
                                    byte[] bytes = br.ReadBytes(bl);
                                    int pad = ((bl + 3) & ~3) - bl;
                                    if (pad > 0) ms.Position += pad;
                                    if (pname == "strings") table._strings = bytes;
                                    break;
                                }
                                case 32: // PACKED_INT32_ARRAY
                                {
                                    int cl = br.ReadInt32();
                                    var arr = new int[cl];
                                    for (int k = 0; k < cl; k++) arr[k] = br.ReadInt32();
                                    if (pname == "hash_table") table._hashTable = arr;
                                    else if (pname == "bucket_table") table._bucketTable = arr;
                                    break;
                                }
                                default:
                                    p = propCount;
                                    break;
                            }
                        }
                    }

                    return table._hashTable != null && table._bucketTable != null && table._strings != null
                        ? table
                        : null;
                }
            }

            public string Lookup(string key)
            {
                if (_hashTable == null || _hashTable.Length == 0 || string.IsNullOrEmpty(key))
                    return null;

                byte[] keyBytes = Encoding.UTF8.GetBytes(key);
                uint h = GodotHash(0u, keyBytes) % (uint)_hashTable.Length;
                int p = _hashTable[h];
                if (p < 0 || p + 1 >= _bucketTable.Length) return null;

                int bsize = _bucketTable[p];
                uint bfunc = unchecked((uint)_bucketTable[p + 1]);
                uint k2 = GodotHash(bfunc, keyBytes);

                for (int i = 0; i < bsize; i++)
                {
                    int b = p + 2 + i * 4;
                    if (b + 3 >= _bucketTable.Length) break;
                    if (unchecked((uint)_bucketTable[b]) == k2)
                    {
                        int soff = _bucketTable[b + 1];
                        int compSize = _bucketTable[b + 2];
                        int uncompSize = _bucketTable[b + 3];
                        if (soff < 0 || compSize < 0 || soff + compSize > _strings.Length) return null;

                        string decoded = compSize == uncompSize
                            ? Encoding.UTF8.GetString(_strings, soff, compSize)
                            : SmazDecompress(_strings, soff, compSize, uncompSize);
                        return decoded.TrimEnd('\0');
                    }
                }
                return null;
            }

            private static uint GodotHash(uint d, byte[] utf8)
            {
                if (d == 0u) d = 0x1000193u;
                for (int i = 0; i < utf8.Length; i++)
                    d = unchecked((d * 0x1000193u) ^ utf8[i]);
                return d;
            }

            private static string SmazDecompress(byte[] buf, int offset, int compLen, int uncompLen)
            {
                var outBytes = new List<byte>(Mathf.Max(uncompLen, compLen * 2));
                int end = offset + compLen;
                int i = offset;
                while (i < end)
                {
                    byte c = buf[i++];
                    if (c == 254)
                    {
                        if (i < end) outBytes.Add(buf[i++]);
                    }
                    else if (c == 255)
                    {
                        if (i >= end) break;
                        int ln = buf[i++] + 1;
                        for (int k = 0; k < ln && i < end; k++)
                            outBytes.Add(buf[i++]);
                    }
                    else
                    {
                        string tok = SmazCodebook[c];
                        for (int k = 0; k < tok.Length; k++)
                            outBytes.Add((byte)tok[k]);
                    }
                }
                return Encoding.UTF8.GetString(outBytes.ToArray());
            }
        }
    }
}
