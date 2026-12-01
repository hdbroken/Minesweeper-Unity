public enum CellMarkState
{
    Empty,
    Flag,
    Question
}

/// <summary>
/// Represents an individual board cell.
/// - Can be a mine or safe.
/// - Maintains its state: revealed, interactable, and mark (Empty, Flag, Question). 
/// - Stores the number of nearby mines (proximity).
/// - Provides simple methods to change its state (reveal, mark, set values).
/// </summary>
public class Cell
{
    private bool _isMine;
    private bool _isRevealed;
    private bool _isInteractable = true;
    private CellMarkState _markState = CellMarkState.Empty;
    private int _proximityCount;

    public bool IsMine => _isMine;
    public bool IsRevealed => _isRevealed;
    public bool IsDetonated { get; private set; }
    public bool IsInteractable => _isInteractable;
    public CellMarkState MarkState => _markState;
    public int ProximityCount => _proximityCount;

    public void SetMine(bool value) => _isMine = value;
    public void SetProximityCount(int count) => _proximityCount = count;
    public void Reveal() => _isRevealed = true;

    internal void Detonate()
    {
        IsDetonated = true;
        Reveal();
    }
    public void Interactable(bool isInteractable) => _isInteractable = isInteractable;

    internal void Hydrate(bool revealed, CellMarkState mark)
    {
        _isRevealed = revealed;
        IsDetonated = false;
        _markState = mark;
        _isInteractable = mark == CellMarkState.Empty;
    }

    public void ToggleMark(CellMarkState mark = CellMarkState.Flag)
    {
        if (_isRevealed)
        {
            return;
        }

        if (mark != CellMarkState.Flag && mark != CellMarkState.Question)
        {
            throw new System.ArgumentOutOfRangeException(nameof(mark));
        }

        _markState = _markState == mark ? CellMarkState.Empty : mark;
        _isInteractable = _markState == CellMarkState.Empty;
    }
}
