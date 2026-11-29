using TMPro;
using UnityEngine;

namespace GeneratedThemes
{
    /// <summary>Composition root connecting existing game services to authored prefab instances.</summary>
    public sealed class AuthoredGameSession : MonoBehaviour
    {
        [SerializeField] private GameInitializer _initializer;
        [SerializeField] private BoardView _board;
        [SerializeField] private HudView _hud;
        [SerializeField] private TextMeshProUGUI _status;
        [SerializeField] private GameObject _menu;

        private void OnEnable()
        {
            _hud.OnRestartRequested += RestartGame;
            _hud.OnReturnToMainMenuRequested += AbandonGame;
            _hud.OnSettingsRequested += CloseMenu;
        }

        private void Start() => RestartGame();

        public void RestartGame()
        {
            DisconnectResult();
            _initializer.InitializeGame(_board, _hud);
            _initializer.GameController.OnGameStateChanged += HandleResult;
            _status.text = string.Empty;
            CloseMenu();
        }

        private void AbandonGame()
        {
            DisconnectResult();
            _initializer.Shutdown();
            _status.text = string.Empty;
            CloseMenu();
        }

        public void CloseMenu() => _menu.SetActive(false);

        private void HandleResult(GameState state)
        {
            _hud.ShowResult(state);
            _status.text = state == GameState.Won ? "¡Victoria!" : "Fin de partida";
        }

        private void DisconnectResult()
        {
            if (_initializer && _initializer.GameController != null)
            {
                _initializer.GameController.OnGameStateChanged -= HandleResult;
            }
        }

        private void OnDisable()
        {
            if (_hud)
            {
                _hud.OnRestartRequested -= RestartGame;
                _hud.OnReturnToMainMenuRequested -= AbandonGame;
                _hud.OnSettingsRequested -= CloseMenu;
            }

            DisconnectResult();
            if (_initializer)
            {
                _initializer.Shutdown();
            }
        }
    }
}
