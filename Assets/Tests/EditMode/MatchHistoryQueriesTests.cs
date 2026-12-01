using System;
using System.IO;
using System.Linq;
using Minesweeper.Persistence;
using NUnit.Framework;

public sealed class MatchHistoryQueriesTests
{
    private static readonly DateTime FirstCompletion = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly MatchConfiguration Easy = MatchConfiguration.ForPreset(MatchDifficulty.Easy, LegacyThemeIds.Beach);
    private static readonly MatchConfiguration CustomEasy = new MatchConfiguration(MatchDifficulty.Custom, LegacyThemeIds.Space, 9, 9, 10);
    private static readonly MatchConfiguration Wide = new MatchConfiguration(MatchDifficulty.Custom, LegacyThemeIds.Forest, 6, 8, 10);
    private static readonly MatchConfiguration Tall = new MatchConfiguration(MatchDifficulty.Custom, LegacyThemeIds.Forest, 8, 6, 10);
    private static readonly MatchConfiguration FewerMines = new MatchConfiguration(MatchDifficulty.Custom, LegacyThemeIds.Space, 9, 9, 9);
    private string _directory;

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine("Temp", "MatchHistoryQueriesTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TearDown]
    public void TearDown()
    {
        Directory.Delete(_directory, recursive: true);
    }

    [Test]
    public void HistoryFiltersComposeAndUseStableOrderAtEqualUtc()
    {
        GuestSnapshot snapshot = Fixture(
            Row(3, Easy, MatchOutcome.Win, 5, 1),
            Row(2, CustomEasy, MatchOutcome.Loss, 1, 2),
            Row(1, CustomEasy, MatchOutcome.Abandoned, 1, 2));

        Assert.That(Ids(MatchHistoryQueries.GetHistory(snapshot)), Is.EqualTo(new[] { 1, 2, 3 }));
        Assert.That(Ids(MatchHistoryQueries.GetHistory(snapshot, MatchDifficulty.Custom)), Is.EqualTo(new[] { 1, 2 }));
        Assert.That(Ids(MatchHistoryQueries.GetHistory(snapshot, outcome: MatchOutcome.Win)), Is.EqualTo(new[] { 3 }));
        Assert.That(Ids(MatchHistoryQueries.GetHistory(snapshot, MatchDifficulty.Custom, MatchOutcome.Loss)),
            Is.EqualTo(new[] { 2 }));
        Assert.That(MatchHistoryQueries.GetHistory(snapshot, MatchDifficulty.Easy, MatchOutcome.Loss), Is.Empty);
    }

    [Test]
    public void RecordsUseExactGridAndMinesAndRankOnlyWinsAcrossThemesAndDifficulty()
    {
        GuestSnapshot snapshot = Fixture(
            Row(7, Easy, MatchOutcome.Win, 3, 0),
            Row(4, new MatchConfiguration(MatchDifficulty.Easy, LegacyThemeIds.Forest, 9, 9, 10), MatchOutcome.Win, 2, 2),
            Row(3, CustomEasy, MatchOutcome.Win, 2, 2),
            Row(5, Easy, MatchOutcome.Win, 2, 1),
            Row(6, CustomEasy, MatchOutcome.Win, 1, 3),
            Row(8, Easy, MatchOutcome.Loss, 0, 3),
            Row(9, CustomEasy, MatchOutcome.Abandoned, 0, 3),
            Row(1, Wide, MatchOutcome.Win, 1, 0),
            Row(2, Tall, MatchOutcome.Win, 1, 0),
            Row(10, FewerMines, MatchOutcome.Loss, 1, 0));

        Assert.That(MatchHistoryQueries.GetConfigurations(snapshot),
            Is.EqualTo(new[] { (6, 8, 10), (8, 6, 10), (9, 9, 9), (9, 9, 10) }));
        Assert.That(Ids(MatchHistoryQueries.GetPersonalRecords(snapshot, (9, 9, 10))), Is.EqualTo(new[] { 6, 5, 3, 4, 7 }));
        Assert.That(Ids(MatchHistoryQueries.GetPersonalRecords(snapshot, (6, 8, 10))), Is.EqualTo(new[] { 1 }));
        Assert.That(Ids(MatchHistoryQueries.GetPersonalRecords(snapshot, (8, 6, 10))), Is.EqualTo(new[] { 2 }));
        Assert.That(MatchHistoryQueries.GetPersonalRecords(snapshot, (9, 9, 9)), Is.Empty);
    }

    [Test]
    public void OldStatisticsDoNotCreateRowsOrGroups()
    {
        GuestSnapshot snapshot = GuestSnapshotRules.RecordCompletedMatch(GuestSnapshotRules.CreateGuest(), won: true);
        Assert.That(snapshot.Wins, Is.EqualTo(1));
        Assert.That(MatchHistoryQueries.GetHistory(snapshot), Is.Empty);
        Assert.That(MatchHistoryQueries.GetConfigurations(snapshot), Is.Empty);
        Assert.That(MatchHistoryQueries.GetPersonalRecords(snapshot, (9, 9, 10)), Is.Empty);
    }

    [Test]
    public void ResumedWinUsesConfirmedTimeAndKeepsOfficialBestAfterCustomWin()
    {
        var profile = GuestProfileSession.Open(_directory);
        Assert.That(profile.TryCreatePendingMatch(SavedMatchState.CreateUnstarted(Easy)), Is.True);
        Guid id = profile.PendingMatch.MatchId;
        var checkpoint = new SavedMatchState(SavedMatchState.CurrentSchemaVersion, id, Easy, profile.PendingMatch.Seed, Board.GenerationVersion,
            (0, 0), 50, CellInteractionMode.Reveal, true, new[] { 0 }, Array.Empty<int>(), Array.Empty<int>());
        Assert.That(profile.TrySavePendingMatch(checkpoint), Is.True);
        profile = GuestProfileSession.Open(_directory);
        Assert.That(profile.TryResolvePendingMatch(id, MatchOutcome.Win, TimeSpan.FromTicks(10)), Is.True);

        SavedMatchState custom = SavedMatchState.CreateUnstarted(CustomEasy);
        Assert.That(profile.TryCreatePendingMatch(custom), Is.True);
        Assert.That(profile.TryResolvePendingMatch(custom.MatchId, MatchOutcome.Win, TimeSpan.FromTicks(2), (0, 0)), Is.True);
        var ranked = MatchHistoryQueries.GetPersonalRecords(profile.Snapshot, (9, 9, 10));

        Assert.That(ranked.Select(result => result.Entry.MatchId), Is.EqualTo(new[] { custom.MatchId, id }));
        Assert.That(ranked.Select(result => result.Entry.Elapsed.Ticks), Is.EqualTo(new[] { 2L, 50L }));
        Assert.That(ranked.All(result => result.IsConfirmed), Is.True);
        Assert.That(profile.Snapshot.GetStatistics(MatchDifficulty.Easy).BestTime?.Ticks, Is.EqualTo(50));
        Assert.That(profile.Snapshot.GetStatistics(MatchDifficulty.Custom).BestTime, Is.Null);
    }

    [Test]
    public void LiveQueriesMarkTemporaryRowsInHistoryAndRecords()
    {
        var profile = GuestProfileSession.Open(_directory);
        SavedMatchState confirmed = SavedMatchState.CreateUnstarted(Easy);
        Assert.That(profile.TryCreatePendingMatch(confirmed), Is.True);
        Assert.That(profile.TryResolvePendingMatch(confirmed.MatchId, MatchOutcome.Win, TimeSpan.FromTicks(50), (0, 0)), Is.True);
        SavedMatchState temporary = SavedMatchState.CreateUnstarted(CustomEasy);
        Assert.That(profile.TryCreatePendingMatch(temporary), Is.True);
        File.WriteAllText(Path.Combine(_directory, "guest.json.pending"), "{");
        Assert.That(profile.TryResolvePendingMatch(temporary.MatchId, MatchOutcome.Win, TimeSpan.FromTicks(5), (0, 0)), Is.False);

        GuestSnapshot live = profile.MatchStatisticsSnapshot;
        Assert.That(MatchHistoryQueries.GetHistory(live).Single(result => result.Entry.MatchId == temporary.MatchId)
            .IsConfirmed, Is.False);
        Assert.That(MatchHistoryQueries.GetHistory(profile.Snapshot).Single().Entry.MatchId, Is.EqualTo(confirmed.MatchId));
        Assert.That(MatchHistoryQueries.GetPersonalRecords(live, (9, 9, 10)).Select(result => result.IsConfirmed),
            Is.EqualTo(new[] { false, true }));
    }

    private GuestSnapshot Fixture(params MatchHistoryEntry[] rows)
    {
        MatchHistoryJournal.Prefix prefix = new MatchHistoryJournal(_directory).Append(null, rows);
        return GuestSnapshotRules.CreateGuest().WithConfirmedHistory(prefix);
    }

    private static MatchHistoryEntry Row(int id, MatchConfiguration configuration, MatchOutcome outcome,
        int ticks, int utcSeconds)
    {
        return new MatchHistoryEntry(new Guid(id, 0, 0, new byte[8]), 0, Board.GenerationVersion, (0, 0),
            configuration, outcome, TimeSpan.FromTicks(ticks), FirstCompletion.AddSeconds(utcSeconds));
    }

    private static int[] Ids(System.Collections.Generic.IReadOnlyList<MatchHistoryResult> rows)
    {
        return rows.Select(row => BitConverter.ToInt32(row.Entry.MatchId.ToByteArray(), 0)).ToArray();
    }
}
