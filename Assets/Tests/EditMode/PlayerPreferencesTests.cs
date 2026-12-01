using System;
using System.IO;
using System.Linq;
using Minesweeper.Persistence;
using NUnit.Framework;
using NUnit.Framework.Interfaces;
using UnityEditor;

public sealed class PlayerPreferencesTests
{
    private string _root;
    private string PreferencesRoot => Path.Combine(_root, "settings");
    private string PreferencesFile => Path.Combine(PreferencesRoot, "preferences.json");
    private string ProfileRoot => Path.Combine(_root, "profile");

    [SetUp]
    public void SetUp()
    {
        _root = Path.GetFullPath(Path.Combine("Temp", "MinesweeperPreferencesTests", Guid.NewGuid().ToString("N")));
    }

    [TearDown]
    public void TearDown()
    {
        if (!Directory.Exists(_root))
        {
            return;
        }

        if (TestContext.CurrentContext.Result.Outcome.Status == TestStatus.Failed)
        {
            string archive = Path.GetFullPath(Path.Combine("Logs", "TestStorageFailures"));
            Directory.CreateDirectory(archive);
            Directory.Move(_root, Path.Combine(archive, Path.GetFileName(_root)));
        }
        else
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Test]
    public void PreviewNotifiesImmediatelyAndOnlyCommitChangesTheFile()
    {
        var session = PlayerPreferencesSession.Open(PreferencesRoot);
        AssertDefaults(session.Current);
        PlayerPreferences observed = null;
        session.Changed += preferences => observed = preferences;
        session.Apply(Edited(0.2f));
        Assert.That(observed.MusicVolume, Is.EqualTo(0.2f));
        Assert.That(File.Exists(PreferencesFile), Is.False);
        Assert.That(session.TryCommit(), Is.True);
        string committed = File.ReadAllText(PreferencesFile);
        session.Apply(Edited(0.35f));
        session.Apply(Edited(0.45f));
        Assert.That(observed.MusicVolume, Is.EqualTo(0.45f));
        Assert.That(File.ReadAllText(PreferencesFile), Is.EqualTo(committed));
        Assert.That(PlayerPreferencesSession.Open(PreferencesRoot).Current.MusicVolume, Is.EqualTo(0.2f));
        Assert.That(session.TryCommit(), Is.True);

        PlayerPreferences restored = PlayerPreferencesSession.Open(PreferencesRoot).Current;
        Assert.That(restored.MusicEnabled, Is.False);
        Assert.That(restored.MusicVolume, Is.EqualTo(0.45f));
        Assert.That(restored.SfxEnabled, Is.False);
        Assert.That(restored.SfxVolume, Is.EqualTo(0.8f));
        Assert.That(restored.VibrationEnabled, Is.False);
        Assert.That(restored.DefaultTheme, Is.EqualTo(LegacyThemeIds.Space));
        Assert.That(restored.DefaultDifficulty, Is.EqualTo(MatchDifficulty.Custom));
        Assert.That(restored.LastCustom.Rows, Is.EqualTo(6));
        Assert.That(restored.LastCustom.Columns, Is.EqualTo(7));
        Assert.That(restored.LastCustom.MineCount, Is.EqualTo(12));
    }

