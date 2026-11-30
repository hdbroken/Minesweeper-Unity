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
                return legacy;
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

            if (!TryReadTotals(breakdown["overall"] as JObject, activeMatch != null, false, out MatchStatistics overall)
                || overall.Wins != legacy.Wins || overall.Losses != legacy.Losses)
            {
                return null;
            }

            string[] names = { "easy", "medium", "hard", "custom" };
            MatchStatistics[] byDifficulty = new MatchStatistics[names.Length];
            long remainingWins = overall.Wins;
            long remainingLosses = overall.Losses;
            long remainingAbandonments = overall.Abandonments;
            long remainingTicks = overall.ActivePlayTime.Ticks;
            for (int index = 0; index < names.Length; index++)
            {
                bool hasActiveMatch = activeMatch != null && (int)activeMatch.Difficulty == index;
                if (!TryReadTotals(breakdown[names[index]] as JObject, hasActiveMatch, index != (int)MatchDifficulty.Custom,
                    out MatchStatistics totals)
                    || totals.Wins > remainingWins || totals.Losses > remainingLosses
                    || totals.Abandonments > remainingAbandonments || totals.ActivePlayTime.Ticks > remainingTicks)
                {
                    return null;
                }

                byDifficulty[index] = totals;
                remainingWins -= totals.Wins;
                remainingLosses -= totals.Losses;
                remainingAbandonments -= totals.Abandonments;
                remainingTicks -= totals.ActivePlayTime.Ticks;
            }

            return new GuestSnapshot(legacy.GuestId, legacy.CreatedUtc, overall, byDifficulty, activeMatch,
                legacy.ActiveMatchCheckpointJson);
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

        private static bool TryReadTotals(JObject document, bool active, bool tracksBestTime, out MatchStatistics totals)
        {
            totals = default;
            if (!TryCount(document, "starts", out long starts)
                || !TryCount(document, "wins", out long wins) || wins > starts
                || !TryCount(document, "losses", out long losses) || losses > starts - wins
                || !TryCount(document, "abandonments", out long abandonments) || abandonments > starts - wins - losses
                || starts - wins - losses - abandonments != (active ? 1 : 0)
                || !TryCount(document, "activePlayTicks", out long ticks)
                || !TryCount(document, "currentWinStreak", out long current)
                || !TryCount(document, "longestWinStreak", out long longest) || current > longest || longest > wins)
            {
                return false;
            }

            TimeSpan? bestTime = null;
            if (document["bestTimeTicks"]?.Type != JTokenType.Null)
            {
                if (!tracksBestTime || wins == 0
                    || !TryCount(document, "bestTimeTicks", out long bestTicks) || bestTicks > ticks)
                {
                    return false;
                }

                bestTime = TimeSpan.FromTicks(bestTicks);
            }
            else if (tracksBestTime && wins > 0)
            {
                return false;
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
