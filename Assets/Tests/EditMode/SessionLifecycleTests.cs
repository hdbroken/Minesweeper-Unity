using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class SessionLifecycleTests
{
    [UnityTest]
    public IEnumerator MainSceneProcessesRepeatedNavigationAndKeepsTheFinishedBoard()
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

        var hamburger = SerializedReference<MonoBehaviour>(hud, "_hamburgerMenu");
        var result = SerializedReference<Component>(hud, "_resultText");
        var timer = SerializedReference<Component>(hud, "_timerText");
        Call(initializer, "ConfigureBoard", 2, 1, 1);
        Assert.That(hud.gameObject.activeInHierarchy, Is.False);
        Assert.That(FindComponents("CellView"), Is.Empty);

        for (int cycle = 0; cycle < 3; cycle++)
        {
            Call(manager, "StartGame");
            object session = Read(initializer, "GameController");
            AssertCleanSession(session, board, result);
            Assert.That(menu.gameObject.activeInHierarchy, Is.False);
            Assert.That(ListenerCount(hud, "OnRestartRequested"), Is.EqualTo(1));
            Assert.That(ListenerCount(hud, "OnReturnToMainMenuRequested"), Is.EqualTo(1));
            Assert.That(ListenerCount(hamburger, "OnRestartSelected"), Is.EqualTo(1));
            Assert.That(ListenerCount(hamburger, "OnMainMenuSelected"), Is.EqualTo(1));

            if (cycle < 2)
            {
                yield return null;
                bool won = cycle == 0;
                var firstCell = (Cell)Call(session, "GetCell", 0, 0);
                int clickedColumn = firstCell.IsMine == won ? 1 : 0;
                Call(session, "HandleCellClick", clickedColumn, 0);

                Assert.That(Read(session, "State").ToString(), Is.EqualTo(won ? "Won" : "Lost"));
                Assert.That(Read(initializer, "GameController"), Is.SameAs(session));
                Assert.That(board.gameObject.activeInHierarchy, Is.True);
                Assert.That(FindComponents("CellView"), Has.Length.EqualTo(2));
                Assert.That(result.gameObject.activeInHierarchy, Is.True);
                Assert.That(Read(result, "text"), Is.EqualTo(won ? "Victory!" : "Game Over"));
                var stoppedTime = (TimeSpan)Call(session, "GetTime");
                Assert.That(Read(session, "IsTimerRunning"), Is.False);
                Assert.That(Read(timer, "text"), Is.EqualTo(stoppedTime.ToString(@"mm\:ss\.fff")));
                Call(session, "SetMarkMode", true);
                Call(session, "HandleCellClick", 0, 0);
                yield return null;

                Assert.That(Read(result, "isTextOverflowing"), Is.False);
                Assert.That(Call(session, "GetTime"), Is.EqualTo(stoppedTime));
                Assert.That(Read(session, "FlagCount"), Is.Zero);
                for (int column = 0; column < 2; column++)
                {
                    Assert.That(((Cell)Call(session, "GetCell", column, 0)).IsRevealed, Is.True);
                }
            }

            if (cycle != 1)
            {
                InvokeButton(hamburger, "_restartButton");
                object replacement = Read(initializer, "GameController");
                Assert.That(replacement, Is.Not.SameAs(session));
                Assert.That(Read(session, "IsTimerRunning"), Is.False);
                AssertCleanSession(replacement, board, result);
                Assert.That(hamburger.gameObject.activeSelf, Is.False);
                session = replacement;
            }

            MonoBehaviour[] cells = FindComponents("CellView");
            InvokeButton(hamburger, "_mainMenuButton");
            Assert.That(Read(initializer, "GameController"), Is.Null);
            Assert.That(Read(session, "IsTimerRunning"), Is.False);
            Assert.That(Read(board, "CellCount"), Is.Zero);
            Assert.That(cells.All(cell => !cell.gameObject.activeSelf), Is.True);
            Assert.That(FindComponents("CellView"), Is.Empty);
            Assert.That(hud.gameObject.activeInHierarchy, Is.False);
            Assert.That(hamburger.gameObject.activeSelf, Is.False);
            Assert.That(menu.gameObject.activeInHierarchy, Is.True);
            yield return null;
        }

        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator ThemedSceneKeepsResultsAndRestartsAfterLocalExit(
        [Values("Beach", "Forest", "Space")] string theme)
    {
        yield return new EnterPlayMode();
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
            $"Assets/GeneratedThemes/Scenes/{theme}.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;

        MonoBehaviour root = FindComponent("AuthoredGameSession");
        var initializer = SerializedReference<MonoBehaviour>(root, "_initializer");
        var board = SerializedReference<MonoBehaviour>(root, "_board");
        var hud = SerializedReference<MonoBehaviour>(root, "_hud");
        var status = SerializedReference<Component>(root, "_status");
        var clock = SerializedReference<Component>(hud, "_timerText");
        var hamburger = SerializedReference<MonoBehaviour>(hud, "_hamburgerMenu");
        MonoBehaviour[] authoredCells = FindComponents("CellView");
        Assert.That(authoredCells, Has.Length.EqualTo(72));
        Assert.That(FindComponents("GameInitializer"), Has.Length.EqualTo(1));

        for (int cycle = 0; cycle < 3; cycle++)
        {
            object session = Read(initializer, "GameController");
            Assert.That(Read(session, "State").ToString(), Is.EqualTo("Playing"));
            Assert.That(Read(session, "IsTimerRunning"), Is.True);
            Assert.That(Read(session, "InteractionMode").ToString(), Is.EqualTo("Reveal"));
            Assert.That(Read(session, "FlagCount"), Is.Zero);
            Assert.That(Read(status, "text"), Is.Empty);
            Assert.That(Read(clock, "text"), Is.EqualTo("00:00"));
            Assert.That(Read(board, "CellCount"), Is.EqualTo(72));
            Assert.That(ListenerCount(hud, "OnRestartRequested"), Is.EqualTo(1));
            Assert.That(ListenerCount(hud, "OnReturnToMainMenuRequested"), Is.EqualTo(1));
            Assert.That(ListenerCount(hamburger, "OnRestartSelected"), Is.EqualTo(1));
            Assert.That(ListenerCount(hamburger, "OnMainMenuSelected"), Is.EqualTo(1));
            CollectionAssert.AreEquivalent(authoredCells, FindComponents("CellView"));

            int columns = (int)Read(board, "Columns");
            int rows = (int)Read(board, "Rows");
            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    var cell = (Cell)Call(session, "GetCell", column, row);
                    Assert.That(cell.IsRevealed, Is.False);
                    Assert.That(cell.MarkState, Is.EqualTo(CellMarkState.Empty));
                }
            }

            if (cycle < 2)
            {
                bool won = cycle == 0;
                for (int row = 0; row < rows; row++)
                {
                    for (int column = 0; column < columns; column++)
                    {
                        var cell = (Cell)Call(session, "GetCell", column, row);
                        if (cell.IsMine != won && !cell.IsRevealed)
                        {
                            Call(session, "HandleCellClick", column, row);
                        }
                    }
                }

                Assert.That(Read(session, "State").ToString(), Is.EqualTo(won ? "Won" : "Lost"));
                Assert.That(Read(status, "text"), Is.EqualTo(won ? "¡Victoria!" : "Fin de partida"));
                Assert.That(status.gameObject.activeInHierarchy, Is.True);
                Assert.That(Read(session, "IsTimerRunning"), Is.False);
                var stoppedTime = (TimeSpan)Call(session, "GetTime");
                Assert.That(Read(clock, "text"), Is.EqualTo($"{(int)stoppedTime.TotalMinutes:D2}:{stoppedTime.Seconds:D2}"));
                Call(session, "SetMarkMode", true);
                Call(session, "HandleCellClick", 0, 0);
                yield return null;
                Assert.That(Read(session, "FlagCount"), Is.Zero);
                Assert.That(Call(session, "GetTime"), Is.EqualTo(stoppedTime));
                Assert.That(Read(initializer, "GameController"), Is.SameAs(session));
                CollectionAssert.AreEquivalent(authoredCells, FindComponents("CellView"));
            }

            if (cycle >= 2)
            {
                ClickButton(hud, "_hamburgerButton");
            }

            Assert.That(hamburger.gameObject.activeInHierarchy, Is.True);
            if (cycle == 0)
            {
                ClickButton(hud, "_hamburgerButton");
                Assert.That(hamburger.gameObject.activeSelf, Is.False);
                Assert.That(Read(initializer, "GameController"), Is.SameAs(session));
                ClickButton(hud, "_hamburgerButton");
            }

            if (cycle == 1)
            {
                ClickButton(hamburger, "_restartButton");
            }
            else
            {
                ClickButton(hamburger, "_mainMenuButton");
                Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(theme));
                Assert.That(Read(initializer, "GameController"), Is.Null);
                Assert.That(Read(board, "CellCount"), Is.Zero);
                Assert.That(FindComponents("CellView"), Is.Empty);
                Assert.That(Read(status, "text"), Is.Empty);
                Assert.That(hamburger.gameObject.activeSelf, Is.False);
                yield return null;

                ClickButton(hud, "_hamburgerButton");
                Assert.That(hamburger.gameObject.activeInHierarchy, Is.True);
                ClickButton(hamburger, "_restartButton");
            }

            Assert.That(Read(session, "IsTimerRunning"), Is.False);
            Assert.That(Read(initializer, "GameController"), Is.Not.SameAs(session));
            Assert.That(hamburger.gameObject.activeSelf, Is.False);
        }

        Assert.That(Read(board, "CellCount"), Is.EqualTo(72));
        Assert.That(Read(initializer, "GameController"), Is.Not.Null);
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator ConfiguredThemeReplaysTheExactRequestAndReleasesItOnExit(
        [Values("Beach", "Forest", "Space")] string themeName)
    {
        yield return new EnterPlayMode();
        var theme = Enum.Parse<MatchTheme>(themeName);
        MatchConfiguration request = theme == MatchTheme.Forest
            ? new MatchConfiguration(MatchDifficulty.Custom, theme, 6, 11, 9)
            : MatchConfiguration.ForPreset(MatchDifficulty.Easy, theme);
        string scenePath = $"Assets/GeneratedThemes/Scenes/{request.Theme}.unity";
        UnityAction<Scene, LoadSceneMode> configureScene = CreateSceneConfiguration(scenePath, request);
        SceneManager.sceneLoaded += configureScene;
        try
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                scenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
        }
        finally
        {
            SceneManager.sceneLoaded -= configureScene;
        }

        yield return VerifyConfiguredTheme(request);
        yield return new ExitPlayMode();
    }

    // Create the closure after EnterPlayMode has reloaded the test domain.
    private static UnityAction<Scene, LoadSceneMode> CreateSceneConfiguration(string scenePath, MatchConfiguration request)
    {
        return (scene, _) =>
        {
            if (scene.path == scenePath)
            {
                Call(FindComponent("AuthoredGameSession"), "ConfigureMatch", request);
            }
        };
    }

    private static IEnumerator VerifyConfiguredTheme(MatchConfiguration request)
    {
        MonoBehaviour root = FindComponent("AuthoredGameSession");
        var initializer = SerializedReference<MonoBehaviour>(root, "_initializer");
        var board = SerializedReference<MonoBehaviour>(root, "_board");
        var hud = SerializedReference<MonoBehaviour>(root, "_hud");
        var hamburger = SerializedReference<MonoBehaviour>(hud, "_hamburgerMenu");
        MonoBehaviour[] pooledCells = FindComponents("CellView");
        AssertConfiguredMatch(root, board, Read(initializer, "GameController"), request);

        // Record what navigation sees from inside the callback.
        int exits = 0;
        Action onExit = () =>
        {
            Assert.That(Read(initializer, "GameController"), Is.Null);
            Assert.That(Read(board, "CellCount"), Is.Zero);
            exits++;
        };
        EventInfo returnEvent = root.GetType().GetEvent("ReturnToMainMenuRequested");
        returnEvent.AddEventHandler(root, onExit);

        for (int cycle = 0; cycle < 2; cycle++)
        {
            object controller = Read(initializer, "GameController");
            bool won = cycle == 0;
            for (int row = 0; row < request.Rows; row++)
            {
                for (int column = 0; column < request.Columns; column++)
                {
                    var cell = (Cell)Call(controller, "GetCell", column, row);
                    if (cell.IsMine != won && !cell.IsRevealed)
                    {
                        Call(controller, "HandleCellClick", column, row);
                    }
                }
            }

            Assert.That(Read(controller, "State").ToString(), Is.EqualTo(won ? "Won" : "Lost"));
            Assert.That(Read(controller, "IsTimerRunning"), Is.False);
            Assert.That(hamburger.gameObject.activeInHierarchy, Is.True);
            AssertResultText(FindText(hamburger, "Title"), won ? "¡Victoria!" : "Fin de partida");
            AssertResultButton(hamburger, "_restartButton", "Jugar de nuevo");
            AssertResultButton(hamburger, "_mainMenuButton", "Menú principal");
            Assert.That(SerializedReference<Component>(hamburger, "_settingsButton").gameObject.activeSelf, Is.False);

            if (won)
            {
                ClickButton(hamburger, "_restartButton");
                object replay = Read(initializer, "GameController");
                Assert.That(replay, Is.Not.SameAs(controller));
                AssertConfiguredMatch(root, board, replay, request);
                CollectionAssert.AreEquivalent(pooledCells, FindComponents("CellView"));
                Assert.That(pooledCells.All(cell => !(bool)Read(cell, "IsSurfaceExposed")), Is.True);
                Assert.That(hamburger.gameObject.activeSelf, Is.False);
                Assert.That(SerializedReference<Component>(hamburger, "_settingsButton").gameObject.activeSelf, Is.True);
            }
            else
            {
                ClickButton(hamburger, "_mainMenuButton");
                Assert.That(exits, Is.EqualTo(1));
                Call(root, "Shutdown");
                Call(root, "Shutdown");
                Assert.That(pooledCells.All(cell => !cell.gameObject.activeSelf), Is.True);
                Assert.That(FindComponents("CellView"), Is.Empty);
                Assert.That(Read(initializer, "GameController"), Is.Null);
                Assert.That(exits, Is.EqualTo(1));
            }

            Assert.That(ListenerCount(controller, "OnGameStateChanged"), Is.Zero);
            Assert.That(ListenerCount(controller, "OnInteractionModeChanged"), Is.Zero);
            TimeSpan stoppedTime = (TimeSpan)Call(controller, "GetTime");
            yield return null;
            Assert.That(Call(controller, "GetTime"), Is.EqualTo(stoppedTime));
        }

        returnEvent.RemoveEventHandler(root, onExit);
    }

    private static void AssertConfiguredMatch(
        MonoBehaviour root, MonoBehaviour board, object controller, MatchConfiguration request)
    {
        Assert.That(Read(root, "ActiveRequest"), Is.SameAs(request));
        Assert.That(Read(board, "Rows"), Is.EqualTo(request.Rows));
        Assert.That(Read(board, "Columns"), Is.EqualTo(request.Columns));
        Assert.That(Read(board, "CellCount"), Is.EqualTo(request.Rows * request.Columns));
        Assert.That(Read(controller, "MineCount"), Is.EqualTo(request.MineCount));
        Assert.That(Read(controller, "IsTimerRunning"), Is.True);
        Assert.That(Read(controller, "FlagCount"), Is.Zero);
        Assert.That(Read(controller, "InteractionMode").ToString(), Is.EqualTo("Reveal"));
        for (int row = 0; row < request.Rows; row++)
        {
            for (int column = 0; column < request.Columns; column++)
            {
                var cell = (Cell)Call(controller, "GetCell", column, row);
                Assert.That(cell.IsRevealed, Is.False);
                Assert.That(cell.MarkState, Is.EqualTo(CellMarkState.Empty));
            }
        }
    }

    private static void AssertResultButton(MonoBehaviour menu, string field, string label)
    {
        var button = SerializedReference<Component>(menu, field);
        Assert.That(button.gameObject.activeInHierarchy, Is.True);
        Assert.That(Read(button, "interactable"), Is.True);
        AssertResultText(FindText(button, "Label"), label);
    }

    private static void AssertResultText(TMP_Text text, string expected)
    {
        text.ForceMeshUpdate();
        Assert.That(text.text, Is.EqualTo(expected));
        Assert.That(text.isTextOverflowing, Is.False);
    }

    private static TMP_Text FindText(Component parent, string objectName)
    {
        return parent.GetComponentsInChildren<TMP_Text>(true).Single(component => component.name == objectName);
    }

    private static void AssertCleanSession(object session, MonoBehaviour board, Component result)
    {
        Assert.That(Read(session, "State").ToString(), Is.EqualTo("Playing"));
        Assert.That(Call(session, "GetTime"), Is.EqualTo(TimeSpan.Zero));
        Assert.That(Read(session, "IsTimerRunning"), Is.True);
        Assert.That(Read(session, "InteractionMode").ToString(), Is.EqualTo("Reveal"));
        Assert.That(Read(board, "CellCount"), Is.EqualTo(2));
        Assert.That(result.gameObject.activeSelf, Is.False);
        for (int column = 0; column < 2; column++)
        {
            var cell = (Cell)Call(session, "GetCell", column, 0);
            Assert.That(cell.IsRevealed, Is.False);
            Assert.That(cell.MarkState, Is.EqualTo(CellMarkState.Empty));
        }
    }

    private static int ListenerCount(object component, string eventName)
    {
        FieldInfo eventField = component.GetType().GetField(eventName, BindingFlags.Instance | BindingFlags.NonPublic);
        return ((Delegate)eventField.GetValue(component))?.GetInvocationList().Length ?? 0;
    }

    private static void InvokeButton(MonoBehaviour menu, string field)
    {
        Call(menu, "Show");
        ClickButton(menu, field);
    }

    private static void ClickButton(MonoBehaviour menu, string field)
    {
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
