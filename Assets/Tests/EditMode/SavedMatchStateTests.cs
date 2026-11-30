using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

public class SavedMatchStateTests
{
    private static readonly Type ControllerType = Type.GetType("GameController, Assembly-CSharp", throwOnError: true);
    private static readonly MatchConfiguration Configuration = new MatchConfiguration(
        MatchDifficulty.Custom, LegacyThemeIds.Space, 6, 7, 12);

    [Test]
    public void DeferredMatchPreservesMarksAndGeneratesOnlyAfterItsFirstAcceptedReveal()
    {
        var board = new Board(Configuration.Columns, Configuration.Rows, Configuration.MineCount, seed: 0);
        using var original = (IDisposable)Activator.CreateInstance(ControllerType, board, new GameTimer());
        Mode(original, CellInteractionMode.Flag);
        Click(original, 1, 0);
        Mode(original, CellInteractionMode.Question);
        Click(original, 0, 1);
        SavedMatchState snapshot = Capture(original, statisticsStarted: false);

        var timer = new GameTimer();
        using IDisposable restored = Restore(snapshot, timer);
        int starts = 0;
        int mutations = 0;
        Subscribe(restored, "FirstRevealAccepted", () => starts++);
        Subscribe(restored, "BoardMutationCompleted", () => mutations++);
        Click(restored, 2, 0);
        Assert.That(Capture(restored, false).QuestionIndices, Is.EqualTo(new[] { 7 }));
        Assert.That(mutations, Is.Zero);

        Activate(restored);
        Assert.That(timer.IsRunning, Is.False);
        Assert.That(snapshot.Opening, Is.Null);
        Assert.That(snapshot.HasStarted, Is.False);
        Assert.That(snapshot.FlagIndices, Is.EqualTo(new[] { 1 }));
        Assert.That(MineIndices(Board.Restore(snapshot)), Is.Empty);

        Mode(restored, CellInteractionMode.Reveal);
        Click(restored, 1, 0);
        Assert.That(starts, Is.Zero);
        Click(restored, 0, 0);

        SavedMatchState opened = Capture(restored, true);
        Assert.That(opened.MatchId, Is.EqualTo(snapshot.MatchId));
        Assert.That(opened.Opening, Is.EqualTo((0, 0)));
        Assert.That(opened.HasStarted, Is.True);
        Assert.That(opened.FlagIndices, Is.EqualTo(snapshot.FlagIndices));
        Assert.That(opened.QuestionIndices, Is.EqualTo(snapshot.QuestionIndices));
        Assert.That(opened.RevealedIndices.Count, Is.GreaterThan(1));
        Assert.That(starts, Is.EqualTo(1));
        Assert.That(mutations, Is.EqualTo(1));
        Assert.That(timer.IsRunning, Is.True);
    }

