using System;
using System.Collections.Generic;

namespace SortStreak
{
    internal enum Page { Home, Play, Mode, Board, Rank }
    internal enum Mode { Main, Daily, Advanced, Bonus, Timed }

    internal sealed class PlayFlow
    {
        private readonly Func<DateTime> today;
        private readonly Func<LevelBank> bankLoader;
        private LevelBank bank;
        private readonly Dictionary<string, Board> sessions = new Dictionary<string, Board>();
        private DateTime date;
        private Page boardReturn = Page.Mode;

        internal PlayFlow(Func<DateTime> today, LevelBank bank)
        {
            this.today = today;
            this.bank = bank;
        }

        internal PlayFlow(Func<DateTime> today, Func<LevelBank> bankLoader)
        {
            this.today = today;
            this.bankLoader = bankLoader;
        }

        private LevelBank Bank
        {
            get
            {
                if (bank == null && bankLoader != null)
                    bank = bankLoader();
                return bank;
            }
        }

        internal Page CurrentPage { get; private set; }
        internal Mode CurrentMode { get; private set; }
        internal int Index { get; private set; }
        internal Board Board { get; private set; }
        internal Level Level { get { return GetLevel(Index); } }
        internal string DateLabel { get { return date.ToString("ddd, dd MMM yyyy"); } }
        internal int Count { get { return CurrentMode == Mode.Daily ? 1 : Levels.Length; } }

        private Level[] Levels { get { return Bank.Get(CurrentMode); } }

        internal Level GetLevel(int index)
        {
            Level[] levels = Levels;
            int dailyIndex = (int)(date.Ticks / TimeSpan.TicksPerDay % levels.Length);
            return levels[CurrentMode == Mode.Daily ? dailyIndex : index];
        }

        internal string Key(int index)
        {
            return CurrentMode == Mode.Daily
                ? "Daily." + date.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture)
                : CurrentMode + "." + index;
        }

        internal void OpenPlay() { CurrentPage = Page.Play; }
        internal void OpenRank() { CurrentPage = Page.Rank; }
        internal Page BoardReturn { get { return boardReturn; } }

        // Avoid forcing 1,262-level LevelBank.txt parse on cold boot when bank hasn't been needed yet
        internal int MainCount { get { return bank != null ? bank.Get(Mode.Main).Length : 386; } }

        internal int NextMain(Func<int, bool> completed)
        {
            int len = Bank.Get(Mode.Main).Length;
            int next = 0;
            while (next + 1 < len && completed(next))
                next++;
            return next;
        }

        internal void OpenMainFromHome(int index)
        {
            OpenMode(Mode.Main);
            boardReturn = Page.Home;
            OpenBoard(index);
        }

        internal void AdvanceTimed()
        {
            OpenBoard((Index + 1) % Count);
            Restart();
        }

        internal void OpenMode(Mode mode)
        {
            CurrentMode = mode;
            boardReturn = Page.Mode;
            date = today().Date;
            CurrentPage = Page.Mode;
        }

        internal void OpenBoard(int index)
        {
            Index = index;
            string key = Key(index);
            Board board;
            if (!sessions.TryGetValue(key, out board) || board.Won)
            {
                board = new Board(GetLevel(index));
                sessions[key] = board;
            }
            Board = board;
            CurrentPage = Page.Board;
        }

        internal bool HasSession(int index)
        {
            Board board;
            return sessions.TryGetValue(Key(index), out board) && board.Moves > 0 && !board.Won;
        }

        internal void Restart()
        {
            Board = new Board(Level);
            sessions[Key(Index)] = Board;
        }

        internal void Back()
        {
            switch (CurrentPage)
            {
                case Page.Board: CurrentPage = boardReturn; break;
                case Page.Rank: CurrentPage = Page.Home; break;
                case Page.Mode: CurrentPage = Page.Play; break;
                case Page.Play: CurrentPage = Page.Home; break;
            }
        }
    }
}
