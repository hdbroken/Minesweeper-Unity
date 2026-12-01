using System;
using System.Collections.Generic;
using UnityEngine;

public enum AcceptedCellAction
{
    Reveal,
    Flag,
    Question,
    ClearMark
}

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
    private bool _isMutatingBoard;
    private bool _awaitingRestoreActivation;
    private bool _hasAcceptedReveal;
    private bool _isSuspended;
    private readonly GameTimer _timer;

    /// <summary>Identifies this match independently of its reproducible board layout.</summary>
    public Guid MatchId { get; }

    /// <summary>Gets the saved statistics status for the restored identity.</summary>
    public bool RestoredStatisticsStarted { get; }

    /// <summary>Gets the seed used to generate this match's board.</summary>
    public uint Seed => _board.Seed;
    internal (int Column, int Row)? Opening => _board.Opening;

    public event Action<GameState> OnGameStateChanged;
    /// <summary>Fires once before the first accepted reveal can resolve the match.</summary>
    public event Action FirstRevealAccepted;
    /// <summary>Fires after a cell action, its expansion, and any result have been processed.</summary>
    public event Action BoardMutationCompleted;
    /// <summary>Reports one accepted input after its cells and result have been updated.</summary>
    public event Action<AcceptedCellAction> CellActionAccepted;
    public GameState State => _gameState;
    public bool HasAcceptedReveal => _hasAcceptedReveal;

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
        : this(board, timer, Guid.NewGuid())
    {
    }

    private GameController(Board board, GameTimer timer, Guid matchId)
    {
        MatchId = matchId;
        _board = board ?? throw new ArgumentNullException(nameof(board));
        _timer = timer ?? throw new ArgumentNullException(nameof(timer));
        _timer.Reset();
    }

    /// <summary>Hydrates a pending match and leaves its input and clock stopped until activation.</summary>
    public static GameController Restore(SavedMatchState snapshot, GameTimer timer)
    {
        if (timer == null)
        {
            throw new ArgumentNullException(nameof(timer));
        }

        return new GameController(snapshot, Board.Restore(snapshot), timer);
    }

    private GameController(SavedMatchState snapshot, Board board, GameTimer timer)
        : this(board, timer, snapshot.MatchId)
    {
        _hasAcceptedReveal = snapshot.HasStarted;
        _interactionMode = snapshot.InteractionMode;
        _awaitingRestoreActivation = true;
        RestoredStatisticsStarted = snapshot.StatisticsStarted;
        _timer.RestoreStopped(snapshot.Elapsed);
    }

    /// <summary>Enables a restored match after views, statistics and input have been connected.</summary>
    public void ActivateRestoredMatch() => ActivateRestoredMatchCore(skipCurrentFrame: false);

    internal void ActivateRestoredMatchCore(bool skipCurrentFrame)
    {
        if (_isDisposed || !_awaitingRestoreActivation)
        {
            return;
        }

        _awaitingRestoreActivation = false;
        if (_hasAcceptedReveal)
        {
            _timer.Resume(skipCurrentFrame);
        }
    }

    /// <summary>Captures the completed board and the profile's recorded-start status for this identity.</summary>
    public SavedMatchState CaptureSavedMatch(MatchConfiguration configuration, bool statisticsStarted)
    {
        if (_isDisposed || _isMutatingBoard || _gameState != GameState.Playing)
        {
            throw new InvalidOperationException("Only a stable, unfinished match can be captured.");
        }

        if (configuration == null)
        {
            throw new ArgumentNullException(nameof(configuration));
        }

        if (configuration.Columns != _board.Columns || configuration.Rows != _board.Rows
            || configuration.MineCount != _board.MineCount)
        {
            throw new ArgumentException("The configuration must describe the current board.", nameof(configuration));
        }

        if (_hasAcceptedReveal != _board.Opening.HasValue)
        {
            throw new InvalidOperationException("The accepted reveal and board generation must agree.");
        }

        var revealed = new List<int>();
        var flags = new List<int>();
        var questions = new List<int>();
        for (int row = 0; row < _board.Rows; row++)
        {
            for (int column = 0; column < _board.Columns; column++)
            {
                Cell cell = _board.GetCell(column, row);
                int index = row * _board.Columns + column;
                if (cell.IsRevealed)
                {
                    revealed.Add(index);
                }
                else if (cell.MarkState == CellMarkState.Flag)
                {
                    flags.Add(index);
                }
                else if (cell.MarkState == CellMarkState.Question)
                {
                    questions.Add(index);
                }
            }
        }

        return new SavedMatchState(SavedMatchState.CurrentSchemaVersion, MatchId, configuration, Seed,
            Board.GenerationVersion, _board.Opening, _timer.Elapsed.Ticks, _interactionMode, statisticsStarted,
            revealed, flags, questions);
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
        if (_isDisposed || _isMutatingBoard || _awaitingRestoreActivation || _isSuspended
            || _gameState != GameState.Playing
            || column < 0 || column >= _board.Columns || row < 0 || row >= _board.Rows)
        {
            return;
        }

        Cell cell = GetCell(column, row);
        if (_interactionMode == CellInteractionMode.Reveal
            && (cell.IsRevealed || cell.MarkState != CellMarkState.Empty))
        {
            return;
        }

        // Cell notifications are synchronous. Complete the action before allowing capture or another click.
        _isMutatingBoard = true;
        bool changed;
        AcceptedCellAction action;
        try
        {
            if (_interactionMode == CellInteractionMode.Reveal)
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
                if (!_isDisposed && _gameState == GameState.Playing)
                {
                    _timer.Resume();
                }

                changed = true;
                action = AcceptedCellAction.Reveal;
            }
            else
            {
                CellMarkState previousMark = cell.MarkState;
                CellMarkState mark = _interactionMode == CellInteractionMode.Flag
                    ? CellMarkState.Flag
                    : CellMarkState.Question;
                _board.ToggleCellMark(column, row, mark);
                changed = previousMark != cell.MarkState;
                action = cell.MarkState switch
                {
                    CellMarkState.Flag => AcceptedCellAction.Flag,
                    CellMarkState.Question => AcceptedCellAction.Question,
                    _ => AcceptedCellAction.ClearMark
                };
            }
        }
        finally
        {
            _isMutatingBoard = false;
        }

        if (changed && !_isDisposed)
        {
            BoardMutationCompleted?.Invoke();
            if (!_isDisposed)
            {
                CellActionAccepted?.Invoke(action);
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
