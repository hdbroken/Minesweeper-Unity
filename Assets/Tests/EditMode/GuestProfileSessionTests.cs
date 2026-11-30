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
    [TestCase("{\"schemaVersion\":2}", GuestFileStatus.IncompatibleVersion)]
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
            File.WriteAllText(Primary, "{\"schemaVersion\":2}");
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
            Assert.That(File.ReadAllText(Primary), Is.EqualTo("{\"schemaVersion\":2}"));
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
        string divergent = validDivergentHistory ? File.ReadAllText(Primary) : "{\"schemaVersion\":2}";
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
