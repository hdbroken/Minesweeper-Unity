using UnityEngine;

public class GameInitializer : MonoBehaviour
{
    private GameController _gameController;
    private CameraController _cameraController;
    private BoardViewController _boardViewController;
    private BoardView _boardView;
    private HudView _hudView;

    [SerializeField] private TimerDriver _timerDriver;
    [SerializeField, Min(1)] private int _columns = 10;
    [SerializeField, Min(1)] private int _rows = 10;
    [SerializeField, Min(0)] private int _mines = 5;
    [SerializeField, Min(1)] private int _proximityRange = 1;
    [SerializeField] private BoardDecorationSettings _decorationSettings;

    [SerializeField] private float paddingX;
    [SerializeField] private float paddingY;

    public GameController GameController => _gameController;

    private void OnEnable()
    {
        if (_timerDriver == null) throw new System.ArgumentNullException(nameof(_timerDriver));
    }

    public void InitializeGame(BoardView boardview, HudView hudview)
    {
        _boardView = boardview ?? throw new System.ArgumentNullException(nameof(boardview));
        _hudView = hudview ?? throw new System.ArgumentNullException(nameof(hudview));

        Shutdown();
        Board board = new Board(_columns, _rows, _mines, _proximityRange);
        GameTimer gameTimer = new GameTimer();
        _gameController = new GameController(board, gameTimer);
        _boardViewController = new BoardViewController(_gameController);
        _timerDriver.Initialize(gameTimer);
        _cameraController = new CameraController(Camera.main, paddingX, paddingY);

        _boardView.SetDecorationSettings(_decorationSettings);
        _boardView.Init(_boardViewController, _cameraController);
        _hudView.Init(_boardViewController);
    }

    public void Shutdown()
    {
        _boardView?.Release();
        _boardViewController?.UnsubscribeEvents();
        _boardViewController = null;
        _gameController?.Dispose();
        _gameController = null;
    }
    public void ConfigureBoard(int columns, int rows, int mines)
    {
        if (columns < 1 || rows < 1 || (long)columns * rows > int.MaxValue || mines < 0 || mines >= (long)columns * rows)
            throw new System.ArgumentOutOfRangeException(nameof(mines), "Use a positive grid with fewer mines than cells.");
        _columns = columns;
        _rows = rows;
        _mines = mines;
    }
    private void OnDestroy() => Shutdown();
}
