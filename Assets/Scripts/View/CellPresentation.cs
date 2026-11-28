using UnityEngine;

/// <summary>Presentation strategy. Themes never mutate game rules.</summary>
public abstract class CellPresentation : MonoBehaviour
{
    public virtual void ConfigureCoordinates(int column, int row, bool isBottomRow = false) { }
    public virtual void ConfigureDecoration(bool visible, float size) { }
    public virtual bool IsSurfaceExposed(Cell cell) => cell.IsRevealed;
    public virtual void SetRevealedNeighbors(bool left, bool right, bool top, bool bottom) { }
    public abstract void Render(Cell cell);
    public abstract void ResetVisual();
}
