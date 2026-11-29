using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;

public class BoardTests
{
    [Test]
    public void VersionOnePinsSquareAndRectangularLayouts()
    {
        Assert.That(Board.GenerationVersion, Is.EqualTo(1));
        Board square = new Board(5, 5, 5, seed: 0);
        Board rectangle = new Board(7, 4, 6, seed: uint.MaxValue);

        square.RevealCell(2, 2);
        rectangle.RevealCell(0, 2);

        Assert.That(MinePositions(square), Is.EqualTo(new[] { (2, 0), (0, 1), (0, 2), (3, 4), (4, 4) }));
        Assert.That(MinePositions(rectangle), Is.EqualTo(new[] { (4, 0), (3, 1), (4, 1), (6, 2), (5, 3), (6, 3) }));
    }

    [TestCase(5, 5, 16, 2, 2)]
    [TestCase(5, 5, 16, 0, 2)]
    [TestCase(5, 5, 16, 0, 0)]
    [TestCase(7, 1, 4, 3, 0)]
    [TestCase(1, 7, 4, 0, 3)]
    [TestCase(2, 4, 2, 0, 1)]
    [TestCase(1, 1, 0, 0, 0)]
    public void ProtectsOpeningAtMaximumMineCount(int columns, int rows, int mines, int column, int row)
    {
        Board board = new Board(columns, rows, mines, seed: 9);
        Assert.That(MinePositions(board), Is.Empty);

        board.RevealCell(column, row);

        Assert.That(board.GetCell(column, row).IsRevealed, Is.True);
        Assert.That(board.GetCell(column, row).ProximityCount, Is.Zero);
        var positions = MinePositions(board);
        Assert.That(positions, Has.Count.EqualTo(mines));
        foreach ((int mineColumn, int mineRow) in positions)
        {
            Assert.That(Math.Abs(mineColumn - column) > 1 || Math.Abs(mineRow - row) > 1, Is.True);
        }
    }