    [Test]
    public void GeneratedMatchRoundTripsCompletedMutationAndContinuesFromSavedTime()
    {
        var originalBoard = new Board(Configuration.Columns, Configuration.Rows, Configuration.MineCount, seed: 0);
        var originalTimer = new GameTimer();
        using var original = (IDisposable)Activator.CreateInstance(ControllerType, originalBoard, originalTimer);
        Mode(original, CellInteractionMode.Flag);
        Click(original, 1, 0);
        Mode(original, CellInteractionMode.Question);
        Click(original, 0, 1);
        Mode(original, CellInteractionMode.Reveal);
        SavedMatchState completed = null;
        Subscribe(original, "BoardMutationCompleted", () => completed = Capture(original, true));
        Click(original, 0, 0);
        Assert.That(completed.RevealedIndices, Has.Count.EqualTo(originalBoard.RevealedCellsCount));

        originalTimer.Update(2.5f);
        Mode(original, CellInteractionMode.Question);
        SavedMatchState snapshot = Capture(original, true);
        Board restoredBoard = Board.Restore(snapshot);
        Assert.That(MineIndices(restoredBoard), Is.EqualTo(MineIndices(originalBoard)));
        Assert.That(restoredBoard.FlagCount, Is.EqualTo(1));
        Assert.That(restoredBoard.RevealedCellsCount, Is.EqualTo(originalBoard.RevealedCellsCount));
        for (int row = 0; row < Configuration.Rows; row++)
        {
            for (int column = 0; column < Configuration.Columns; column++)
            {
                Cell expected = originalBoard.GetCell(column, row);
                Cell actual = restoredBoard.GetCell(column, row);
                Assert.That(actual.IsRevealed, Is.EqualTo(expected.IsRevealed));
                Assert.That(actual.MarkState, Is.EqualTo(expected.MarkState));
                Assert.That(actual.IsInteractable, Is.EqualTo(expected.IsInteractable));
                Assert.That(actual.ProximityCount, Is.EqualTo(expected.ProximityCount));
            }
        }

        var timer = new GameTimer();
        using IDisposable restored = Restore(snapshot, timer);
        int starts = 0;
        int mutations = 0;
        Subscribe(restored, "FirstRevealAccepted", () => starts++);
        Subscribe(restored, "BoardMutationCompleted", () => mutations++);
        bool statisticsStarted = (bool)ControllerType.GetProperty("RestoredStatisticsStarted").GetValue(restored);
        SavedMatchState roundTrip = Capture(restored, statisticsStarted);
        Assert.That(roundTrip.MatchId, Is.EqualTo(snapshot.MatchId));
        Assert.That(roundTrip.Configuration.Difficulty, Is.EqualTo(MatchDifficulty.Custom));
        Assert.That(roundTrip.Configuration.Theme, Is.EqualTo(LegacyThemeIds.Space));
        Assert.That(roundTrip.Configuration.Rows, Is.EqualTo(6));
        Assert.That(roundTrip.Configuration.Columns, Is.EqualTo(7));
        Assert.That(roundTrip.Configuration.MineCount, Is.EqualTo(12));
        Assert.That(roundTrip.Seed, Is.Zero);
        Assert.That(roundTrip.GenerationVersion, Is.EqualTo(1));
        Assert.That(roundTrip.SchemaVersion, Is.EqualTo(1));
        Assert.That(roundTrip.Opening, Is.EqualTo(snapshot.Opening));
        Assert.That(roundTrip.RevealedIndices, Is.EqualTo(snapshot.RevealedIndices));
        Assert.That(roundTrip.FlagIndices, Is.EqualTo(snapshot.FlagIndices));
        Assert.That(roundTrip.QuestionIndices, Is.EqualTo(snapshot.QuestionIndices));
        Assert.That(roundTrip.InteractionMode, Is.EqualTo(CellInteractionMode.Question));
        Assert.That(roundTrip.StatisticsStarted, Is.True);

        Assert.That(timer.IsRunning, Is.False);
        timer.Update(10f);
        Assert.That(timer.Elapsed, Is.EqualTo(TimeSpan.FromSeconds(2.5)));
        Activate(restored);
        Activate(restored);
        timer.Update(1.5f);
        Assert.That(timer.Elapsed, Is.EqualTo(TimeSpan.FromSeconds(4)));
        Assert.That(starts, Is.Zero);
        Assert.That(mutations, Is.Zero);
        Assert.That(ControllerType.GetProperty("State").GetValue(restored).ToString(), Is.EqualTo("Playing"));

        Mode(restored, CellInteractionMode.Reveal);
        Click(restored, 1, 0);
        Assert.That(starts, Is.Zero);
        Assert.That(mutations, Is.Zero);
        Mode(restored, CellInteractionMode.Flag);
        Click(restored, 1, 0);
        Mode(restored, CellInteractionMode.Reveal);
        Click(restored, 1, 0);
        Assert.That(starts, Is.Zero);
        Assert.That(mutations, Is.EqualTo(2));
        Assert.That(timer.Elapsed, Is.EqualTo(TimeSpan.FromSeconds(4)));
    }

    [Test]
    public void SupportsMaximumCustomGridAndCappedElapsedWithoutBorrowingInputArrays()
    {
        const int size = MatchConfiguration.MaximumCustomDimension;
        var configuration = new MatchConfiguration(MatchDifficulty.Custom, LegacyThemeIds.Forest, size, size,
            MatchConfiguration.GetCustomMineCap(size, size));
        int[] flags = { size * size - 1 };
        var snapshot = new SavedMatchState(1, Guid.NewGuid(), configuration, uint.MaxValue, 1, (0, 0),
            long.MaxValue, CellInteractionMode.Flag, false, new[] { 0 }, flags, Array.Empty<int>());
        flags[0] = -1;

        Board board = Board.Restore(snapshot);
        Assert.That(MineIndices(board), Has.Length.EqualTo(configuration.MineCount));
        Assert.That(board.GetCell(size - 1, size - 1).MarkState, Is.EqualTo(CellMarkState.Flag));
        var timer = new GameTimer();
        using IDisposable restored = Restore(snapshot, timer);
        Activate(restored);
        timer.Update(1f);
        Assert.That(timer.Elapsed, Is.EqualTo(TimeSpan.MaxValue));
        Assert.That(Capture(restored, false, configuration).StatisticsStarted, Is.False);
    }

