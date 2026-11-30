using System;
using Minesweeper.Persistence;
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

        private MatchStatisticsRecorder _statistics;
        private bool _isSuspended;

        public MatchConfiguration ActiveRequest { get; private set; }

        public event Action ReturnToMainMenuRequested;

        /// <summary>Supplies the configuration before the themed scene starts its first match.</summary>
        public void ConfigureMatch(MatchConfiguration request)
        {
            if (_initializer.GameController != null)
            {
                throw new InvalidOperationException("End the current match before configuring another one.");
            }

            ActiveRequest = request ?? throw new ArgumentNullException(nameof(request));
        }

        private void OnEnable()
        {
            _hud.OnRestartRequested += RestartGame;
            _hud.OnReturnToMainMenuRequested += ReturnToMainMenu;
            _hud.OnSettingsRequested += CloseMenu;
        }

        private void Start() => RestartGame();

        public void RestartGame()
        {
            DisconnectMatch();
            if (ActiveRequest != null)
            {
                _initializer.ConfigureBoard(ActiveRequest.Columns, ActiveRequest.Rows, ActiveRequest.MineCount);
            }

            _initializer.InitializeGame(_board, _hud);
            GameController controller = _initializer.GameController;
            controller.SetSuspended(_isSuspended);
            if (GuestProfileSession.Current != null)
            {
                // Directly opened theme scenes use their authored, non-preset board.
                _statistics = new MatchStatisticsRecorder(GuestProfileSession.Current, controller,
                    ActiveRequest?.Difficulty ?? MatchDifficulty.Custom);
            }

            controller.OnGameStateChanged += HandleResult;
            _status.text = string.Empty;
            CloseMenu();
        }

        /// <summary>Releases the match before notifying the owner of scene navigation.</summary>
        public void ReturnToMainMenu()
        {
            Shutdown();
            ReturnToMainMenuRequested?.Invoke();
        }

        /// <summary>Releases the current match and leaves the scene ready for another one.</summary>
        public void Shutdown()
        {
            DisconnectMatch();
            if (_initializer)
            {
                _initializer.Shutdown();
            }

            if (_status)
            {
                _status.text = string.Empty;
            }

            if (_menu)
            {
                CloseMenu();
            }
        }

        public void CloseMenu() => _menu.SetActive(false);

        private void HandleResult(GameState state)
        {
            _status.text = state == GameState.Won ? "¡Victoria!" : "Fin de partida";
            _hud.ShowResult(state);
            _hud.ShowResultActions(_status.text);
        }

        private void DisconnectMatch()
        {
            _statistics?.Dispose();
            _statistics = null;
            if (_initializer && _initializer.GameController != null)
            {
                _initializer.GameController.OnGameStateChanged -= HandleResult;
            }
        }

        private void OnApplicationPause(bool suspended)
        {
            _isSuspended = suspended;
            if (_initializer)
            {
                _initializer.GameController?.SetSuspended(suspended);
            }

            if (suspended)
            {
                _statistics?.Checkpoint();
            }
        }

        private void OnApplicationQuit() => Shutdown();

        private void OnDisable()
        {
            if (_hud)
            {
                _hud.OnRestartRequested -= RestartGame;
                _hud.OnReturnToMainMenuRequested -= ReturnToMainMenu;
                _hud.OnSettingsRequested -= CloseMenu;
            }

            Shutdown();
        }
    }
}
