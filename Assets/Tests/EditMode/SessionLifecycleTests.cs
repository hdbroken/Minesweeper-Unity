using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class SessionLifecycleTests
{
    [UnityTest]
    public IEnumerator MainSceneKeepsFinishedBoardUntilRestartOrReturnToMenu()
    {
        yield return new EnterPlayMode();
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
            "Assets/Scenes/MainScene.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;

        MonoBehaviour manager = FindComponent("GameManager");
        MonoBehaviour initializer = FindComponent("GameInitializer");
        var board = SerializedReference<MonoBehaviour>(manager, "_boardView");
        var hud = SerializedReference<MonoBehaviour>(manager, "_hudView");
        var menu = SerializedReference<MonoBehaviour>(manager, "_mainMenu");

        Call(initializer, "ConfigureBoard", 2, 1, 1);
        Call(manager, "StartGame");
        object finished = Read(initializer, "GameController");
        var firstCell = (Cell)Call(finished, "GetCell", 0, 0);
        Call(finished, "HandleCellClick", firstCell.IsMine ? 1 : 0, 0);
        yield return null;

        Assert.That(Read(finished, "State").ToString(), Is.EqualTo("Won"));
        Assert.That(Read(initializer, "GameController"), Is.SameAs(finished));
        Assert.That(board.gameObject.activeInHierarchy, Is.True);
        Assert.That(Read(board, "CellCount"), Is.EqualTo(2));
        Assert.That(menu.gameObject.activeSelf, Is.False);

        var hamburgerMenu = SerializedReference<MonoBehaviour>(hud, "_hamburgerMenu");
        InvokeButton(hamburgerMenu, "_restartButton");
        object restarted = Read(initializer, "GameController");
        Assert.That(restarted, Is.Not.SameAs(finished));
        Assert.That(Read(restarted, "State").ToString(), Is.EqualTo("Playing"));

        InvokeButton(hamburgerMenu, "_mainMenuButton");
        Assert.That(Read(initializer, "GameController"), Is.Null);
        Assert.That(board.gameObject.activeSelf, Is.False);
        Assert.That(menu.gameObject.activeInHierarchy, Is.True);
        yield return new ExitPlayMode();
    }

    private static void InvokeButton(MonoBehaviour menu, string field)
    {
        Call(menu, "Show");
        object clickEvent = Read(SerializedReference<Component>(menu, field), "onClick");
        Call(clickEvent, "Invoke");
    }

    [UnityTest]
    public IEnumerator ReinitializationAndShutdownReleaseAuthoredAndPooledCells()
    {
        yield return new EnterPlayMode();
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
            "Assets/GeneratedThemes/Scenes/Forest.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;

        MonoBehaviour initializer = FindComponent("GameInitializer");
        MonoBehaviour board = FindComponent("BoardView");
        MonoBehaviour hud = FindComponent("HudView");
        MonoBehaviour session = FindComponent("AuthoredGameSession");
        var status = SerializedReference<Component>(session, "_status");
        Assert.That(status, Is.Not.Null);
        object themedController = Read(initializer, "GameController");
        Assert.That(themedController, Is.Not.Null);
        for (int row = 0; row < (int)Read(board, "Rows"); row++)
        {
            for (int column = 0; column < (int)Read(board, "Columns"); column++)
            {
                if (((Cell)Call(themedController, "GetCell", column, row)).IsMine)
                {
                    Call(themedController, "HandleCellClick", column, row);
                }
            }
        }
        yield return null;
        Assert.That(Read(themedController, "State").ToString(), Is.EqualTo("Lost"));
        Assert.That(Read(status, "text"), Is.EqualTo("Fin de partida"));
        Assert.That(Read(initializer, "GameController"), Is.SameAs(themedController));
        Assert.That(Read(board, "CellCount"), Is.EqualTo(72));
        Call(session, "RestartGame");
        Assert.That(Read(status, "text"), Is.Empty);
        Assert.That(Read(initializer, "GameController"), Is.Not.SameAs(themedController));
        yield return null;

        MonoBehaviour authoredCell = FindComponent("CellView");
        authoredCell.transform.SetParent(null, true);

        object oldController = Read(initializer, "GameController");
        var counter = SerializedReference<Component>(hud, "_mineCounterText");
        var modeLabel = SerializedReference<Component>(hud, "_modeButtonText");
        var timerLabel = SerializedReference<Component>(hud, "_timerText");
        int mines = (int)Read(oldController, "MineCount");
        Call(oldController, "SetMarkMode", true);
        Call(oldController, "HandleCellClick", 0, 0);
        Call(hud, "SelectQuestionMode");
        Call(oldController, "HandleCellClick", 1, 0);
        Assert.That(Read(counter, "text"), Is.EqualTo((mines - 1).ToString()));
        Assert.That(Read(modeLabel, "text"), Is.EqualTo("Question"));
        Assert.That((TimeSpan)Call(oldController, "GetTime"), Is.GreaterThan(TimeSpan.Zero));

        Call(initializer, "InitializeGame", board, hud);
        object currentController = Read(initializer, "GameController");
        Assert.That(currentController, Is.Not.SameAs(oldController));
        Assert.That(Read(oldController, "IsTimerRunning"), Is.False);
        Assert.That(Read(currentController, "FlagCount"), Is.Zero);
        Assert.That(Read(currentController, "IsTimerRunning"), Is.True);
        Assert.That(Call(currentController, "GetTime"), Is.EqualTo(TimeSpan.Zero));
        Assert.That(Read(counter, "text"), Is.EqualTo(mines.ToString()));
        Assert.That(Read(modeLabel, "text"), Is.EqualTo("Reveal"));
        Assert.That(Read(timerLabel, "text"), Does.StartWith("00:00"));
        Assert.That(authoredCell.gameObject.activeInHierarchy, Is.True);
        for (int column = 0; column < 2; column++)
        {
            var cell = (Cell)Call(currentController, "GetCell", column, 0);
            Assert.That(cell.MarkState, Is.EqualTo(CellMarkState.Empty));
            Assert.That(cell.IsRevealed, Is.False);
        }

        Call(oldController, "SetMarkMode", true);
        Call(oldController, "HandleCellClick", 0, 0);
        Assert.That(Read(modeLabel, "text"), Is.EqualTo("Reveal"));
        Assert.That(Read(counter, "text"), Is.EqualTo(mines.ToString()));

        Call(initializer, "Shutdown");
        Call(initializer, "Shutdown");
        Assert.That(Read(initializer, "GameController"), Is.Null);
        Assert.That(Read(board, "CellCount"), Is.Zero);
        Assert.That(authoredCell.gameObject.activeSelf, Is.False);
        Assert.That(Read(currentController, "IsTimerRunning"), Is.False);
        Call(hud, "SelectQuestionMode");
        Assert.That(Read(currentController, "InteractionMode").ToString(), Is.EqualTo("Reveal"));
        TimeSpan stoppedTime = (TimeSpan)Call(currentController, "GetTime");
        yield return null;
        Assert.That(Call(currentController, "GetTime"), Is.EqualTo(stoppedTime));

        Call(initializer, "ConfigureBoard", 3, 2, 1);
        Call(initializer, "InitializeGame", board, hud);
        MonoBehaviour[] pooledCells = FindComponents("CellView");
        Assert.That(pooledCells, Has.Length.EqualTo(6));
        Assert.That(authoredCell.gameObject.activeSelf, Is.False);
        Call(initializer, "Shutdown");
        Assert.That(pooledCells.All(cell => !cell.gameObject.activeSelf), Is.True);
        Call(initializer, "InitializeGame", board, hud);
        CollectionAssert.AreEquivalent(pooledCells, FindComponents("CellView"));

        Call(initializer, "ConfigureBoard", 8, 9, mines);
        Call(initializer, "InitializeGame", board, hud);
        Assert.That(Read(board, "CellCount"), Is.EqualTo(72));
        Assert.That(authoredCell.gameObject.activeInHierarchy, Is.True);
        Assert.That(pooledCells.All(cell => !cell.gameObject.activeSelf), Is.True);

        Call(initializer, "Shutdown");
        yield return new ExitPlayMode();
    }

    // The test assembly can reference the model directly. Unity's predefined
    // Assembly-CSharp exposes the scene components to this test through reflection.
    private static object Call(object target, string name, params object[] arguments)
    {
        return target.GetType().GetMethod(name).Invoke(target, arguments);
    }

    private static object Read(object target, string property)
    {
        return target.GetType().GetProperty(property, BindingFlags.Instance | BindingFlags.Public)
            .GetValue(target);
    }

    private static T SerializedReference<T>(MonoBehaviour component, string field) where T : Component
    {
        using var serialized = new SerializedObject(component);
        return (T)serialized.FindProperty(field).objectReferenceValue;
    }

    private static MonoBehaviour FindComponent(string typeName)
    {
        return FindComponents(typeName).First();
    }

    private static MonoBehaviour[] FindComponents(string typeName)
    {
        return UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
            .Where(component => component && component.GetType().Name == typeName).ToArray();
    }
}
