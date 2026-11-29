using System;
using UnityEngine;

public class GameManager : MonoBehaviour
{
    [SerializeField] private MainMenuView _mainMenu;
    [SerializeField] private GameInitializer _gameInitializer;
    [SerializeField] private BoardView _boardView;
    [SerializeField] private HudView _hudView;

    private void Awake()
    {
        if (_mainMenu == null) throw new ArgumentNullException(nameof(_mainMenu));
        if (_gameInitializer == null) throw new ArgumentNullException(nameof(_gameInitializer));
        if (_boardView == null) throw new ArgumentNullException(nameof(_boardView));
        if (_hudView == null) throw new ArgumentNullException(nameof(_hudView));
    }

    private void OnEnable()
    {
        _hudView.OnRestartRequested += OnHudRestartRequested;
        _hudView.OnReturnToMainMenuRequested += OnHudReturnToMainMenuRequested;
    }

    private void OnDisable()
    {
        if (_hudView)
        {
            _hudView.OnRestartRequested -= OnHudRestartRequested;
            _hudView.OnReturnToMainMenuRequested -= OnHudReturnToMainMenuRequested;
        }
        DisconnectResult();
    }

    public void StartGame()
    {
        if (!isActiveAndEnabled || _gameInitializer.GameController != null)
        {
            return;
        }

        _boardView.gameObject.SetActive(true);
        _hudView.gameObject.SetActive(true);
        BeginSession();
        _mainMenu.gameObject.SetActive(false);
    }

    private void OnHudRestartRequested()
    {
        if (_gameInitializer.GameController != null)
        {
            DisconnectResult();
            BeginSession();
        }
    }

    private void OnHudReturnToMainMenuRequested()
    {
        DisconnectResult();
        _gameInitializer.Shutdown();
        _hudView.gameObject.SetActive(false);
        _boardView.gameObject.SetActive(false);
        _mainMenu.gameObject.SetActive(true);
    }

    private void BeginSession()
    {
        _gameInitializer.InitializeGame(_boardView, _hudView);
        _gameInitializer.GameController.OnGameStateChanged += _hudView.ShowResult;
    }

    private void DisconnectResult()
    {
        if (_gameInitializer && _gameInitializer.GameController != null)
        {
            _gameInitializer.GameController.OnGameStateChanged -= _hudView.ShowResult;
        }
    }
}
