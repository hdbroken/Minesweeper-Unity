using System;

namespace Minesweeper.Persistence
{
    public enum MatchOutcome
    {
        Win,
        Loss,
        Abandoned
    }

    /// <summary>Read-only totals for all matches or one difficulty.</summary>
    public readonly struct MatchStatistics
    {
        public long Starts { get; }
        public long Wins { get; }
        public long Losses { get; }
        public long Abandonments { get; }
        public TimeSpan ActivePlayTime { get; }
        public long CurrentWinStreak { get; }
        public long LongestWinStreak { get; }
        public TimeSpan? BestTime { get; }
        public double? WinRate => Wins == 0 && Losses == 0 ? (double?)null : (double)Wins / (Wins + Losses);

        internal MatchStatistics(long starts, long wins, long losses, long abandonments, TimeSpan activePlayTime,
            long currentWinStreak, long longestWinStreak, TimeSpan? bestTime)
        {
            Starts = starts;
            Wins = wins;
            Losses = losses;
            Abandonments = abandonments;
            ActivePlayTime = activePlayTime;
            CurrentWinStreak = currentWinStreak;
            LongestWinStreak = longestWinStreak;
            BestTime = bestTime;
        }

        internal MatchStatistics Start()
        {
            return new MatchStatistics(checked(Starts + 1), Wins, Losses, Abandonments, ActivePlayTime,
                CurrentWinStreak, LongestWinStreak, BestTime);
        }

        internal MatchStatistics Resolve(MatchOutcome outcome, TimeSpan elapsed, bool tracksBestTime)
        {
            bool won = outcome == MatchOutcome.Win;
            long streak = won ? checked(CurrentWinStreak + 1) : 0;
            TimeSpan? best = BestTime;
            if (tracksBestTime && won && (!best.HasValue || elapsed < best.Value))
            {
                best = elapsed;
            }

            return new MatchStatistics(Starts, checked(Wins + (won ? 1 : 0)),
                checked(Losses + (outcome == MatchOutcome.Loss ? 1 : 0)),
                checked(Abandonments + (outcome == MatchOutcome.Abandoned ? 1 : 0)), ActivePlayTime + elapsed,
                streak, Math.Max(streak, LongestWinStreak), best);
        }
    }

    /// <summary>Identifies the only outstanding recorded match and its foreground checkpoint.</summary>
    internal sealed class RecordedMatch
    {
        public Guid Id { get; }
        public MatchDifficulty Difficulty { get; }
        public TimeSpan Elapsed { get; }

        public RecordedMatch(Guid id, MatchDifficulty difficulty, TimeSpan elapsed)
        {
            Id = id;
            Difficulty = difficulty;
            Elapsed = elapsed;
        }
    }
}
