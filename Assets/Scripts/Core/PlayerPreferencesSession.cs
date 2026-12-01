using System;
using System.IO;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Minesweeper.Persistence
{
    /// <summary>Owns live preferences and saves them only when the caller explicitly commits.</summary>
    public sealed class PlayerPreferencesSession
    {
        private const int SchemaVersion = 1;
        private readonly string _path;
        private string _committedJson;
        private bool _incompatible;

#if UNITY_EDITOR
        /// <summary>Identifies an isolated preferences root across Play Mode domain reloads.</summary>
        public const string TestRootSessionKey = "Minesweeper.PlayerPreferences.TestRoot";
#endif

        public PlayerPreferences Current { get; private set; } = PlayerPreferences.Defaults;
        public event Action<PlayerPreferences> Changed;

        private PlayerPreferencesSession(string directory)
        {
            _path = Path.Combine(directory, "preferences.json");
        }

        /// <summary>Opens the local game settings using the root selected before scene startup.</summary>
        public static PlayerPreferencesSession OpenLocal()
        {
#if UNITY_EDITOR
            string root = UnityEditor.SessionState.GetString(TestRootSessionKey, string.Empty);
            if (!string.IsNullOrEmpty(root))
            {
                return Open(root);
            }
#endif
            return Open(Application.persistentDataPath);
        }

        /// <summary>Loads settings from the given directory, falling back to defaults when unavailable.</summary>
        public static PlayerPreferencesSession Open(string directory)
        {
            var session = new PlayerPreferencesSession(directory);
            try
            {
                using var file = new FileStream(session._path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
                using var reader = new JsonTextReader(new StreamReader(file)) { MaxDepth = 4 };
                JObject json = JObject.Load(reader, new JsonLoadSettings
                {
                    DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
                });
                if (reader.Read())
                {
                    throw new JsonReaderException("Unexpected content after preferences.");
                }

                session._incompatible = Read<int>(json, "version", JTokenType.Integer) != SchemaVersion;
                if (!session._incompatible)
                {
                    session.Current = Decode(json);
                    session._committedJson = Encode(session.Current);
                }
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException
                || exception is JsonException || exception is ArgumentException || exception is OverflowException || exception is InvalidCastException)
            {
                // A missing or invalid file leaves the settings usable in memory.
            }

            return session;
        }

        /// <summary>Publishes a validated change immediately without touching storage.</summary>
        public void Apply(PlayerPreferences preferences)
        {
            if (preferences == null)
            {
                throw new ArgumentNullException(nameof(preferences));
            }

            if (ReferenceEquals(Current, preferences))
            {
                return;
            }

            Current = preferences;
            Changed?.Invoke(Current);
        }

        /// <summary>Persists current preferences, retaining live values if writing fails.</summary>
        public bool TryCommit()
        {
            return !_incompatible && TryWrite();
        }

        /// <summary>Restores defaults in memory and explicitly replaces any previous preferences file.</summary>
        public bool TryReset()
        {
            Apply(PlayerPreferences.Defaults);
            if (!TryWrite())
            {
                return false;
            }

            _incompatible = false;
            return true;
        }

        private bool TryWrite()
        {
            string json = Encode(Current);
            if (json == _committedJson)
            {
                return true;
            }

            string staging = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            bool ownsStaging = false;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path));
                using (var stream = new FileStream(staging, FileMode.CreateNew, FileAccess.Write))
                {
                    ownsStaging = true;
                    using var writer = new StreamWriter(stream);
                    writer.Write(json);
                    writer.Flush();
                    stream.Flush(flushToDisk: true);
                }

                // Publish only a complete file. A failed replace leaves the committed file intact.
                if (File.Exists(_path))
                {
                    byte[] previous = ReadFingerprint(_path);
                    byte[] candidate = ReadFingerprint(staging);
                    AtomicFileReplacement.Publish(
                        () => File.Replace(staging, _path, null),
                        () => candidate != null && previous != null
                            && MatchesFingerprint(staging, candidate) && MatchesFingerprint(_path, previous));
                }
                else
                {
                    File.Move(staging, _path);
                }

                _committedJson = json;
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException
                || exception is NotSupportedException)
            {
                return false;
            }
            finally
            {
                if (ownsStaging)
                {
                    try
                    {
                        File.Delete(staging);
                    }
                    catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
                    {
                        // An abandoned staging file is never loaded.
                    }
                }
            }
        }

        private static bool MatchesFingerprint(string path, byte[] expected)
        {
            byte[] current = ReadFingerprint(path);
            return current != null && current.AsSpan().SequenceEqual(expected);
        }

        private static byte[] ReadFingerprint(string path)
        {
            try
            {
                using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
                using var hash = SHA256.Create();
                return hash.ComputeHash(file);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                return null;
            }
        }

        private static PlayerPreferences Decode(JObject json)
        {
            return new PlayerPreferences(
                Read<bool>(json, "musicEnabled", JTokenType.Boolean), ReadVolume(json, "musicVolume"),
                Read<bool>(json, "sfxEnabled", JTokenType.Boolean), ReadVolume(json, "sfxVolume"),
                Read<bool>(json, "vibrationEnabled", JTokenType.Boolean),
                ReadDefaultTheme(json),
                (MatchDifficulty)Read<int>(json, "defaultDifficulty", JTokenType.Integer),
                Read<int>(json, "customRows", JTokenType.Integer),
                Read<int>(json, "customColumns", JTokenType.Integer),
                Read<int>(json, "customMines", JTokenType.Integer));
        }

        private static int ReadDefaultTheme(JObject json)
        {
            JToken theme = json["defaultTheme"];
            if (theme?.Type == JTokenType.String && theme.Value<string>() == "random")
            {
                return PlayerPreferences.RandomTheme;
            }

            int id = Read<int>(json, "defaultTheme", JTokenType.Integer);
            if (id < 0)
            {
                throw new JsonReaderException("Invalid theme ID.");
            }

            return id;
        }

        private static float ReadVolume(JObject json, string name)
        {
            double value = Read<double>(json, name, JTokenType.Float, JTokenType.Integer);
            if (double.IsNaN(value) || value < 0d || value > 1d)
            {
                throw new JsonReaderException($"Invalid volume: {name}.");
            }

            return (float)value;
        }

        private static T Read<T>(JObject json, string name, JTokenType expected, JTokenType alternate = JTokenType.None)
        {
            JToken token = json[name];
            if (token == null || (token.Type != expected && token.Type != alternate))
            {
                throw new JsonReaderException($"Invalid preference: {name}.");
            }

            return token.Value<T>();
        }

        private static string Encode(PlayerPreferences preferences)
        {
            return new JObject
            {
                ["version"] = SchemaVersion,
                ["musicEnabled"] = preferences.MusicEnabled,
                ["musicVolume"] = preferences.MusicVolume,
                ["sfxEnabled"] = preferences.SfxEnabled,
                ["sfxVolume"] = preferences.SfxVolume,
                ["vibrationEnabled"] = preferences.VibrationEnabled,
                ["defaultTheme"] = preferences.DefaultTheme == PlayerPreferences.RandomTheme
                    ? new JValue("random") : new JValue(preferences.DefaultTheme),
                ["defaultDifficulty"] = (int)preferences.DefaultDifficulty,
                ["customRows"] = preferences.LastCustom.Rows,
                ["customColumns"] = preferences.LastCustom.Columns,
                ["customMines"] = preferences.LastCustom.MineCount
            }.ToString(Formatting.None);
        }
    }
}
