using System;

public enum MatchDifficulty
{
    Easy,
    Medium,
    Hard,
    Custom
}

/// <summary>Reserves the numeric IDs written by versions before the theme catalog.</summary>
public static class LegacyThemeIds
{
    public const int Beach = 0;
    public const int Forest = 1;
    public const int Space = 2;
}

/// <summary>Contains a complete, validated request for a new match.</summary>
public sealed class MatchConfiguration
{
    public const int MinimumCustomDimension = 6;
    public const int MaximumCustomDimension = 16;
    public const int MinimumCustomMineCount = 1;
    public const int MaximumCustomMinePercent = 30;

    public MatchDifficulty Difficulty { get; }
    public int Theme { get; }
    public int Rows { get; }
    public int Columns { get; }
    public int MineCount { get; }

    /// <summary>Gets the fraction of cells occupied by mines.</summary>
    public double MineDensity => (double)MineCount / (Rows * Columns);

    public MatchConfiguration(MatchDifficulty difficulty, int theme, int rows, int columns, int mineCount)
    {
        if (theme < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(theme));
        }

        if (difficulty == MatchDifficulty.Custom)
        {
            int cap = GetCustomMineCap(rows, columns);
            if (mineCount < MinimumCustomMineCount || mineCount > cap)
            {
                throw new ArgumentOutOfRangeException(nameof(mineCount), $"Use {MinimumCustomMineCount} through {cap} mines for this grid.");
            }
        }
        else
        {
            (int presetSize, int presetMines) = GetPreset(difficulty);
            if (rows != presetSize || columns != presetSize || mineCount != presetMines)
            {
                throw new ArgumentException("The dimensions and mine count must match the selected difficulty.");
            }
        }

        Difficulty = difficulty;
        Theme = theme;
        Rows = rows;
        Columns = columns;
        MineCount = mineCount;
    }

    public static MatchConfiguration ForPreset(MatchDifficulty difficulty, int theme)
    {
        (int size, int mineCount) = GetPreset(difficulty);
        return new MatchConfiguration(difficulty, theme, size, size, mineCount);
    }

    /// <summary>Returns the inclusive mine limit for the supplied Custom grid.</summary>
    public static int GetCustomMineCap(int rows, int columns)
    {
        ValidateCustomDimension(rows, nameof(rows));
        ValidateCustomDimension(columns, nameof(columns));
        return rows * columns * MaximumCustomMinePercent / 100;
    }

    private static (int Size, int MineCount) GetPreset(MatchDifficulty difficulty)
    {
        return difficulty switch
        {
            MatchDifficulty.Easy => (9, 10),
            MatchDifficulty.Medium => (12, 25),
            MatchDifficulty.Hard => (16, 55),
            _ => throw new ArgumentOutOfRangeException(nameof(difficulty), "Select Easy, Medium, or Hard.")
        };
    }

    private static void ValidateCustomDimension(int dimension, string parameterName)
    {
        if (dimension < MinimumCustomDimension || dimension > MaximumCustomDimension)
        {
            throw new ArgumentOutOfRangeException(parameterName, $"Use {MinimumCustomDimension} through {MaximumCustomDimension} cells.");
        }
    }
}
