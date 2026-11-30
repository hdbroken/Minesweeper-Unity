using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Minesweeper.Persistence;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class GameControllerTerminalTests
{
    [TestCase(true)]
    [TestCase(false)]
    public void StatisticsOverflowDoesNotInterruptTheRevealOrTerminalNotification(bool overflowOnStart)
    {
        string directory = Path.Combine("Temp", "TerminalOverflowTests", Guid.NewGuid().ToString("N"));
        string primary = Path.Combine(directory, "guest.json");
        try
        {
            GuestProfileSession profile = GuestProfileSession.Open(directory);
            if (overflowOnStart)
            {
                File.WriteAllText(primary,
                    $"{{\"schemaVersion\":1,\"guestId\":\"{profile.Snapshot.GuestId:D}\","
                    + $"\"createdUtc\":\"{profile.Snapshot.CreatedUtc:O}\","
                    + $"\"statistics\":{{\"completedMatches\":{long.MaxValue},\"wins\":0,\"losses\":{long.MaxValue}}},"
                    + "\"activeMatchCheckpoint\":null}");
                profile = GuestProfileSession.Open(directory);
            }
            else
            {
                Guid first = Guid.NewGuid();
                profile.RecordMatchStart(first, MatchDifficulty.Easy);
                profile.ResolveMatch(first, MatchOutcome.Win, TimeSpan.MaxValue);
            }

            var board = overflowOnStart ? new Board(1, 1, 0, seed: 3) : new Board(5, 1, 2, seed: 3);
            var timer = new GameTimer();
            Type controllerType = Type.GetType("GameController, Assembly-CSharp", throwOnError: true);
            using var controller = (IDisposable)Activator.CreateInstance(controllerType, board, timer);
            Type recorderType = Type.GetType("Minesweeper.Persistence.MatchStatisticsRecorder, Assembly-CSharp", true);
            using var recorder = (IDisposable)Activator.CreateInstance(recorderType, profile, controller,
                MatchDifficulty.Custom);
            var click = (Action<int, int>)controllerType.GetMethod("HandleCellClick")
                .CreateDelegate(typeof(Action<int, int>), controller);
            var results = new List<string>();
            EventInfo resultEvent = controllerType.GetEvent("OnGameStateChanged");
            Delegate listener = (Delegate)typeof(GameControllerTerminalTests)
                .GetMethod(nameof(CreateResultListener), BindingFlags.Static | BindingFlags.NonPublic)
                .MakeGenericMethod(resultEvent.EventHandlerType.GetGenericArguments()[0])
                .Invoke(null, new object[] { (Action<object>)(state => results.Add(state.ToString())) });
            resultEvent.AddEventHandler(controller, listener);

            if (!overflowOnStart)
            {
                click(0, 0);
                timer.Update(2f);
            }

            string before = File.ReadAllText(primary);
            LogAssert.Expect(LogType.Warning, "Rejected match statistics outside the supported limits.");
            click(overflowOnStart ? 0 : 3, 0);
            Assert.That(results, Is.EqualTo(new[] { "Won" }));
            Assert.That(timer.IsRunning, Is.False);
            Assert.That(File.ReadAllText(primary), Is.EqualTo(before));
            if (!overflowOnStart)
            {
                LogAssert.Expect(LogType.Warning, "Rejected match statistics outside the supported limits.");
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestCase(false, "Won")]
    [TestCase(true, "Lost")]
    public void TerminalFirstAcceptedRevealLeavesClockAtZero(bool hitMine, string expectedResult)
    {
        var board = hitMine ? new Board(5, 1, 2, seed: 3) : new Board(1, 1, 0, seed: 3);
        if (hitMine)
        {
            // Pre-generate the layout. A fresh board always protects its opening.
            board.RevealCell(0, 0);
        }

        var timer = new GameTimer();
        timer.Start();
        timer.Update(2f);
        Type controllerType = Type.GetType("GameController, Assembly-CSharp", throwOnError: true);
        using var controller = (IDisposable)Activator.CreateInstance(controllerType, board, timer);
        Type recorderType = Type.GetType("Minesweeper.Persistence.MatchStatisticsRecorder, Assembly-CSharp", true);
        string directory = Path.Combine("Temp", "FirstRevealTests", Guid.NewGuid().ToString("N"));
        try
        {
            GuestProfileSession profile = GuestProfileSession.Open(directory);
            using var recorder = (IDisposable)Activator.CreateInstance(recorderType, profile, controller,
                MatchDifficulty.Custom);
            var click = (Action<int, int>)controllerType.GetMethod("HandleCellClick")
                .CreateDelegate(typeof(Action<int, int>), controller);
            void SetMode(CellInteractionMode mode) => controllerType.GetMethod("SetInteractionMode")
                .Invoke(controller, new object[] { mode });

            int openingColumn = hitMine ? 2 : 0;
            SetMode(CellInteractionMode.Flag);
            click(openingColumn, 0);
            SetMode(CellInteractionMode.Reveal);
            click(openingColumn, 0);
            click(-1, 0);
            Assert.That(profile.Snapshot.Overall.Starts, Is.Zero);
            SetMode(CellInteractionMode.Flag);
            click(openingColumn, 0);
            SetMode(CellInteractionMode.Reveal);
            VerifyFirstResult(controllerType, controller, click, board, timer, hitMine, expectedResult);

            recorder.Dispose();
            MatchStatistics totals = GuestProfileSession.Open(directory).Snapshot.Overall;
            Assert.That((totals.Starts, totals.Wins, totals.Losses, totals.Abandonments),
                Is.EqualTo(hitMine ? (1L, 0L, 1L, 0L) : (1L, 1L, 0L, 0L)));
            Assert.That(totals.ActivePlayTime, Is.EqualTo(TimeSpan.Zero));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static void VerifyFirstResult(Type controllerType, IDisposable controller, Action<int, int> click,
        Board board, GameTimer timer, bool hitMine, string expectedResult)
    {
        Assert.That(timer.Elapsed, Is.EqualTo(TimeSpan.Zero));
        Assert.That(timer.IsRunning, Is.False);
        board.OnCellRevealed += (_, _) => Assert.That(timer.IsRunning, Is.False);

        click(hitMine ? 2 : 0, 0);
        timer.Update(3f);
        Assert.That(controllerType.GetProperty("State").GetValue(controller).ToString(), Is.EqualTo(expectedResult));
        Assert.That(timer.IsRunning, Is.False);
        Assert.That(timer.Elapsed, Is.EqualTo(TimeSpan.Zero));
    }

    [TestCase(true, "Won")]
    [TestCase(false, "Lost")]
    public void TerminalResultFreezesBoardAndClock(bool win, string expectedResult)
    {
        var board = new Board(5, 1, 2, seed: 3);
        var timer = new GameTimer();
        Type controllerType = Type.GetType("GameController, Assembly-CSharp", throwOnError: true);
        using var controller = (IDisposable)Activator.CreateInstance(controllerType, board, timer);
        var click = (Action<int, int>)controllerType.GetMethod("HandleCellClick")
            .CreateDelegate(typeof(Action<int, int>), controller);
        var getCell = (Func<int, int, Cell>)controllerType.GetMethod("GetCell")
            .CreateDelegate(typeof(Func<int, int, Cell>), controller);
        var getTime = (Func<TimeSpan>)controllerType.GetMethod("GetTime")
            .CreateDelegate(typeof(Func<TimeSpan>), controller);
        MethodInfo setMode = controllerType.GetMethod("SetInteractionMode");
        void SelectMode(CellInteractionMode mode) => setMode.Invoke(controller, new object[] { mode });

        var positions = new[] { (0, 0), (1, 0), (2, 0), (3, 0), (4, 0) };
        Cell[] cells = positions.Select(position => getCell(position.Item1, position.Item2)).ToArray();
        // Opening at (0, 0) reveals (1, 0) and places mines at (2, 0) and (4, 0).
        const int FlagColumn = 2;
        const int FlagRow = 0;
        var (targetColumn, targetRow) = win ? (3, 0) : (4, 0);
        SelectMode(CellInteractionMode.Flag);
        click(FlagColumn, FlagRow);
        SelectMode(CellInteractionMode.Question);
        click(3, 0);
        SelectMode(CellInteractionMode.Reveal);
        click(FlagColumn, FlagRow);
        click(3, 0);
        timer.Update(10f);
        Assert.That(timer.IsRunning, Is.False);
        Assert.That(getTime(), Is.EqualTo(TimeSpan.Zero));
        SelectMode(CellInteractionMode.Question);
        click(3, 0);
        SelectMode(CellInteractionMode.Reveal);
        click(0, 0);
        Assert.That(timer.IsRunning, Is.True);
        Assert.That(getCell(1, 0).IsRevealed, Is.True);
        Assert.That(getCell(FlagColumn, FlagRow).IsMine, Is.True);
        timer.Update(2f);
        click(0, 0);
        TimeSpan finalTime = getTime();
        Assert.That(finalTime, Is.EqualTo(TimeSpan.FromSeconds(2)));

        int reveals = 0;
        int markChanges = 0;
        board.OnCellRevealed += (_, _) =>
        {
            reveals++;
            if (reveals > 1)
            {
                Assert.That(timer.IsRunning, Is.False);
                timer.Update(10f);
            }
        };
        board.OnFlagToggled += (_, _) => markChanges++;

        var results = new List<string>();
        void RecordResult(object result)
        {
            results.Add(result.ToString());
            Assert.That(timer.IsRunning, Is.False);
            Assert.That(getTime(), Is.EqualTo(finalTime));
            Assert.That(cells.All(cell => cell.IsRevealed), Is.True);
            click(targetColumn, targetRow);
        }

        EventInfo resultEvent = controllerType.GetEvent("OnGameStateChanged");
        Type resultType = resultEvent.EventHandlerType.GetGenericArguments()[0];
        Delegate listener = (Delegate)typeof(GameControllerTerminalTests)
            .GetMethod(nameof(CreateResultListener), BindingFlags.Static | BindingFlags.NonPublic)
            .MakeGenericMethod(resultType).Invoke(null, new object[] { (Action<object>)RecordResult });
        resultEvent.AddEventHandler(controller, listener);

        click(targetColumn, targetRow);
        var finalCells = cells.Select(cell => (cell.IsRevealed, cell.MarkState, cell.IsInteractable)).ToArray();
        int revealedCount = board.RevealedCellsCount;
        int finalRevealEvents = reveals;
        Assert.That(board.FlagCount, Is.EqualTo(1));
        Assert.That(getCell(FlagColumn, FlagRow).MarkState, Is.EqualTo(CellMarkState.Flag));

        foreach (CellInteractionMode mode in Enum.GetValues(typeof(CellInteractionMode)))
        {
            SelectMode(mode);
            foreach (var (column, row) in positions)
            {
                click(column, row);
            }
        }
        timer.Update(20f);

        Assert.That(results, Is.EqualTo(new[] { expectedResult }));
        Assert.That(controllerType.GetProperty("State").GetValue(controller).ToString(), Is.EqualTo(expectedResult));
        Assert.That(cells.Select(cell => (cell.IsRevealed, cell.MarkState, cell.IsInteractable)), Is.EqualTo(finalCells));
        Assert.That(board.FlagCount, Is.EqualTo(1));
        Assert.That(board.MineCount, Is.EqualTo(2));
        Assert.That(board.RevealedCellsCount, Is.EqualTo(revealedCount));
        Assert.That(markChanges, Is.Zero);
        Assert.That(reveals, Is.EqualTo(finalRevealEvents));
        Assert.That(getTime(), Is.EqualTo(finalTime));
    }

    // The EditMode assembly references the model; the controller is in Assembly-CSharp.
    private static Action<T> CreateResultListener<T>(Action<object> callback)
    {
        return result => callback(result);
    }
}
