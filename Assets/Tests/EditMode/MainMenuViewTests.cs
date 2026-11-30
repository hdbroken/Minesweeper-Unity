using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class MainMenuViewTests : ProfilePlayModeTests
{
    [UnityTest]
    public IEnumerator AuthoredFrontEndNavigatesAndSubmitsOnlyValidRequests()
    {
        PrepareProfileRoot();
        yield return new EnterPlayMode();
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
            "Assets/Scenes/MainScene.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;

        Type menuType = Type.GetType("MainMenuView, Assembly-CSharp", throwOnError: true);
        var menu = (MonoBehaviour)UnityEngine.Object.FindFirstObjectByType(menuType);
        using var bindings = new SerializedObject(menu);
        var received = new List<MatchConfiguration>();
        Action<MatchConfiguration> record = received.Add;
        EventInfo request = menuType.GetEvent("MatchRequested");
        request.AddEventHandler(menu, record);

        Button settings = Reference<Button>(bindings, "_settingsButton");
        Button credits = Reference<Button>(bindings, "_creditsButton");
        Button play = Reference<Button>(bindings, "_playButton");
        Button[] back = References<Button>(bindings, "_backButtons");
        Button[] difficulties = References<Button>(bindings, "_difficultyButtons");
        Button[] themes = References<Button>(bindings, "_themeButtons");
        Button start = Reference<Button>(bindings, "_startButton");

        Click(settings);
        GameObject settingsPage = Reference<GameObject>(bindings, "_settingsPage");
        Assert.That(settingsPage.activeInHierarchy, Is.True);
        CollectionAssert.AreEqual(new[] { back[1] }, settingsPage.GetComponentsInChildren<Selectable>());
        Click(back[1]);
        Click(credits);
        Assert.That(Reference<GameObject>(bindings, "_creditsPage").activeInHierarchy, Is.True);
        Click(back[2]);
        Click(play);
        Assert.That(Reference<GameObject>(bindings, "_setupPage").activeInHierarchy, Is.True);
        Click(back[0]);
        Click(play);

        TMP_Text[] presets = References<TMP_Text>(bindings, "_presetLabels");
        for (int i = 0; i < presets.Length; i++)
        {
            MatchConfiguration preset = MatchConfiguration.ForPreset((MatchDifficulty)i, MatchTheme.Beach);
            Assert.That(presets[i].text, Does.Contain($"{preset.Rows} × {preset.Columns} · {preset.MineCount} mines"));
        }

        Click(difficulties[(int)MatchDifficulty.Custom]);
        Click(themes[(int)MatchTheme.Space]);
        var rows = Reference<TMP_InputField>(bindings, "_rows");
        var columns = Reference<TMP_InputField>(bindings, "_columns");
        var mines = Reference<TMP_InputField>(bindings, "_mines");
        var feedback = Reference<TMP_Text>(bindings, "_feedback");
        var range = Reference<TMP_Text>(bindings, "_mineRange");
        var density = Reference<TMP_Text>(bindings, "_density");

        rows.text = "";
        AssertInvalid(start, feedback, received);
        rows.text = "6";
        columns.text = "12";
        Assert.That(range.text, Does.Contain("1–21"));
        mines.text = "22";
        AssertInvalid(start, feedback, received);
        Assert.That(density.text, Does.Contain("30.6"));
        mines.text = "21";
        Assert.That(start.interactable, Is.True);
        columns.text = "10";
        Assert.That(range.text, Does.Contain("1–18"));
        AssertInvalid(start, feedback, received);
        mines.text = "18";
        Assert.That(density.text, Does.Contain("30.0"));
        Assert.That(feedback.text, Is.Empty);
        Click(start);

        Assert.That(received, Has.Count.EqualTo(1));
        MatchConfiguration selection = received[0];
        Assert.That(selection.Difficulty, Is.EqualTo(MatchDifficulty.Custom));
        Assert.That(selection.Theme, Is.EqualTo(MatchTheme.Space));
        Assert.That(selection.Rows, Is.EqualTo(6));
        Assert.That(selection.Columns, Is.EqualTo(10));
        Assert.That(selection.MineCount, Is.EqualTo(18));

        request.RemoveEventHandler(menu, record);
        yield return new ExitPlayMode();
    }

    private static T Reference<T>(SerializedObject target, string field) where T : UnityEngine.Object
    {
        var value = target.FindProperty(field).objectReferenceValue as T;
        Assert.That(value, Is.Not.Null, field);
        return value;
    }

    private static T[] References<T>(SerializedObject target, string field) where T : UnityEngine.Object
    {
        SerializedProperty array = target.FindProperty(field);
        var values = new T[array.arraySize];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = (T)array.GetArrayElementAtIndex(i).objectReferenceValue;
            Assert.That(values[i], Is.Not.Null, field);
        }

        return values;
    }

    private static void Click(Button button)
    {
        Assert.That(button.gameObject.activeInHierarchy && button.interactable, Is.True, button.name);
        Press(button);
    }

    private static void Press(Button button)
    {
        var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
    }

    private static void AssertInvalid(Button start, TMP_Text feedback, List<MatchConfiguration> received)
    {
        Assert.That(start.interactable, Is.False);
        Assert.That(feedback.text, Is.Not.Empty);
        Press(start);
        start.onClick.Invoke();
        Assert.That(received, Is.Empty);
    }
}
