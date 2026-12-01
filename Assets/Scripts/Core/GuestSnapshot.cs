using System;
using System.Collections.Generic;

namespace Minesweeper.Persistence
{
    /// <summary>Contains the guest identity and all locally committed match data.</summary>
    public sealed class GuestSnapshot
    {
        public const int SchemaVersion = 3;
        internal const int SchemaWithoutHistory = 2;
        internal MatchHistoryJournal.Prefix HistoryPrefix { get; }
        internal MatchHistoryEntry[] UnpublishedHistory { get; }

        public long ConfirmedHistoryCount => HistoryPrefix?.Count ?? 0;

        /// <summary>Enumerates the history confirmed together with this snapshot.</summary>
        public IEnumerable<MatchHistoryEntry> ReadConfirmedHistory()
        {
            for (long ordinal = 1; ordinal <= ConfirmedHistoryCount; ordinal++)
            {
                yield return HistoryPrefix.Rows.Get(ordinal).Entry;
            }
        }
        internal const int ResolvedMatchCapacity = 128;
        private readonly MatchStatistics[] _byDifficulty;
        private readonly Guid[] _resolvedMatches;

        public Guid GuestId { get; }
        public DateTime CreatedUtc { get; }
        public long CompletedMatches => Wins + Losses;
        public long Wins => Overall.Wins;
        public long Losses => Overall.Losses;
        public MatchStatistics Overall { get; }
        public string ActiveMatchCheckpointJson { get; }
        public SavedMatchState PendingMatch { get; }
        internal string RetainedLegacyCheckpointJson { get; }
        internal RecordedMatch ActiveMatch { get; }
        internal object Origin { get; }
        internal int ResolvedMatchCount => _resolvedMatches.Length;

        internal GuestSnapshot(Guid guestId, DateTime createdUtc, long completedMatches, long wins, long losses,
            string activeMatchCheckpointJson, SavedMatchState pendingMatch = null, string retainedLegacyCheckpointJson = null)
            : this(guestId, createdUtc,
                new MatchStatistics(completedMatches, wins, losses, 0, TimeSpan.Zero, 0, 0, null),
                new MatchStatistics[4], null, activeMatchCheckpointJson, pendingMatch: pendingMatch,
                retainedLegacyCheckpointJson: retainedLegacyCheckpointJson)
        {
        }

        internal GuestSnapshot(Guid guestId, DateTime createdUtc, MatchStatistics overall,
            MatchStatistics[] byDifficulty, RecordedMatch activeMatch, string activeMatchCheckpointJson,
            object origin = null, Guid[] resolvedMatches = null, SavedMatchState pendingMatch = null,
            string retainedLegacyCheckpointJson = null, MatchHistoryJournal.Prefix historyPrefix = null,
            MatchHistoryEntry[] unpublishedHistory = null)
        {
            HistoryPrefix = historyPrefix;
            UnpublishedHistory = unpublishedHistory ?? Array.Empty<MatchHistoryEntry>();
            GuestId = guestId;
            CreatedUtc = createdUtc;
            Overall = overall;
            _byDifficulty = byDifficulty;
            ActiveMatch = activeMatch;
            PendingMatch = pendingMatch;
            RetainedLegacyCheckpointJson = retainedLegacyCheckpointJson;
            Origin = origin ?? new object();
            _resolvedMatches = resolvedMatches ?? Array.Empty<Guid>();
            ActiveMatchCheckpointJson = activeMatchCheckpointJson;
        }

        /// <summary>Gets the recorded totals for the requested difficulty.</summary>
        public MatchStatistics GetStatistics(MatchDifficulty difficulty)
        {
            if (difficulty < MatchDifficulty.Easy || difficulty > MatchDifficulty.Custom)
            {
                throw new ArgumentOutOfRangeException(nameof(difficulty));
            }

            return _byDifficulty[(int)difficulty];
        }

        internal bool WasResolved(Guid matchId) => Array.IndexOf(_resolvedMatches, matchId) >= 0
            || (HistoryPrefix?.Rows.Contains(matchId, ConfirmedHistoryCount) ?? false)
            || Array.Exists(UnpublishedHistory, entry => entry.MatchId == matchId);

