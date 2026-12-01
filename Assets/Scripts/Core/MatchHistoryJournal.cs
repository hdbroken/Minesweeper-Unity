using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using Newtonsoft.Json.Linq;

namespace Minesweeper.Persistence
{
    /// <summary>Describes one finished or explicitly abandoned match.</summary>
    public sealed class MatchHistoryEntry
    {
        public Guid MatchId { get; }
        public uint Seed { get; }
        public int GenerationVersion { get; }
        public int OpeningColumn { get; }
        public int OpeningRow { get; }
        public MatchConfiguration Configuration { get; }
        public MatchOutcome Outcome { get; }
        public TimeSpan Elapsed { get; }
        public DateTime CompletedUtc { get; }

        internal MatchHistoryEntry(Guid matchId, uint seed, int generationVersion, (int Column, int Row) opening,
            MatchConfiguration configuration, MatchOutcome outcome, TimeSpan elapsed, DateTime completedUtc)
        {
            if (matchId == Guid.Empty || generationVersion <= 0 || configuration == null
                || opening.Column < 0 || opening.Column >= configuration.Columns
                || opening.Row < 0 || opening.Row >= configuration.Rows
                || (outcome != MatchOutcome.Win && outcome != MatchOutcome.Loss && outcome != MatchOutcome.Abandoned)
                || elapsed < TimeSpan.Zero || completedUtc.Kind != DateTimeKind.Utc || completedUtc == default)
            {
                throw new ArgumentException("Invalid match history entry.");
            }

            MatchId = matchId;
            Seed = seed;
            GenerationVersion = generationVersion;
            OpeningColumn = opening.Column;
            OpeningRow = opening.Row;
            Configuration = configuration;
            Outcome = outcome;
            Elapsed = elapsed;
            CompletedUtc = completedUtc;
        }
    }

    /// <summary>Reads and appends checksummed history under the guest snapshot writer lock.</summary>
    internal sealed class MatchHistoryJournal
    {
        private const int Version = 1;
        private const int PayloadBytes = 80;
        private const int DigestBytes = 32;
        private const int RecordBytes = PayloadBytes + DigestBytes;
        private readonly string _directory;
        private Cache _cache;

        public MatchHistoryJournal(string directory)
        {
            _directory = directory;
        }

        internal sealed class Index
        {
            private readonly Dictionary<Guid, long> _ordinals = new Dictionary<Guid, long>();
            private readonly Dictionary<long, (MatchHistoryEntry Entry, string Digest)> _rows =
                new Dictionary<long, (MatchHistoryEntry, string)>();

            public long Count { get; private set; }
            public bool Contains(Guid id, long count) => _ordinals.TryGetValue(id, out long ordinal) && ordinal <= count;
            public (MatchHistoryEntry Entry, string Digest) Get(long ordinal) => _rows[ordinal];

            public void Add(MatchHistoryEntry entry, string digest)
            {
                long ordinal = checked(Count + 1);
                if (!_ordinals.TryAdd(entry.MatchId, ordinal))
                {
                    throw new InvalidDataException("Duplicate match history identity.");
                }

                _rows.Add(ordinal, (entry, digest));
                Count = ordinal;
            }
        }

        internal sealed class Prefix
        {
            public Guid Id { get; }
            public long Count { get; }
            public long Length => Count * RecordBytes;
            public string Digest => Rows.Get(Count).Digest;
            public Index Rows { get; }

            public Prefix(Guid id, long count, Index rows)
            {
                Id = id;
                Count = count;
                Rows = rows;
            }

            public JObject Write() => new JObject
            {
                ["version"] = Version,
                ["id"] = Id.ToString("N"),
                ["length"] = Length,
                ["count"] = Count,
                ["digest"] = Digest
            };
        }

        private sealed class Cache
        {
            public Guid Id { get; }
            public long Length { get; }
            public DateTime ModifiedUtc { get; }
            public Index Rows { get; }

            public Cache(Guid id, long length, DateTime modifiedUtc, Index rows)
            {
                Id = id;
                Length = length;
                ModifiedUtc = modifiedUtc;
                Rows = rows;
            }
        }

        private string PathFor(Guid id) => Path.Combine(_directory, "guest.history-" + id.ToString("N"));

