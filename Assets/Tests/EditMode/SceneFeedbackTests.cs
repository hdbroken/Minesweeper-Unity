using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using Minesweeper.Persistence;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed class SceneFeedbackTests : ProfilePlayModeTests
{
    [UnityTest]
    public IEnumerator AuthoredPulseUsesAcceptedActionsAndReleasesAnInterruptedResult()
    {
        PrepareProfileRoot();
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync("Beach");
        yield return null;

        MonoBehaviour owner = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
            .Single(item => item.GetType().Name == "SceneFeedback");
        using var bindings = new SerializedObject(owner);
        var visual = (MonoBehaviour)bindings.FindProperty("_visual").objectReferenceValue;
        Assert.That(visual, Is.Not.Null);
        using var authored = new SerializedObject(visual);
        var target = (Transform)authored.FindProperty("_target").objectReferenceValue;
        Assert.That(target, Is.Not.Null);
        Assert.That(target.name, Is.EqualTo("Coastal Shell"));
        Assert.That(target.gameObject.scene, Is.EqualTo(SceneManager.GetActiveScene()));
        Vector3 rest = target.localScale;
        Assert.That(Pulse(visual), Is.Null);

        var board = new Board(5, 1, 2, seed: 3);
        using IDisposable controller = CreateController(board);
        Bind(owner, controller);
        Bind(owner, controller);
        Assert.That(OwnerSubscriptionCount(controller, owner), Is.EqualTo(1));
        SetMode(controller, CellInteractionMode.Flag);
        Click(controller, 4);
        object flag = Pulse(visual);
        Assert.That(flag, Is.Not.Null);
        SetMode(controller, CellInteractionMode.Question);
        Click(controller, 4);
        object question = Pulse(visual);
        Assert.That(question, Is.Not.SameAs(flag));
        Click(controller, 4);
        object removal = Pulse(visual);
        Assert.That(removal, Is.Not.SameAs(question));
        SetMode(controller, CellInteractionMode.Reveal);
        Click(controller, 0);
        Assert.That(board.RevealedCellsCount, Is.GreaterThan(1));
        object expansion = Pulse(visual);
        Assert.That(expansion, Is.Not.SameAs(removal));
        Click(controller, 0);
        Assert.That(Pulse(visual), Is.SameAs(expansion));
        Click(controller, FindMine(board));
        Assert.That(State(controller), Is.EqualTo("Lost"));
        Assert.That(Pulse(visual), Is.Not.SameAs(expansion));
        SeekPulseAccent(visual, authored.FindProperty("_duration").floatValue);
        Assert.That(target.localScale.x, Is.LessThan(rest.x));
        CapturePulse("defeat");

        Bind(owner, null);
        Assert.That(OwnerSubscriptionCount(controller, owner), Is.Zero);
        Assert.That(Pulse(visual), Is.Null);
        Assert.That(target.localScale, Is.EqualTo(rest));
        var sfx = (AudioSource)bindings.FindProperty("_effects").objectReferenceValue;
        Assert.That(sfx.isPlaying, Is.False);

        var winningBoard = new Board(4, 1, 1, seed: 3);
        using IDisposable winning = CreateController(winningBoard);
        Bind(owner, winning);
        Click(winning, 0);
        for (int column = 0; column < 4; column++)
        {
            if (!winningBoard.GetCell(column, 0).IsMine)
            {
                Click(winning, column);
            }
        }
        Assert.That(State(winning), Is.EqualTo("Won"));
        SeekPulseAccent(visual, authored.FindProperty("_duration").floatValue);
        Assert.That(target.localScale.x, Is.GreaterThan(rest.x));
        CapturePulse("victory");
        visual.enabled = false;
        Assert.That(target.localScale, Is.EqualTo(rest));
        Assert.That(Pulse(visual), Is.Null);

        var optionalBoard = new Board(4, 1, 1, seed: 3);
        using IDisposable optional = CreateController(optionalBoard);
        Bind(owner, null);
        bindings.FindProperty("_effects").objectReferenceValue = null;
        authored.FindProperty("_target").objectReferenceValue = null;
        authored.ApplyModifiedPropertiesWithoutUndo();
        bindings.ApplyModifiedPropertiesWithoutUndo();
        visual.enabled = true;
        Bind(owner, optional);
        Click(optional, 0);
        Assert.That(optionalBoard.RevealedCellsCount, Is.GreaterThan(0));
        Assert.That(Pulse(visual), Is.Null);
        Bind(owner, null);
    }

    private static IDisposable CreateController(Board board)
    {
        Type type = Type.GetType("GameController, Assembly-CSharp", throwOnError: true);
        return (IDisposable)Activator.CreateInstance(type, board, new GameTimer());
    }

    private static void Bind(MonoBehaviour owner, IDisposable controller) =>
        owner.GetType().GetMethod("BindMatch").Invoke(owner, new object[] { controller });

    private static void SetMode(IDisposable controller, CellInteractionMode mode) =>
        controller.GetType().GetMethod("SetInteractionMode").Invoke(controller, new object[] { mode });

    private static void Click(IDisposable controller, int column) =>
        controller.GetType().GetMethod("HandleCellClick").Invoke(controller, new object[] { column, 0 });

    private static string State(IDisposable controller) =>
        controller.GetType().GetProperty("State").GetValue(controller).ToString();

    private static int FindMine(Board board) =>
        Enumerable.Range(0, 5).First(column => board.GetCell(column, 0).IsMine);

    private static int OwnerSubscriptionCount(IDisposable controller, MonoBehaviour owner)
    {
        var field = controller.GetType().GetField("CellActionAccepted", BindingFlags.Instance | BindingFlags.NonPublic);
        var subscriptions = (Delegate)field.GetValue(controller);
        return subscriptions?.GetInvocationList().Count(listener => ReferenceEquals(listener.Target, owner)) ?? 0;
    }

    private static object Pulse(MonoBehaviour visual) =>
        visual.GetType().GetField("_pulse", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(visual);

    private static void SeekPulseAccent(MonoBehaviour visual, float duration)
    {
        object pulse = Pulse(visual);
        Assert.That(pulse, Is.Not.Null);
        Type extensions = pulse.GetType().Assembly.GetType("DG.Tweening.TweenExtensions", throwOnError: true);
        extensions.GetMethod("Goto").Invoke(null, new object[] { pulse, duration * 0.4f, false });
    }

    private static void CapturePulse(string name)
    {
        string output = Environment.GetEnvironmentVariable("MINESWEEPER_FEEDBACK_CAPTURE");
        if (!string.IsNullOrEmpty(output))
        {
            RenderScene(Path.Combine(output, name + ".png"), 390, 844);
        }
    }

    [Test]
    public void ReportsExactlyOneAcceptedCellActionIncludingExpansion()
    {
        Type type = Type.GetType("GameController, Assembly-CSharp", throwOnError: true);
        var board = new Board(5, 1, 2, seed: 3);
        using var controller = (IDisposable)Activator.CreateInstance(type, board, new GameTimer());
        var actions = new List<string>();
        EventInfo cellAction = type.GetEvent("CellActionAccepted");
        var parameter = Expression.Parameter(cellAction.EventHandlerType.GetGenericArguments()[0]);
        Action<object> record = action => actions.Add(action.ToString());
        cellAction.AddEventHandler(controller, Expression.Lambda(cellAction.EventHandlerType,
            Expression.Invoke(Expression.Constant(record), Expression.Convert(parameter, typeof(object))), parameter).Compile());
        var click = (Action<int, int>)type.GetMethod("HandleCellClick").CreateDelegate(typeof(Action<int, int>), controller);
        var mode = (Action<CellInteractionMode>)type.GetMethod("SetInteractionMode")
            .CreateDelegate(typeof(Action<CellInteractionMode>), controller);

        click(-1, 0);
        mode(CellInteractionMode.Flag);
        click(4, 0);
        mode(CellInteractionMode.Question);
        click(4, 0);
        click(4, 0);
        mode(CellInteractionMode.Reveal);
        click(0, 0);
        click(0, 0);
        Assert.That(board.RevealedCellsCount, Is.GreaterThan(1));
        int mine = Enumerable.Range(0, 5).First(column => board.GetCell(column, 0).IsMine);
        click(mine, 0);
        click(mine, 0);
        Assert.That(actions, Is.EqualTo(new[] { "Flag", "Question", "ClearMark", "Reveal", "Reveal" }));
    }

    [UnityTest]
    public IEnumerator AllAuthoredScenesUseOneLocalPairOfChannels()
    {
        PrepareProfileRoot();
        var settings = PlayerPreferencesSession.Open(PreferencesRoot);
        settings.Apply(new PlayerPreferences(false, 0.2f, true, 0.75f, false,
            LegacyThemeIds.Beach, MatchDifficulty.Easy, 9, 9, 10));
        Assert.That(settings.TryCommit(), Is.True);
        yield return new EnterPlayMode();
        foreach (int buildIndex in new[] { 0, 1, 2, 3, 0 })
        {
            yield return SceneManager.LoadSceneAsync(buildIndex);
            yield return null;
            MonoBehaviour[] owners = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
                .Where(component => component.GetType().Name == "SceneFeedback").ToArray();
            Assert.That(owners.Length, Is.EqualTo(1));
            MonoBehaviour feedback = owners[0];
            var serialized = new SerializedObject(feedback);
            var music = (AudioSource)serialized.FindProperty("_music").objectReferenceValue;
            var effects = (AudioSource)serialized.FindProperty("_effects").objectReferenceValue;
            var visual = (MonoBehaviour)serialized.FindProperty("_visual").objectReferenceValue;
            Assert.That(visual == null, Is.EqualTo(buildIndex == 0));
            Assert.That(music, Is.Not.SameAs(effects));
            Assert.That(music.clip, Is.Not.Null);
            Assert.That(music.loop && music.mute && !music.playOnAwake, Is.True);
            Assert.That(music.volume, Is.EqualTo(0.2f));
            Assert.That(effects.mute || effects.playOnAwake, Is.False);
            Assert.That(effects.volume, Is.EqualTo(0.75f));
            Assert.That(UnityEngine.Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Any(button => Enumerable.Range(0, button.onClick.GetPersistentEventCount())
                    .Any(index => button.onClick.GetPersistentTarget(index) == feedback)), Is.True);
            if (buildIndex != 0)
            {
                var initializer = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
                    .Single(component => component.GetType().Name == "GameInitializer");
                Assert.That(new SerializedObject(initializer).FindProperty("_feedback").objectReferenceValue,
                    Is.SameAs(feedback));
            }

            var live = (PlayerPreferencesSession)feedback.GetType().GetProperty("Preferences").GetValue(feedback);
            live.Apply(new PlayerPreferences(true, 0.4f, false, 0.6f, true,
                LegacyThemeIds.Beach, MatchDifficulty.Easy, 9, 9, 10));
            Assert.That(music.mute, Is.False);
            Assert.That(music.volume, Is.EqualTo(0.4f));
            Assert.That(effects.mute, Is.True);
            Assert.That(effects.volume, Is.EqualTo(0.6f));
        }
    }
}
