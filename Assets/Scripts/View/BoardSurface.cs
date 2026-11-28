using UnityEngine;

public abstract class BoardSurface : MonoBehaviour
{
    public abstract void FitGrid(int columns, int rows, float step);
}