        public Prefix Read(JToken token)
        {
            if (!(token is JObject pointer) || !TryInteger(pointer["version"], out long version)
                || version != Version || pointer["id"]?.Type != JTokenType.String
                || !Guid.TryParseExact((string)pointer["id"], "N", out Guid id) || id == Guid.Empty
                || !TryInteger(pointer["count"], out long count) || count <= 0 || count > long.MaxValue / RecordBytes
                || !TryInteger(pointer["length"], out long length) || length != count * RecordBytes
                || pointer["digest"]?.Type != JTokenType.String || ((string)pointer["digest"]).Length != 44)
            {
                throw new InvalidDataException("Invalid match history pointer.");
            }

            string path = PathFor(id);
            try
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                if (stream.Length < length)
                {
                    throw new InvalidDataException("The match history prefix is incomplete.");
                }

                DateTime modified = File.GetLastWriteTimeUtc(path);
                using SHA256 sha = SHA256.Create();
                using var reader = new BinaryReader(stream);
                byte[] previous = id.ToByteArray();
                var record = new byte[RecordBytes];
                Index rows;
                if (_cache != null && _cache.Rows.Count > 0 && _cache.Id == id
                    && _cache.Length == stream.Length && _cache.ModifiedUtc == modified)
                {
                    rows = _cache.Rows;
                    long last = Math.Min(count, rows.Count);
                    stream.Position = (last - 1) * RecordBytes;
                    previous = last == 1 ? previous : DecodeDigest(rows.Get(last - 1).Digest);
                    ReadRecord(reader, sha, record, last, ref previous);
                    if (EncodeDigest(previous) != rows.Get(last).Digest)
                    {
                        rows = new Index();
                    }
                }
                else
                {
                    rows = new Index();
                }

                if (rows.Count < count)
                {
                    stream.Position = rows.Count * RecordBytes;
                    previous = rows.Count == 0 ? id.ToByteArray() : DecodeDigest(rows.Get(rows.Count).Digest);
                    while (rows.Count < count)
                    {
                        MatchHistoryEntry entry = ReadRecord(reader, sha, record, rows.Count + 1, ref previous);
                        rows.Add(entry, EncodeDigest(previous));
                    }
                }

                var prefix = new Prefix(id, count, rows);
                if (prefix.Digest != (string)pointer["digest"])
                {
                    throw new InvalidDataException("The match history digest does not match its pointer.");
                }

                _cache = new Cache(id, stream.Length, modified, rows);
                return prefix;
            }
            catch (Exception exception) when (exception is FileNotFoundException || exception is EndOfStreamException
                || exception is ArgumentException || exception is DirectoryNotFoundException)
            {
                throw new InvalidDataException("Could not read the match history prefix.", exception);
            }
        }

