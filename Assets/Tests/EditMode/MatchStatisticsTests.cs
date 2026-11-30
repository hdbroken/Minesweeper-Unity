using System;
using System.IO;
using Minesweeper.Persistence;
using NUnit.Framework;
using NUnit.Framework.Interfaces;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class MatchStatisticsTests
{
    private const string InvalidStatisticsWarning = "Rejected match statistics outside the supported limits.";
    private string _directory;
    private GuestProfileSession _profile;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine("Temp", "MatchStatisticsTests", Guid.NewGuid().ToString("N"));
        _profile = GuestProfileSession.Open(_directory);
    }

    [TearDown]
    public void TearDown()
    {
        if (!Directory.Exists(_directory))
        {
            return;
        }

        if (TestContext.CurrentContext.Result.Outcome.Status == TestStatus.Failed)
        {
            string archive = Path.Combine("Logs", "TestStorageFailures");
            Directory.CreateDirectory(archive);
            Directory.Move(_directory, Path.Combine(archive, Path.GetFileName(_directory)));
        }
        else
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Test]
    public void OfficialBestsAndStreaksSurviveCustomResultsAndReload()
    {
        Assert.That(_profile.Snapshot.Overall.WinRate, Is.Null);
        Record(MatchDifficulty.Easy, MatchOutcome.Win, 9);
        Record(MatchDifficulty.Easy, MatchOutcome.Win, 4);
        Record(MatchDifficulty.Easy, MatchOutcome.Win, 8);
        Record(MatchDifficulty.Hard, MatchOutcome.Win, 7);
        Record(MatchDifficulty.Custom, MatchOutcome.Abandoned, 5);
        Record(MatchDifficulty.Custom, MatchOutcome.Win, 3);
        Record(MatchDifficulty.Custom, MatchOutcome.Loss, 1);

        GuestSnapshot snapshot = GuestProfileSession.Open(_directory).Snapshot;
        MatchStatistics overall = snapshot.Overall;
        Assert.That((overall.Starts, overall.Wins, overall.Losses, overall.Abandonments), Is.EqualTo((7L, 5L, 1L, 1L)));
        Assert.That(overall.WinRate, Is.EqualTo(5d / 6d));
        Assert.That(overall.ActivePlayTime, Is.EqualTo(TimeSpan.FromSeconds(37)));
        Assert.That((overall.CurrentWinStreak, overall.LongestWinStreak), Is.EqualTo((0L, 4L)));
        Assert.That(overall.BestTime, Is.Null);

        MatchStatistics easy = snapshot.GetStatistics(MatchDifficulty.Easy);
        Assert.That((easy.CurrentWinStreak, easy.LongestWinStreak), Is.EqualTo((3L, 3L)));
        Assert.That(easy.BestTime, Is.EqualTo(TimeSpan.FromSeconds(4)));
        Assert.That(snapshot.GetStatistics(MatchDifficulty.Hard).BestTime, Is.EqualTo(TimeSpan.FromSeconds(7)));
        Assert.That(snapshot.GetStatistics(MatchDifficulty.Medium).Starts, Is.Zero);
        MatchStatistics custom = snapshot.GetStatistics(MatchDifficulty.Custom);
        Assert.That((custom.Starts, custom.Wins, custom.Losses, custom.Abandonments), Is.EqualTo((3L, 1L, 1L, 1L)));
        Assert.That((custom.CurrentWinStreak, custom.LongestWinStreak), Is.EqualTo((0L, 1L)));
        Assert.That(custom.BestTime, Is.Null);

        Record(MatchDifficulty.Easy, MatchOutcome.Abandoned, 1);
        Assert.That(_profile.Snapshot.GetStatistics(MatchDifficulty.Easy).CurrentWinStreak, Is.Zero);
        Assert.That(_profile.Snapshot.GetStatistics(MatchDifficulty.Easy).LongestWinStreak, Is.EqualTo(3));
        Assert.That(_profile.Snapshot.GetStatistics(MatchDifficulty.Easy).BestTime, Is.EqualTo(TimeSpan.FromSeconds(4)));
    }

    [Test]
    public void RelaunchReconcilesOnlyTheSavedForegroundTimeAndRejectsStaleNotifications()
    {
        Guid first = Guid.NewGuid();
        string primary = Path.Combine(_directory, "guest.json");
        _profile.RecordMatchStart(first, MatchDifficulty.Medium);
        _profile.RecordMatchStart(first, MatchDifficulty.Medium);
        _profile.CheckpointMatch(first, TimeSpan.FromSeconds(6));
        string savedCheckpoint = File.ReadAllText(primary);
        _profile.CheckpointMatch(first, TimeSpan.FromSeconds(2));
        Assert.That(File.ReadAllText(primary), Is.EqualTo(savedCheckpoint));
        Assert.That(_profile.Snapshot.Overall.ActivePlayTime, Is.EqualTo(TimeSpan.Zero));

        GuestProfileSession restarted = GuestProfileSession.Open(_directory);
        Assert.That(restarted.Snapshot.Overall.Starts, Is.EqualTo(1));
        Assert.That(restarted.Snapshot.Overall.Abandonments, Is.EqualTo(1));
        Assert.That(restarted.Snapshot.Overall.ActivePlayTime, Is.EqualTo(TimeSpan.FromSeconds(6)));
        Assert.That(restarted.Snapshot.ActiveMatchCheckpointJson, Is.Null);
        Assert.That(restarted.Snapshot.Overall.WinRate, Is.Null);

        Guid second = Guid.NewGuid();
        restarted.RecordMatchStart(second, MatchDifficulty.Hard);
        restarted.ResolveMatch(first, MatchOutcome.Win, TimeSpan.FromMinutes(2));
        restarted.CheckpointMatch(first, TimeSpan.FromMinutes(2));
        restarted.ResolveMatch(second, MatchOutcome.Win, TimeSpan.FromSeconds(3));
        string committed = File.ReadAllText(primary);
        restarted.ResolveMatch(second, MatchOutcome.Loss, TimeSpan.FromSeconds(3));
        GuestProfileSession reopened = GuestProfileSession.Open(_directory);
        reopened.ResolveMatch(second, MatchOutcome.Win, TimeSpan.FromSeconds(3));
        Assert.That(File.ReadAllText(primary), Is.EqualTo(committed));
        MatchStatistics overall = reopened.Snapshot.Overall;
        Assert.That((overall.Starts, overall.Wins, overall.Losses, overall.Abandonments), Is.EqualTo((2L, 1L, 0L, 1L)));
        Assert.That(overall.ActivePlayTime, Is.EqualTo(TimeSpan.FromSeconds(9)));
    }

    [Test]
    public void OriginalSchemaKeepsHistoricalTotalsAndAnOpaqueCheckpoint()
    {
        string primary = Path.Combine(_directory, "guest.json");
        File.WriteAllText(primary,
            $"{{\"schemaVersion\":1,\"guestId\":\"{_profile.Snapshot.GuestId:D}\","
            + $"\"createdUtc\":\"{_profile.Snapshot.CreatedUtc:O}\","
            + "\"statistics\":{\"completedMatches\":3,\"wins\":2,\"losses\":1},"
            + "\"activeMatchCheckpoint\":{\"recordingVersion\":1}}");
        GuestProfileSession migrated = GuestProfileSession.Open(_directory);
        Assert.That(migrated.Snapshot.Overall.Starts, Is.EqualTo(3));
        Assert.That(migrated.Snapshot.Overall.WinRate, Is.EqualTo(2d / 3d));
        Assert.That(migrated.Snapshot.Overall.Abandonments, Is.Zero);
        Assert.That(migrated.Snapshot.GetStatistics(MatchDifficulty.Easy).Starts, Is.Zero);
        Assert.That(migrated.Snapshot.ActiveMatchCheckpointJson, Is.EqualTo("{\"recordingVersion\":1}"));

        Assert.That(migrated.TrySave(migrated.Snapshot), Is.True);
        GuestSnapshot reopened = GuestProfileSession.Open(_directory).Snapshot;
        Assert.That(reopened.Overall.Starts, Is.EqualTo(3));
        Assert.That(reopened.ActiveMatchCheckpointJson, Is.EqualTo("{\"recordingVersion\":1}"));
    }

    [Test]
    public void LateStartsAreIgnoredBeforeAndAfterReloadForResolvedIdentities()
    {
        Guid match = Guid.NewGuid();
        string primary = Path.Combine(_directory, "guest.json");
        _profile.RecordMatchStart(match, MatchDifficulty.Hard);
        _profile.ResolveMatch(match, MatchOutcome.Win, TimeSpan.FromSeconds(2));
        string committed = File.ReadAllText(primary);

        _profile.RecordMatchStart(match, MatchDifficulty.Custom);
        _profile.ResolveMatch(match, MatchOutcome.Loss, TimeSpan.FromSeconds(3));
        GuestProfileSession reopened = GuestProfileSession.Open(_directory);
        reopened.RecordMatchStart(match, MatchDifficulty.Easy);
        reopened.CheckpointMatch(match, TimeSpan.FromSeconds(4));
        reopened.ResolveMatch(match, MatchOutcome.Loss, TimeSpan.FromSeconds(5));

        Assert.That(File.ReadAllText(primary), Is.EqualTo(committed));
        Assert.That((reopened.Snapshot.Overall.Starts, reopened.Snapshot.Wins, reopened.Snapshot.Losses),
            Is.EqualTo((1L, 1L, 0L)));
        Assert.That(reopened.Snapshot.ActiveMatchCheckpointJson, Is.Null);
    }

    [Test]
    public void OnlyTheMostRecentResolvedIdentitiesAreRetained()
    {
        Guid oldest = Guid.NewGuid();
        Guid newest = oldest;
        for (int index = 0; index < 129; index++)
        {
            newest = index == 0 ? oldest : Guid.NewGuid();
            _profile.RecordMatchStart(newest, MatchDifficulty.Custom);
            Assert.That(_profile.Snapshot.Overall.Starts, Is.EqualTo(index + 1),
                $"Start {index + 1}: {_profile.Status}, pending file {_profile.PendingStatus}.");
            _profile.ResolveMatch(newest, MatchOutcome.Loss, TimeSpan.Zero);
            Assert.That(_profile.Snapshot.Overall.Losses, Is.EqualTo(index + 1),
                $"Result {index + 1}: {_profile.Status}, pending file {_profile.PendingStatus}.");
        }

        GuestProfileSession reopened = GuestProfileSession.Open(_directory);
        reopened.RecordMatchStart(newest, MatchDifficulty.Custom);
        Assert.That(reopened.Snapshot.Overall.Starts, Is.EqualTo(129));
        reopened.RecordMatchStart(oldest, MatchDifficulty.Custom);
        Assert.That(reopened.Snapshot.Overall.Starts, Is.EqualTo(130));
        Assert.That(reopened.Snapshot.ActiveMatchCheckpointJson, Does.Contain(oldest.ToString("D")));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void HistoryRejectsDuplicatedOrCurrentlyActiveIdentities(bool useActiveIdentity)
    {
        Guid resolved = Guid.NewGuid();
        Guid active = Guid.NewGuid();
        _profile.RecordMatchStart(resolved, MatchDifficulty.Easy);
        _profile.ResolveMatch(resolved, MatchOutcome.Abandoned, TimeSpan.Zero);
        _profile.RecordMatchStart(active, MatchDifficulty.Hard);

        string primary = Path.Combine(_directory, "guest.json");
        string original = File.ReadAllText(primary);
        string history = $"\"resolvedMatchIds\":[\"{resolved:D}\"]";
        string corrupt = original.Replace(history, useActiveIdentity
            ? $"\"resolvedMatchIds\":[\"{active:D}\"]"
            : $"\"resolvedMatchIds\":[\"{resolved:D}\",\"{resolved:D}\"]");
        Assert.That(corrupt, Is.Not.EqualTo(original));
        File.WriteAllText(primary, corrupt);

        GuestProfileSession reopened = GuestProfileSession.Open(_directory);
        Assert.That(reopened.PrimaryStatus, Is.EqualTo(GuestFileStatus.Invalid));
        Assert.That(reopened.Status, Is.EqualTo(GuestProfileStatus.RecoveredBackup));
        Assert.That(File.ReadAllText(primary), Is.EqualTo(corrupt));
    }

    [Test]
    public void ExistingBreakdownWithoutHistoryKeepsItsRecordedStatistics()
    {
        Record(MatchDifficulty.Hard, MatchOutcome.Win, 7);
        string primary = Path.Combine(_directory, "guest.json");
        string content = File.ReadAllText(primary);
        int history = content.IndexOf("\"resolvedMatchIds\":[", StringComparison.Ordinal);
        int end = content.IndexOf("],", history, StringComparison.Ordinal);
        File.WriteAllText(primary, content.Remove(history, end + 2 - history));

        GuestProfileSession reopened = GuestProfileSession.Open(_directory);
        Assert.That(reopened.Status, Is.EqualTo(GuestProfileStatus.Loaded));
        Assert.That(reopened.Snapshot.GetStatistics(MatchDifficulty.Hard).BestTime, Is.EqualTo(TimeSpan.FromSeconds(7)));
        Assert.That(reopened.Snapshot.Wins, Is.EqualTo(1));
    }

    [Test]
    public void InterruptedResolutionPreservesStageAndRetriesFromTheLastCommitOnce()
    {
        Guid match = Guid.NewGuid();
        string primary = Path.Combine(_directory, "guest.json");
        string stage = primary + ".pending";
        _profile.RecordMatchStart(match, MatchDifficulty.Hard);
        _profile.CheckpointMatch(match, TimeSpan.FromSeconds(5));
        string saved = File.ReadAllText(primary);
        const string InterruptedStage = "{\"schemaVersion\":1,";
        File.WriteAllText(stage, InterruptedStage);

        LogAssert.Expect(LogType.Warning, "Match statistics remain in memory because the guest snapshot could not be saved.");
        _profile.ResolveMatch(match, MatchOutcome.Win, TimeSpan.FromSeconds(9));
        _profile.ResolveMatch(match, MatchOutcome.Win, TimeSpan.FromSeconds(9));
        _profile.RecordMatchStart(match, MatchDifficulty.Hard);
        Assert.That(_profile.MatchStatisticsSnapshot.Overall.Wins, Is.EqualTo(1));
        Assert.That(_profile.MatchStatisticsSnapshot.Overall.Starts, Is.EqualTo(1));
        Assert.That(File.ReadAllText(primary), Is.EqualTo(saved));

        GuestProfileSession readOnly = GuestProfileSession.Open(_directory);
        Assert.That(readOnly.Status, Is.EqualTo(GuestProfileStatus.InterruptedWrite));
        Assert.That(readOnly.MatchStatisticsSnapshot.Overall.Abandonments, Is.EqualTo(1));
        Assert.That(readOnly.MatchStatisticsSnapshot.Overall.ActivePlayTime, Is.EqualTo(TimeSpan.FromSeconds(5)));
        readOnly.ResolveMatch(match, MatchOutcome.Win, TimeSpan.FromSeconds(9));
        readOnly.RecordMatchStart(match, MatchDifficulty.Hard);
        Assert.That(readOnly.MatchStatisticsSnapshot.Overall.Wins, Is.Zero);
        Assert.That(readOnly.MatchStatisticsSnapshot.Overall.Starts, Is.EqualTo(1));
        Assert.That(File.ReadAllText(stage), Is.EqualTo(InterruptedStage));
        Assert.That(File.ReadAllText(primary), Is.EqualTo(saved));

        Assert.That(readOnly.TryRecover(), Is.True);
        Assert.That(File.ReadAllText(Directory.GetFiles(_directory, "guest.json.pending.preserved-*")[0]),
            Is.EqualTo(InterruptedStage));
        GuestProfileSession recovered = GuestProfileSession.Open(_directory);
        recovered.ResolveMatch(match, MatchOutcome.Win, TimeSpan.FromSeconds(9));
        recovered.RecordMatchStart(match, MatchDifficulty.Hard);
        GuestSnapshot snapshot = GuestProfileSession.Open(_directory).Snapshot;
        Assert.That((snapshot.Overall.Starts, snapshot.Wins, snapshot.Overall.Abandonments), Is.EqualTo((1L, 0L, 1L)));
        Assert.That(snapshot.Overall.ActivePlayTime, Is.EqualTo(TimeSpan.FromSeconds(5)));
    }

    [Test]
    public void InvalidInputsPreserveTheLastCommitAndDoNotDisableLaterWrites()
    {
        string primary = Path.Combine(_directory, "guest.json");
        string original = File.ReadAllText(primary);
        GuestSnapshot malformed = GuestSnapshotRules.WithCheckpoint(_profile.Snapshot, "[invalid");
        LogAssert.Expect(LogType.Warning, InvalidStatisticsWarning);
        Assert.That(_profile.TrySave(malformed), Is.False);
        Assert.That(_profile.CanSave, Is.True);
        Assert.That(File.ReadAllText(primary), Is.EqualTo(original));
        Assert.That(File.Exists(primary + ".pending"), Is.False);

        Guid match = Guid.NewGuid();
        LogAssert.Expect(LogType.Warning, InvalidStatisticsWarning);
        _profile.RecordMatchStart(match, (MatchDifficulty)(-1));
        Assert.That(File.ReadAllText(primary), Is.EqualTo(original));
        _profile.RecordMatchStart(match, MatchDifficulty.Easy);
        string started = File.ReadAllText(primary);
        LogAssert.Expect(LogType.Warning, InvalidStatisticsWarning);
        _profile.CheckpointMatch(match, TimeSpan.FromTicks(-1));
        LogAssert.Expect(LogType.Warning, InvalidStatisticsWarning);
        _profile.ResolveMatch(match, MatchOutcome.Win, TimeSpan.FromTicks(-1));
        LogAssert.Expect(LogType.Warning, InvalidStatisticsWarning);
        _profile.ResolveMatch(match, (MatchOutcome)99, TimeSpan.Zero);
        Assert.That(File.ReadAllText(primary), Is.EqualTo(started));
        Assert.That(_profile.MatchStatisticsSnapshot, Is.SameAs(_profile.Snapshot));
        _profile.ResolveMatch(match, MatchOutcome.Win, TimeSpan.Zero);
        Assert.That(GuestProfileSession.Open(_directory).Snapshot.Wins, Is.EqualTo(1));
    }

    [Test]
    public void AccumulatedTimeAllowsTheExactBoundaryAndRejectsOneTickMore()
    {
        string primary = Path.Combine(_directory, "guest.json");
        Guid first = Guid.NewGuid();
        _profile.RecordMatchStart(first, MatchDifficulty.Easy);
        _profile.ResolveMatch(first, MatchOutcome.Win, TimeSpan.FromTicks(long.MaxValue - 1));

        Guid second = Guid.NewGuid();
        _profile.RecordMatchStart(second, MatchDifficulty.Hard);
        _profile.CheckpointMatch(second, TimeSpan.FromTicks(1));
        string checkpoint = File.ReadAllText(primary);
        LogAssert.Expect(LogType.Warning, InvalidStatisticsWarning);
        _profile.CheckpointMatch(second, TimeSpan.FromTicks(2));
        LogAssert.Expect(LogType.Warning, InvalidStatisticsWarning);
        _profile.ResolveMatch(second, MatchOutcome.Win, TimeSpan.FromTicks(2));
        Assert.That(File.ReadAllText(primary), Is.EqualTo(checkpoint));
        Assert.That(_profile.MatchStatisticsSnapshot, Is.SameAs(_profile.Snapshot));

        GuestProfileSession reopened = GuestProfileSession.Open(_directory);
        Assert.That(reopened.Snapshot.Overall.ActivePlayTime, Is.EqualTo(TimeSpan.MaxValue));
        Assert.That(reopened.Snapshot.Overall.Abandonments, Is.EqualTo(1));
        Assert.That(reopened.Snapshot.ActiveMatchCheckpointJson, Is.Null);
    }

    [TestCase("-1")]
    [TestCase("9223372036854775808")]
    [TestCase("1")]
    public void NonRepresentableOrUnattributedTimeIsRejectedAndPreserved(string ticks)
    {
        string primary = Path.Combine(_directory, "guest.json");
        string original = File.ReadAllText(primary);
        string field = "\"activePlayTicks\":0";
        int index = original.IndexOf(field, StringComparison.Ordinal);
        string corrupt = original.Remove(index, field.Length).Insert(index, $"\"activePlayTicks\":{ticks}");
        File.WriteAllText(primary, corrupt);
        GuestProfileSession reopened = GuestProfileSession.Open(_directory);
        Assert.That(reopened.PrimaryStatus, Is.EqualTo(GuestFileStatus.Invalid));
        Assert.That(reopened.TrySave(reopened.Snapshot), Is.False);
        Assert.That(File.ReadAllText(primary), Is.EqualTo(corrupt));
        Assert.That(File.Exists(primary + ".pending"), Is.False);
    }

    [Test]
    public void AnOverflowingSavedCheckpointLeavesTheOriginalAndUsesTheBackup()
    {
        string primary = Path.Combine(_directory, "guest.json");
        Guid first = Guid.NewGuid();
        _profile.RecordMatchStart(first, MatchDifficulty.Easy);
        _profile.ResolveMatch(first, MatchOutcome.Win, TimeSpan.MaxValue);
        _profile.RecordMatchStart(Guid.NewGuid(), MatchDifficulty.Hard);
        string original = File.ReadAllText(primary);
        string corrupt = original.Replace("\"elapsedTicks\":0", "\"elapsedTicks\":1");
        Assert.That(corrupt, Is.Not.EqualTo(original));
        File.WriteAllText(primary, corrupt);
        string backup = File.ReadAllText(primary + ".bak");

        GuestProfileSession reopened = GuestProfileSession.Open(_directory);
        Assert.That(reopened.PrimaryStatus, Is.EqualTo(GuestFileStatus.Invalid));
        Assert.That(reopened.Status, Is.EqualTo(GuestProfileStatus.RecoveredBackup));
        Assert.That(reopened.Snapshot.Overall.ActivePlayTime, Is.EqualTo(TimeSpan.MaxValue));
        Assert.That(File.ReadAllText(primary), Is.EqualTo(corrupt));
        Assert.That(File.ReadAllText(primary + ".bak"), Is.EqualTo(backup));
    }

    [Test]
    public void TimerIgnoresInvalidFrameDeltasAndSaturatesOnOverflow()
    {
        GameTimer timer = new GameTimer();
        timer.Start();
        timer.Update(1f);
        timer.Update(-1f);
        timer.Update(float.NaN);
        timer.Update(float.PositiveInfinity);
        Assert.That(timer.Elapsed, Is.EqualTo(TimeSpan.FromSeconds(1)));
        timer.Update(float.MaxValue);
        timer.Update(1f);
        Assert.That(timer.Elapsed, Is.EqualTo(TimeSpan.MaxValue));
    }

    [Test]
    public void TimerIgnoresSuspendedTimeAndResumeFrame()
    {
        GameTimer timer = new GameTimer();
        timer.Start();
        timer.Update(2);
        timer.SetSuspended(true);
        timer.Update(60);
        Assert.That(timer.IsRunning, Is.False);
        Assert.That(timer.Elapsed, Is.EqualTo(TimeSpan.FromSeconds(2)));
        timer.SetSuspended(false);
        timer.Update(30);
        timer.Update(1);
        Assert.That(timer.IsRunning, Is.True);
        Assert.That(timer.Elapsed, Is.EqualTo(TimeSpan.FromSeconds(3)));
    }

    private void Record(MatchDifficulty difficulty, MatchOutcome outcome, int seconds)
    {
        Guid match = Guid.NewGuid();
        _profile.RecordMatchStart(match, difficulty);
        Assert.That(_profile.Snapshot.ActiveMatchCheckpointJson, Does.Contain(match.ToString("D")),
            $"Start {difficulty}: {_profile.Status}, pending file {_profile.PendingStatus}.");
        _profile.ResolveMatch(match, outcome, TimeSpan.FromSeconds(seconds));
        Assert.That(_profile.Snapshot.ActiveMatchCheckpointJson, Is.Null,
            $"Result {difficulty}/{outcome}: {_profile.Status}, pending file {_profile.PendingStatus}.");
    }
}
