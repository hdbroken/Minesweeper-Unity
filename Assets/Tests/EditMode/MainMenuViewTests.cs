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

    [Test]
    public void StatisticsHistorySlotsLinkToTheSavedPrefab()
    {
        Scene preview = EditorSceneManager.OpenPreviewScene("Assets/Scenes/MainScene.unity");
        try
        {
            Type type = Type.GetType("MatchHistoryView, Assembly-CSharp", throwOnError: true);
            MonoBehaviour historyView = null;
            foreach (GameObject root in preview.GetRootGameObjects())
            {
                historyView = root.GetComponentInChildren(type, includeInactive: true) as MonoBehaviour;
                if (historyView != null)
                {
                    break;
                }
            }

            Assert.That(historyView, Is.Not.Null);
            using var history = new SerializedObject(historyView);
            TMP_Text[] rows = References<TMP_Text>(history, "_rows");
            Assert.That(rows, Has.Length.EqualTo(4));
            foreach (TMP_Text row in rows)
            {
                TMP_Text source = PrefabUtility.GetCorrespondingObjectFromSource(row);
                Assert.That(source, Is.Not.Null);
                Assert.That(AssetDatabase.GetAssetPath(source), Is.EqualTo("Assets/Prefabs/StatisticsResultRow.prefab"));
                Assert.That(source.font, Is.Not.Null);
                Assert.That(source.fontSharedMaterial, Is.Not.Null);
            }
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }

    [UnityTest]
    public IEnumerator StatisticsHistoryAndRecordsUseSavedSlotsAndPreserveBack()
    {
        PrepareProfileRoot();
        yield return new EnterPlayMode();
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
            "Assets/Scenes/MainScene.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        ReopenStatistics();

        using SerializedObject statistics = FindStatistics();
        using var history = new SerializedObject(Reference<MonoBehaviour>(statistics, "_matchHistory"));
        TMP_Text[] rows = References<TMP_Text>(history, "_rows");
        Assert.That(rows, Has.Length.EqualTo(4));
        foreach (TMP_Text row in rows)
        {
            Assert.That(row.font, Is.Not.Null);
        }

        Button historyTab = Reference<Button>(history, "_historyTab");
        Button recordsTab = Reference<Button>(history, "_recordsTab");
        Button nextPage = Reference<Button>(history, "_nextPage");
        TMP_Text empty = Reference<TMP_Text>(history, "_empty");
        TMP_Text page = Reference<TMP_Text>(history, "_pageLabel");
        Click(historyTab);
        Assert.That(empty.gameObject.activeInHierarchy, Is.True);
        Assert.That(empty.text, Is.EqualTo("No match history yet."));
        Assert.That(nextPage.gameObject.activeInHierarchy, Is.False);
        yield return CaptureHistory("history-empty", history);

        GuestProfileSession profile = GuestProfileSession.Current;
        var easy = MatchConfiguration.ForPreset(MatchDifficulty.Easy, LegacyThemeIds.Beach);
        var custom = new MatchConfiguration(MatchDifficulty.Custom, LegacyThemeIds.Space, 9, 9, 10);
        var onlyDefeats = MatchConfiguration.ForPreset(MatchDifficulty.Hard, LegacyThemeIds.Forest);
        for (int index = 0; index < 4; index++)
        {
            AddHistoryResult(profile, easy, MatchOutcome.Win, TimeSpan.FromSeconds(20 + index));
        }
        AddHistoryResult(profile, custom, MatchOutcome.Win, TimeSpan.FromSeconds(9));
        AddHistoryResult(profile, onlyDefeats, MatchOutcome.Loss, TimeSpan.FromSeconds(5));

        ReopenStatistics();
        Assert.That(DisplayedWins(statistics), Is.EqualTo("5"));
        Click(historyTab);
        Assert.That(page.text, Is.EqualTo("1 / 2"));
        Assert.That(rows[0].text, Does.Contain("Defeat").And.Contain("Hard").And.Contain("16 x 16")
            .And.Contain("55 mines").And.Contain("00:05.000").And.Contain("UTC"));
        yield return CaptureHistory("history-full", history);
        Click(nextPage);
        Assert.That(page.text, Is.EqualTo("2 / 2"));
        Assert.That(rows[2].transform.parent.gameObject.activeInHierarchy, Is.False);
        Assert.That(nextPage.interactable, Is.False);
        Click(Reference<Button>(history, "_outcome"));
        Click(Reference<Button>(history, "_outcome"));
        Assert.That(rows[0].text, Does.Contain("Defeat"));
        Assert.That(rows[1].transform.parent.gameObject.activeInHierarchy, Is.False);
        Click(Reference<Button>(history, "_difficulty"));
        Assert.That(empty.text, Is.EqualTo("No results match these filters."));
        Assert.That(empty.gameObject.activeInHierarchy, Is.True);

        Click(recordsTab);
        Assert.That(rows[0].text, Does.StartWith("#1").And.Contain("00:09.000").And.Contain("9 x 9"));
        yield return CaptureHistory("records-full", history);
        Click(nextPage);
        Assert.That(rows[0].text, Does.StartWith("#5"));
        Click(Reference<Button>(history, "_nextConfiguration"));
        Assert.That(Reference<TMP_Text>(history, "_configurationLabel").text, Does.Contain("16 x 16"));
        Assert.That(empty.text, Is.EqualTo("No victories for this configuration."));
        Assert.That(empty.gameObject.activeInHierarchy, Is.True);
        yield return CaptureHistory("records-empty", history);

        SavedMatchState temporary = SavedMatchState.CreateUnstarted(easy);
        Assert.That(profile.TryCreatePendingMatch(temporary), Is.True);
        File.WriteAllText(Path.Combine(ProfileRoot, "guest.json.pending"), "{");
        Assert.That(profile.TryResolvePendingMatch(temporary.MatchId, MatchOutcome.Win, TimeSpan.FromSeconds(1),
            (0, 0)), Is.False);
        ReopenStatistics();
        Click(historyTab);
        Assert.That(rows[0].text, Does.Contain("Temporary"));
        Assert.That(Reference<TMP_Text>(statistics, "_profileStatus").text,
            Does.Contain("Interrupted profile write").And.Contain("memory-only"));
        yield return CaptureHistory("history-temporary", history);
        Click(Reference<Button>(statistics, "_totalsButton"));
        Assert.That(rows[0].text, Does.Not.Contain("Temporary"));
        Click(Reference<Button>(history, "_summaryTab"));
        Assert.That(DisplayedWins(statistics), Is.EqualTo("5"));
        Click(((MonoBehaviour)statistics.targetObject).transform.Find("Back(Clone)").GetComponent<Button>());
        Assert.That(((MonoBehaviour)statistics.targetObject).gameObject.activeInHierarchy, Is.False);
        yield return new ExitPlayMode();
    }

    private static IEnumerator CaptureHistory(string state, SerializedObject history)
    {
        yield return null;
        Canvas.ForceUpdateCanvases();
        var view = (MonoBehaviour)history.targetObject;
        foreach (TMP_Text text in view.GetComponentsInChildren<TMP_Text>())
        {
            text.ForceMeshUpdate();
            Assert.That(text.isTextOverflowing, Is.False, $"{state}: {text.transform.parent.name}/{text.name}");
        }

        string output = Environment.GetEnvironmentVariable("MINESWEEPER_HISTORY_CAPTURE");
        if (!string.IsNullOrEmpty(output))
        {
            RenderScene(Path.Combine(output, state + "-portrait.png"), 390, 844);
            RenderScene(Path.Combine(output, state + "-landscape.png"), 960, 600);
            RenderScene(Path.Combine(output, state + "-small.png"), 320, 568);
        }
    }

    private static void AddHistoryResult(GuestProfileSession profile, MatchConfiguration configuration,
        MatchOutcome outcome, TimeSpan elapsed)
    {
        SavedMatchState pending = SavedMatchState.CreateUnstarted(configuration);
        Assert.That(profile.TryCreatePendingMatch(pending), Is.True);
        Assert.That(profile.TryResolvePendingMatch(pending.MatchId, outcome, elapsed, (0, 0)), Is.True);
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
            RenderScene(Path.Combine(output, state + ".png"), 390, 844);
            if (state == "saved" || state == "conflict")
            {
                RenderScene(Path.Combine(output, state + "-landscape.png"), 960, 600);
            }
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
            MatchConfiguration preset = MatchConfiguration.ForPreset((MatchDifficulty)i, LegacyThemeIds.Beach);
            Assert.That(presets[i].text, Does.Contain($"{preset.Rows} × {preset.Columns} · {preset.MineCount} mines"));
        }

        Click(difficulties[(int)MatchDifficulty.Custom]);
        Click(themes[LegacyThemeIds.Space]);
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
        Assert.That(selection.Theme, Is.EqualTo(LegacyThemeIds.Space));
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
