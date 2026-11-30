using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Minesweeper.Persistence;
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
    public IEnumerator StatisticsComparesCurrentAndSavedTotalsAndRecoversPendingWrites()
    {
        PrepareProfileRoot();
        GuestProfileSession.Open(ProfileRoot);
        File.WriteAllText(Path.Combine(ProfileRoot, "guest.json.pending"), "{");
        yield return new EnterPlayMode();
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
            "Assets/Scenes/MainScene.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        ReopenStatistics();

        GuestProfileSession profile = GuestProfileSession.Current;
        AddWin(profile);
        using (SerializedObject statistics = FindStatistics())
        {
            ReopenStatistics();
            TMP_Text status = Reference<TMP_Text>(statistics, "_profileStatus");
            Button totals = Reference<Button>(statistics, "_totalsButton");
            Button recover = Reference<Button>(statistics, "_recoveryButton");
            Assert.That(status.text, Does.Contain("Interrupted profile write").And.Contain("memory-only"));
            Assert.That(DisplayedWins(statistics), Is.EqualTo("1"));
            Assert.That(Reference<TMP_Text>(statistics, "_totalsButtonLabel").text, Is.EqualTo("View saved totals"));
            yield return CaptureStatistics("interrupted-current");
            Click(totals);
            Assert.That(status.text, Does.Contain("Showing saved totals"));
            Assert.That(DisplayedWins(statistics), Is.EqualTo("0"));
            yield return CaptureStatistics("interrupted-saved");
            Click(recover);
            Assert.That(status.text, Is.EqualTo("Profile saved."));
            Assert.That(DisplayedWins(statistics), Is.EqualTo("1"));
            Assert.That(totals.gameObject.activeSelf || recover.gameObject.activeSelf, Is.False);
            Assert.That(GuestProfileSession.Open(ProfileRoot).Snapshot.Wins, Is.EqualTo(1));
        }

        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
            "Assets/Scenes/MainScene.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        ReopenStatistics();
        using SerializedObject reloaded = FindStatistics();
        Assert.That(Reference<TMP_Text>(reloaded, "_profileStatus").text, Is.EqualTo("Profile saved."));
        Assert.That(DisplayedWins(reloaded), Is.EqualTo("1"));
        yield return CaptureStatistics("saved");
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator StatisticsLabelsUnavailableAndReadOnlyProfiles(
        [Values("backup", "unreadable", "unavailable")] string state)
    {
        PrepareProfileRoot();
        string primary = Path.Combine(ProfileRoot, "guest.json");
        if (state == "backup")
        {
            GuestProfileSession fixture = GuestProfileSession.Open(ProfileRoot);
            Assert.That(fixture.TrySave(fixture.Snapshot), Is.True);
        }

        if (state == "unavailable")
        {
            Directory.CreateDirectory(primary);
        }
        else
        {
            File.WriteAllText(primary, "{\"schemaVersion\":3}");
        }

        yield return new EnterPlayMode();
        GuestProfileSession profile = GuestProfileSession.Current;
        AddWin(profile);
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
            "Assets/Scenes/MainScene.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        ReopenStatistics();

        using SerializedObject statistics = FindStatistics();
        TMP_Text status = Reference<TMP_Text>(statistics, "_profileStatus");
        Button totals = Reference<Button>(statistics, "_totalsButton");
        Button recover = Reference<Button>(statistics, "_recoveryButton");
        string description = state switch
        {
            "backup" => "Recovered backup",
            "unreadable" => "Profile could not be read",
            _ => "Profile storage unavailable"
        };
        Assert.That(status.text, Does.Contain(description).And.Contain("memory-only"));
        Assert.That(DisplayedWins(statistics), Is.EqualTo("1"));
        Assert.That(totals.gameObject.activeSelf, Is.EqualTo(state == "backup"));
        Assert.That(recover.gameObject.activeSelf, Is.EqualTo(state == "unavailable"));
        yield return CaptureStatistics(state);
        if (state == "backup")
        {
            Click(totals);
            Assert.That(status.text, Does.Contain("Showing backup totals"));
            Assert.That(DisplayedWins(statistics), Is.EqualTo("0"));
        }
        else if (state == "unavailable")
        {
            Directory.Delete(Path.Combine(ProfileRoot, "guest.json"));
            Click(recover);
            Assert.That(status.text, Is.EqualTo("Profile saved."));
            Assert.That(GuestProfileSession.Open(ProfileRoot).Snapshot.Wins, Is.EqualTo(1));
        }

        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator StatisticsReloadsTheConfirmedHistoryAfterAWriterConflict()
    {
        PrepareProfileRoot();
        yield return new EnterPlayMode();
        GuestProfileSession profile = GuestProfileSession.Current;
        AddWin(GuestProfileSession.Open(ProfileRoot));
        AddWin(profile);
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
            "Assets/Scenes/MainScene.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        ReopenStatistics();

        using SerializedObject statistics = FindStatistics();
        TMP_Text status = Reference<TMP_Text>(statistics, "_profileStatus");
        Assert.That(status.text, Does.Contain("Profile changed elsewhere").And.Contain("discards temporary progress"));
        yield return CaptureStatistics("conflict");
        Click(Reference<Button>(statistics, "_recoveryButton"));
        Assert.That(status.text, Is.EqualTo("Saved profile reloaded. Temporary progress was discarded."));
        Assert.That(DisplayedWins(statistics), Is.EqualTo("1"));
        Assert.That(profile.HasTemporaryProgress, Is.False);
        Assert.That(GuestProfileSession.Open(ProfileRoot).Snapshot.Wins, Is.EqualTo(1));
        yield return new ExitPlayMode();
    }

    private static void AddWin(GuestProfileSession profile)
    {
        Guid matchId = Guid.NewGuid();
        profile.RecordMatchStart(matchId, MatchDifficulty.Easy);
        profile.ResolveMatch(matchId, MatchOutcome.Win, TimeSpan.FromSeconds(4));
    }

    private static SerializedObject FindStatistics()
    {
        Type type = Type.GetType("StatisticsView, Assembly-CSharp", throwOnError: true);
        return new SerializedObject(UnityEngine.Object.FindFirstObjectByType(type));
    }

    private static void ReopenStatistics()
    {
        Type type = Type.GetType("MainMenuView, Assembly-CSharp", throwOnError: true);
        using var menu = new SerializedObject(UnityEngine.Object.FindFirstObjectByType(type));
        var statistics = Reference<MonoBehaviour>(menu, "_statisticsPage");
        if (statistics.gameObject.activeInHierarchy)
        {
            Click(statistics.transform.Find("Back(Clone)").GetComponent<Button>());
        }

        Click(Reference<Button>(menu, "_statisticsButton"));
    }

    private static string DisplayedWins(SerializedObject statistics)
    {
        return ((TMP_Text)statistics.FindProperty("_overall._wins").objectReferenceValue).text;
    }

    private static IEnumerator CaptureStatistics(string state)
    {
        yield return null;
        Canvas.ForceUpdateCanvases();
        using SerializedObject statistics = FindStatistics();
        TMP_Text status = Reference<TMP_Text>(statistics, "_profileStatus");
        status.ForceMeshUpdate();
        Assert.That(status.isTextOverflowing, Is.False, state);
        string output = Environment.GetEnvironmentVariable("MINESWEEPER_STATS_CAPTURE");
        if (!string.IsNullOrEmpty(output))
        {
            RenderStatistics(Path.Combine(output, state + ".png"), 390, 844);
            if (state == "saved" || state == "conflict")
            {
                RenderStatistics(Path.Combine(output, state + "-landscape.png"), 960, 600);
            }
        }
    }

    private static void RenderStatistics(string output, int width, int height)
    {
        Camera camera = Camera.main;
        RenderTexture target = RenderTexture.GetTemporary(width, height, 24);
        RenderTexture previousTarget = camera.targetTexture;
        RenderTexture previousActive = RenderTexture.active;
        Texture2D image = new Texture2D(width, height, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            File.WriteAllBytes(output, image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.DestroyImmediate(image);
        }
    }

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
        Type settingsType = Type.GetType("SettingsView, Assembly-CSharp", throwOnError: true);
        using var settingsBindings = new SerializedObject(settingsPage.GetComponent(settingsType));
        Click(Reference<Button>(settingsBindings, "_back"));
        Click(credits);
        Assert.That(Reference<GameObject>(bindings, "_creditsPage").activeInHierarchy, Is.True);
        Click(back[1]);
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
