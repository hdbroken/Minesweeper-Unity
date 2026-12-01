using UnityEngine;
using TMPro;
using System;
using UnityEngine.EventSystems;

/// <summary> 
/// Visual representation of a single board cell.
/// - Displays sprite and text based on the model state (Cell).
/// - Receives coordinates and click callback from BoardView.
/// - Notifies CellViewController when the player interacts.
/// - Updates its visual appearance whenever the model changes.
/// </summary>
public class CellView : MonoBehaviour
{
    [SerializeField] private TextMeshPro _txtCellInfo;
    [SerializeField] private SpriteRenderer _cellSpriteRenderer;
    [SerializeField] private CellPresentation _presentation;

    [Header("Sprites")]
    [SerializeField] private Sprite _flagSprite;
    [SerializeField] private Sprite _questionSprite;
    [SerializeField] private Sprite _mineSprite;
    [SerializeField] private Sprite _emptySprite;
    [SerializeField] private Color _unrevealedCellColor = Color.gray;

    private Cell _cell;
    private Action<int, int> _onCellClicked;
    private int _column;
    private int _row;

    public int Column => _column;
    public int Row => _row;
    public float CellSize => _cellSpriteRenderer != null ? _cellSpriteRenderer.bounds.size.x : 1f;
    public bool IsSurfaceExposed => _cell != null && (_presentation ? _presentation.IsSurfaceExposed(_cell) : _cell.IsRevealed);

    public float GetDecorationPercentage(float fallback) =>
        _presentation ? _presentation.GetDecorationPercentage(fallback) : fallback;

    public void ConfigureDecoration(bool visible, float size)
    {
        if (_presentation) _presentation.ConfigureDecoration(visible, size);
    }

    public void SetRevealedNeighbors(bool left, bool right, bool top, bool bottom)
    {
        if (_presentation) _presentation.SetRevealedNeighbors(left, right, top, bottom);
    }

    public void Unbind()
    {
        if (_cell == null)
        {
            return;
        }

        _cell = null;
        _onCellClicked = null;
        if (_presentation != null)
        {
            _presentation.ResetVisual();
        }
        else if (_txtCellInfo != null)
        {
            ResetCellView();
        }
    }

    /// <summary> 
    /// Initializes the visual cell:
    /// - Associates the model (Cell).
    /// - Stores grid coordinates.
    /// - Registers the click callback (provided by CellViewController).
    /// - Refreshes initial appearance. 
    /// </summary>
    public void Init(Cell cell, int column, int row, Action<int, int> onCellClickCallBack, bool isBottomRow = false, uint matchSeed = 0)
    {
        if (cell == null)
        {
            throw new ArgumentNullException(nameof(cell));
        }

        _onCellClicked = onCellClickCallBack ?? throw new ArgumentNullException(nameof(onCellClickCallBack));
        _cell = cell;

        _column = column;
        _row = row;
        if (_presentation != null) _presentation.ConfigureCoordinates(column, row, isBottomRow, matchSeed);

        UpdateVisual();
    }

    /// <summary>
    /// Handles mouse click:
    /// - If not revealed, triggers the callback(assigned during initialization) with its coordinates.
    /// - Callback flows to CellViewController -> GameController.
    /// </summary>
    private void OnMouseDown()
    {
        if (IsPointerOverUI()) return;

        if (_cell == null) return;

        if (_cell.IsRevealed) return;

        _onCellClicked?.Invoke(_column, _row);
    }

    /// <summary>
    /// Detects if the current pointer or touch is over a UI element.
    /// Works for both PC and Mobile.
    /// </summary>
    private bool IsPointerOverUI()
    {
        if (EventSystem.current == null) return false;

        // Check for mouse pointer
        if (EventSystem.current.IsPointerOverGameObject())
            return true;

        // Check for mobile touches
        if (Input.touchCount > 0)
        {
            Touch touch = Input.GetTouch(0);
            if (EventSystem.current.IsPointerOverGameObject(touch.fingerId))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Updates visual appearance based on model state:
    /// - Revealed mine: mine sprite.
    /// - Revealed safe: proximity number or empty.
    /// - Unrevealed but marked: flag or question sprite.
    /// - Unrevealed and unmarked: empty sprite.
    /// </summary>
    public void UpdateVisual()
    {
        if (_cell == null) return;

        if (_presentation != null)
        {
            _presentation.Render(_cell);
            return;
        }

        if (_txtCellInfo == null) return;

        ResetCellView();
        if (_cell.IsRevealed)
        {
            if (_cell.IsMine)
            {
                _cellSpriteRenderer.sprite = _mineSprite;
            }
            else
            {
                _cellSpriteRenderer.color = Color.white; // Change color to indicate revealed state
                _txtCellInfo.text = _cell.ProximityCount > 0 ? _cell.ProximityCount.ToString() : string.Empty;
            }
        }
        else
        {
            if (_cell.MarkState == CellMarkState.Flag)
                _cellSpriteRenderer.sprite = _flagSprite;
            else if (_cell.MarkState == CellMarkState.Question)
                _cellSpriteRenderer.sprite = _questionSprite;
        }
    }

    private void ResetCellView()
    {
        _cellSpriteRenderer.sprite = _emptySprite;
        _cellSpriteRenderer.color = _unrevealedCellColor;
        _txtCellInfo.text = string.Empty;
    }
}
