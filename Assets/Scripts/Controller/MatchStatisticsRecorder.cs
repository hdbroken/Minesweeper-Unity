using System;

namespace Minesweeper.Persistence
{
    /// <summary>Translates one controller's events and lifecycle into guest statistics updates.</summary>
    public sealed class MatchStatisticsRecorder : IDisposable
    {
        private const double CheckpointIntervalSeconds = 5;

        private readonly GuestProfileSession _profile;
        private readonly GameController _controller;
        private readonly MatchDifficulty _difficulty;
        private readonly MatchConfiguration _configuration;
        private TimeSpan _lastCapturedTime;
        private double _nextCheckpoint;
        private bool _dirty;
        private bool _disposed;

        public MatchStatisticsRecorder(GuestProfileSession profile, GameController controller, MatchDifficulty difficulty)
        {
            _profile = profile ?? throw new ArgumentNullException(nameof(profile));
            _controller = controller ?? throw new ArgumentNullException(nameof(controller));
            _difficulty = difficulty;
            _controller.FirstRevealAccepted += RecordStart;
            _controller.OnGameStateChanged += RecordResult;
        }

        /// <summary>Binds the controller to the one resumable slot after its views are ready.</summary>
        public MatchStatisticsRecorder(GuestProfileSession profile, GameController controller,
            MatchConfiguration configuration, SavedMatchState restored)
        {
            _profile = profile ?? throw new ArgumentNullException(nameof(profile));
            _controller = controller ?? throw new ArgumentNullException(nameof(controller));
            _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
            if (restored == null)
            {
                _profile.TryCreatePendingMatch(_controller.CaptureSavedMatch(_configuration, false));
            }

            _lastCapturedTime = _controller.GetTime();
            ScheduleCheckpoint();
            _controller.BoardMutationCompleted += BoardChanged;
            _controller.OnInteractionModeChanged += ModeChanged;
            _controller.OnGameStateChanged += RecordResult;
        }

        /// <summary>Checks the deadline without capturing or writing on each frame.</summary>
        public void Tick()
        {
            if (!_disposed && _configuration != null && _controller.State == GameState.Playing
                && UnityEngine.Time.realtimeSinceStartupAsDouble >= _nextCheckpoint)
            {
                Checkpoint();
            }
        }

        private void BoardChanged()
        {
            if (_controller.State != GameState.Playing)
            {
                return;
            }

            _dirty = true;
            if (_controller.HasAcceptedReveal && _profile.PendingMatch is SavedMatchState pending
                && pending.MatchId == _controller.MatchId && !pending.HasStarted)
            {
                Checkpoint();
            }
        }

        private void ModeChanged(CellInteractionMode mode)
        {
            _dirty = true;
        }

        private void ScheduleCheckpoint()
        {
            _nextCheckpoint = UnityEngine.Time.realtimeSinceStartupAsDouble + CheckpointIntervalSeconds;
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
            if (_disposed || _controller.State != GameState.Playing)
            {
                return;
            }

            TimeSpan elapsed = _controller.GetTime();
            if (_configuration == null)
            {
                _profile.CheckpointMatch(_controller.MatchId, elapsed);
                return;
            }

            ScheduleCheckpoint();
            SavedMatchState pending = _profile.PendingMatch;
            if (pending?.MatchId != _controller.MatchId || (!_dirty && elapsed == _lastCapturedTime))
            {
                return;
            }

            // A restored snapshot retains its original recorded-start policy.
            bool statisticsStarted = pending.HasStarted ? pending.StatisticsStarted : _controller.HasAcceptedReveal;
            SavedMatchState checkpoint = _controller.CaptureSavedMatch(_configuration, statisticsStarted);
            _profile.TrySavePendingMatch(checkpoint);
            if (ReferenceEquals(_profile.PendingMatch, checkpoint))
            {
                _lastCapturedTime = elapsed;
                _dirty = false;
            }
        }

        /// <summary>Intentionally removes the current pending identity before a replacement game.</summary>
        public void Discard()
        {
            if (!_disposed && _configuration != null && _controller.State == GameState.Playing)
            {
                _profile.TryDiscardPendingMatch(_controller.MatchId, _controller.GetTime());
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
            if (_configuration == null)
            {
                _profile.ResolveMatch(_controller.MatchId, outcome, _controller.GetTime());
            }
            else
            {
                _profile.TryResolvePendingMatch(_controller.MatchId, outcome, _controller.GetTime(), _controller.Opening);
            }
        }

        /// <summary>Disconnects the controller, preserving resumable matches and closing legacy sessions.</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            if (_configuration != null)
            {
                Checkpoint();
            }

            _disposed = true;
            _controller.FirstRevealAccepted -= RecordStart;
            _controller.OnGameStateChanged -= RecordResult;
            _controller.BoardMutationCompleted -= BoardChanged;
            _controller.OnInteractionModeChanged -= ModeChanged;
            if (_configuration == null)
            {
                Resolve(_controller.State);
            }
        }
    }
}
