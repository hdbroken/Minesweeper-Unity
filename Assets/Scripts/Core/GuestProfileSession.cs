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
        private bool _hasUsedPendingMatch;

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
        /// <summary>Gets the board available to restore, including temporary progress in this process.</summary>
        public SavedMatchState PendingMatch => MatchStatisticsSnapshot.PendingMatch;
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

        /// <summary>Gets the local guest data directory, including the isolated Editor test override.</summary>
        public static string GetLocalDirectory()
        {
#if UNITY_EDITOR
            string testRoot = UnityEditor.SessionState.GetString(TestRootSessionKey, string.Empty);
            if (!string.IsNullOrEmpty(testRoot))
            {
                return testRoot;
            }
#endif
            return Application.persistentDataPath;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            Current = Open(GetLocalDirectory());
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
            session._hasUsedPendingMatch = session.Snapshot.PendingMatch != null;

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
                    _hasUsedPendingMatch |= Snapshot.PendingMatch != null;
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
            if (match != null && Snapshot.PendingMatch == null)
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
                if (snapshot.PendingMatch != null || snapshot.ActiveMatch != null || snapshot.WasResolved(matchId))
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
                if (snapshot.PendingMatch != null || match?.Id != matchId || elapsed <= match.Elapsed)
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
                if (snapshot.PendingMatch != null || match?.Id != matchId)
                {
                    return snapshot;
                }

                return Resolve(snapshot, match, outcome, elapsed);
            });
        }

        /// <summary>Creates the pending slot before the first reveal. Returns true on confirmed publication.</summary>
        public bool TryCreatePendingMatch(SavedMatchState match)
        {
            return ApplyMatchStatistics(snapshot =>
                match != null && !match.HasStarted && snapshot.PendingMatch == null && snapshot.ActiveMatch == null
                    && !snapshot.WasResolved(match.MatchId)
                    && (snapshot.ActiveMatchCheckpointJson == null || snapshot.RetainedLegacyCheckpointJson == null)
                ? snapshot.Update(snapshot.Overall, null, pendingMatch: match, retainOpaqueCheckpoint: true)
                : snapshot);
        }

        /// <summary>Publishes the completed board mutation and its elapsed checkpoint, recording a first start if requested.</summary>
        public bool TrySavePendingMatch(SavedMatchState match)
        {
            return ApplyMatchStatistics(snapshot =>
            {
                SavedMatchState previous = snapshot.PendingMatch;
                if (match == null || previous == null || !SavedMatchState.CanAdvance(previous, match))
                {
                    return snapshot;
                }

                if (!match.StatisticsStarted)
                {
                    return snapshot.Update(snapshot.Overall, null, pendingMatch: match);
                }

                MatchDifficulty difficulty = match.Configuration.Difficulty;
                RecordedMatch checkpoint = new RecordedMatch(match.MatchId, difficulty, match.Elapsed);
                bool recordStart = !previous.StatisticsStarted;
                MatchStatistics totals = snapshot.GetStatistics(difficulty);
                return snapshot.Update(recordStart ? snapshot.Overall.Start() : snapshot.Overall,
                    checkpoint, MatchStatisticsJson.WriteCheckpoint(checkpoint), difficulty,
                    recordStart ? totals.Start() : totals, pendingMatch: match);
            });
        }

        /// <summary>Discards the matching board and counts abandonment only if play had started.</summary>
        public bool TryDiscardPendingMatch(Guid matchId, TimeSpan elapsed = default)
        {
            return elapsed >= TimeSpan.Zero && ChangePendingOutcome(matchId, MatchOutcome.Abandoned, elapsed);
        }

        /// <summary>Clears the matching board and commits a terminal result once, including a win on the opening.</summary>
        public bool TryResolvePendingMatch(Guid matchId, MatchOutcome outcome, TimeSpan elapsed)
        {
            return TryResolvePendingMatch(matchId, outcome, elapsed, null);
        }

        /// <summary>Includes the controller opening when a terminal move precedes its first checkpoint.</summary>
        public bool TryResolvePendingMatch(Guid matchId, MatchOutcome outcome, TimeSpan elapsed,
            (int Column, int Row)? opening)
        {
            return (outcome == MatchOutcome.Win || outcome == MatchOutcome.Loss) && elapsed >= TimeSpan.Zero
                && ChangePendingOutcome(matchId, outcome, elapsed, opening);
        }

        private bool ChangePendingOutcome(Guid matchId, MatchOutcome outcome, TimeSpan elapsed,
            (int Column, int Row)? opening = null)
        {
            return ApplyMatchStatistics(snapshot => PendingOutcome(snapshot, matchId, outcome, elapsed, opening));
        }

        /// <summary>Publishes the replacement and its abandonment accounting in one commit.</summary>
        public bool TryReplacePendingMatch(SavedMatchState expected, SavedMatchState replacement)
        {
            return ApplyMatchStatistics(snapshot =>
            {
                if (expected == null || !ReferenceEquals(snapshot.PendingMatch, expected)
                    || replacement == null || replacement.HasStarted || replacement.MatchId == expected.MatchId
                    || snapshot.WasResolved(replacement.MatchId))
                {
                    return snapshot;
                }

                GuestSnapshot discarded = PendingOutcome(snapshot, expected.MatchId, MatchOutcome.Abandoned,
                    expected.Elapsed);
                return discarded.Update(discarded.Overall, null, pendingMatch: replacement, retainOpaqueCheckpoint: true);
            }, retainOnFailure: false);
        }

        private static GuestSnapshot PendingOutcome(GuestSnapshot snapshot, Guid matchId, MatchOutcome outcome,
            TimeSpan elapsed, (int Column, int Row)? opening = null)
        {
            SavedMatchState pending = snapshot.PendingMatch;
            if (pending?.MatchId != matchId)
            {
                return snapshot;
            }

            if (opening.HasValue && ((pending.HasStarted && pending.Opening != opening)
                || opening.Value.Column < 0 || opening.Value.Column >= pending.Configuration.Columns
                || opening.Value.Row < 0 || opening.Value.Row >= pending.Configuration.Rows))
            {
                return snapshot;
            }

            elapsed = elapsed > pending.Elapsed ? elapsed : pending.Elapsed;
            MatchHistoryEntry entry = null;
            if ((pending.Opening ?? opening) is (int column, int row))
            {
                entry = new MatchHistoryEntry(matchId, pending.Seed, pending.GenerationVersion, (column, row),
                    pending.Configuration, outcome, elapsed, DateTime.UtcNow);
            }

            RecordedMatch recorded = snapshot.ActiveMatch;
            if (recorded != null)
            {
                return Resolve(snapshot, recorded, outcome, elapsed, entry);
            }

            if (!pending.HasStarted && outcome == MatchOutcome.Abandoned)
            {
                return snapshot.Update(snapshot.Overall, null);
            }

            MatchDifficulty difficulty = pending.Configuration.Difficulty;
            recorded = new RecordedMatch(matchId, difficulty, pending.Elapsed);
            GuestSnapshot started = snapshot.Update(snapshot.Overall.Start(), recorded, difficulty: difficulty,
                totals: snapshot.GetStatistics(difficulty).Start());
            return Resolve(started, recorded, outcome, elapsed, entry);
        }

        private static GuestSnapshot Resolve(GuestSnapshot snapshot, RecordedMatch match, MatchOutcome outcome,
            TimeSpan elapsed, MatchHistoryEntry entry = null)
        {
            TimeSpan activeTime = elapsed > match.Elapsed ? elapsed : match.Elapsed;
            MatchDifficulty difficulty = match.Difficulty;
            MatchStatistics totals = snapshot.GetStatistics(difficulty);
            return snapshot.Update(snapshot.Overall.Resolve(outcome, activeTime, tracksBestTime: false), null,
                difficulty: difficulty, totals: totals.Resolve(outcome, activeTime, difficulty != MatchDifficulty.Custom),
                resolvedMatchId: match.Id, historyEntry: entry);
        }

        private bool ApplyMatchStatistics(Func<GuestSnapshot, GuestSnapshot> update, bool retainOnFailure = true)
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
                    return false;
                }

                if (ReferenceEquals(current, next))
                {
                    return false;
                }

                if (!MatchStatisticsJson.IsValid(next))
                {
                    Debug.LogWarning(InvalidStatisticsWarning);
                    return false;
                }

                bool couldSave = CanSave;
                _hasUsedPendingMatch |= next.PendingMatch != null;
                if (!Commit(next))
                {
                    if (retainOnFailure)
                    {
                        _uncommittedMatchStatistics = next;
                    }

                    if (couldSave && retainOnFailure)
                    {
                        Debug.LogWarning("Match statistics remain in memory because the guest snapshot could not be saved.");
                    }

                    return false;
                }

                return true;
            }
        }

        /// <summary>Commits the full snapshot for this guest and keeps the last committed snapshot on failure.</summary>
        public bool TrySave(GuestSnapshot snapshot)
        {
            lock (_sync)
            {
                if (!CanSave || snapshot == null || snapshot.GuestId != Snapshot.GuestId
                    || snapshot.CreatedUtc != Snapshot.CreatedUtc || snapshot.Origin != Snapshot.Origin
                    || (_hasUsedPendingMatch && !ReferenceEquals(snapshot, MatchStatisticsSnapshot)))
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

            GuestProfileStatus outcome = _store.Commit(snapshot, data, _committedContent,
                out GuestSnapshotStore.State state, out string content, out GuestSnapshot committed);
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
            Snapshot = committed;
            _hasPersistedSnapshot = true;
            _uncommittedMatchStatistics = null;
            return true;
        }
    }
}
