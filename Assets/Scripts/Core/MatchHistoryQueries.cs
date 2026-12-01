using System;
using System.Collections.Generic;
using System.Linq;

namespace Minesweeper.Persistence
{
    /// <summary>One history result and its confirmation state in the source snapshot.</summary>
    public readonly struct MatchHistoryResult
    {
        public MatchHistoryEntry Entry { get; }
        public bool IsConfirmed { get; }

        internal MatchHistoryResult(MatchHistoryEntry entry, bool isConfirmed)
        {
            Entry = entry;
            IsConfirmed = isConfirmed;
        }
    }

    /// <summary>Projects history and personal records without modifying profile data.</summary>
    public static class MatchHistoryQueries
    {
        /// <summary>Returns the newest results first, with optional difficulty and outcome filters.</summary>
        public static IReadOnlyList<MatchHistoryResult> GetHistory(GuestSnapshot snapshot,
            MatchDifficulty? difficulty = null, MatchOutcome? outcome = null)
        {
            return Array.AsReadOnly(GetResults(snapshot)
                .Where(result => (!difficulty.HasValue || result.Entry.Configuration.Difficulty == difficulty)
                    && (!outcome.HasValue || result.Entry.Outcome == outcome))
                .OrderByDescending(result => result.Entry.CompletedUtc)
                .ThenBy(result => result.Entry.MatchId)
                .ToArray());
        }

        /// <summary>Lists exact configurations represented in history, in row, column, then mine order.</summary>
        public static IReadOnlyList<(int Rows, int Columns, int MineCount)> GetConfigurations(GuestSnapshot snapshot)
        {
            return Array.AsReadOnly(GetResults(snapshot)
                .Select(result => GetConfiguration(result.Entry))
                .Distinct()
                .OrderBy(configuration => configuration.Rows)
                .ThenBy(configuration => configuration.Columns)
                .ThenBy(configuration => configuration.MineCount)
                .ToArray());
        }

        /// <summary>Ranks victories on the exact ordered grid and mine count by active time, UTC, and match ID.</summary>
        public static IReadOnlyList<MatchHistoryResult> GetPersonalRecords(GuestSnapshot snapshot,
            (int Rows, int Columns, int MineCount) configuration)
        {
            return Array.AsReadOnly(GetResults(snapshot)
                .Where(result => result.Entry.Outcome == MatchOutcome.Win && GetConfiguration(result.Entry) == configuration)
                .OrderBy(result => result.Entry.Elapsed.Ticks)
                .ThenBy(result => result.Entry.CompletedUtc)
                .ThenBy(result => result.Entry.MatchId)
                .ToArray());
        }

        private static (int Rows, int Columns, int MineCount) GetConfiguration(MatchHistoryEntry entry)
        {
            MatchConfiguration configuration = entry.Configuration;
            return (configuration.Rows, configuration.Columns, configuration.MineCount);
        }

        private static IEnumerable<MatchHistoryResult> GetResults(GuestSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            foreach (MatchHistoryEntry entry in snapshot.ReadConfirmedHistory())
            {
                yield return new MatchHistoryResult(entry, isConfirmed: true);
            }

            foreach (MatchHistoryEntry entry in snapshot.UnpublishedHistory)
            {
                yield return new MatchHistoryResult(entry, isConfirmed: false);
            }
        }
    }
}