        public Prefix Append(Prefix prefix, IReadOnlyList<MatchHistoryEntry> entries)
        {
            Guid id = prefix?.Id ?? Guid.NewGuid();
            string path = PathFor(id);
            long confirmedLength = prefix?.Length ?? 0;
            long count = prefix?.Count ?? 0;
            Index rows = prefix?.Rows ?? new Index();
            if (rows.Count != count)
            {
                var confirmed = new Index();
                for (long ordinal = 1; ordinal <= count; ordinal++)
                {
                    var row = rows.Get(ordinal);
                    confirmed.Add(row.Entry, row.Digest);
                }
                rows = confirmed;
            }

            byte[] digest = prefix == null ? id.ToByteArray() : DecodeDigest(prefix.Digest);
            var ids = new HashSet<Guid>();
            foreach (MatchHistoryEntry entry in entries)
            {
                if (rows.Contains(entry.MatchId, count) || !ids.Add(entry.MatchId))
                {
                    throw new InvalidDataException("A match history identity is already present.");
                }
            }

            using (var stream = new FileStream(path, prefix == null ? FileMode.CreateNew : FileMode.Open,
                FileAccess.ReadWrite, FileShare.None))
            {
                if (stream.Length < confirmedLength)
                {
                    throw new IOException("The match history changed before append.");
                }

                using SHA256 sha = SHA256.Create();
                if (prefix != null)
                {
                    stream.Position = confirmedLength - RecordBytes;
                    byte[] previous = count == 1 ? id.ToByteArray() : DecodeDigest(rows.Get(count - 1).Digest);
                    using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
                    ReadRecord(reader, sha, new byte[RecordBytes], count, ref previous);
                    if (prefix.Digest != EncodeDigest(previous))
                    {
                        throw new InvalidDataException("The match history changed before append.");
                    }
                }

                if (stream.Length > confirmedLength)
                {
                    // Preserve the unpublished bytes before reusing the confirmed end of the journal.
                    stream.Position = confirmedLength;
                    using (var recovery = new FileStream(path + ".tail-" + confirmedLength + "-" + Guid.NewGuid().ToString("N"),
                        FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        stream.CopyTo(recovery);
                        recovery.Flush(flushToDisk: true);
                    }
                    stream.SetLength(confirmedLength);
                }

                stream.Position = confirmedLength;
                using var buffer = new MemoryStream(PayloadBytes);
                using var writer = new BinaryWriter(buffer);
                foreach (MatchHistoryEntry entry in entries)
                {
                    buffer.Position = 0;
                    WriteEntry(writer, checked(++count), entry);
                    byte[] payload = buffer.GetBuffer();
                    digest = Hash(sha, digest, payload);
                    stream.Write(payload, 0, PayloadBytes);
                    stream.Write(digest, 0, DigestBytes);
                }

                stream.Flush(flushToDisk: true);
            }

            // Re-read the bytes from disk before letting the snapshot publish their pointer.
            _cache = new Cache(id, count * RecordBytes, File.GetLastWriteTimeUtc(path), rows);
            try
            {
                return Read(new JObject
                {
                    ["version"] = Version,
                    ["id"] = id.ToString("N"),
                    ["length"] = count * RecordBytes,
                    ["count"] = count,
                    ["digest"] = EncodeDigest(digest)
                });
            }
            catch
            {
                _cache = null;
                throw;
            }
        }

        private static MatchHistoryEntry ReadRecord(BinaryReader reader, SHA256 sha, byte[] record, long ordinal,
            ref byte[] previous)
        {
            int read = 0;
            while (read < RecordBytes)
            {
                int part = reader.Read(record, read, RecordBytes - read);
                if (part == 0)
                {
                    throw new EndOfStreamException();
                }
                read += part;
            }

            previous = Hash(sha, previous, record);
            for (int i = 0; i < DigestBytes; i++)
            {
                if (record[PayloadBytes + i] != previous[i])
                {
                    throw new InvalidDataException("Invalid match history checksum.");
                }
            }

            using var recordReader = new BinaryReader(new MemoryStream(record, writable: false));
            if (recordReader.ReadInt64() != ordinal)
            {
                throw new InvalidDataException("Invalid match history ordinal.");
            }

            var id = new Guid(recordReader.ReadBytes(16));
            uint seed = recordReader.ReadUInt32();
            int generation = recordReader.ReadInt32();
            var opening = (recordReader.ReadInt32(), recordReader.ReadInt32());
            int rows = recordReader.ReadInt32();
            int columns = recordReader.ReadInt32();
            int mines = recordReader.ReadInt32();
            var difficulty = (MatchDifficulty)recordReader.ReadInt32();
            int theme = recordReader.ReadInt32();
            var outcome = (MatchOutcome)recordReader.ReadInt32();
            TimeSpan elapsed = TimeSpan.FromTicks(recordReader.ReadInt64());
            var utc = new DateTime(recordReader.ReadInt64(), DateTimeKind.Utc);
            return new MatchHistoryEntry(id, seed, generation, opening,
                new MatchConfiguration(difficulty, theme, rows, columns, mines), outcome, elapsed, utc);
        }

        private static void WriteEntry(BinaryWriter writer, long ordinal, MatchHistoryEntry entry)
        {
            writer.Write(ordinal);
            writer.Write(entry.MatchId.ToByteArray());
            writer.Write(entry.Seed);
            writer.Write(entry.GenerationVersion);
            writer.Write(entry.OpeningColumn);
            writer.Write(entry.OpeningRow);
            writer.Write(entry.Configuration.Rows);
            writer.Write(entry.Configuration.Columns);
            writer.Write(entry.Configuration.MineCount);
            writer.Write((int)entry.Configuration.Difficulty);
            writer.Write(entry.Configuration.Theme);
            writer.Write((int)entry.Outcome);
            writer.Write(entry.Elapsed.Ticks);
            writer.Write(entry.CompletedUtc.Ticks);
        }

        private static byte[] Hash(SHA256 sha, byte[] previous, byte[] payload)
        {
            var input = new byte[previous.Length + PayloadBytes];
            Buffer.BlockCopy(previous, 0, input, 0, previous.Length);
            Buffer.BlockCopy(payload, 0, input, previous.Length, PayloadBytes);
            return sha.ComputeHash(input);
        }

        private static string EncodeDigest(byte[] digest) => Convert.ToBase64String(digest);
        private static byte[] DecodeDigest(string digest) => Convert.FromBase64String(digest);

        private static bool TryInteger(JToken value, out long number)
        {
            number = 0;
            return value?.Type == JTokenType.Integer
                && long.TryParse(value.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number);
        }
    }
}
