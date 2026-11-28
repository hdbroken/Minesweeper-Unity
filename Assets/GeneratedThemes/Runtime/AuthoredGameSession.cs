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
        private void Start() => RestartGame();
        public void RestartGame()
        {
            Disconnect();
            _initializer.InitializeGame(_board, _hud);
            _initializer.GameController.OnGameStateChanged += HandleResult;
            _hud.OnRestartRequested += RestartGame;
            _hud.OnReturnToMainMenuRequested += CloseMenu;
            _hud.OnSettingsRequested += CloseMenu;
            _status.text = string.Empty;
            CloseMenu();
        }
        public void CloseMenu() => _menu.SetActive(false);
        private void HandleResult(GameState state) => _status.text = state == GameState.Won ? "¡Victoria!" : "Fin de partida";
        private void Disconnect()
        {
            if (_initializer.GameController != null) _initializer.GameController.OnGameStateChanged -= HandleResult;
            _hud.OnRestartRequested -= RestartGame;
            _hud.OnReturnToMainMenuRequested -= CloseMenu;
            _hud.OnSettingsRequested -= CloseMenu;
        }
        private void OnDestroy()
        {
            if (_initializer) { Disconnect(); _initializer.Shutdown(); }
        }
    }
}
