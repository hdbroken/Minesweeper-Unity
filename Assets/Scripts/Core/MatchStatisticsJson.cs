using System;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Minesweeper.Persistence
{
    /// <summary>Encodes the bounded match data alongside the original guest statistics fields.</summary>
    internal static class MatchStatisticsJson
    {
        private const string CheckpointVersion = "checkpointVersion";

        internal static JObject Write(GuestSnapshot snapshot)
        {
            return new JObject
            {
                [CheckpointVersion] = new JValue(snapshot.ActiveMatch == null ? (int?)null : 1),
                ["overall"] = WriteTotals(snapshot.Overall),
                ["easy"] = WriteTotals(snapshot.GetStatistics(MatchDifficulty.Easy)),
                ["medium"] = WriteTotals(snapshot.GetStatistics(MatchDifficulty.Medium)),
                ["hard"] = WriteTotals(snapshot.GetStatistics(MatchDifficulty.Hard)),
                ["custom"] = WriteTotals(snapshot.GetStatistics(MatchDifficulty.Custom))
            };
        }

        internal static string WriteCheckpoint(RecordedMatch match)
        {
            return new JObject
            {
                ["matchId"] = match.Id.ToString("D"),
                ["difficulty"] = (int)match.Difficulty,
                ["elapsedTicks"] = match.Elapsed.Ticks
            }.ToString(Formatting.None);
        }

        internal static GuestSnapshot Read(JObject statistics, GuestSnapshot legacy, JObject checkpoint)
        {
            JToken recording = statistics["matchRecording"];
            if (recording == null)
            {
                return IsValid(legacy) ? legacy : null;
            }

            if (!(recording is JObject breakdown))
            {
                return null;
            }

            RecordedMatch activeMatch = null;
            JToken versionToken = breakdown[CheckpointVersion];
            if (versionToken != null && versionToken.Type != JTokenType.Null)
            {
                if (!TryCount(breakdown, CheckpointVersion, out long version) || version != 1
                    || checkpoint?["matchId"]?.Type != JTokenType.String
                    || !Guid.TryParseExact((string)checkpoint["matchId"], "D", out Guid id) || id == Guid.Empty
                    || !TryCount(checkpoint, "difficulty", out long difficulty) || difficulty > (long)MatchDifficulty.Custom
                    || !TryCount(checkpoint, "elapsedTicks", out long elapsedTicks))
                {
                    return null;
                }

                activeMatch = new RecordedMatch(id, (MatchDifficulty)difficulty, TimeSpan.FromTicks(elapsedTicks));
            }

            if (!TryReadTotals(breakdown["overall"] as JObject, out MatchStatistics overall)
                || overall.Wins != legacy.Wins || overall.Losses != legacy.Losses)
            {
                return null;
            }

            string[] names = { "easy", "medium", "hard", "custom" };
            MatchStatistics[] byDifficulty = new MatchStatistics[names.Length];
            for (int index = 0; index < names.Length; index++)
            {
                if (!TryReadTotals(breakdown[names[index]] as JObject, out byDifficulty[index]))
                {
                    return null;
                }
            }

            GuestSnapshot snapshot = new GuestSnapshot(legacy.GuestId, legacy.CreatedUtc, overall, byDifficulty,
                activeMatch, legacy.ActiveMatchCheckpointJson);
            return IsValid(snapshot) ? snapshot : null;
        }

        /// <summary>Checks the same statistics invariants before committing and after reading a snapshot.</summary>
        internal static bool IsValid(GuestSnapshot snapshot)
        {
            RecordedMatch active = snapshot.ActiveMatch;
            MatchStatistics overall = snapshot.Overall;
            if (!AreTotalsValid(overall, active != null, tracksBestTime: false)
                || (active != null && (active.Id == Guid.Empty || !IsDifficultyDefined(active.Difficulty)
                    || active.Elapsed < TimeSpan.Zero
                    || active.Elapsed.Ticks > TimeSpan.MaxValue.Ticks - overall.ActivePlayTime.Ticks)))
            {
                return false;
            }

            long remainingWins = overall.Wins;
            long remainingLosses = overall.Losses;
            long remainingAbandonments = overall.Abandonments;
            long remainingTicks = overall.ActivePlayTime.Ticks;
            for (MatchDifficulty difficulty = MatchDifficulty.Easy; difficulty <= MatchDifficulty.Custom; difficulty++)
            {
                MatchStatistics totals = snapshot.GetStatistics(difficulty);
                if (!AreTotalsValid(totals, active?.Difficulty == difficulty, difficulty != MatchDifficulty.Custom)
                    || totals.Wins > remainingWins || totals.Losses > remainingLosses
                    || totals.Abandonments > remainingAbandonments || totals.ActivePlayTime.Ticks > remainingTicks)
                {
                    return false;
                }

                remainingWins -= totals.Wins;
                remainingLosses -= totals.Losses;
                remainingAbandonments -= totals.Abandonments;
                remainingTicks -= totals.ActivePlayTime.Ticks;
            }

            // Only wins and losses may be unattributed in a migrated legacy snapshot.
            return remainingAbandonments == 0 && remainingTicks == 0;
        }

        internal static bool IsDifficultyDefined(MatchDifficulty difficulty) =>
            difficulty >= MatchDifficulty.Easy && difficulty <= MatchDifficulty.Custom;

        private static bool AreTotalsValid(MatchStatistics totals, bool active, bool tracksBestTime)
        {
            long starts = totals.Starts;
            long wins = totals.Wins;
            long losses = totals.Losses;
            long abandonments = totals.Abandonments;
            if (starts < 0 || wins < 0 || wins > starts || losses < 0 || losses > starts - wins
                || abandonments < 0 || abandonments > starts - wins - losses
                || starts - wins - losses - abandonments != (active ? 1 : 0)
                || totals.ActivePlayTime < TimeSpan.Zero || totals.CurrentWinStreak < 0
                || totals.LongestWinStreak < totals.CurrentWinStreak || totals.LongestWinStreak > wins)
            {
                return false;
            }

            if (!tracksBestTime || wins == 0)
            {
                return !totals.BestTime.HasValue;
            }

            return totals.BestTime.HasValue && totals.BestTime.Value >= TimeSpan.Zero
                && totals.BestTime.Value <= totals.ActivePlayTime;
        }

        private static JObject WriteTotals(MatchStatistics totals)
        {
            return new JObject
            {
                ["starts"] = totals.Starts,
                ["wins"] = totals.Wins,
                ["losses"] = totals.Losses,
                ["abandonments"] = totals.Abandonments,
                ["activePlayTicks"] = totals.ActivePlayTime.Ticks,
                ["currentWinStreak"] = totals.CurrentWinStreak,
                ["longestWinStreak"] = totals.LongestWinStreak,
                ["bestTimeTicks"] = new JValue(totals.BestTime?.Ticks)
            };
        }

        private static bool TryReadTotals(JObject document, out MatchStatistics totals)
        {
            totals = default;
            if (!TryCount(document, "starts", out long starts)
                || !TryCount(document, "wins", out long wins)
                || !TryCount(document, "losses", out long losses)
                || !TryCount(document, "abandonments", out long abandonments)
                || !TryCount(document, "activePlayTicks", out long ticks)
                || !TryCount(document, "currentWinStreak", out long current)
                || !TryCount(document, "longestWinStreak", out long longest))
            {
                return false;
            }

            TimeSpan? bestTime = null;
            if (document["bestTimeTicks"]?.Type != JTokenType.Null)
            {
                if (!TryCount(document, "bestTimeTicks", out long bestTicks))
                {
                    return false;
                }

                bestTime = TimeSpan.FromTicks(bestTicks);
            }

            totals = new MatchStatistics(starts, wins, losses, abandonments, TimeSpan.FromTicks(ticks), current,
                longest, bestTime);
            return true;
        }

        private static bool TryCount(JObject document, string key, out long value)
        {
            value = 0;
            JToken token = document?[key];
            return token?.Type == JTokenType.Integer
                && long.TryParse(token.ToString(Formatting.None), NumberStyles.None, CultureInfo.InvariantCulture,
                    out value);
        }
    }
}
