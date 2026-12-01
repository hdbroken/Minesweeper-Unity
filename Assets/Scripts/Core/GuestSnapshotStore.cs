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
        private readonly MatchHistoryJournal _history;
        private readonly string _backupPath;
        private readonly string _stagingPath;

        public GuestSnapshotStore(string directory)
        {
            _primaryPath = Path.Combine(Path.GetFullPath(directory), "guest.json");
            _history = new MatchHistoryJournal(Path.GetDirectoryName(_primaryPath));
            _backupPath = _primaryPath + ".bak";
            _stagingPath = _primaryPath + ".pending";
        }

        internal sealed class State
        {
            public (GuestFileStatus Status, GuestSnapshot Snapshot, string Content) Primary { get; }
            public (GuestFileStatus Status, GuestSnapshot Snapshot, string Content) Backup { get; }
            public (GuestFileStatus Status, GuestSnapshot Snapshot, string Content) Pending { get; }

            public State(GuestSnapshotStore store)
            {
                Primary = store.Read(store._primaryPath);
                Backup = store.Read(store._backupPath);
                Pending = store.Read(store._stagingPath);
            }

            public bool IsUnavailable => Primary.Status == GuestFileStatus.Unavailable
                || Backup.Status == GuestFileStatus.Unavailable || Pending.Status == GuestFileStatus.Unavailable;

            public bool MustPreserveBackup => Backup.Status != GuestFileStatus.Missing
                && (Primary.Status != GuestFileStatus.Valid || Backup.Status != GuestFileStatus.Valid
                    || !CanBePredecessor(Backup.Snapshot, Primary.Snapshot));

            public GuestProfileStatus Status
            {
                get
                {
                    if (IsUnavailable)
                    {
                        return GuestProfileStatus.StorageUnavailable;
                    }

                    if (Primary.Status != GuestFileStatus.Valid)
                    {
                        return Backup.Status == GuestFileStatus.Valid
                            ? GuestProfileStatus.RecoveredBackup : GuestProfileStatus.Temporary;
                    }

                    if (Pending.Status != GuestFileStatus.Missing)
                    {
                        return GuestProfileStatus.InterruptedWrite;
                    }

                    return MustPreserveBackup ? GuestProfileStatus.PreservedHistory : GuestProfileStatus.Loaded;
                }
            }
        }

        public State ReadState() => new State(this);

        private static bool CanBePredecessor(GuestSnapshot backup, GuestSnapshot primary)
        {
            if (backup.GuestId != primary.GuestId || backup.CreatedUtc != primary.CreatedUtc
                || !Precedes(backup.Overall, primary.Overall)
                || (backup.HistoryPrefix != null && (primary.HistoryPrefix == null
                    || backup.HistoryPrefix.Id != primary.HistoryPrefix.Id
                    || backup.ConfirmedHistoryCount > primary.ConfirmedHistoryCount
                    || primary.HistoryPrefix.Rows.Get(backup.ConfirmedHistoryCount).Digest != backup.HistoryPrefix.Digest))
                || (backup.RetainedLegacyCheckpointJson != null
                    && backup.RetainedLegacyCheckpointJson != primary.RetainedLegacyCheckpointJson)
                || (backup.PendingMatch != null && primary.PendingMatch?.MatchId == backup.PendingMatch.MatchId
                    && !SavedMatchState.CanAdvance(backup.PendingMatch, primary.PendingMatch)))
            {
                return false;
            }

            for (MatchDifficulty difficulty = MatchDifficulty.Easy; difficulty <= MatchDifficulty.Custom; difficulty++)
            {
                if (!Precedes(backup.GetStatistics(difficulty), primary.GetStatistics(difficulty)))
                {
                    return false;
                }
            }

            if (backup.ActiveMatch != null && primary.ActiveMatch != null
                && backup.Overall.Starts == primary.Overall.Starts)
            {
                return backup.ActiveMatch.Id == primary.ActiveMatch.Id
                    && backup.ActiveMatch.Elapsed <= primary.ActiveMatch.Elapsed;
            }

            return true;
        }

        private static bool Precedes(MatchStatistics previous, MatchStatistics current)
        {
            return previous.Starts <= current.Starts && previous.Wins <= current.Wins
                && previous.Losses <= current.Losses && previous.Abandonments <= current.Abandonments
                && previous.ActivePlayTime <= current.ActivePlayTime && previous.LongestWinStreak <= current.LongestWinStreak
                && (!previous.BestTime.HasValue || (current.BestTime.HasValue && current.BestTime <= previous.BestTime));
        }

        /// <summary>Compares the committed base under an exclusive writer handle before creating a stage.</summary>
        public GuestProfileStatus Commit(GuestSnapshot candidate, byte[] data, string expectedPrimary,
            out State state, out string committedContent, out GuestSnapshot committedSnapshot)
        {
            state = null;
            committedContent = null;
            committedSnapshot = null;
            try
            {
                using FileStream writer = AcquireWriter();
                state = ReadState();
                if (state.IsUnavailable)
                {
                    return GuestProfileStatus.StorageUnavailable;
                }

                if ((expectedPrimary == null && state.Primary.Status != GuestFileStatus.Missing)
                    || (expectedPrimary != null && (state.Primary.Status != GuestFileStatus.Valid
                        || state.Primary.Content != expectedPrimary)))
                {
                    return GuestProfileStatus.WriteConflict;
                }

                if (state.Pending.Status != GuestFileStatus.Missing)
                {
                    return GuestProfileStatus.InterruptedWrite;
                }

                if (state.MustPreserveBackup)
                {
                    return GuestProfileStatus.PreservedHistory;
                }

                GuestSnapshot snapshot = candidate.WithConfirmedHistory(state.Primary.Snapshot?.HistoryPrefix);
                if (candidate.UnpublishedHistory.Length > 0)
                {
                    snapshot = candidate.WithConfirmedHistory(_history.Append(snapshot.HistoryPrefix,
                        candidate.UnpublishedHistory));
                    if (!TryEncode(snapshot, out data))
                    {
                        return GuestProfileStatus.WriteFailed;
                    }
                }
                else if (!JToken.DeepEquals(snapshot.HistoryPrefix?.Write(), candidate.HistoryPrefix?.Write()))
                {
                    return GuestProfileStatus.WriteConflict;
                }

                using (FileStream stream = new FileStream(_stagingPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(data, 0, data.Length);
                    stream.Flush(flushToDisk: true);
                }

                var staged = Read(_stagingPath);
                if (staged.Status != GuestFileStatus.Valid)
                {
                    state = ReadState();
                    return GuestProfileStatus.WriteFailed;
                }

                try
                {
                    Publish(state, expectedPrimary, staged.Content);
                }
                catch (Exception exception) when (IsFileAccessFailure(exception))
                {
                    // Publication can report failure after the primary has already changed.
                    state = ReadState();
                    if (state.Primary.Content != staged.Content)
                    {
                        return GuestProfileStatus.StorageUnavailable;
                    }
                }

                committedContent = staged.Content;
                committedSnapshot = snapshot;
                state = ReadState();
                return expectedPrimary == null ? GuestProfileStatus.Created : GuestProfileStatus.Loaded;
            }
            catch (Exception exception) when (IsFileAccessFailure(exception))
            {
                state = ReadState();
                return GuestProfileStatus.StorageUnavailable;
            }
        }

        private void Publish(State state, string expectedPrimary, string stagedContent)
        {
            if (expectedPrimary == null)
            {
                File.Move(_stagingPath, _primaryPath);
                return;
            }

            AtomicFileReplacement.Publish(
                () => File.Replace(_stagingPath, _primaryPath, _backupPath),
                () =>
                {
                    State current = ReadState();
                    return !current.IsUnavailable
                        && current.Primary.Status == state.Primary.Status
                        && current.Primary.Content == state.Primary.Content
                        && current.Backup.Status == state.Backup.Status
                        && current.Backup.Content == state.Backup.Content
                        && current.Pending.Status == GuestFileStatus.Valid
                        && current.Pending.Content == stagedContent;
                });
        }

        /// <summary>Preserves ambiguous files under unique sibling names and returns the current disk base.</summary>
        public GuestProfileStatus Recover(out State state)
        {
            try
            {
                using FileStream writer = AcquireWriter();
                state = ReadState();
                if (state.IsUnavailable)
                {
                    return state.Status;
                }

                if (state.Primary.Status == GuestFileStatus.Valid
                    || (state.Primary.Status == GuestFileStatus.Missing && state.Backup.Status == GuestFileStatus.Missing))
                {
                    if (state.Pending.Status != GuestFileStatus.Missing)
                    {
                        Archive(_stagingPath);
                    }

                    if (state.MustPreserveBackup)
                    {
                        Archive(_backupPath);
                    }

                    state = ReadState();
                }

                return state.Status;
            }
            catch (Exception exception) when (IsFileAccessFailure(exception))
            {
                state = ReadState();
                return GuestProfileStatus.StorageUnavailable;
            }
        }

        private FileStream AcquireWriter()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_primaryPath));
            // The handle releases on exit or crash. Keeping the file avoids a lock-file deletion race.
            return new FileStream(_primaryPath + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }

        private static void Archive(string path)
        {
            File.Move(path, path + ".preserved-" + Guid.NewGuid().ToString("N"));
        }

        /// <summary>Rejects malformed or oversized snapshots before creating a pending file.</summary>
        public static bool TryEncode(GuestSnapshot snapshot, out byte[] data)
        {
            data = null;
            try
            {
                data = Serialize(snapshot);
                return data.Length <= MaximumSnapshotBytes;
            }
            catch (Exception exception) when (exception is JsonException || exception is EncoderFallbackException)
            {
                return false;
            }
        }

        private static byte[] Serialize(GuestSnapshot snapshot)
        {
            JObject document = new JObject
            {
                ["schemaVersion"] = snapshot.HistoryPrefix == null
                    ? GuestSnapshot.SchemaWithoutHistory : GuestSnapshot.SchemaVersion,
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
                    : ParseObject(snapshot.ActiveMatchCheckpointJson),
                ["pendingMatch"] = SavedMatchJson.Write(snapshot.PendingMatch)
            };

            if (snapshot.RetainedLegacyCheckpointJson != null)
            {
                document["legacyCheckpoint"] = ParseObject(snapshot.RetainedLegacyCheckpointJson);
            }

            if (snapshot.HistoryPrefix != null)
            {
                document["history"] = snapshot.HistoryPrefix.Write();
            }

            return Utf8.GetBytes(document.ToString(Formatting.None));
        }

        private (GuestFileStatus Status, GuestSnapshot Snapshot, string Content) Read(string path)
        {
            try
            {
                string content;
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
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

                if (version != 1 && version != GuestSnapshot.SchemaWithoutHistory && version != GuestSnapshot.SchemaVersion)
                {
                    return (GuestFileStatus.IncompatibleVersion, null, null);
                }

                JToken pending = document["pendingMatch"];
                JToken retainedLegacy = document["legacyCheckpoint"];
                if ((version == 1 && (pending != null || retainedLegacy != null))
                    || (version >= GuestSnapshot.SchemaWithoutHistory && pending == null)
                    || (version == GuestSnapshot.SchemaVersion) != (document["history"] != null)
                    || (retainedLegacy != null && !(retainedLegacy is JObject)))
                {
                    return (GuestFileStatus.Invalid, null, null);
                }

                GuestFileStatus pendingStatus = SavedMatchJson.Read(pending, out SavedMatchState savedMatch);
                if (pendingStatus != GuestFileStatus.Valid)
                {
                    return (pendingStatus, null, null);
                }

                GuestSnapshot snapshot = ReadSnapshot(document, savedMatch);
                if (snapshot != null && version == GuestSnapshot.SchemaVersion)
                {
                    snapshot = snapshot.WithConfirmedHistory(_history.Read(document["history"]));
                    if (!MatchStatisticsJson.IsValid(snapshot) || snapshot.ConfirmedHistoryCount > snapshot.Overall.Starts)
                    {
                        snapshot = null;
                    }
                }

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
            catch (Exception exception) when (exception is JsonException || exception is DecoderFallbackException
                || exception is InvalidDataException)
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

        private static GuestSnapshot ReadSnapshot(JObject document, SavedMatchState pending)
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

            if (pending != null && ((checkpoint is JObject) != pending.StatisticsStarted
                || !(statistics["matchRecording"] is JObject)))
            {
                return null;
            }

            GuestSnapshot legacy = new GuestSnapshot(guestId, createdUtc, completedMatches, wins, losses,
                (checkpoint as JObject)?.ToString(Formatting.None), pending,
                (document["legacyCheckpoint"] as JObject)?.ToString(Formatting.None));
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
            return exception is IOException || exception is UnauthorizedAccessException || exception is SecurityException
                || exception is InvalidDataException;
        }
    }
}
