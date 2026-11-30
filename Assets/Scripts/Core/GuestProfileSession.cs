using System;
using UnityEngine;

namespace Minesweeper.Persistence
{
    public enum GuestProfileStatus
    {
        Created,
        Loaded,
        RecoveredBackup,
        InterruptedWrite,
        Temporary,
        WriteFailed,
        WriteConflict,
        StorageUnavailable,
        PreservedHistory
    }

    /// <summary>Owns the current guest and disables commits when disk state needs to be preserved.</summary>
    public sealed class GuestProfileSession
    {
        private const string InvalidStatisticsWarning = "Rejected match statistics outside the supported limits.";
        private readonly GuestSnapshotStore _store;
        private readonly object _sync = new object();
        private string _committedContent;
        private GuestSnapshot _uncommittedMatchStatistics;
        private bool _hasPersistedSnapshot;

#if UNITY_EDITOR
        /// <summary>Identifies a test root that survives the Editor's Play Mode domain reload.</summary>
        public const string TestRootSessionKey = "Minesweeper.GuestProfile.TestRoot";
#endif

        public static GuestProfileSession Current { get; private set; }

        public GuestSnapshot Snapshot { get; private set; }
        public bool HasConfirmedSnapshot => _hasPersistedSnapshot;
        public bool HasTemporaryProgress => _uncommittedMatchStatistics != null;
        /// <summary>Gets the live statistics, including in-memory changes during read-only recovery.</summary>
        public GuestSnapshot MatchStatisticsSnapshot => _uncommittedMatchStatistics ?? Snapshot;
        public GuestProfileStatus Status { get; private set; }
        public GuestFileStatus PrimaryStatus { get; private set; }
        public GuestFileStatus BackupStatus { get; private set; }
        public GuestFileStatus PendingStatus { get; private set; }
        public bool HasInterruptedWrite => PendingStatus != GuestFileStatus.Missing;
        public bool CanSave => Status == GuestProfileStatus.Created || Status == GuestProfileStatus.Loaded;

        private GuestProfileSession(GuestSnapshotStore store)
        {
            _store = store;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
#if UNITY_EDITOR
            string testRoot = UnityEditor.SessionState.GetString(TestRootSessionKey, string.Empty);
            Current = Open(string.IsNullOrEmpty(testRoot) ? Application.persistentDataPath : testRoot);
#else
            Current = Open(Application.persistentDataPath);
#endif
            if (!Current.CanSave)
            {
                Debug.LogWarning($"Guest profile: {Current.Status}. Primary: {Current.PrimaryStatus}. "
                    + $"Backup: {Current.BackupStatus}. Pending write: {Current.HasInterruptedWrite}. Saving is disabled.");
            }
        }

        /// <summary>Loads the committed guest or creates a new one only when storage is empty.</summary>
        public static GuestProfileSession Open(string directory)
        {
            GuestSnapshotStore store = new GuestSnapshotStore(directory);
            GuestSnapshotStore.State state = store.ReadState();
            GuestProfileSession session = new GuestProfileSession(store)
            {
                Snapshot = state.Primary.Snapshot ?? state.Backup.Snapshot ?? GuestSnapshotRules.CreateGuest(),
                _committedContent = state.Primary.Content,
                _hasPersistedSnapshot = state.Primary.Snapshot != null || state.Backup.Snapshot != null,
                Status = state.Status
            };
            session.UpdateFileStatuses(state);

            if (session.IsEmptyStore())
            {
                session.Status = GuestProfileStatus.Created;
                session.TrySave(session.Snapshot);
            }

            session.ReconcileActiveMatch();
            return session;
        }

        /// <summary>Rechecks storage once and restores saving from the authoritative committed base when safe.</summary>
        public bool TryRecover()
        {
            lock (_sync)
            {
                Status = _store.Recover(out GuestSnapshotStore.State state);
                UpdateFileStatuses(state);
                if (Status == GuestProfileStatus.Loaded && state.Primary.Content != _committedContent)
                {
                    // A different commit invalidates local updates derived from the previous base.
                    Snapshot = state.Primary.Snapshot;
                    _committedContent = state.Primary.Content;
                    _uncommittedMatchStatistics = null;
                    _hasPersistedSnapshot = true;
                }

                if (Status == GuestProfileStatus.Temporary && IsEmptyStore())
                {
                    if (_hasPersistedSnapshot)
                    {
                        // A missing committed base cannot authorize saving stale in-memory history.
                        return false;
                    }

                    Status = GuestProfileStatus.Created;
                    return TrySave(MatchStatisticsSnapshot);
                }

                return CanSave;
            }
        }

        private bool IsEmptyStore()
        {
            return PrimaryStatus == GuestFileStatus.Missing && BackupStatus == GuestFileStatus.Missing
                && PendingStatus == GuestFileStatus.Missing;
        }

        private void UpdateFileStatuses(GuestSnapshotStore.State state)
        {
            PrimaryStatus = state.Primary.Status;
            BackupStatus = state.Backup.Status;
            PendingStatus = state.Pending.Status;
        }

        private void ReconcileActiveMatch()
        {
            RecordedMatch match = Snapshot.ActiveMatch;
            if (match != null)
            {
                ResolveMatch(match.Id, MatchOutcome.Abandoned, match.Elapsed);
            }
        }