        internal GuestSnapshot WithConfirmedHistory(MatchHistoryJournal.Prefix prefix) =>
            ReferenceEquals(prefix, HistoryPrefix) && UnpublishedHistory.Length == 0
                ? this
                : new GuestSnapshot(GuestId, CreatedUtc, Overall, _byDifficulty, ActiveMatch, ActiveMatchCheckpointJson,
                    Origin, _resolvedMatches, PendingMatch, RetainedLegacyCheckpointJson, prefix);

        internal Guid GetResolvedMatchId(int index) => _resolvedMatches[index];

        internal GuestSnapshot Update(MatchStatistics overall, RecordedMatch activeMatch,
            string checkpointJson = null, MatchDifficulty? difficulty = null, MatchStatistics totals = default,
            Guid? resolvedMatchId = null, SavedMatchState pendingMatch = null, bool retainOpaqueCheckpoint = false,
            MatchHistoryEntry historyEntry = null)
        {
            MatchStatistics[] byDifficulty = _byDifficulty;
            if (difficulty.HasValue)
            {
                byDifficulty = (MatchStatistics[])_byDifficulty.Clone();
                byDifficulty[(int)difficulty.Value] = totals;
            }

            Guid[] resolvedMatches = resolvedMatchId.HasValue ? AppendResolvedMatch(resolvedMatchId.Value) : _resolvedMatches;
            string retainedCheckpoint = retainOpaqueCheckpoint
                ? ActiveMatchCheckpointJson ?? RetainedLegacyCheckpointJson
                : RetainedLegacyCheckpointJson;
            MatchHistoryEntry[] unpublished = UnpublishedHistory;
            if (historyEntry != null)
            {
                unpublished = new MatchHistoryEntry[UnpublishedHistory.Length + 1];
                Array.Copy(UnpublishedHistory, unpublished, UnpublishedHistory.Length);
                unpublished[unpublished.Length - 1] = historyEntry;
            }

            return new GuestSnapshot(GuestId, CreatedUtc, overall, byDifficulty, activeMatch, checkpointJson,
                Origin, resolvedMatches, pendingMatch, retainedCheckpoint, HistoryPrefix, unpublished);
        }

        /// <summary>Keeps the most recent resolved identities in resolution order.</summary>
        private Guid[] AppendResolvedMatch(Guid matchId)
        {
            int retained = Math.Min(_resolvedMatches.Length, ResolvedMatchCapacity - 1);
            Guid[] history = new Guid[retained + 1];
            Array.Copy(_resolvedMatches, _resolvedMatches.Length - retained, history, 0, retained);
            history[retained] = matchId;
            return history;
        }
    }

    /// <summary>Applies local guest updates without accessing storage.</summary>
    public static class GuestSnapshotRules
    {
        public static GuestSnapshot CreateGuest()
        {
            return new GuestSnapshot(Guid.NewGuid(), DateTime.UtcNow, 0, 0, 0, null);
        }

        public static GuestSnapshot RecordCompletedMatch(GuestSnapshot snapshot, bool won)
        {
            if (snapshot.ActiveMatch != null || snapshot.PendingMatch != null)
            {
                throw new InvalidOperationException("A recorded match must be resolved by its identity.");
            }

            return snapshot.Update(snapshot.Overall.Start().Resolve(won ? MatchOutcome.Win : MatchOutcome.Loss,
                TimeSpan.Zero, tracksBestTime: false), null);
        }

        /// <summary>Replaces the pending match with its JSON object, or clears it with null.</summary>
        public static GuestSnapshot WithCheckpoint(GuestSnapshot snapshot, string checkpointJson)
        {
            if (snapshot.ActiveMatch != null || snapshot.PendingMatch != null)
            {
                throw new InvalidOperationException("A recorded match must be checkpointed by its identity.");
            }

            return snapshot.Update(snapshot.Overall, null, checkpointJson);
        }

        internal static bool HasValidStatistics(long completedMatches, long wins, long losses)
        {
            return completedMatches >= 0 && wins >= 0 && losses >= 0
                && wins <= completedMatches && losses == completedMatches - wins;
        }
    }
}
