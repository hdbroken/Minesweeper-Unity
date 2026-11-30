using System;
using UnityEngine;

public enum GameState
{
    Playing,
    Won,
    Lost
}

/// <summary> 
/// Main controller for game logic.
/// - Coordinates the board (Board) and the timer (GameTimer).
/// - Maintains game state (Playing, Won, Lost). 
/// - Exposes board events externally (OnCellRevealed, OnFlagToggled). 
/// - Handles cell clicks: reveal or flag depending on current mode.
/// - Evaluates win/lose conditions. 
/// </summary>
public class GameController : IDisposable
{
    private readonly Board _board;
    private GameState _gameState;
    private CellInteractionMode _interactionMode = CellInteractionMode.Reveal;
    private bool _mineRevealed = false;
    private bool _isDisposed;
    private bool _isRevealing;
    private bool _hasAcceptedReveal;
    private bool _isSuspended;
    private readonly GameTimer _timer;

    /// <summary>Identifies this match independently of its reproducible board layout.</summary>
    public Guid MatchId { get; } = Guid.NewGuid();

    /// <summary>Gets the seed used to generate this match's board.</summary>
    public uint Seed => _board.Seed;

    public event Action<GameState> OnGameStateChanged;
    /// <summary>Fires once before the first accepted reveal can resolve the match.</summary>
    public event Action FirstRevealAccepted;
    public GameState State => _gameState;

    // Properties exposed to view/controllers
    public bool IsMarkMode => _interactionMode == CellInteractionMode.Flag;
    public CellInteractionMode InteractionMode => _interactionMode;
    public event Action<CellInteractionMode> OnInteractionModeChanged;
    public bool IsTimerRunning => _timer.IsRunning;
    public Cell GetCell(int column, int row) => _board.GetCell(column, row);
    public int MineCount => _board.MineCount;
    public int FlagCount => _board.FlagCount;

    /// <summary>
    /// Creates a match with a stopped clock until an accepted reveal.
    /// </summary>
    public GameController(Board board, GameTimer timer)
    {
        _board = board ?? throw new ArgumentNullException(nameof(board));
        _timer = timer ?? throw new ArgumentNullException(nameof(timer));
        _timer.Reset();
    }

    /// <summary>
    /// Events exposed externally:
    /// - OnCellRevealed: fired when the board reveals a cell.
    /// - OnFlagToggled: fired when the board flags/unflags a cell.
    /// Consumed by BoardViewController.
    /// </summary>
    public event Action<int, int> OnCellRevealed
    {
        add { _board.OnCellRevealed += value; }
        remove { _board.OnCellRevealed -= value; }
    }

    public event Action<int, int> OnFlagToggled
    {
        add { _board.OnFlagToggled += value; }
        remove { _board.OnFlagToggled -= value; }
    }

    /// <summary>
    /// Ends the session and prevents further cell input.
    /// </summary>
    private void EndGame()
    {
        _isDisposed = true;
        StopTimer();
    }

    private void StopTimer()
    {
        _timer.Stop();
    }

    public TimeSpan GetTime()
    {
        return _timer.Elapsed;
    }

    /// <summary>Pauses input and clock accumulation while the application is suspended.</summary>
    public void SetSuspended(bool suspended)
    {
        _isSuspended = suspended;
        _timer.SetSuspended(suspended);
    }

    /// <summary>
    /// Reveals a cell: 
    /// - If mine: defeat.
    /// - If safe and proximity = 0: auto-reveals neighbors. 
    /// - Then checks victory conditions.
    /// </summary>
    private void RevealCell(int column, int row)
    {
        _board.RevealCell(column, row);

        Cell cell = _board.GetCell(column, row);
        if (cell.IsMine)
        {
            _mineRevealed = true;            
        }
        else if (cell.ProximityCount == 0)
        {
            _board.AutoRevealCells(cell, column, row);
        }

        CheckVictory();
    }

    private void ToggleCellMark(int column, int row, CellMarkState mark)
    {
        _board.ToggleCellMark(column, row, mark);
    }

    /// <summary> 
    /// Evaluates win/lose conditions:
    /// - Mine revealed: defeat.
    /// - All safe cells revealed: victory.
    /// In both cases, reveals the full board calling FinishGame.
    /// </summary>
    private void CheckVictory()
    {
        if (_isDisposed || _gameState != GameState.Playing)
        {
            return;
        }

        if (_mineRevealed)
        {
            FinishGame(GameState.Lost, "Game Over! Mine revealed.");
            return;
        }

        // Victory by revealing all safe cells
        if (_board.RevealedCellsCount == _board.TotalCells - _board.MineCount)
        {
            FinishGame(GameState.Won, "Victory: All safe cells revealed!");
            return;
        }
    }

    private void FinishGame(GameState result, string logMessage)
    {
        _gameState = result;
        StopTimer();
        _board.RevealAllCells();
        Debug.Log(logMessage);
        OnGameStateChanged?.Invoke(result);
    }

    public void HandleCellClick(int column, int row)
    {
        if (_isDisposed || _isRevealing || _isSuspended || _gameState != GameState.Playing
            || column < 0 || column >= _board.Columns || row < 0 || row >= _board.Rows)
        {
            return;
        }

        if (_interactionMode == CellInteractionMode.Flag)
        {
            ToggleCellMark(column, row, CellMarkState.Flag);
        }
        else if (_interactionMode == CellInteractionMode.Question)
        {
            ToggleCellMark(column, row, CellMarkState.Question);
        }
        else
        {
            Cell cell = GetCell(column, row);
            if (cell.IsRevealed || cell.MarkState != CellMarkState.Empty)
            {
                return;
            }

            // Board notifications are synchronous. Finish this reveal before accepting another click.
            _isRevealing = true;
            try
            {
                if (!_hasAcceptedReveal)
                {
                    _hasAcceptedReveal = true;
                    FirstRevealAccepted?.Invoke();
                }

                if (_isDisposed)
                {
                    return;
                }

                RevealCell(column, row);
                if (!_isDisposed && _gameState == GameState.Playing && !_timer.IsRunning)
                {
                    _timer.Start();
                }
            }
            finally
            {
                _isRevealing = false;
            }
        }
    }

    public void SetMarkMode(bool mark)
    {
        SetInteractionMode(mark ? CellInteractionMode.Flag : CellInteractionMode.Reveal);
    }

    public void SetInteractionMode(CellInteractionMode mode)
    {
        if (mode < CellInteractionMode.Reveal || mode > CellInteractionMode.Question)
        {
            throw new ArgumentOutOfRangeException(nameof(mode));
        }

        if (_interactionMode == mode)
        {
            return;
        }

        _interactionMode = mode;
        OnInteractionModeChanged?.Invoke(mode);
    }

    public (int Rows, int Columns) GetBoardDimensions()
    {
        return (_board.Rows, _board.Columns);
    }

    public void Dispose() => EndGame();
}
