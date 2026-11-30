using System;
using NUnit.Framework;

public class MatchConfigurationTests
{
    [TestCase(MatchDifficulty.Easy, LegacyThemeIds.Beach, 9, 10)]
    [TestCase(MatchDifficulty.Medium, LegacyThemeIds.Forest, 12, 25)]
    [TestCase(MatchDifficulty.Hard, LegacyThemeIds.Space, 16, 55)]
    public void PresetCreatesAnExactMatchRequest(MatchDifficulty difficulty, int theme, int size, int mines)
    {
        MatchConfiguration request = MatchConfiguration.ForPreset(difficulty, theme);

        Assert.That(request.Difficulty, Is.EqualTo(difficulty));
        Assert.That(request.Theme, Is.EqualTo(theme));
        Assert.That(request.Rows, Is.EqualTo(size));
        Assert.That(request.Columns, Is.EqualTo(size));
        Assert.That(request.MineCount, Is.EqualTo(mines));
        Assert.That(request.MineDensity, Is.EqualTo((double)mines / (size * size)).Within(1e-10));
    }

    [TestCase(6, 16, 1, 28)]
    [TestCase(16, 6, 28, 28)]
    [TestCase(6, 6, 10, 10)]
    [TestCase(16, 16, 76, 76)]
    public void CustomAcceptsIndependentDimensionsAndInclusiveMineBounds(int rows, int columns, int mines, int cap)
    {
        MatchConfiguration request = new MatchConfiguration(MatchDifficulty.Custom, LegacyThemeIds.Space, rows, columns, mines);

        Assert.That(request.Difficulty, Is.EqualTo(MatchDifficulty.Custom));
        Assert.That(request.Theme, Is.EqualTo(LegacyThemeIds.Space));
        Assert.That(request.Rows, Is.EqualTo(rows));
        Assert.That(request.Columns, Is.EqualTo(columns));
        Assert.That(request.MineCount, Is.EqualTo(mines));
        Assert.That(MatchConfiguration.GetCustomMineCap(rows, columns), Is.EqualTo(cap));
        Assert.That(request.MineDensity, Is.EqualTo((double)mines / (rows * columns)).Within(1e-10));
    }

    [TestCase(5, 6, "rows")]
    [TestCase(17, 6, "rows")]
    [TestCase(6, 5, "columns")]
    [TestCase(6, 17, "columns")]
    public void CustomRejectsOutOfRangeDimensions(int rows, int columns, string parameterName)
    {
        Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MatchConfiguration(MatchDifficulty.Custom, LegacyThemeIds.Beach, rows, columns, 1)).ParamName,
            Is.EqualTo(parameterName));
    }

    [TestCase(0)]
    [TestCase(29)]
    public void CustomRejectsMineCountsOutsideTheCurrentCap(int mines)
    {
        Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MatchConfiguration(MatchDifficulty.Custom, LegacyThemeIds.Beach, 6, 16, mines)).ParamName,
            Is.EqualTo("mineCount"));
    }

    [TestCase(8, 9, 10)]
    [TestCase(9, 8, 10)]
    [TestCase(9, 9, 11)]
    public void PresetRejectsInconsistentData(int rows, int columns, int mines)
    {
        Assert.Throws<ArgumentException>(() =>
            new MatchConfiguration(MatchDifficulty.Easy, LegacyThemeIds.Beach, rows, columns, mines));
    }

    [Test]
    public void RejectsUndefinedThemeAndDifficulty()
    {
        Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() =>
            MatchConfiguration.ForPreset(MatchDifficulty.Easy, -1)).ParamName, Is.EqualTo("theme"));
        Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MatchConfiguration((MatchDifficulty)99, LegacyThemeIds.Beach, 9, 9, 10)).ParamName, Is.EqualTo("difficulty"));
    }

    [Test]
    public void CustomRequiresExplicitDimensionsAndMineCount()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MatchConfiguration.ForPreset(MatchDifficulty.Custom, LegacyThemeIds.Beach));
    }
}