    [Test]
    public void RejectsInvalidVersionsBoundsAndLifecycle()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(schemaVersion: 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(generationVersion: 2));
        Assert.Throws<ArgumentException>(() => Create(id: Guid.Empty));
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(ticks: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(mode: (CellInteractionMode)3));
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(opening: (7, 0), revealed: new[] { 0 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(opening: (0, -1), revealed: new[] { 0 }));
        Assert.Throws<ArgumentException>(() => Create(ticks: 1));
        Assert.Throws<ArgumentException>(() => Create(statisticsStarted: true));
        Assert.Throws<ArgumentException>(() => Create(revealed: new[] { 0 }));
        Assert.Throws<ArgumentException>(() => Create(opening: (0, 0)));
        Assert.Throws<ArgumentException>(() => Create(flags: new[] { -1 }));
        Assert.Throws<ArgumentException>(() => Create(flags: new[] { 42 }));
        Assert.Throws<ArgumentException>(() => Create(flags: new[] { 1, 0 }));
        Assert.Throws<ArgumentException>(() => Create(flags: new[] { 0, 0 }));
        Assert.Throws<ArgumentException>(() => Create(flags: new[] { 0 }, questions: new[] { 0 }));
        Assert.Throws<ArgumentException>(() => Create(opening: (0, 0), revealed: new[] { 0 }, flags: new[] { 0 }));
        Assert.Throws<ArgumentException>(() => Create(flags: new int[43]));

        var board = new Board(Configuration.Columns, Configuration.Rows, Configuration.MineCount, seed: 0);
        board.RevealCell(0, 0);
        int[] mines = MineIndices(board);
        Assert.Throws<ArgumentException>(() => Create(opening: (0, 0), revealed: new[] { 0, mines[0] }));
        int[] allSafe = Enumerable.Range(0, board.TotalCells).Except(mines).ToArray();
        Assert.Throws<ArgumentException>(() => Create(opening: (0, 0), revealed: allSafe));
    }

    private static SavedMatchState Create(int schemaVersion = 1, int generationVersion = 1, Guid? id = null,
        (int Column, int Row)? opening = null, long ticks = 0, CellInteractionMode mode = CellInteractionMode.Reveal,
        bool statisticsStarted = false, int[] revealed = null, int[] flags = null, int[] questions = null)
    {
        return new SavedMatchState(schemaVersion, id ?? Guid.NewGuid(), Configuration, 0, generationVersion, opening,
            ticks, mode, statisticsStarted, revealed ?? Array.Empty<int>(), flags ?? Array.Empty<int>(),
            questions ?? Array.Empty<int>());
    }

    private static int[] MineIndices(Board board)
    {
        return Enumerable.Range(0, board.TotalCells)
            .Where(index => board.GetCell(index % board.Columns, index / board.Columns).IsMine).ToArray();
    }

    private static SavedMatchState Capture(IDisposable controller, bool statisticsStarted,
        MatchConfiguration configuration = null)
    {
        return (SavedMatchState)ControllerType.GetMethod("CaptureSavedMatch")
            .Invoke(controller, new object[] { configuration ?? Configuration, statisticsStarted });
    }

    private static IDisposable Restore(SavedMatchState state, GameTimer timer)
    {
        return (IDisposable)ControllerType.GetMethod("Restore", BindingFlags.Public | BindingFlags.Static)
            .Invoke(null, new object[] { state, timer });
    }

    private static void Activate(IDisposable controller)
    {
        ControllerType.GetMethod("ActivateRestoredMatch").Invoke(controller, null);
    }

    private static void Mode(IDisposable controller, CellInteractionMode mode)
    {
        ControllerType.GetMethod("SetInteractionMode").Invoke(controller, new object[] { mode });
    }

    private static void Click(IDisposable controller, int column, int row)
    {
        ControllerType.GetMethod("HandleCellClick").Invoke(controller, new object[] { column, row });
    }

    private static void Subscribe(IDisposable controller, string eventName, Action listener)
    {
        ControllerType.GetEvent(eventName).AddEventHandler(controller, listener);
    }
}
