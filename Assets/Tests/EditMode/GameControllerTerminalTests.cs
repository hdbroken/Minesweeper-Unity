using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

public class GameControllerTerminalTests
{
    [TestCase(true, "Won")]
    [TestCase(false, "Lost")]
    public void TerminalResultFreezesBoardAndClock(bool win, string expectedResult)
    {
        var board = new Board(2, 2, 2);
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

        var positions = new[] { (0, 0), (0, 1), (1, 0), (1, 1) };
        Cell[] cells = positions.Select(position => getCell(position.Item1, position.Item2)).ToArray();
        var mines = positions.Where(position => getCell(position.Item1, position.Item2).IsMine).ToArray();
        var safe = positions.Except(mines).ToArray();
        var (flagColumn, flagRow) = mines[0];
        var (targetColumn, targetRow) = win ? safe[1] : mines[1];
        SelectMode(CellInteractionMode.Flag);
        click(flagColumn, flagRow);
        SelectMode(CellInteractionMode.Reveal);
        click(safe[0].Item1, safe[0].Item2);
        timer.Update(2f);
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
        Assert.That(getCell(flagColumn, flagRow).MarkState, Is.EqualTo(CellMarkState.Flag));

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
