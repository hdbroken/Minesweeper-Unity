using System;
using System.Collections.Generic;
using System.Security.Cryptography;

/// <summary>
/// Represents the game board. 
/// - Contains the grid of cells (Cell).
/// - Generates mines and calculates proximity.
/// - Maintains counters for revealed cells and flags. 
/// - Exposes events:
///   OnCellRevealed: fired when a cell is revealed.
///   OnFlagToggled: fired when a cell is flagged/unflagged.
/// These events are consumed by GameController and then propagated to BoardViewController.
/// </summary>
public class Board
{
    private readonly int _columns;
    private readonly int _rows;
    private readonly int _mineCount;

    private readonly Cell[,] _grid;
    private int _revealedCellsCount = 0;
    private int _totalCells = 0;
    private int _flagsCount = 0;

    public int Columns => _columns;
    public int Rows => _rows;
    public int MineCount => _mineCount;
    public int RevealedCellsCount => _revealedCellsCount;
    public int FlagCount => _flagsCount;
    public int TotalCells => _totalCells;

    /// <summary>Identifies the candidate order, random sequence, and sampling rules.</summary>
    public const int GenerationVersion = 1;

    /// <summary>Gets the seed used to generate the layout after the first accepted reveal.</summary>
    public uint Seed { get; }

    /// <summary>Gets the cell that generated the layout, if a reveal has been accepted.</summary>
    public (int Column, int Row)? Opening { get; private set; }

    /// <summary>
    /// Events:
    /// - OnCellRevealed: notifies coordinates of a revealed cell.
    /// - OnFlagToggled: notifies coordinates of a flagged/unflagged cell.
    /// </summary>
    public event Action<int, int> OnCellRevealed;
    public event Action<int, int> OnFlagToggled;

    /// <summary>Creates an empty grid with an automatically selected seed.</summary>
    public Board(int columns, int rows, int mineCount)
        : this(columns, rows, mineCount, CreateSeed())
    {
    }

    /// <summary>Creates an empty grid whose layout is reproducible for a given opening and version.</summary>
    public Board(int columns, int rows, int mineCount, uint seed)
    {
        ValidateConfiguration(columns, rows, mineCount);
        Seed = seed;
        _columns = columns;
        _rows = rows;
        _mineCount = mineCount;
        _grid = new Cell[_columns, _rows];
        _revealedCellsCount = 0;
        _totalCells = _columns * _rows;

        for (int row = 0; row < _rows; row++)
        {
            for (int column = 0; column < _columns; column++)
            {
                _grid[column, row] = new Cell();
            }
        }
    }

