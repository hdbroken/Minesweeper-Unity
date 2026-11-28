using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;

public class BoardTests
{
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
