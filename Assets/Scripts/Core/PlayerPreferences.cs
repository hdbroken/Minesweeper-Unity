using System;

namespace Minesweeper.Persistence
{
    /// <summary>Holds a validated, immutable snapshot of the player's offline settings.</summary>
    public sealed class PlayerPreferences
    {
        public const int RandomTheme = -1;

        public static PlayerPreferences Defaults { get; } =
            new PlayerPreferences(true, 1f, true, 1f, true, LegacyThemeIds.Beach, MatchDifficulty.Easy, 9, 9, 10);

        public bool MusicEnabled { get; }
        public float MusicVolume { get; }
        public bool SfxEnabled { get; }
        public float SfxVolume { get; }
        public bool VibrationEnabled { get; }
        public int DefaultTheme { get; }
        public MatchDifficulty DefaultDifficulty { get; }
        public MatchConfiguration LastCustom { get; }

        public PlayerPreferences(bool musicEnabled, float musicVolume, bool sfxEnabled, float sfxVolume,
            bool vibrationEnabled, int defaultTheme, MatchDifficulty defaultDifficulty,
            int customRows, int customColumns, int customMines)
        {
            ValidateVolume(musicVolume, nameof(musicVolume));
            ValidateVolume(sfxVolume, nameof(sfxVolume));
            if (!Enum.IsDefined(typeof(MatchDifficulty), defaultDifficulty))
            {
                throw new ArgumentOutOfRangeException(nameof(defaultDifficulty));
            }

            if (defaultTheme < RandomTheme)
            {
                throw new ArgumentOutOfRangeException(nameof(defaultTheme));
            }

            int customTheme = defaultTheme == RandomTheme ? LegacyThemeIds.Beach : defaultTheme;
            LastCustom = new MatchConfiguration(MatchDifficulty.Custom, customTheme,
                customRows, customColumns, customMines);
            MusicEnabled = musicEnabled;
            MusicVolume = musicVolume;
            SfxEnabled = sfxEnabled;
            SfxVolume = sfxVolume;
            VibrationEnabled = vibrationEnabled;
            DefaultTheme = defaultTheme;
            DefaultDifficulty = defaultDifficulty;
        }

        private static void ValidateVolume(float volume, string parameterName)
        {
            if (float.IsNaN(volume) || volume < 0f || volume > 1f)
            {
                throw new ArgumentOutOfRangeException(parameterName);
            }
        }
    }
}
