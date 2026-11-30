using Minesweeper.Persistence;
using UnityEngine;

/// <summary>Exposes new-match defaults and remembers a Custom request once navigation accepts it.</summary>
public sealed class NewMatchDefaults : MonoBehaviour
{
    [SerializeField] private SceneFeedback _feedback;

    public PlayerPreferences Current => _feedback.Preferences.Current;

    public bool TryRemember(MatchConfiguration configuration)
    {
        PlayerPreferences preferences = Current;
        if (configuration.Difficulty != MatchDifficulty.Custom)
        {
            return true;
        }

        MatchConfiguration last = preferences.LastCustom;
        if (last.Rows == configuration.Rows && last.Columns == configuration.Columns
            && last.MineCount == configuration.MineCount)
        {
            return true;
        }

        _feedback.Preferences.Apply(new PlayerPreferences(preferences.MusicEnabled, preferences.MusicVolume,
            preferences.SfxEnabled, preferences.SfxVolume, preferences.VibrationEnabled, preferences.DefaultTheme,
            preferences.DefaultDifficulty, configuration.Rows, configuration.Columns, configuration.MineCount));
        return _feedback.Preferences.TryCommit();
    }
}
