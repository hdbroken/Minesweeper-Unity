using System;

namespace Minesweeper.Persistence
{
    /// <summary>Translates one controller's events and lifecycle into guest statistics updates.</summary>
    public sealed class MatchStatisticsRecorder : IDisposable
    {
        private readonly GuestProfileSession _profile;
        private readonly GameController _controller;
        private readonly MatchDifficulty _difficulty;
        private bool _disposed;

        public MatchStatisticsRecorder(GuestProfileSession profile, GameController controller, MatchDifficulty difficulty)
        {
            _profile = profile ?? throw new ArgumentNullException(nameof(profile));
            _controller = controller ?? throw new ArgumentNullException(nameof(controller));
            _difficulty = difficulty;
            _controller.FirstRevealAccepted += RecordStart;
            _controller.OnGameStateChanged += RecordResult;
        }

        private void RecordStart()
        {
            if (!_disposed)
            {
                _profile.RecordMatchStart(_controller.MatchId, _difficulty);
            }
        }

        /// <summary>Saves new elapsed time for this unresolved match at a lifecycle boundary.</summary>
        public void Checkpoint()
        {
            if (!_disposed)
            {
                _profile.CheckpointMatch(_controller.MatchId, _controller.GetTime());
            }
        }

        private void RecordResult(GameState state)
        {
            if (!_disposed && (state == GameState.Won || state == GameState.Lost))
            {
                Resolve(state);
            }
        }

        private void Resolve(GameState state)
        {
            MatchOutcome outcome = state switch
            {
                GameState.Won => MatchOutcome.Win,
                GameState.Lost => MatchOutcome.Loss,
                _ => MatchOutcome.Abandoned
            };
            _profile.ResolveMatch(_controller.MatchId, outcome, _controller.GetTime());
        }

        /// <summary>Closes an unresolved started match as abandoned and disconnects the controller.</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _controller.FirstRevealAccepted -= RecordStart;
            _controller.OnGameStateChanged -= RecordResult;
            Resolve(_controller.State);
        }
    }
}
