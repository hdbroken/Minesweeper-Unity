using System;
using System.Globalization;
using System.IO;
using System.Security;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Minesweeper.Persistence
{
    public enum GuestFileStatus
    {
        Missing,
        Valid,
        Invalid,
        IncompatibleVersion,
        Unavailable
    }

    /// <summary>Reads committed snapshots and publishes a validated stage with an atomic replacement.</summary>
    internal sealed class GuestSnapshotStore
    {
        private const int MaximumSnapshotBytes = 1024 * 1024;
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        private readonly string _primaryPath;
        private readonly string _backupPath;
        private readonly string _stagingPath;

        public GuestSnapshotStore(string directory)
        {
            _primaryPath = Path.Combine(directory, "guest.json");
            _backupPath = _primaryPath + ".bak";
            _stagingPath = _primaryPath + ".pending";
        }

        public (GuestFileStatus Status, GuestSnapshot Snapshot, string Content) ReadPrimary() => Read(_primaryPath);

        public (GuestFileStatus Status, GuestSnapshot Snapshot, string Content) ReadBackup() => Read(_backupPath);

        public bool HasStagingFile()
        {
            try
            {
                File.GetAttributes(_stagingPath);
                return true;
            }
            catch (FileNotFoundException)
            {
                return false;
            }
            catch (DirectoryNotFoundException)
            {
                return false;
            }
            catch (Exception exception) when (IsFileAccessFailure(exception))
            {
                // An inaccessible stage must also prevent writes.
                return true;
            }
        }

        public bool TryCommit(GuestSnapshot snapshot, string expectedPrimary, out string committedContent)
        {
            committedContent = null;
            try
            {
                JObject document = new JObject
                {
                    ["schemaVersion"] = GuestSnapshot.SchemaVersion,
                    ["guestId"] = snapshot.GuestId.ToString("D"),
                    ["createdUtc"] = snapshot.CreatedUtc.ToString("O", CultureInfo.InvariantCulture),
                    ["statistics"] = new JObject
                    {
                        ["completedMatches"] = snapshot.CompletedMatches,
                        ["wins"] = snapshot.Wins,
                        ["losses"] = snapshot.Losses,
                        ["matchRecording"] = MatchStatisticsJson.Write(snapshot)
                    },
                    ["activeMatchCheckpoint"] = snapshot.ActiveMatchCheckpointJson == null
                        ? (JToken)JValue.CreateNull()
                        : ParseObject(snapshot.ActiveMatchCheckpointJson)
                };

                byte[] data = Utf8.GetBytes(document.ToString(Formatting.None));
                if (data.Length > MaximumSnapshotBytes)
                {
                    return false;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(_primaryPath));
                using (FileStream stream = new FileStream(_stagingPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(data, 0, data.Length);
                    stream.Flush(flushToDisk: true);
                }

                var staged = Read(_stagingPath);
                if (staged.Status != GuestFileStatus.Valid)
                {
                    return false;
                }

                // The stage also excludes another cooperating writer while we check the previous commit.
                var primary = ReadPrimary();
                if (expectedPrimary == null)
                {
                    if (primary.Status != GuestFileStatus.Missing || ReadBackup().Status != GuestFileStatus.Missing)
                    {
                        return false;
                    }

                    File.Move(_stagingPath, _primaryPath);
                }
                else
                {
                    if (primary.Status != GuestFileStatus.Valid || primary.Content != expectedPrimary)
                    {
                        return false;
                    }

                    File.Replace(_stagingPath, _primaryPath, _backupPath);
                }

                committedContent = staged.Content;
                return true;
            }
            catch (Exception exception) when (IsFileAccessFailure(exception)
                || exception is JsonException || exception is EncoderFallbackException)
            {
                return false;
            }
        }

        private static (GuestFileStatus Status, GuestSnapshot Snapshot, string Content) Read(string path)
        {
            try
            {
                string content;
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    long length = stream.Length;
                    if (length > MaximumSnapshotBytes)
                    {
                        return (GuestFileStatus.Invalid, null, null);
                    }

                    using (BinaryReader binaryReader = new BinaryReader(stream))
                    {
                        content = Utf8.GetString(binaryReader.ReadBytes((int)length));
                    }
                }
                JObject document = ParseObject(content);
                if (!TryReadCount(document["schemaVersion"], out long version) || version < 1)
                {
                    return (GuestFileStatus.Invalid, null, null);
                }

                if (version != GuestSnapshot.SchemaVersion)
                {
                    return (GuestFileStatus.IncompatibleVersion, null, null);
                }

                GuestSnapshot snapshot = ReadSnapshot(document);
                return snapshot == null
                    ? (GuestFileStatus.Invalid, null, null)
                    : (GuestFileStatus.Valid, snapshot, content);
            }
            catch (FileNotFoundException)
            {
                return (GuestFileStatus.Missing, null, null);
            }
            catch (DirectoryNotFoundException)
            {
                return (GuestFileStatus.Missing, null, null);
            }
            catch (Exception exception) when (exception is JsonException || exception is DecoderFallbackException)
            {
                return (GuestFileStatus.Invalid, null, null);
            }
            catch (Exception exception) when (IsFileAccessFailure(exception))
            {
                return (GuestFileStatus.Unavailable, null, null);
            }
        }

        private static JObject ParseObject(string content)
        {
            using (JsonTextReader reader = new JsonTextReader(new StringReader(content))
            {
                DateParseHandling = DateParseHandling.None,
                MaxDepth = 32
            })
            {
                JObject document = JObject.Load(reader, new JsonLoadSettings
                {
                    DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
                });

                if (reader.Read())
                {
                    throw new JsonReaderException("Unexpected content after the JSON object.");
                }

                return document;
            }
        }

        private static GuestSnapshot ReadSnapshot(JObject document)
        {
            if (document["guestId"]?.Type != JTokenType.String
                || !Guid.TryParseExact((string)document["guestId"], "D", out Guid guestId) || guestId == Guid.Empty
                || document["createdUtc"]?.Type != JTokenType.String
                || !DateTime.TryParseExact((string)document["createdUtc"], "O", CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind, out DateTime createdUtc)
                || createdUtc.Kind != DateTimeKind.Utc || createdUtc == default
                || !(document["statistics"] is JObject statistics)
                || !TryReadCount(statistics["completedMatches"], out long completedMatches)
                || !TryReadCount(statistics["wins"], out long wins)
                || !TryReadCount(statistics["losses"], out long losses)
                || !GuestSnapshotRules.HasValidStatistics(completedMatches, wins, losses))
            {
                return null;
            }

            JToken checkpoint = document["activeMatchCheckpoint"];
            if (checkpoint?.Type != JTokenType.Null && !(checkpoint is JObject))
            {
                return null;
            }

            GuestSnapshot legacy = new GuestSnapshot(guestId, createdUtc, completedMatches, wins, losses,
                (checkpoint as JObject)?.ToString(Formatting.None));
            return MatchStatisticsJson.Read(statistics, legacy, checkpoint as JObject);
        }

        private static bool TryReadCount(JToken token, out long value)
        {
            value = 0;
            return token?.Type == JTokenType.Integer
                && long.TryParse(token.ToString(Formatting.None), NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture, out value);
        }

        private static bool IsFileAccessFailure(Exception exception)
        {
            return exception is IOException || exception is UnauthorizedAccessException || exception is SecurityException;
        }
    }
}
