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
        private bool _isPaused;
        private SavedMatchState _restoreRequest;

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

        /// <summary>Supplies the original match before Unity starts the themed scene.</summary>
        public void ConfigureResume(SavedMatchState snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            ConfigureMatch(snapshot.Configuration);
            _restoreRequest = snapshot;
        }

        private void OnEnable()
        {
            _hud.OnRestartRequested += RestartGame;
            _hud.OnReturnToMainMenuRequested += ReturnToMainMenu;
            _hud.OnPauseChanged += SetPaused;
            _hud.BindPauseSettings(_initializer.Feedback);
        }

        private void Start()
        {
            SavedMatchState snapshot = _restoreRequest;
            _restoreRequest = null;
            BeginMatch(snapshot);
        }

        private void Update()
        {
            if (!_isSuspended && !_isPaused)
            {
                _statistics?.Tick();
            }
        }

        public void RestartGame()
        {
            _statistics?.Discard();
            BeginMatch(null);
        }

        private void BeginMatch(SavedMatchState snapshot)
        {
            DisconnectMatch();
            CloseMenu();
            if (ActiveRequest != null)
            {
                _initializer.ConfigureBoard(ActiveRequest.Columns, ActiveRequest.Rows, ActiveRequest.MineCount);
            }

            if (snapshot == null)
            {
                _initializer.InitializeGame(_board, _hud);
            }
            else
            {
                _initializer.RestoreGame(_board, _hud, snapshot);
            }
            GameController controller = _initializer.GameController;
            controller.SetSuspended(_isSuspended);
            GuestProfileSession profile = GuestProfileSession.Current;
            if (profile != null)
            {
                if (ActiveRequest != null)
                {
                    _statistics = new MatchStatisticsRecorder(profile, controller, ActiveRequest, snapshot);
                }
                else if (profile.PendingMatch == null)
                {
                    // Direct editor preview scenes retain their authored, non-preset board.
                    _statistics = new MatchStatisticsRecorder(profile, controller, MatchDifficulty.Custom);
                }
            }

            controller.OnGameStateChanged += HandleResult;
            _status.text = string.Empty;
            controller.ActivateRestoredMatchCore(skipCurrentFrame: true);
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

        public void CloseMenu()
        {
            _hud.ResetPause();
            SetPaused(false);
        }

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
            UpdateSuspension();

            if (suspended)
            {
                _statistics?.Checkpoint();
            }
        }

        private void SetPaused(bool paused)
        {
            _isPaused = paused;
            UpdateSuspension();
        }

        private void UpdateSuspension()
        {
            if (_initializer)
            {
                _initializer.GameController?.SetSuspended(_isSuspended || _isPaused);
            }
        }

        private void OnApplicationQuit() => Shutdown();

        private void OnDisable()
        {
            if (_hud)
            {
                _hud.OnRestartRequested -= RestartGame;
                _hud.OnReturnToMainMenuRequested -= ReturnToMainMenu;
                _hud.OnPauseChanged -= SetPaused;
            }

            Shutdown();
        }
    }
}