        /// <summary>Starts a fresh identity unless it is active or in the retained resolved history.</summary>
        public void RecordMatchStart(Guid matchId, MatchDifficulty difficulty)
        {
            if (matchId == Guid.Empty || !MatchStatisticsJson.IsDifficultyDefined(difficulty))
            {
                Debug.LogWarning(InvalidStatisticsWarning);
                return;
            }

            ApplyMatchStatistics(snapshot =>
            {
                if (snapshot.ActiveMatch != null || snapshot.WasResolved(matchId))
                {
                    return snapshot;
                }

                RecordedMatch match = new RecordedMatch(matchId, difficulty, TimeSpan.Zero);
                return snapshot.Update(snapshot.Overall.Start(), match, MatchStatisticsJson.WriteCheckpoint(match),
                    difficulty, snapshot.GetStatistics(difficulty).Start());
            });
        }

        /// <summary>Persists elapsed play for the current match when progress has changed.</summary>
        public void CheckpointMatch(Guid matchId, TimeSpan elapsed)
        {
            if (elapsed < TimeSpan.Zero)
            {
                Debug.LogWarning(InvalidStatisticsWarning);
                return;
            }

            ApplyMatchStatistics(snapshot =>
            {
                RecordedMatch match = snapshot.ActiveMatch;
                if (match?.Id != matchId || elapsed <= match.Elapsed)
                {
                    return snapshot;
                }

                RecordedMatch checkpoint = new RecordedMatch(match.Id, match.Difficulty, elapsed);
                return snapshot.Update(snapshot.Overall, checkpoint, MatchStatisticsJson.WriteCheckpoint(checkpoint));
            });
        }

        /// <summary>Resolves the matching checkpoint and remembers its identity in the same commit.</summary>
        public void ResolveMatch(Guid matchId, MatchOutcome outcome, TimeSpan elapsed)
        {
            if (outcome < MatchOutcome.Win || outcome > MatchOutcome.Abandoned || elapsed < TimeSpan.Zero)
            {
                Debug.LogWarning(InvalidStatisticsWarning);
                return;
            }

            ApplyMatchStatistics(snapshot =>
            {
                RecordedMatch match = snapshot.ActiveMatch;
                if (match?.Id != matchId)
                {
                    return snapshot;
                }

                TimeSpan activeTime = elapsed > match.Elapsed ? elapsed : match.Elapsed;
                MatchDifficulty difficulty = match.Difficulty;
                MatchStatistics totals = snapshot.GetStatistics(difficulty);
                return snapshot.Update(snapshot.Overall.Resolve(outcome, activeTime, tracksBestTime: false), null,
                    difficulty: difficulty,
                    totals: totals.Resolve(outcome, activeTime, difficulty != MatchDifficulty.Custom),
                    resolvedMatchId: matchId);
            });
        }

        private void ApplyMatchStatistics(Func<GuestSnapshot, GuestSnapshot> update)
        {
            lock (_sync)
            {
                GuestSnapshot current = MatchStatisticsSnapshot;
                GuestSnapshot next;
                try
                {
                    next = update(current);
                }
                catch (OverflowException)
                {
                    Debug.LogWarning(InvalidStatisticsWarning);
                    return;
                }

                if (ReferenceEquals(current, next))
                {
                    return;
                }

                if (!MatchStatisticsJson.IsValid(next))
                {
                    Debug.LogWarning(InvalidStatisticsWarning);
                    return;
                }

                bool couldSave = CanSave;
                if (!Commit(next))
                {
                    _uncommittedMatchStatistics = next;
                    if (couldSave)
                    {
                        Debug.LogWarning("Match statistics remain in memory because the guest snapshot could not be saved.");
                    }
                }
            }
        }

        /// <summary>Commits the full snapshot for this guest and keeps the last committed snapshot on failure.</summary>
        public bool TrySave(GuestSnapshot snapshot)
        {
            lock (_sync)
            {
                if (!CanSave || snapshot == null || snapshot.GuestId != Snapshot.GuestId
                    || snapshot.CreatedUtc != Snapshot.CreatedUtc || snapshot.Origin != Snapshot.Origin)
                {
                    return false;
                }

                if (!MatchStatisticsJson.IsValid(snapshot))
                {
                    Debug.LogWarning(InvalidStatisticsWarning);
                    return false;
                }

                return Commit(snapshot);
            }
        }

        private bool Commit(GuestSnapshot snapshot)
        {
            if (!CanSave)
            {
                return false;
            }

            if (!GuestSnapshotStore.TryEncode(snapshot, out byte[] data))
            {
                Debug.LogWarning(InvalidStatisticsWarning);
                return false;
            }

            GuestProfileStatus outcome = _store.Commit(data, _committedContent,
                out GuestSnapshotStore.State state, out string content);
            if (state != null)
            {
                UpdateFileStatuses(state);
            }

            if (content == null)
            {
                Status = outcome;
                return false;
            }

            _committedContent = content;
            Snapshot = snapshot;
            _hasPersistedSnapshot = true;
            _uncommittedMatchStatistics = null;
            return true;
        }
    }
}
