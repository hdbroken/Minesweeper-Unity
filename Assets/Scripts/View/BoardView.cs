using System;
using UnityEngine;

/// <summary>Binds the game model to a cell source; allocation and theme rendering are separate.</summary>
public class BoardView : MonoBehaviour, IBoardView
{
    [SerializeField] private Transform _cellsParent;
    [SerializeField] private CellView _cellPrefab;
    [SerializeField] private int _authoredColumns;
    [SerializeField] private int _authoredRows;
    [SerializeField] private CellView[] _authoredCells = Array.Empty<CellView>();
    [SerializeField] private bool _fitCameraToBoard = true;
    [SerializeField] private Vector2 _layoutBounds;
    [SerializeField] private float _cellStep;
    [SerializeField] private BoardDecorationSettings _decorationSettings;
    [SerializeField] private BoardSurface _boardSurface;
    private IBoardCellSource _cellSource;
    private CellView[] _activeCells = Array.Empty<CellView>();
    private int _columns, _rows;
    private uint _matchVisualSeed;
    private BoardViewController _boardViewController;
    public int Columns => _columns;
    public int Rows => _rows;
    public int CellCount => _activeCells.Length;

    public void Init(BoardViewController boardViewController, CameraController cameraController)
    {
        if (cameraController == null) throw new ArgumentNullException(nameof(cameraController));
        Release();
        _boardViewController = boardViewController ?? throw new ArgumentNullException(nameof(boardViewController));
        _matchVisualSeed = DecorationDistribution.MatchSeed(boardViewController.MatchId);
        GenerateBoard(boardViewController.Columns, boardViewController.Rows);
        _boardViewController.OnCellUpdated += UpdateCell;
        _boardViewController.InitializeMineCounter();
        if (_fitCameraToBoard)
        {
            float size = _activeCells[0].CellSize;
            cameraController.FitCameraToBoard(Rows, Columns, size, size * .1f);
        }
    }

    // Reuses the authored grid or requests pooled prefab instances for a different size.
    public void GenerateBoard(int columns, int rows)
    {
        if (_cellSource == null)
        {
            float step = _cellStep > 0 ? _cellStep : _cellPrefab.CellSize * 1.1f;
            _cellSource = new PrefabBoardCellSource(_cellPrefab, _cellsParent ? _cellsParent : transform,
                _authoredCells, _authoredColumns, _authoredRows, _layoutBounds, step);
        }
        _activeCells = _cellSource.GetCells(columns, rows);
        _columns = columns;
        _rows = rows;
        for (int row = 0; row < rows; row++)
            for (int column = 0; column < columns; column++)
            {
                CellView view = _activeCells[row * columns + column];
                if (!view) throw new InvalidOperationException($"Missing authored cell {column},{row}.");
                // Row zero is at the top; recalculate this for every generated grid and pooled reuse.
                bool isBottomRow = row == rows - 1;
                view.Init(_boardViewController.GetCell(column, row), column, row,
                    _boardViewController.CellViewController.HandleCellClick, isBottomRow, _matchVisualSeed);
            }
        for (int row = 0; row < rows; row++)
            for (int column = 0; column < columns; column++) RefreshDepthNeighbors(column, row);
        RefreshDecorations();
        RefreshBoardSurface();
    }

    public void RefreshBoardSurface()
    {
        if (_boardSurface == null)
        {
            return;
        }
        int columns = Application.isPlaying ? _columns : _authoredColumns;
        int rows = Application.isPlaying ? _rows : _authoredRows;
        float step = _layoutBounds.x > 0 && _layoutBounds.y > 0
            ? Mathf.Min(_layoutBounds.x / columns, _layoutBounds.y / rows) : _cellStep;
        _boardSurface.FitGrid(columns, rows, step);
    }

    public void SetDecorationSettings(BoardDecorationSettings settings)
    {
        if (settings) _decorationSettings = settings;
    }

    public void RefreshDecorations()
    {
        bool playing = Application.isPlaying;
        CellView[] cells = playing ? _activeCells : _authoredCells;
        int columns = playing ? _columns : _authoredColumns;
        int rows = playing ? _rows : _authoredRows;
        if (cells.Length == 0 || columns <= 0 || rows <= 0)
        {
            return;
        }

        float fallback = _decorationSettings ? _decorationSettings.DecorationPercentage : 0f;
        float percentage = _cellPrefab ? _cellPrefab.GetDecorationPercentage(fallback) : fallback;
        float size = _decorationSettings ? _decorationSettings.DecorationSize : 0.6f;
        int salt = _decorationSettings ? _decorationSettings.Seed : 0;
        bool[] mask = DecorationDistribution.CreateMask(columns, rows, percentage, _matchVisualSeed, salt);
        for (int i = 0; i < cells.Length; i++)
        {
            if (cells[i])
            {
                cells[i].ConfigureDecoration(mask[i], size);
            }
        }
    }
    public void UpdateCell(int column, int row)
    {
        _activeCells[row * Columns + column].UpdateVisual();
        RefreshDepthNeighbors(column, row);
        RefreshDepthNeighbors(column - 1, row);
        RefreshDepthNeighbors(column + 1, row);
        RefreshDepthNeighbors(column, row - 1);
        RefreshDepthNeighbors(column, row + 1);
    }
    private bool IsSurfaceExposed(int column, int row) => column >= 0 && column < Columns && row >= 0 && row < Rows
        && _activeCells[row * Columns + column].IsSurfaceExposed;
    private void RefreshDepthNeighbors(int column, int row)
    {
        if (column < 0 || column >= Columns || row < 0 || row >= Rows) return;
        _activeCells[row * Columns + column].SetRevealedNeighbors(IsSurfaceExposed(column - 1, row),
            IsSurfaceExposed(column + 1, row), IsSurfaceExposed(column, row - 1), IsSurfaceExposed(column, row + 1));
    }
    public void ClearBoard()
    {
        foreach (CellView cell in _activeCells)
        {
            if (cell)
            {
                cell.Unbind();
                cell.gameObject.SetActive(false);
            }
        }
        _activeCells = Array.Empty<CellView>();
        _columns = 0;
        _rows = 0;
    }
    public void Release()
    {
        if (_boardViewController != null) _boardViewController.OnCellUpdated -= UpdateCell;
        _boardViewController = null;
        ClearBoard();
    }
    private void OnDisable() => Release();
}

