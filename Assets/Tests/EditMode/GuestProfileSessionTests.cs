using System;
using System.IO;
using Minesweeper.Persistence;
using NUnit.Framework;

public sealed class GuestProfileSessionTests
{
    private string _directory;
    private string Primary => Path.Combine(_directory, "guest.json");
    private string Backup => Primary + ".bak";
    private string Stage => Primary + ".pending";
    private static readonly MatchConfiguration SavedConfiguration =
        new MatchConfiguration(MatchDifficulty.Custom, LegacyThemeIds.Space, 6, 7, 12);

    [Test]
    public void PendingBoardAndStatisticsPublishTogetherAndResolveOnce()
    {
        GuestProfileSession profile = GuestProfileSession.Open(_directory);
        Guid matchId = Guid.NewGuid();
        for (int index = 0; index < 129; index++)
        {
            Guid oldMatch = Guid.NewGuid();
            profile.RecordMatchStart(oldMatch, MatchDifficulty.Easy);
            profile.ResolveMatch(oldMatch, MatchOutcome.Loss, TimeSpan.Zero);
        }

        Assert.That(profile.TryCreatePendingMatch(Pending(matchId)), Is.True);
        GuestProfileSession restored = GuestProfileSession.Open(_directory);
        Assert.That(restored.PendingMatch.FlagIndices, Is.EqualTo(new[] { 41 }));
        Assert.That(restored.Snapshot.Overall.Starts, Is.EqualTo(129));
        Assert.That(restored.TrySavePendingMatch(Pending(matchId, started: true)), Is.True);

        restored = GuestProfileSession.Open(_directory);
        Assert.That(restored.PendingMatch.MatchId, Is.EqualTo(matchId));
        Assert.That(restored.PendingMatch.StatisticsStarted, Is.True);
        Assert.That(restored.PendingMatch.Elapsed.Ticks, Is.EqualTo(20));
        Assert.That(Board.Restore(restored.PendingMatch).RevealedCellsCount, Is.EqualTo(1));
        restored.RecordMatchStart(matchId, MatchDifficulty.Custom);
        Assert.That(restored.TrySavePendingMatch(Pending(matchId, started: true, ticks: 40)), Is.True);
        Assert.That(restored.Snapshot.Overall.Starts, Is.EqualTo(130));
        GuestSnapshot beforeResolution = restored.Snapshot;
        Assert.That(restored.TryResolvePendingMatch(matchId, MatchOutcome.Win, TimeSpan.FromTicks(50)), Is.True);
        Assert.That(restored.TrySave(beforeResolution), Is.False);

        restored = GuestProfileSession.Open(_directory);
        Assert.That(restored.PendingMatch, Is.Null);
        Assert.That(restored.Snapshot.ActiveMatchCheckpointJson, Is.Null);
        Assert.That(restored.TryResolvePendingMatch(matchId, MatchOutcome.Win, TimeSpan.FromTicks(50)), Is.False);
        Assert.That(restored.Snapshot.Overall.Starts, Is.EqualTo(130));
        Assert.That(restored.Snapshot.Overall.Wins, Is.EqualTo(1));
        Assert.That(restored.Snapshot.Overall.ActivePlayTime.Ticks, Is.EqualTo(50));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void DiscardCountsOnlyStartedPlay(bool started)
    {
        GuestProfileSession profile = GuestProfileSession.Open(_directory);
        Guid id = Guid.NewGuid();
        Assert.That(profile.TryCreatePendingMatch(Pending(id)), Is.True);
        if (started)
        {
            Assert.That(profile.TrySavePendingMatch(Pending(id, started: true)), Is.True);
        }

        Assert.That(GuestProfileSession.Open(_directory).TryDiscardPendingMatch(id), Is.True);
        profile = GuestProfileSession.Open(_directory);
        Assert.That(profile.TryDiscardPendingMatch(id), Is.False);
        Assert.That(profile.PendingMatch, Is.Null);
        Assert.That(profile.Snapshot.Overall.Abandonments, Is.EqualTo(started ? 1 : 0));
    }

    [Test]
    public void OpeningWinCommitsStartAndResultInOneRevision()
    {
        GuestProfileSession profile = GuestProfileSession.Open(_directory);
        Guid id = Guid.NewGuid();
        Assert.That(profile.TryCreatePendingMatch(Pending(id)), Is.True);
        Assert.That(profile.TryResolvePendingMatch(id, MatchOutcome.Win, TimeSpan.Zero), Is.True);
        profile = GuestProfileSession.Open(_directory);
        Assert.That(profile.PendingMatch, Is.Null);
        Assert.That(profile.Snapshot.Overall.Starts, Is.EqualTo(1));
        Assert.That(profile.Snapshot.Overall.Wins, Is.EqualTo(1));
    }

    [Test]
    public void InterruptedStartCanBeRetriedButIsNeverPromotedOnReload()
    {
        GuestProfileSession profile = GuestProfileSession.Open(_directory);
        Guid id = Guid.NewGuid();
        Assert.That(profile.TryCreatePendingMatch(Pending(id)), Is.True);
        string committed = File.ReadAllText(Primary);
        File.WriteAllText(Stage, committed);
        Assert.That(profile.TrySavePendingMatch(Pending(id, started: true)), Is.False);
        Assert.That(profile.HasTemporaryProgress, Is.True);
        Assert.That(profile.PendingMatch.HasStarted, Is.True);
        Assert.That(profile.Snapshot.Overall.Starts, Is.Zero);
        Assert.That(GuestProfileSession.Open(_directory).PendingMatch.HasStarted, Is.False);
        Assert.That(File.ReadAllText(Primary), Is.EqualTo(committed));
        Assert.That(File.ReadAllText(Stage), Is.EqualTo(committed));
        Assert.That(profile.TryRecover(), Is.True);
        Assert.That(profile.TrySave(profile.MatchStatisticsSnapshot), Is.True);
        Assert.That(GuestProfileSession.Open(_directory).Snapshot.Overall.Starts, Is.EqualTo(1));
        Assert.That(Directory.GetFiles(_directory, "guest.json.pending.preserved-*"), Has.Length.EqualTo(1));
    }

    [Test]
    public void ConflictingPendingWriteCannotReplaceTheConfirmedBoard()
    {
        GuestProfileSession profile = GuestProfileSession.Open(_directory);
        Guid id = Guid.NewGuid();
        Assert.That(profile.TryCreatePendingMatch(Pending(id)), Is.True);
        GuestProfileSession stale = GuestProfileSession.Open(_directory);
        Assert.That(profile.TrySavePendingMatch(Pending(id, started: true, ticks: 40)), Is.True);
        Assert.That(stale.TrySavePendingMatch(Pending(id, started: true, ticks: 20)), Is.False);
        Assert.That(stale.Status, Is.EqualTo(GuestProfileStatus.WriteConflict));
        Assert.That(stale.TryRecover(), Is.True);
        Assert.That(stale.HasTemporaryProgress, Is.False);
        Assert.That(stale.PendingMatch.Elapsed.Ticks, Is.EqualTo(40));
        Assert.That(stale.Snapshot.Overall.Starts, Is.EqualTo(1));
        Assert.That(File.Exists(Stage), Is.False);
    }

    [Test]
    public void FailedResolutionKeepsConfirmedBoardUntilRecoveryPublishesResult()
    {
        GuestProfileSession profile = GuestProfileSession.Open(_directory);
        Guid id = Guid.NewGuid();
        Assert.That(profile.TryCreatePendingMatch(Pending(id)), Is.True);
        Assert.That(profile.TrySavePendingMatch(Pending(id, started: true)), Is.True);
        string committed = File.ReadAllText(Primary);
        File.WriteAllText(Stage, "{");

        Assert.That(profile.TryResolvePendingMatch(id, MatchOutcome.Loss, TimeSpan.FromTicks(25)), Is.False);
        Assert.That(profile.PendingMatch, Is.Null);
        Assert.That(profile.MatchStatisticsSnapshot.Overall.Losses, Is.EqualTo(1));
        Assert.That(profile.Snapshot.Overall.Losses, Is.Zero);
        Assert.That(File.ReadAllText(Primary), Is.EqualTo(committed));
        Assert.That(GuestProfileSession.Open(_directory).PendingMatch.MatchId, Is.EqualTo(id));

        Assert.That(profile.TryRecover(), Is.True);
        Assert.That(profile.TrySave(profile.MatchStatisticsSnapshot), Is.True);
        profile = GuestProfileSession.Open(_directory);
        Assert.That(profile.PendingMatch, Is.Null);
        Assert.That(profile.TryResolvePendingMatch(id, MatchOutcome.Loss, TimeSpan.FromTicks(25)), Is.False);
        Assert.That(profile.Snapshot.Overall.Losses, Is.EqualTo(1));
    }

    [TestCase("\"generationVersion\":1", "\"generationVersion\":2", GuestFileStatus.IncompatibleVersion)]
    [TestCase("\"generationVersion\":1", "\"generationVersion\":0", GuestFileStatus.Invalid)]
    [TestCase("\"elapsedTicks\":20,\"mode\"", "\"elapsedTicks\":21,\"mode\"", GuestFileStatus.Invalid)]
    [TestCase("\"statisticsStarted\":true", "\"statisticsStarted\":false", GuestFileStatus.Invalid)]
    [TestCase("\"flags\":[41]", "\"flags\":[0]", GuestFileStatus.Invalid)]
    [TestCase("\"difficulty\":3,\"theme\"", "\"difficulty\":0,\"theme\"", GuestFileStatus.Invalid)]
    public void InvalidPendingDataPreservesBothPrimaryAndRecoverableBackup(
        string field, string replacement, GuestFileStatus status)
    {
        GuestProfileSession profile = GuestProfileSession.Open(_directory);
        Guid id = Guid.NewGuid();
        Assert.That(profile.TryCreatePendingMatch(Pending(id)), Is.True);
        Assert.That(profile.TrySavePendingMatch(Pending(id, started: true)), Is.True);
        string content = File.ReadAllText(Primary);
        Assert.That(content, Does.Contain(field));
        string invalid = content.Replace(field, replacement);
        string backup = File.ReadAllText(Backup);
        File.WriteAllText(Primary, invalid);

        profile = GuestProfileSession.Open(_directory);
        Assert.That(profile.PrimaryStatus, Is.EqualTo(status));
        Assert.That(profile.PendingMatch.MatchId, Is.EqualTo(id));
        Assert.That(profile.PendingMatch.HasStarted, Is.False);
        Assert.That(profile.TryRecover(), Is.False);
        Assert.That(File.ReadAllText(Primary), Is.EqualTo(invalid));
        Assert.That(File.ReadAllText(Backup), Is.EqualTo(backup));
    }

    [Test]
    public void OpaqueLegacyCheckpointRemainsAvailableAfterPlayingANewMatch()
    {
        GuestProfileSession profile = GuestProfileSession.Open(_directory);
        string legacy = File.ReadAllText(Primary).Replace("\"schemaVersion\":2", "\"schemaVersion\":1")
            .Replace(",\"pendingMatch\":null", string.Empty)
            .Replace("\"activeMatchCheckpoint\":null", "\"activeMatchCheckpoint\":{\"seed\":123}");
        File.WriteAllText(Primary, legacy);
        profile = GuestProfileSession.Open(_directory);
        Assert.That(profile.Snapshot.Overall.Abandonments, Is.Zero);
        Guid id = Guid.NewGuid();
        Assert.That(profile.TryCreatePendingMatch(Pending(id)), Is.True);
        Assert.That(profile.TrySavePendingMatch(Pending(id, started: true)), Is.True);
        Assert.That(profile.TryDiscardPendingMatch(id), Is.True);
        Assert.That(File.ReadAllText(Primary), Does.Contain("\"legacyCheckpoint\":{\"seed\":123}"));
    }

    [Test]
    public void LegacyStatisticsCheckpointReconcilesOnceWithoutInventingABoard()
    {
        GuestProfileSession profile = GuestProfileSession.Open(_directory);
        Guid id = Guid.NewGuid();
        profile.RecordMatchStart(id, MatchDifficulty.Easy);
        profile.CheckpointMatch(id, TimeSpan.FromTicks(30));
        string legacy = File.ReadAllText(Primary).Replace("\"schemaVersion\":2", "\"schemaVersion\":1")
            .Replace(",\"pendingMatch\":null", string.Empty);
        File.WriteAllText(Primary, legacy);

        profile = GuestProfileSession.Open(_directory);
        Assert.That(profile.PendingMatch, Is.Null);
        Assert.That(profile.Snapshot.Overall.Starts, Is.EqualTo(1));
        Assert.That(profile.Snapshot.Overall.Abandonments, Is.EqualTo(1));
        Assert.That(profile.Snapshot.Overall.ActivePlayTime.Ticks, Is.EqualTo(30));
        Assert.That(File.ReadAllText(Backup), Is.EqualTo(legacy));
        Assert.That(GuestProfileSession.Open(_directory).Snapshot.Overall.Abandonments, Is.EqualTo(1));
    }

    [Test]
    public void MissingBoardCannotBeReconciledAsALegacyStatisticsCheckpoint()
    {
        GuestProfileSession profile = GuestProfileSession.Open(_directory);
        Guid id = Guid.NewGuid();
        Assert.That(profile.TryCreatePendingMatch(Pending(id)), Is.True);
        Assert.That(profile.TrySavePendingMatch(Pending(id, started: true)), Is.True);
        string content = File.ReadAllText(Primary);
        int pendingStart = content.IndexOf(",\"pendingMatch\":", StringComparison.Ordinal);
        string missingBoard = content.Substring(0, pendingStart) + ",\"pendingMatch\":null}";
        File.WriteAllText(Primary, missingBoard);

        profile = GuestProfileSession.Open(_directory);
        Assert.That(profile.PrimaryStatus, Is.EqualTo(GuestFileStatus.Invalid));
        Assert.That(profile.Snapshot.Overall.Abandonments, Is.Zero);
        Assert.That(File.ReadAllText(Primary), Is.EqualTo(missingBoard));
    }

    [Test]
    public void CheckpointIdentityMustMatchPendingBoard()
    {
        GuestProfileSession profile = GuestProfileSession.Open(_directory);
        Guid id = Guid.NewGuid();
        Assert.That(profile.TryCreatePendingMatch(Pending(id)), Is.True);
        Assert.That(profile.TrySavePendingMatch(Pending(id, started: true)), Is.True);
        string content = File.ReadAllText(Primary);
        int checkpointId = content.IndexOf(id.ToString("D"), StringComparison.Ordinal);
        string mismatch = content.Remove(checkpointId, 36).Insert(checkpointId, Guid.NewGuid().ToString("D"));
        File.WriteAllText(Primary, mismatch);

        profile = GuestProfileSession.Open(_directory);
        Assert.That(profile.PrimaryStatus, Is.EqualTo(GuestFileStatus.Invalid));
        Assert.That(profile.PendingMatch.MatchId, Is.EqualTo(id));
        Assert.That(File.ReadAllText(Primary), Is.EqualTo(mismatch));
    }

    private static SavedMatchState Pending(Guid id, bool started = false, long ticks = 20)
    {
        return new SavedMatchState(SavedMatchState.CurrentSchemaVersion, id, SavedConfiguration, 0,
            Board.GenerationVersion, started ? (0, 0) : ((int, int)?)null, started ? ticks : 0,
            CellInteractionMode.Question, started, started ? new[] { 0 } : Array.Empty<int>(),
            new[] { 41 }, new[] { 40 });
    }

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine("Temp", "GuestProfileTests", Guid.NewGuid().ToString("N"));
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Test]
    public void MissingStoreCreatesAndRestoresAnAnonymousIdentity()
    {
        DateTime before = DateTime.UtcNow;
        GuestProfileSession first = GuestProfileSession.Open(_directory);
        GuestProfileSession reopened = GuestProfileSession.Open(_directory);

        Assert.That(first.Status, Is.EqualTo(GuestProfileStatus.Created));
        Assert.That(reopened.Status, Is.EqualTo(GuestProfileStatus.Loaded));
        Assert.That(first.Snapshot.GuestId, Is.Not.EqualTo(Guid.Empty));
        Assert.That(GuestSnapshotRules.CreateGuest().GuestId, Is.Not.EqualTo(first.Snapshot.GuestId));
        Assert.That(first.Snapshot.CreatedUtc.Kind, Is.EqualTo(DateTimeKind.Utc));
        Assert.That(first.Snapshot.CreatedUtc, Is.InRange(before, DateTime.UtcNow));
        Assert.That(reopened.Snapshot.GuestId, Is.EqualTo(first.Snapshot.GuestId));
        Assert.That(reopened.Snapshot.CreatedUtc, Is.EqualTo(first.Snapshot.CreatedUtc));
        Assert.That(reopened.Snapshot.CompletedMatches, Is.Zero);
        Assert.That(reopened.Snapshot.ActiveMatchCheckpointJson, Is.Null);
    }

