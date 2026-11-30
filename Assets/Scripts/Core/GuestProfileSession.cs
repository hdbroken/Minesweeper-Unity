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
        WriteFailed
    }

    /// <summary>Owns the current guest and disables commits when disk state needs to be preserved.</summary>
    public sealed class GuestProfileSession
    {
        private readonly GuestSnapshotStore _store;
        private readonly object _sync = new object();
        private string _committedContent;
        private GuestSnapshot _uncommittedMatchStatistics;

#if UNITY_EDITOR
        /// <summary>Identifies a test root that survives the Editor's Play Mode domain reload.</summary>
        public const string TestRootSessionKey = "Minesweeper.GuestProfile.TestRoot";
#endif

        public static GuestProfileSession Current { get; private set; }

        public GuestSnapshot Snapshot { get; private set; }
        /// <summary>Gets the live statistics, including in-memory changes during read-only recovery.</summary>
        public GuestSnapshot MatchStatisticsSnapshot => _uncommittedMatchStatistics ?? Snapshot;
        public GuestProfileStatus Status { get; private set; }
        public GuestFileStatus PrimaryStatus { get; private set; }
        public GuestFileStatus? BackupStatus { get; private set; }
        public bool HasInterruptedWrite { get; private set; }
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
            var primary = store.ReadPrimary();
            GuestProfileSession session = new GuestProfileSession(store)
            {
                PrimaryStatus = primary.Status,
                HasInterruptedWrite = store.HasStagingFile()
            };

            if (primary.Status == GuestFileStatus.Valid)
            {
                session.Snapshot = primary.Snapshot;
                session._committedContent = primary.Content;
                session.Status = session.HasInterruptedWrite ? GuestProfileStatus.InterruptedWrite : GuestProfileStatus.Loaded;
                session.ReconcileActiveMatch();
                return session;
            }

            var backup = store.ReadBackup();
            session.BackupStatus = backup.Status;
            if (backup.Status == GuestFileStatus.Valid)
            {
                session.Snapshot = backup.Snapshot;
                session.Status = GuestProfileStatus.RecoveredBackup;
                session.ReconcileActiveMatch();
                return session;
            }

            session.Snapshot = GuestSnapshotRules.CreateGuest();
            session.Status = GuestProfileStatus.Temporary;
            if (primary.Status == GuestFileStatus.Missing && backup.Status == GuestFileStatus.Missing
                && !session.HasInterruptedWrite)
            {
                session.Status = GuestProfileStatus.Created;
                session.TrySave(session.Snapshot);
            }

            return session;
        }

        private void ReconcileActiveMatch()
        {
            RecordedMatch match = Snapshot.ActiveMatch;
            if (match != null)
            {
                ResolveMatch(match.Id, MatchOutcome.Abandoned, match.Elapsed);
            }
        }

        /// <summary>Records the start and creates its checkpoint in the same snapshot.</summary>
        public void RecordMatchStart(Guid matchId, MatchDifficulty difficulty)
        {
            if (matchId == Guid.Empty)
            {
                throw new ArgumentException("A match must have an identity.", nameof(matchId));
            }

            ApplyMatchStatistics(snapshot =>
            {
                if (snapshot.ActiveMatch != null)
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

        /// <summary>Resolves only the matching pending checkpoint and clears it in the same commit.</summary>
        public void ResolveMatch(Guid matchId, MatchOutcome outcome, TimeSpan elapsed)
        {
            if (outcome < MatchOutcome.Win || outcome > MatchOutcome.Abandoned)
            {
                throw new ArgumentOutOfRangeException(nameof(outcome));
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
                    totals: totals.Resolve(outcome, activeTime, difficulty != MatchDifficulty.Custom));
            });
        }

        private void ApplyMatchStatistics(Func<GuestSnapshot, GuestSnapshot> update)
        {
            lock (_sync)
            {
                GuestSnapshot current = MatchStatisticsSnapshot;
                GuestSnapshot next = update(current);
                if (ReferenceEquals(current, next))
                {
                    return;
                }

                bool couldSave = CanSave;
                if (!TrySave(next))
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
                    || snapshot.CreatedUtc != Snapshot.CreatedUtc)
                {
                    return false;
                }

                if (!_store.TryCommit(snapshot, _committedContent, out string content))
                {
                    Status = GuestProfileStatus.WriteFailed;
                    return false;
                }

                _committedContent = content;
                Snapshot = snapshot;
                return true;
            }
        }
    }
}
