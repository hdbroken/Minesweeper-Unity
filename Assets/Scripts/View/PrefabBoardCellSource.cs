using UnityEngine;

/// <summary>Owns prefab allocation and layout; independent of the board model and input.</summary>
public sealed class PrefabBoardCellSource : IBoardCellSource
{
    private readonly CellView _prefab;
    private readonly Transform _parent;
    private readonly CellView[] _authored;
    private readonly int _columns, _rows;
    private readonly Vector2 _bounds;
    private readonly float _baseStep;
    private CellViewPool _pool;
    private CellView[] _dynamic = System.Array.Empty<CellView>();

    public PrefabBoardCellSource(CellView prefab, Transform parent, CellView[] authored,
        int columns, int rows, Vector2 bounds, float baseStep)
    {
        _prefab = prefab;
        _parent = parent;
        _authored = authored;
        _columns = columns;
        _rows = rows;
        _bounds = bounds;
        _baseStep = baseStep;
    }

    public CellView[] GetCells(int columns, int rows)
    {
        foreach (CellView cell in _dynamic)
        {
            _pool.Return(cell);
        }
        _dynamic = System.Array.Empty<CellView>();
        bool reuseAuthored = columns == _columns && rows == _rows && _authored.Length == columns * rows;
        foreach (CellView cell in _authored) if (cell) cell.gameObject.SetActive(reuseAuthored);
        CellView[] cells;
        if (reuseAuthored) cells = _authored;
        else
        {
            if (!_prefab) throw new System.InvalidOperationException("Assign a cell prefab to generate board variants.");
            if (_pool == null) _pool = new CellViewPool(_prefab, columns * rows, _parent);
            else _pool.EnsureCapacity(columns * rows);
            cells = _dynamic = new CellView[columns * rows];
            for (int i = 0; i < cells.Length; i++) cells[i] = _pool.Get();
        }
        float step = _bounds.x > 0 && _bounds.y > 0
            ? Mathf.Min(_bounds.x / columns, _bounds.y / rows) : _baseStep;
        for (int row = 0; row < rows; row++)
            for (int column = 0; column < columns; column++)
            {
                CellView cell = cells[row * columns + column];
                // Original BoardView centering algorithm, shared by every theme and size.
                cell.transform.localPosition = new Vector3((column - (columns - 1) * .5f) * step,
                    ((rows - 1) * .5f - row) * step, 0);
                cell.transform.localScale = _prefab.transform.localScale * (step / _baseStep);
            }
        return cells;
    }
}