    [Test]
    public void RandomPreferenceRoundTripsWithoutBecomingAMatchTheme()
    {
        var session = PlayerPreferencesSession.Open(PreferencesRoot);
        session.Apply(new PlayerPreferences(true, 1f, true, 1f, true,
            PlayerPreferences.RandomTheme, MatchDifficulty.Custom, 6, 12, 21));
        Assert.That(session.TryCommit(), Is.True);
        Assert.That(File.ReadAllText(PreferencesFile), Does.Contain("\"defaultTheme\":\"random\""));

        PlayerPreferences restored = PlayerPreferencesSession.Open(PreferencesRoot).Current;
        Assert.That(restored.DefaultTheme, Is.EqualTo(PlayerPreferences.RandomTheme));
        Assert.That(restored.LastCustom.Rows, Is.EqualTo(6));
        Assert.That(restored.LastCustom.Columns, Is.EqualTo(12));
        Assert.That(restored.LastCustom.MineCount, Is.EqualTo(21));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MatchConfiguration.ForPreset(MatchDifficulty.Easy, PlayerPreferences.RandomTheme));
    }

    [TestCase("{")]
    [TestCase("{}")]
    [TestCase("future")]
    [TestCase("musicVolume")]
    [TestCase("defaultTheme")]
    [TestCase("defaultDifficulty")]
    [TestCase("customMines")]
    [TestCase("customRows")]
    public void InvalidOrFutureDocumentUsesDefaultsAndCanBeExplicitlyReset(string change)
    {
        var session = PlayerPreferencesSession.Open(PreferencesRoot);
        session.Apply(Edited(0.25f));
        Assert.That(session.TryCommit(), Is.True);
        string valid = File.ReadAllText(PreferencesFile);
        string invalid = change switch
        {
            "{" or "{}" => change,
            "future" => valid.Replace("\"version\":1", "\"version\":2"),
            "musicVolume" => valid.Replace("\"musicVolume\":0.25", "\"musicVolume\":1.01"),
            "defaultTheme" => valid.Replace("\"defaultTheme\":2", "\"defaultTheme\":-1"),
            "defaultDifficulty" => valid.Replace("\"defaultDifficulty\":3", "\"defaultDifficulty\":-1"),
            "customMines" => valid.Replace("\"customMines\":12", "\"customMines\":13"),
            _ => valid.Replace("\"customRows\":6", "\"customRows\":5")
        };
        Assert.That(invalid, Is.Not.EqualTo(valid));
        File.WriteAllText(PreferencesFile, invalid);

        session = PlayerPreferencesSession.Open(PreferencesRoot);
        AssertDefaults(session.Current);
        Assert.That(File.ReadAllText(PreferencesFile), Is.EqualTo(invalid));
        if (change == "future")
        {
            session.Apply(Edited(0.5f));
            Assert.That(session.TryCommit(), Is.False);
            Assert.That(File.ReadAllText(PreferencesFile), Is.EqualTo(invalid));
        }

        Assert.That(session.TryReset(), Is.True);
        AssertDefaults(PlayerPreferencesSession.Open(PreferencesRoot).Current);
    }

    [TestCase(float.NaN)]
    [TestCase(float.PositiveInfinity)]
    [TestCase(-0.01f)]
    public void RejectsInvalidLiveVolumes(float volume)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Edited(volume));
    }

    [Test]
    public void ResetAndWriteFailurePreserveGuestStatisticsAndPendingMatch()
    {
        GuestProfileSession profile = GuestProfileSession.Open(ProfileRoot);
        Guid matchId = Guid.NewGuid();
        var pending = new SavedMatchState(SavedMatchState.CurrentSchemaVersion, matchId,
            MatchConfiguration.ForPreset(MatchDifficulty.Easy, LegacyThemeIds.Beach), 0,
            Board.GenerationVersion, (0, 0), 20, CellInteractionMode.Question, true,
            new[] { 0 }, Array.Empty<int>(), Array.Empty<int>());
        var unopened = new SavedMatchState(SavedMatchState.CurrentSchemaVersion, matchId,
            pending.Configuration, 0, Board.GenerationVersion, null, 0, CellInteractionMode.Question, false,
            Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>());
        Assert.That(profile.TryCreatePendingMatch(unopened), Is.True);
        Assert.That(profile.TrySavePendingMatch(pending), Is.True);
        Assert.That(profile.PendingMatch.StatisticsStarted, Is.True);
        Guid guestId = profile.Snapshot.GuestId;
        Assert.That(profile.Snapshot.Overall.Starts, Is.EqualTo(1));

        string[] files = Directory.GetFiles(ProfileRoot);
        byte[][] before = files.Select(File.ReadAllBytes).ToArray();
        var session = PlayerPreferencesSession.Open(PreferencesRoot);
        session.Apply(Edited(0.25f));
        Assert.That(session.TryCommit(), Is.True);
        Assert.That(session.TryReset(), Is.True);
        AssertDefaults(PlayerPreferencesSession.Open(PreferencesRoot).Current);

        string blockedRoot = Path.Combine(_root, "blocked");
        File.WriteAllText(blockedRoot, "This path is a file.");
        var blocked = PlayerPreferencesSession.Open(blockedRoot);
        blocked.Apply(Edited(0.5f));
        Assert.That(blocked.TryCommit(), Is.False);
        Assert.That(blocked.Current.MusicVolume, Is.EqualTo(0.5f));
        Assert.That(blocked.TryReset(), Is.False);
        AssertDefaults(blocked.Current);

        Assert.That(Directory.GetFiles(ProfileRoot), Is.EquivalentTo(files));
        for (int index = 0; index < files.Length; index++)
        {
            Assert.That(File.ReadAllBytes(files[index]), Is.EqualTo(before[index]));
        }

        profile = GuestProfileSession.Open(ProfileRoot);
        Assert.That(profile.Snapshot.GuestId, Is.EqualTo(guestId));
        Assert.That(profile.Snapshot.Overall.Starts, Is.EqualTo(1));
        Assert.That(profile.PendingMatch.MatchId, Is.EqualTo(matchId));
    }

    [Test]
    [Platform("Win")]
    public void ResetUnderPersistentPublicationLockPreservesTheExistingDocument()
    {
        Directory.CreateDirectory(PreferencesRoot);
        File.WriteAllText(PreferencesFile, "{}");
        var session = PlayerPreferencesSession.Open(PreferencesRoot);
        using (File.Open(PreferencesFile, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.That(session.TryReset(), Is.False);
            AssertDefaults(session.Current);
            Assert.That(File.ReadAllText(PreferencesFile), Is.EqualTo("{}"));
            Assert.That(Directory.GetFiles(PreferencesRoot, "*.tmp"), Is.Empty);
        }

        Assert.That(session.TryReset(), Is.True);
        AssertDefaults(PlayerPreferencesSession.Open(PreferencesRoot).Current);
    }

    [Test]
    public void LocalFactoryUsesItsOwnRootOverride()
    {
        const string key = PlayerPreferencesSession.TestRootSessionKey;
        Assert.That(SessionState.GetString(key, string.Empty), Is.Empty);
        SessionState.SetString(key, PreferencesRoot);
        try
        {
            var session = PlayerPreferencesSession.OpenLocal();
            session.Apply(Edited(0.25f));
            Assert.That(session.TryCommit(), Is.True);
            Assert.That(File.Exists(PreferencesFile), Is.True);
            Assert.That(PlayerPreferencesSession.OpenLocal().Current.MusicVolume, Is.EqualTo(0.25f));
        }
        finally
        {
            SessionState.EraseString(key);
        }
    }

    private static PlayerPreferences Edited(float volume)
    {
        return new PlayerPreferences(false, volume, false, 0.8f, false,
            LegacyThemeIds.Space, MatchDifficulty.Custom, 6, 7, 12);
    }

    private static void AssertDefaults(PlayerPreferences preferences)
    {
        Assert.That(preferences.MusicEnabled, Is.True);
        Assert.That(preferences.MusicVolume, Is.EqualTo(1f));
        Assert.That(preferences.SfxEnabled, Is.True);
        Assert.That(preferences.SfxVolume, Is.EqualTo(1f));
        Assert.That(preferences.VibrationEnabled, Is.True);
        Assert.That(preferences.DefaultTheme, Is.EqualTo(LegacyThemeIds.Beach));
        Assert.That(preferences.DefaultDifficulty, Is.EqualTo(MatchDifficulty.Easy));
        Assert.That(preferences.LastCustom.Rows, Is.EqualTo(9));
        Assert.That(preferences.LastCustom.Columns, Is.EqualTo(9));
        Assert.That(preferences.LastCustom.MineCount, Is.EqualTo(10));
    }
}
