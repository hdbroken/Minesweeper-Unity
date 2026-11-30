using System;

namespace Minesweeper.Persistence
{
    /// <summary>Contains the guest identity and all locally committed match data.</summary>
    public sealed class GuestSnapshot
    {
        public const int SchemaVersion = 1;

        public Guid GuestId { get; }
        public DateTime CreatedUtc { get; }
        public long CompletedMatches { get; }
        public long Wins { get; }
        public long Losses { get; }
        public string ActiveMatchCheckpointJson { get; }

        internal GuestSnapshot(Guid guestId, DateTime createdUtc, long completedMatches, long wins, long losses,
            string activeMatchCheckpointJson)
        {
            GuestId = guestId;
            CreatedUtc = createdUtc;
            CompletedMatches = completedMatches;
            Wins = wins;
            Losses = losses;
            ActiveMatchCheckpointJson = activeMatchCheckpointJson;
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
            return new GuestSnapshot(snapshot.GuestId, snapshot.CreatedUtc, checked(snapshot.CompletedMatches + 1),
                snapshot.Wins + (won ? 1 : 0), snapshot.Losses + (won ? 0 : 1), null);
        }

        /// <summary>Replaces the pending match with its JSON object, or clears it with null.</summary>
        public static GuestSnapshot WithCheckpoint(GuestSnapshot snapshot, string checkpointJson)
        {
            return new GuestSnapshot(snapshot.GuestId, snapshot.CreatedUtc, snapshot.CompletedMatches,
                snapshot.Wins, snapshot.Losses, checkpointJson);
        }

        internal static bool HasValidStatistics(long completedMatches, long wins, long losses)
        {
            return completedMatches >= 0 && wins >= 0 && losses >= 0
                && wins <= completedMatches && losses == completedMatches - wins;
        }
    }
}
