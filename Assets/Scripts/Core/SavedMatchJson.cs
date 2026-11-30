using System;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Minesweeper.Persistence
{
    /// <summary>Encodes a pending board and bounds its collections before constructing domain state.</summary>
    internal static class SavedMatchJson
    {
        public static JToken Write(SavedMatchState match)
        {
            if (match == null)
            {
                return JValue.CreateNull();
            }

            MatchConfiguration config = match.Configuration;
            return new JObject
            {
                ["schemaVersion"] = match.SchemaVersion,
                ["matchId"] = match.MatchId.ToString("D"),
                ["difficulty"] = (int)config.Difficulty,
                ["theme"] = (int)config.Theme,
                ["rows"] = config.Rows,
                ["columns"] = config.Columns,
                ["mines"] = config.MineCount,
                ["seed"] = match.Seed,
                ["generationVersion"] = match.GenerationVersion,
                ["opening"] = match.Opening is (int column, int row) ? new JArray(column, row) : (JToken)JValue.CreateNull(),
                ["elapsedTicks"] = match.Elapsed.Ticks,
                ["mode"] = (int)match.InteractionMode,
                ["statisticsStarted"] = match.StatisticsStarted,
                ["revealed"] = new JArray(match.RevealedIndices),
                ["flags"] = new JArray(match.FlagIndices),
                ["questions"] = new JArray(match.QuestionIndices)
            };
        }

        public static GuestFileStatus Read(JToken token, out SavedMatchState match)
        {
            match = null;
            if (token == null || token.Type == JTokenType.Null)
            {
                return GuestFileStatus.Valid;
            }

            if (!(token is JObject document))
            {
                return GuestFileStatus.Invalid;
            }

            try
            {
                int schema = checked((int)ReadInteger(document["schemaVersion"]));
                if (schema < 1)
                {
                    return GuestFileStatus.Invalid;
                }

                if (schema != SavedMatchState.CurrentSchemaVersion)
                {
                    return GuestFileStatus.IncompatibleVersion;
                }

                int generation = checked((int)ReadInteger(document["generationVersion"]));
                if (generation < 1)
                {
                    return GuestFileStatus.Invalid;
                }

                if (generation != Board.GenerationVersion)
                {
                    return GuestFileStatus.IncompatibleVersion;
                }

                if (document["matchId"]?.Type != JTokenType.String
                    || !Guid.TryParseExact((string)document["matchId"], "D", out Guid id)
                    || document["statisticsStarted"]?.Type != JTokenType.Boolean)
                {
                    return GuestFileStatus.Invalid;
                }

                MatchConfiguration config = new MatchConfiguration(
                    (MatchDifficulty)checked((int)ReadInteger(document["difficulty"])),
                    (MatchTheme)checked((int)ReadInteger(document["theme"])),
                    checked((int)ReadInteger(document["rows"])),
                    checked((int)ReadInteger(document["columns"])),
                    checked((int)ReadInteger(document["mines"])));
                (int Column, int Row)? opening = null;
                if (document["opening"]?.Type != JTokenType.Null)
                {
                    int[] coordinates = ReadIndices(document["opening"], 2);
                    if (coordinates.Length != 2)
                    {
                        return GuestFileStatus.Invalid;
                    }

                    opening = (coordinates[0], coordinates[1]);
                }

                int capacity = config.Rows * config.Columns;
                int[] revealed = ReadIndices(document["revealed"], capacity);
                int[] flags = ReadIndices(document["flags"], capacity - revealed.Length);
                int[] questions = ReadIndices(document["questions"], capacity - revealed.Length - flags.Length);
                match = new SavedMatchState(schema, id, config, checked((uint)ReadInteger(document["seed"])),
                    generation, opening, ReadInteger(document["elapsedTicks"]),
                    (CellInteractionMode)checked((int)ReadInteger(document["mode"])),
                    (bool)document["statisticsStarted"], revealed, flags, questions);
                return GuestFileStatus.Valid;
            }
            catch (Exception exception) when (exception is ArgumentException
                || exception is OverflowException || exception is FormatException)
            {
                return GuestFileStatus.Invalid;
            }
        }

        private static long ReadInteger(JToken token)
        {
            if (token?.Type != JTokenType.Integer
                || !long.TryParse(token.ToString(Formatting.None), NumberStyles.None,
                    CultureInfo.InvariantCulture, out long result))
            {
                throw new FormatException("Expected a non-negative integer.");
            }

            return result;
        }

        private static int[] ReadIndices(JToken token, int capacity)
        {
            if (!(token is JArray array) || array.Count > capacity)
            {
                throw new FormatException("Invalid saved match array length.");
            }

            int[] indices = new int[array.Count];
            for (int index = 0; index < array.Count; index++)
            {
                indices[index] = checked((int)ReadInteger(array[index]));
            }

            return indices;
        }
    }
}
