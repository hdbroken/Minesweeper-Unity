using UnityEngine;

public class TestBoard : MonoBehaviour
{
    public BoardView boardView;

    void Start()
    {
        // Crear un tablero
        Board board = new Board(10, 10, 10);

       /* // Recorrer todas las celdas y mostrar su estado
        for (int x = 0; x < board.Columns; x++)
        {
            for (int y = 0; y < board.Rows; y++)
            {
                Cell cell = board.GetCell(x, y);
                string content = cell.IsMine ? "💣" : cell.ProximityCount.ToString();
                Debug.Log($"Cell[{x},{y}] → {content}");
            }
        }    */    

       // boardView.GenerateBoard(board);
    }
}