    [TestCase("not json", GuestFileStatus.Invalid)]
    [TestCase("{\"schemaVersion\":3}", GuestFileStatus.IncompatibleVersion)]
    [TestCase("{\"schemaVersion\":1,\"guestId\":", GuestFileStatus.Invalid)]
    public void UnreadablePrimarySurvivesRepeatedAutosaveAttempts(string data, GuestFileStatus status)
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(Primary, data);
        File.WriteAllText(Backup, "previous unreadable backup");

        GuestProfileSession session = GuestProfileSession.Open(_directory);

        Assert.That(session.Status, Is.EqualTo(GuestProfileStatus.Temporary));
        Assert.That(session.PrimaryStatus, Is.EqualTo(status));
        Assert.That(session.BackupStatus, Is.EqualTo(GuestFileStatus.Invalid));
        Assert.That(session.TrySave(session.Snapshot), Is.False);
        Assert.That(session.TrySave(GuestSnapshotRules.RecordCompletedMatch(session.Snapshot, true)), Is.False);
        Assert.That(File.ReadAllText(Primary), Is.EqualTo(data));
        Assert.That(File.ReadAllText(Backup), Is.EqualTo("previous unreadable backup"));
        Assert.That(File.Exists(Stage), Is.False);
    }

    [TestCase("\"guestId\":\"", "\"guestId\":\"invalid-")]
    [TestCase("\"createdUtc\":\"", "\"createdUtc\":\"invalid-")]
    [TestCase("\"statistics\":", "\"statisticsMissing\":")]
    [TestCase("\"wins\":0", "\"wins\":1")]
    [TestCase("\"losses\":0", "\"losses\":-1")]
    [TestCase("\"completedMatches\":0", "\"completedMatches\":\"0\"")]
    [TestCase("\"activeMatchCheckpoint\":null", "\"activeMatchCheckpoint\":123")]
    public void InvalidProfileStatisticsOrCheckpointShapeRejectsTheWholeSnapshot(string field, string invalidField)
    {
        GuestProfileSession.Open(_directory);
        string content = File.ReadAllText(Primary);
        Assert.That(content, Does.Contain(field));
        File.WriteAllText(Primary, content.Replace(field, invalidField));

        Assert.That(GuestProfileSession.Open(_directory).PrimaryStatus, Is.EqualTo(GuestFileStatus.Invalid));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ReplacementCommitsAllFieldsAndRecoversVerifiedBackupReadOnly(bool deletePrimary)
    {
        GuestProfileSession session = GuestProfileSession.Open(_directory);
        const string Checkpoint = "{\"seed\":123}";
        GuestSnapshot first = GuestSnapshotRules.WithCheckpoint(
            GuestSnapshotRules.RecordCompletedMatch(session.Snapshot, true), Checkpoint);

        Assert.That(session.TrySave(first), Is.True);
        string firstContent = File.ReadAllText(Primary);
        GuestSnapshot second = GuestSnapshotRules.RecordCompletedMatch(first, false);
        Assert.That(session.TrySave(second), Is.True);
        Assert.That(File.ReadAllText(Backup), Is.EqualTo(firstContent));
        Assert.That(File.Exists(Stage), Is.False);

        GuestSnapshot loaded = GuestProfileSession.Open(_directory).Snapshot;
        Assert.That(loaded.CompletedMatches, Is.EqualTo(2));
        Assert.That(loaded.Wins, Is.EqualTo(1));
        Assert.That(loaded.Losses, Is.EqualTo(1));
        Assert.That(loaded.ActiveMatchCheckpointJson, Is.Null);

        if (deletePrimary)
        {
            File.Delete(Primary);
        }
        else
        {
            File.WriteAllText(Primary, "{\"schemaVersion\":3}");
        }

        GuestProfileSession recovered = GuestProfileSession.Open(_directory);
        Assert.That(recovered.Status, Is.EqualTo(GuestProfileStatus.RecoveredBackup));
        Assert.That(recovered.PrimaryStatus,
            Is.EqualTo(deletePrimary ? GuestFileStatus.Missing : GuestFileStatus.IncompatibleVersion));
        Assert.That(recovered.Snapshot.GuestId, Is.EqualTo(first.GuestId));
        Assert.That(recovered.Snapshot.CreatedUtc, Is.EqualTo(first.CreatedUtc));
        Assert.That(recovered.Snapshot.CompletedMatches, Is.EqualTo(1));
        Assert.That(recovered.Snapshot.ActiveMatchCheckpointJson, Is.EqualTo(Checkpoint));
        Assert.That(recovered.TryRecover(), Is.False);
        Assert.That(recovered.TrySave(recovered.Snapshot), Is.False);
        Assert.That(File.ReadAllText(Backup), Is.EqualTo(firstContent));
        Assert.That(File.Exists(Primary), Is.EqualTo(!deletePrimary));
        if (!deletePrimary)
        {
            Assert.That(File.ReadAllText(Primary), Is.EqualTo("{\"schemaVersion\":3}"));
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void InterruptedStageIsPreservedWithoutPromotingUncommittedData(bool completeStage)
    {
        GuestProfileSession session = GuestProfileSession.Open(_directory);
        string committed = File.ReadAllText(Primary);
        string pending = committed.Substring(0, 20);
        if (completeStage)
        {
            string sibling = Path.Combine(_directory, "staged-fixture");
            Directory.CreateDirectory(sibling);
            File.WriteAllText(Path.Combine(sibling, "guest.json"), committed);
            GuestProfileSession other = GuestProfileSession.Open(sibling);
            Assert.That(other.TrySave(GuestSnapshotRules.RecordCompletedMatch(other.Snapshot, true)), Is.True);
            pending = File.ReadAllText(Path.Combine(sibling, "guest.json"));
        }

        File.WriteAllText(Stage, pending);
        Assert.That(session.TrySave(GuestSnapshotRules.RecordCompletedMatch(session.Snapshot, false)), Is.False);
        Assert.That(session.Status, Is.EqualTo(GuestProfileStatus.InterruptedWrite));

        GuestProfileSession reopened = GuestProfileSession.Open(_directory);
        Assert.That(reopened.Status, Is.EqualTo(GuestProfileStatus.InterruptedWrite));
        Assert.That(reopened.PendingStatus, Is.EqualTo(completeStage ? GuestFileStatus.Valid : GuestFileStatus.Invalid));
        Assert.That(reopened.Snapshot.GuestId, Is.EqualTo(session.Snapshot.GuestId));
        Assert.That(reopened.Snapshot.CompletedMatches, Is.Zero);
        Assert.That(reopened.TrySave(reopened.Snapshot), Is.False);
        Assert.That(File.ReadAllText(Primary), Is.EqualTo(committed));
        Assert.That(File.ReadAllText(Stage), Is.EqualTo(pending));

        Assert.That(reopened.TryRecover(), Is.True);
        Assert.That(reopened.PendingStatus, Is.EqualTo(GuestFileStatus.Missing));
        Assert.That(File.Exists(Stage), Is.False);
        Assert.That(File.ReadAllText(Directory.GetFiles(_directory, "guest.json.pending.preserved-*")[0]), Is.EqualTo(pending));
        Assert.That(File.ReadAllText(Primary), Is.EqualTo(committed));
        Assert.That(reopened.TrySave(GuestSnapshotRules.RecordCompletedMatch(reopened.Snapshot, false)), Is.True);
        Assert.That(GuestProfileSession.Open(_directory).Snapshot.Losses, Is.EqualTo(1));
    }

    [Test]
    public void InterruptionBeforeFirstCommitLeavesAnInMemoryGuest()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(Stage, "{");

        GuestProfileSession session = GuestProfileSession.Open(_directory);

        Assert.That(session.Status, Is.EqualTo(GuestProfileStatus.Temporary));
        Assert.That(session.HasInterruptedWrite, Is.True);
        Assert.That(session.Snapshot.GuestId, Is.Not.EqualTo(Guid.Empty));
        Assert.That(session.TrySave(session.Snapshot), Is.False);
        Assert.That(File.Exists(Primary), Is.False);
        Assert.That(File.ReadAllText(Stage), Is.EqualTo("{"));
    }

    [Test]
    public void AStaleWriterPreservesTheLatestCommitAndItsBackup()
    {
        GuestProfileSession first = GuestProfileSession.Open(_directory);
        GuestProfileSession stale = GuestProfileSession.Open(_directory);
        Assert.That(first.TrySave(GuestSnapshotRules.RecordCompletedMatch(first.Snapshot, true)), Is.True);
        string primary = File.ReadAllText(Primary);
        string backup = File.ReadAllText(Backup);

        GuestSnapshot rejected = GuestSnapshotRules.RecordCompletedMatch(stale.Snapshot, false);
        Assert.That(stale.TrySave(rejected), Is.False);
        Assert.That(stale.Status, Is.EqualTo(GuestProfileStatus.WriteConflict));
        Assert.That(stale.PendingStatus, Is.EqualTo(GuestFileStatus.Missing));
        Assert.That(stale.Snapshot.Wins, Is.Zero);
        Assert.That(File.ReadAllText(Primary), Is.EqualTo(primary));
        Assert.That(File.ReadAllText(Backup), Is.EqualTo(backup));
        Assert.That(File.Exists(Stage), Is.False);

        Assert.That(stale.TryRecover(), Is.True);
        Assert.That(stale.Snapshot.Wins, Is.EqualTo(1));
        Assert.That(stale.TrySave(rejected), Is.False, "The rejected branch cannot be replayed over the current commit.");
        Assert.That(stale.TrySave(GuestSnapshotRules.RecordCompletedMatch(stale.Snapshot, false)), Is.True);
        GuestSnapshot saved = GuestProfileSession.Open(_directory).Snapshot;
        Assert.That((saved.Wins, saved.Losses), Is.EqualTo((1L, 1L)));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void RecoveryArchivesIncompatibleOrDivergentBackup(bool validDivergentHistory)
    {
        GuestProfileSession session = GuestProfileSession.Open(_directory);
        string original = File.ReadAllText(Primary);
        Assert.That(session.TrySave(GuestSnapshotRules.RecordCompletedMatch(session.Snapshot, true)), Is.True);
        string divergent = validDivergentHistory ? File.ReadAllText(Primary) : "{\"schemaVersion\":3}";
        File.WriteAllText(Primary, original);
        File.WriteAllText(Backup, divergent);

        GuestProfileSession readOnly = GuestProfileSession.Open(_directory);
        Assert.That(readOnly.Status, Is.EqualTo(GuestProfileStatus.PreservedHistory));
        Assert.That(readOnly.BackupStatus,
            Is.EqualTo(validDivergentHistory ? GuestFileStatus.Valid : GuestFileStatus.IncompatibleVersion));
        Assert.That(readOnly.TrySave(readOnly.Snapshot), Is.False);
        Assert.That(File.ReadAllText(Backup), Is.EqualTo(divergent));

        Assert.That(readOnly.TryRecover(), Is.True);
        Assert.That(File.ReadAllText(Directory.GetFiles(_directory, "guest.json.bak.preserved-*")[0]), Is.EqualTo(divergent));
        Assert.That(readOnly.TrySave(GuestSnapshotRules.RecordCompletedMatch(readOnly.Snapshot, false)), Is.True);
        Assert.That(File.ReadAllText(Backup), Is.EqualTo(original));
        Assert.That(GuestProfileSession.Open(_directory).Snapshot.Wins, Is.Zero);
    }

    [TestCase("guest.json")]
    [TestCase("guest.json.bak")]
    [Platform("Win")]
    public void ReplacementUnderPersistentReadLockPreservesBothCommitsAndTheStage(string lockedFile)
    {
        GuestProfileSession session = GuestProfileSession.Open(_directory);
        Assert.That(session.TrySave(GuestSnapshotRules.RecordCompletedMatch(session.Snapshot, true)), Is.True);
        string primary = File.ReadAllText(Primary);
        string backup = File.ReadAllText(Backup);
        GuestSnapshot next = GuestSnapshotRules.RecordCompletedMatch(session.Snapshot, false);

        using (File.Open(Path.Combine(_directory, lockedFile), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.That(session.TrySave(next), Is.False);
            Assert.That(session.Status, Is.EqualTo(GuestProfileStatus.StorageUnavailable));
            Assert.That(session.PendingStatus, Is.EqualTo(GuestFileStatus.Valid));
            Assert.That(File.ReadAllText(Primary), Is.EqualTo(primary));
            Assert.That(File.ReadAllText(Backup), Is.EqualTo(backup));
        }

        string staged = File.ReadAllText(Stage);
        GuestProfileSession reopened = GuestProfileSession.Open(_directory);
        Assert.That(reopened.Status, Is.EqualTo(GuestProfileStatus.InterruptedWrite));
        Assert.That(reopened.Snapshot.Overall.Losses, Is.Zero);
        Assert.That(session.TryRecover(), Is.True);
        Assert.That(File.ReadAllText(Directory.GetFiles(_directory, "guest.json.pending.preserved-*")[0]),
            Is.EqualTo(staged));
        Assert.That(session.TrySave(next), Is.True);
        Assert.That(GuestProfileSession.Open(_directory).Snapshot.Overall.Losses, Is.EqualTo(1));
    }

    [TestCase("guest.json")]
    [TestCase("guest.json.lock")]
    public void ATransientFileLockAllowsRetryWithoutChangingTheCommittedSnapshot(string lockedFile)
    {
        GuestProfileSession session = GuestProfileSession.Open(_directory);
        GuestSnapshot next = GuestSnapshotRules.RecordCompletedMatch(session.Snapshot, true);
        string original = File.ReadAllText(Primary);
        using (FileStream other = File.Open(Path.Combine(_directory, lockedFile), FileMode.Open, FileAccess.ReadWrite,
            FileShare.None))
        {
            Assert.That(session.TrySave(next), Is.False);
            Assert.That(session.Status, Is.EqualTo(GuestProfileStatus.StorageUnavailable));
            Assert.That(session.TryRecover(), Is.False);
            Assert.That(File.Exists(Stage), Is.False);
        }

        Assert.That(session.Snapshot.Wins, Is.Zero);
        Assert.That(File.ReadAllText(Primary), Is.EqualTo(original));
        Assert.That(session.TryRecover(), Is.True);
        Assert.That(session.TrySave(next), Is.True);
        Assert.That(GuestProfileSession.Open(_directory).Snapshot.Wins, Is.EqualTo(1));
    }
}