    /// <summary>Rejects configurations that cannot protect every opening and its neighbors.</summary>
    public static void ValidateConfiguration(int columns, int rows, int mineCount)
    {
        if (columns < 1)
            {
            throw new ArgumentOutOfRangeException(nameof(columns));
        }
        if (rows < 1 || (long)columns * rows > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(rows));
        }
        int maximumMines = columns * rows - Math.Min(columns, 3) * Math.Min(rows, 3);
        if (mineCount < 0 || mineCount > maximumMines)
        {
            throw new ArgumentOutOfRangeException(nameof(mineCount), $"Use 0 through {maximumMines} mines for this grid.");
        }
    }

    internal static uint CreateSeed()
    {
        using RandomNumberGenerator random = RandomNumberGenerator.Create();
        byte[] bytes = new byte[4];
        random.GetBytes(bytes);
        return (uint)bytes[0] | ((uint)bytes[1] << 8) | ((uint)bytes[2] << 16) | ((uint)bytes[3] << 24);
    }

    private void Generate(int column, int row)
    {
        foreach (int index in SelectMineIndices(_columns, _rows, _mineCount, Seed, column, row))
        {
            _grid[index % _columns, index / _columns].SetMine(true);
        }

        CalculateProximity();
        Opening = (column, row);
    }

    internal static IEnumerable<int> SelectMineIndices(int columns, int rows, int mineCount,
        uint seed, int openingColumn, int openingRow)
    {
        if (mineCount == 0)
        {
            yield break;
        }

        var candidates = new List<int>();
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                if (Math.Abs(column - openingColumn) > 1 || Math.Abs(row - openingRow) > 1)
                {
                    candidates.Add(row * columns + column);
                }
            }
        }

        ulong randomState = seed;
        // Partial Fisher-Yates uses one draw per mine and never selects a cell twice.
        for (int index = 0; index < mineCount; index++)
        {
            ulong sample = NextSample(ref randomState);
            int offset = (int)((sample * (uint)(candidates.Count - index)) >> 32);
            int selectedIndex = index + offset;
            int position = candidates[selectedIndex];
            candidates[selectedIndex] = candidates[index];
            candidates[index] = position;
            yield return position;
        }
    }

    /// <summary>Rebuilds the layout and hydrates cells and counters without gameplay notifications.</summary>
    public static Board Restore(SavedMatchState snapshot)
    {
        if (snapshot == null)
        {
            throw new ArgumentNullException(nameof(snapshot));
        }

        MatchConfiguration configuration = snapshot.Configuration;
        var board = new Board(configuration.Columns, configuration.Rows, configuration.MineCount, snapshot.Seed);
        if (snapshot.Opening is (int column, int row))
        {
            board.Generate(column, row);
        }

        board.HydrateCells(snapshot.RevealedIndices, revealed: true, mark: CellMarkState.Empty);
        board.HydrateCells(snapshot.FlagIndices, revealed: false, mark: CellMarkState.Flag);
        board.HydrateCells(snapshot.QuestionIndices, revealed: false, mark: CellMarkState.Question);
        board._revealedCellsCount = snapshot.RevealedIndices.Count;
        board._flagsCount = snapshot.FlagIndices.Count;
        return board;
    }

    private void HydrateCells(IReadOnlyList<int> indices, bool revealed, CellMarkState mark)
    {
        foreach (int index in indices)
        {
            _grid[index % _columns, index / _columns].Hydrate(revealed, mark);
        }
    }

    private static uint NextSample(ref ulong state)
    {
        // SplitMix64 uses wrapping arithmetic independent of the runtime and Unity random states.
        unchecked
        {
            state += 0x9E3779B97F4A7C15UL;
            ulong value = (state ^ (state >> 30)) * 0xBF58476D1CE4E5B9UL;
            value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
            return (uint)((value ^ (value >> 31)) >> 32);
        }
    }

    private void CalculateProximity()
    {
        for (int column = 0; column < _columns; column++)
        {
            for (int row = 0; row < _rows; row++)
            {
                Cell cell = GetCell(column, row);
                if (cell.IsMine)
                {
                    continue;
                }

                int count = 0;
                foreach ((int neighborColumn, int neighborRow) in GetNeighbors(column, row))
                {
                    if (GetCell(neighborColumn, neighborRow).IsMine)
                    {
                        count++;
                    }
                }

                cell.SetProximityCount(count);
            }
        }
    }

    private IEnumerable<(int Column, int Row)> GetNeighbors(int column, int row)
    {
        int lastColumn = Math.Min(_columns - 1, column + 1);
        int lastRow = Math.Min(_rows - 1, row + 1);
        for (int neighborColumn = Math.Max(0, column - 1); neighborColumn <= lastColumn; neighborColumn++)
        {
            for (int neighborRow = Math.Max(0, row - 1); neighborRow <= lastRow; neighborRow++)
            {
                if (neighborColumn != column || neighborRow != row)
                {
                    yield return (neighborColumn, neighborRow);
                }
            }
        }
    }

    public Cell GetCell(int column, int row)
    {
        return _grid[column, row];
    }

    /// <summary>
    /// Reveals an unmarked cell and publishes its updated state. The first accepted
    /// reveal generates the layout and proximity counts before notifying listeners.
    /// </summary>
    public void RevealCell(int column, int row)
    {
        Cell cell = GetCell(column, row);

        if (cell.IsRevealed || cell.MarkState != CellMarkState.Empty)
        {
            return;
        }

        if (!Opening.HasValue)
        {
            Generate(column, row);
        }

        if (cell.IsMine)
        {
            cell.Detonate();
        }
        else
        {
            cell.Reveal();
        }
        _revealedCellsCount++;
        OnCellRevealed?.Invoke(column, row);
    }

    /// <summary>
    /// Expands from an unmarked zero through adjoining zero cells and reveals their numbered neighbors.
    /// </summary>
    public void AutoRevealCells(Cell startCell, int column, int row)
    {
        if (!Opening.HasValue || startCell.IsMine || startCell.ProximityCount != 0 || startCell.MarkState != CellMarkState.Empty)
        {
            return;
        }

        Queue<(int Column, int Row)> queue = new Queue<(int Column, int Row)>();
        queue.Enqueue((column, row));

        while (queue.Count > 0)
        {
            (int currentColumn, int currentRow) = queue.Dequeue();
            foreach ((int neighborColumn, int neighborRow) in GetNeighbors(currentColumn, currentRow))
            {
                if (neighborColumn == column && neighborRow == row)
                {
                    continue;
                }

                Cell neighbor = GetCell(neighborColumn, neighborRow);
                if (neighbor.IsRevealed || neighbor.IsMine || neighbor.MarkState != CellMarkState.Empty)
                {
                    continue;
                }

                // Revealing before enqueueing also marks the cell as visited.
                RevealCell(neighborColumn, neighborRow);
                if (neighbor.ProximityCount == 0)
                {
                    queue.Enqueue((neighborColumn, neighborRow));
                }
            }
        }
    }

    /// <summary>
    /// Toggles the selected mark directly, without cycling through the other mark.
    /// - Updates flag counter.
    /// - Fires OnFlagToggled event.
    /// </summary>
    public void ToggleCellMark(int column, int row, CellMarkState mark = CellMarkState.Flag)
    {
        Cell cell = GetCell(column, row);
        // 'previousState' stores the cell's state before toggling. 
        // This ensures the marked cells counter is only updated 
        // if the state actually changed. 
        // Prevents double increments/decrements 
        // if ToggleFlag is called rapidly
        CellMarkState previousState = cell.MarkState;

        cell.ToggleMark(mark);

        if (cell.MarkState == CellMarkState.Flag && previousState != CellMarkState.Flag)
            _flagsCount++;
        else if (previousState == CellMarkState.Flag && cell.MarkState != CellMarkState.Flag)
            _flagsCount--;

        OnFlagToggled?.Invoke(column, row);
    }

    /// <summary>
    /// Reveals all cells on the board. 
    /// Used when the game ends (win or loss).
    /// Fires OnCellRevealed for each cell.
    /// </summary>
    public void RevealAllCells()
    {
        for (int column = 0; column < _columns; column++)
        {
            for (int row = 0; row < _rows; row++)
            {
                Cell cell = _grid[column, row];

                if (!cell.IsRevealed)
                {
                    cell.Reveal();

                    OnCellRevealed?.Invoke(column, row);
                }
            }
        }
    }
}
