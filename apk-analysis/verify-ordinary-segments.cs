using System;
using System.Linq;
using SortStreak;

static class VerifyOrdinarySegments
{
    static int checks;

    static void Expect(bool result, string id)
    {
        checks++;
        if (!result)
            throw new InvalidOperationException(id);
    }

    static Board Fixture(int[] source, int[] target)
    {
        return new Board(new Level("ordinary segment fixture", 1, new[] {
            new Column(-1, 6, source), new Column(-1, 6, target)
        }));
    }

    static void Check(string id, Board board, int cut, int count)
    {
        var move = new Board.SegmentMove(0, cut, 1);
        var before = board.Get(0).Count + "/" + board.Get(1).Count;
        Expect(board.PreviewSegmentSize(move) == count, id);
        Expect(board.EnumerateSegmentMoves().Any(m =>
            m.Source == 0 && m.Destination == 1 && m.StartIndex == cut) == (count > 0),
            id + " enumeration");
        Expect(before == board.Get(0).Count + "/" + board.Get(1).Count && board.Moves == 0,
            id + " preview must not mutate");
    }

    static void Main()
    {
        // Relative color identities from CV01–CV04. Covered flowers outside
        // the selected suffix are represented only as occupied slots.
        var overflow = Fixture(new[] { 7, 7, 1, 2, 3, 1 }, new[] { 1, 7, 3, 4, 1 });
        Check("CV01", overflow, 2, 0);
        Check("CV02", overflow, 5, 1);
        Check("CV03", Fixture(new[] { 1, 7, 3, 4, 1, 1 }, new[] { 3, 3 }), 2, 4);
        Check("CV04", Fixture(new[] { 7, 7, 1, 2, 3 }, new[] { 3, 3, 3 }), 2, 0);
        var pair = Fixture(new[] { 1, 1 }, new int[0]);
        Check("S01", pair, 1, 1);
        Check("S02", pair, 0, 2);
        Check("negative index", pair, -1, 0);
        Check("end index", pair, 2, 0);
        Expect(pair.PreviewSegmentSize(new Board.SegmentMove(0, 0, 0)) == 0, "same rope");
        Expect(pair.PreviewSegmentSize(new Board.SegmentMove(0, 0, 2)) == 0, "outside board");
        var final = new Board(new Level("win", 1, new[] {
            new Column(-1, 2, 1), new Column(1, 2, 1), new Column(-1, 2, 2)
        }));
        Expect(final.TryMove(0, 1) && final.Won, "ordinary Unity win fixture");
        Expect(!final.EnumerateSegmentMoves().Any() && !final.TryMove(2, 0), "reject after Unity win");
        Expect(final.Undo() && !final.Won && final.Cups == 0, "restore Unity win snapshot");
        Console.WriteLine("PASS " + checks + " assertions");
    }
}
