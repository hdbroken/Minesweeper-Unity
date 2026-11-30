using System;
using System.Collections;
using System.Collections.Generic;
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
