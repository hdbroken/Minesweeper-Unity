using System;
using System.Collections.Generic;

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
    private int _columns;
    private int _rows;
    private int _mineCount;

    private Cell[,] _grid;
    private int _revealedCellsCount = 0;
    private int _totalCells = 0;
    private int _flagsCount = 0;

    public int Columns => _columns;
    public int Rows => _rows;
    public int MineCount => _mineCount;
    public int RevealedCellsCount => _revealedCellsCount;
    public int FlagCount => _flagsCount;
    public int TotalCells => _totalCells;

    /// <summary>
    /// Events:
    /// - OnCellRevealed: notifies coordinates of a revealed cell.
    /// - OnFlagToggled: notifies coordinates of a flagged/unflagged cell.
    /// </summary>
    public event Action<int, int> OnCellRevealed;
    public event Action<int, int> OnFlagToggled;

    public Board(int columns, int rows, int mineCount)
    {
        if (columns < 1 || rows < 1 || (long)columns * rows > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(columns));
        }
        if (mineCount < 0 || mineCount >= (long)columns * rows)
        {
            throw new ArgumentOutOfRangeException(nameof(mineCount));
        }
        _columns = columns;
        _rows = rows;
        _mineCount = mineCount;
        _grid = new Cell[_columns, _rows];
        _revealedCellsCount = 0;
        _totalCells = _columns * _rows;

        GenerateBoard();
    }

    /// <summary>
    /// Initializes grid, places mines, and calculates proximity.
    /// </summary>
    private void GenerateBoard()
    {
        for (int row = 0; row < _rows; row++)
        {
            for (int column = 0; column < _columns; column++)
            {
                _grid[column, row] = new Cell();
            }
        }

        PlaceMines();
        CalculateProximity();
    }

    private void PlaceMines()
    {
        int placed = 0;
        System.Random rand = new System.Random();
        while (placed < _mineCount)
            {
                int column = rand.Next(_columns);
                int row = rand.Next(_rows);

                if (!_grid[column, row].IsMine)
                {
                    _grid[column, row].SetMine(true);
                    placed++;
                }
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
    /// Reveals a cell:
    /// - Marks the cell as revealed.
    /// - Increments revealed counter.
    /// - Fires OnCellRevealed event.
    /// </summary>
    public void RevealCell(int column, int row)
    {
        Cell cell = GetCell(column, row);

        if (cell.IsRevealed || cell.MarkState == CellMarkState.Flag || cell.MarkState == CellMarkState.Question) return;

        cell.Reveal();
        _revealedCellsCount++;
        OnCellRevealed?.Invoke(column, row);
    }

    /// <summary>
    /// Expands from an unmarked zero through adjoining zero cells and reveals their numbered neighbors.
    /// </summary>
    public void AutoRevealCells(Cell startCell, int column, int row)
    {
        if (startCell.IsMine || startCell.ProximityCount != 0 || startCell.MarkState != CellMarkState.Empty)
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