    [TestCase(0, 4, 0)]
    [TestCase(4, 0, 0)]
    [TestCase(-1, 4, 0)]
    [TestCase(50000, 50000, 0)]
    [TestCase(5, 5, -1)]
    [TestCase(5, 5, 17)]
    [TestCase(2, 4, 3)]
    [TestCase(1, 7, 5)]
    [TestCase(7, 1, 5)]
    [TestCase(3, 3, 1)]
    public void RejectsInvalidConfiguration(int columns, int rows, int mines)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Board(columns, rows, mines, seed: 0));
    }

    [Test]
    public void PendingMarksSurviveAndDoNotChangeAutomaticallySeededLayout()
    {
        UnityEngine.Random.State randomState = UnityEngine.Random.state;
        Board marked = new Board(5, 5, 5);
        marked.ToggleCellMark(1, 1, CellMarkState.Flag);
        marked.ToggleCellMark(2, 1, CellMarkState.Question);

        RevealAndExpand(marked, 1, 1);
        RevealAndExpand(marked, 2, 1);
        Assert.Throws<IndexOutOfRangeException>(() => marked.RevealCell(-1, 0));
        Assert.That(marked.RevealedCellsCount, Is.Zero);
        Assert.That(MinePositions(marked), Is.Empty);
        marked.AutoRevealCells(marked.GetCell(2, 2), 2, 2);
        Assert.That(marked.RevealedCellsCount, Is.Zero);

        Board unmarked = new Board(5, 5, 5, marked.Seed);
        RevealAndExpand(marked, 2, 2);
        RevealAndExpand(unmarked, 2, 2);

        Assert.That(MinePositions(marked), Is.EqualTo(MinePositions(unmarked)));
        Assert.That(marked.GetCell(1, 1).MarkState, Is.EqualTo(CellMarkState.Flag));
        Assert.That(marked.GetCell(2, 1).MarkState, Is.EqualTo(CellMarkState.Question));
        Assert.That(marked.GetCell(1, 1).IsRevealed, Is.False);
        Assert.That(marked.GetCell(2, 1).IsRevealed, Is.False);
        Assert.That(marked.FlagCount, Is.EqualTo(1));
        Assert.That(UnityEngine.Random.state, Is.EqualTo(randomState));
    }

    [TestCase(2, 2, 8)]
    [TestCase(0, 2, 5)]
    [TestCase(0, 0, 3)]
    public void CountsAllInBoundsImmediateNeighbors(int column, int row, int expected)
    {
        Board board = new Board(5, 5, 0);
        for (int candidateColumn = 0; candidateColumn < board.Columns; candidateColumn++)
        {
            for (int candidateRow = 0; candidateRow < board.Rows; candidateRow++)
            {
                board.GetCell(candidateColumn, candidateRow).SetMine(candidateColumn != column || candidateRow != row);
            }
        }

        RecalculateCounts(board);

        Assert.That(board.GetCell(column, row).ProximityCount, Is.EqualTo(expected));
    }

    [Test]
    public void CountsADiagonalMineAndIgnoresMinesTwoPositionsAway()
    {
        Board board = CreateBoard(5, 5, (1, 1), (0, 2), (2, 4), (4, 4));

        Assert.That(board.GetCell(2, 2).ProximityCount, Is.EqualTo(1));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ExpandsAlongASingleRowOrColumnUntilANumberedBoundary(bool vertical)
    {
        Board board = vertical ? CreateBoard(1, 7, (0, 3)) : CreateBoard(7, 1, (3, 0));
        Cell At(int offset) => board.GetCell(vertical ? 0 : offset, vertical ? offset : 0);

        Assert.That(At(1).ProximityCount, Is.Zero);
        Assert.That(At(2).ProximityCount, Is.EqualTo(1));
        Assert.That(At(4).ProximityCount, Is.EqualTo(1));
        Assert.That(At(5).ProximityCount, Is.Zero);

        RevealAndExpand(board, 0, 0);

        for (int offset = 0; offset < 7; offset++)
        {
            Assert.That(At(offset).IsRevealed, Is.EqualTo(offset < 3), $"Offset {offset}");
        }
    }

    [Test]
    public void DoesNotExpandThroughANumberedPassage()
    {
        Board board = CreateBoard(5, 2, (2, 0));

        RevealAndExpand(board, 0, 1);

        Assert.That(board.GetCell(1, 1).IsRevealed, Is.True);
        Assert.That(board.GetCell(1, 1).ProximityCount, Is.EqualTo(1));
        Assert.That(board.GetCell(2, 1).ProximityCount, Is.EqualTo(1));
        Assert.That(board.GetCell(2, 1).IsRevealed, Is.False);
        Assert.That(board.GetCell(4, 1).ProximityCount, Is.Zero);
        Assert.That(board.GetCell(4, 1).IsRevealed, Is.False);
    }

    [Test]
    public void ExpandsDiagonallyPastBothMarkTypesAndRevealsEachCellOnce()
    {
        Board board = CreateBoard(4, 4, (3, 3));
        board.ToggleCellMark(0, 1, CellMarkState.Flag);
        board.ToggleCellMark(1, 0, CellMarkState.Question);
        List<(int Column, int Row)> revealEvents = new List<(int Column, int Row)>();
        board.OnCellRevealed += (column, row) => revealEvents.Add((column, row));

        RevealAndExpand(board, 0, 0);
        RevealAndExpand(board, 0, 0);

        Assert.That(board.GetCell(1, 1).IsRevealed, Is.True);
        Assert.That(board.GetCell(2, 2).ProximityCount, Is.EqualTo(1));
        Assert.That(board.GetCell(2, 2).IsRevealed, Is.True);
        Assert.That(board.GetCell(3, 3).IsRevealed, Is.False);
        Assert.That(board.GetCell(0, 1).IsRevealed, Is.False);
        Assert.That(board.GetCell(1, 0).IsRevealed, Is.False);
        Assert.That(board.GetCell(0, 1).MarkState, Is.EqualTo(CellMarkState.Flag));
        Assert.That(board.GetCell(1, 0).MarkState, Is.EqualTo(CellMarkState.Question));
        Assert.That(board.RevealedCellsCount, Is.EqualTo(13));
        Assert.That(revealEvents, Has.Count.EqualTo(13));
        Assert.That(revealEvents, Is.Unique);
    }

    [TestCase(CellMarkState.Flag)]
    [TestCase(CellMarkState.Question)]
    public void AMarkedZeroBlocksExpansionAndCannotStartIt(CellMarkState mark)
    {
        Board board = new Board(4, 1, 0);
        board.ToggleCellMark(1, 0, mark);

        RevealAndExpand(board, 1, 0);
        Assert.That(board.RevealedCellsCount, Is.Zero);

        RevealAndExpand(board, 0, 0);
        Assert.That(board.RevealedCellsCount, Is.EqualTo(1));
        Assert.That(board.GetCell(1, 0).MarkState, Is.EqualTo(mark));
    }

    private static List<(int Column, int Row)> MinePositions(Board board)
    {
        var positions = new List<(int Column, int Row)>();
        for (int row = 0; row < board.Rows; row++)
        {
            for (int column = 0; column < board.Columns; column++)
            {
                if (board.GetCell(column, row).IsMine)
                {
                    positions.Add((column, row));
                }
            }
        }
        return positions;
    }

    private static Board CreateBoard(int columns, int rows, params (int Column, int Row)[] mines)
    {
        Board board = new Board(columns, rows, 0);
        foreach ((int column, int row) in mines)
        {
            board.GetCell(column, row).SetMine(true);
        }

        RecalculateCounts(board);
        return board;
    }

    private static void RecalculateCounts(Board board)
    {
        // Run production counting on a known mine layout without changing the public constructor.
        typeof(Board).GetMethod("CalculateProximity", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(board, null);
    }

    private static void RevealAndExpand(Board board, int column, int row)
    {
        board.RevealCell(column, row);
        board.AutoRevealCells(board.GetCell(column, row), column, row);
    }
}
