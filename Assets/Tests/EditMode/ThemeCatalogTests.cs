using System.Collections;
using System.IO;
using System.Linq;
using Minesweeper.Persistence;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed class ThemeCatalogTests : ProfilePlayModeTests
{
    private const int ExtraTheme = 417;

    [UnityTest]
    public IEnumerator SelectorsAndContinueShareCatalogWithoutChangingStoredIds()
    {
        PrepareProfileRoot();
        var preferences = PlayerPreferencesSession.Open(PreferencesRoot);
        preferences.Apply(new PlayerPreferences(false, 0.4f, true, 0.7f, false,
            ExtraTheme, MatchDifficulty.Easy, 9, 9, 10));
        Assert.That(preferences.TryCommit(), Is.True);
        var expected = SavedMatchState.CreateUnstarted(MatchConfiguration.ForPreset(MatchDifficulty.Easy, ExtraTheme));
        Assert.That(GuestProfileSession.Open(ProfileRoot).TryCreatePendingMatch(expected), Is.True);
        File.WriteAllText(Path.Combine(ProfileRoot, "expected-match-id"), expected.MatchId.ToString("D"));
        File.Copy(Path.Combine(ProfileRoot, "guest.json"), Path.Combine(ProfileRoot, "original-save.json"));

        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync(0);
        string savedFile = Path.Combine(ProfileRoot, "guest.json");
        string originalSave = File.ReadAllText(Path.Combine(ProfileRoot, "original-save.json"));
        var expectedId = System.Guid.Parse(File.ReadAllText(Path.Combine(ProfileRoot, "expected-match-id")));
        var menu = Find("MainMenuView");
        var settings = Find("SettingsView");
        var authoredCatalog = Reference<ScriptableObject>(menu, "_themeCatalog");
        Assert.That(Reference<ScriptableObject>(settings, "_themeCatalog"), Is.SameAs(authoredCatalog));
        foreach (string pager in new[] { "_previousThemePage", "_nextThemePage" })
        {
            var button = Reference<Button>(menu, pager);
            Assert.That(button.onClick.GetPersistentMethodName(0), Is.EqualTo("PlayButton"));
        }

        var catalog = Object.Instantiate(authoredCatalog);
        SetCatalog(menu, catalog);
        SetCatalog(settings, catalog);
        using var asset = new SerializedObject(catalog);
        var entries = asset.FindProperty("_entries");
        Assert.That(entries.arraySize, Is.EqualTo(3));
        Assert.That(GuestProfileSession.Current.PendingMatch.MatchId, Is.EqualTo(expectedId));
        Assert.That(GuestProfileSession.Current.PendingMatch.Configuration.Theme, Is.EqualTo(ExtraTheme));
        Assert.That(PlayerPreferencesSession.Open(PreferencesRoot).Current.DefaultTheme, Is.EqualTo(ExtraTheme));

        Click(menu, "_continueButton");
        Assert.That(Reference<Button>(menu, "_continueButton").interactable, Is.False);
        Assert.That(Reference<TMP_Text>(menu, "_pendingDetails").text, Does.Contain("Unavailable theme (417)"));
        Assert.That(File.ReadAllText(savedFile), Is.EqualTo(originalSave));
        Click(menu, "_playButton");
        Assert.That(LabelAt(menu, 0).text, Is.EqualTo("Beach"));
        Assert.That(SlotAt(menu, 0).interactable, Is.False);
        Assert.That(Reference<Button>(menu, "_nextThemePage").gameObject.activeSelf, Is.False);
        yield return Capture("01-original-three");
        Assert.That(PlayerPreferencesSession.Open(PreferencesRoot).Current.DefaultTheme, Is.EqualTo(ExtraTheme));

        entries.arraySize = 6;
        Configure(entries, 3, ExtraTheme, "New display label", "Forest", true);
        Configure(entries, 4, 418, "Missing", null, true);
        Configure(entries, 5, 419, "Disabled", "Space", false);
        asset.ApplyModifiedPropertiesWithoutUndo();

        BackFromSetup(menu);
        Assert.That(Reference<Button>(menu, "_continueButton").interactable, Is.True);
        Click(menu, "_playButton");
        Assert.That(LabelAt(menu, 0).text, Is.EqualTo("New display label"));
        Assert.That(SlotAt(menu, 0).interactable, Is.False);
        Assert.That(SlotAt(menu, 1).gameObject.activeSelf, Is.False);
        yield return Capture("02-last-page");
        Click(menu, "_previousThemePage");
        Assert.That(LabelAt(menu, 2).text, Is.EqualTo("Space"));
        yield return Capture("03-first-page");
        Click(menu, "_nextThemePage");
        Assert.That(SlotAt(menu, 0).interactable, Is.False);

        BackFromSetup(menu);
        entries.MoveArrayElement(3, 0);
        asset.ApplyModifiedPropertiesWithoutUndo();
        Click(menu, "_playButton");
        Assert.That(LabelAt(menu, 0).text, Is.EqualTo("New display label"));
        Assert.That(SlotAt(menu, 0).interactable, Is.False);
        BackFromSetup(menu);

        Click(menu, "_settingsButton");
        Assert.That(Reference<TMP_Text>(settings, "_themeLabel").text, Is.EqualTo("New display label"));
        Click(settings, "_theme");
        Assert.That(Reference<TMP_Text>(settings, "_themeLabel").text, Is.EqualTo("Beach"));
        for (int index = 0; index < 3; index++)
        {
            Click(settings, "_theme");
        }

        Click(settings, "_back");
        Assert.That(PlayerPreferencesSession.Open(PreferencesRoot).Current.DefaultTheme, Is.EqualTo(ExtraTheme));

        entries.MoveArrayElement(0, 3);
        Configure(entries, 5, ExtraTheme, "Repeated ID", "Space", false);
        for (int index = 0; index < 3; index++)
        {
            entries.GetArrayElementAtIndex(index).FindPropertyRelative("_enabled").boolValue = false;
        }

        asset.ApplyModifiedPropertiesWithoutUndo();
        Click(menu, "_playButton");
        Assert.That(Reference<Button>(menu, "_startButton").interactable, Is.False);
        Assert.That(Reference<TMP_Text>(menu, "_themeHeading").text, Is.EqualTo("No themes are available."));
        Assert.That(SlotAt(menu, 0).gameObject.activeSelf, Is.False);
        yield return Capture("04-empty");
        BackFromSetup(menu);
        Assert.That(Reference<Button>(menu, "_continueButton").interactable, Is.False);
        Click(menu, "_settingsButton");
        Assert.That(Reference<Button>(settings, "_theme").interactable, Is.False);
        Click(settings, "_back");

        Configure(entries, 5, 419, "Disabled", "Space", false);
        asset.ApplyModifiedPropertiesWithoutUndo();
        Click(menu, "_playButton");
        BackFromSetup(menu);
        Assert.That(File.ReadAllText(savedFile), Is.EqualTo(originalSave));
        Click(menu, "_continueButton");
        float deadline = Time.realtimeSinceStartup + 10;
        while (SceneManager.GetActiveScene().name != "Forest" && Time.realtimeSinceStartup < deadline)
        {
            yield return null;
        }

        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Forest"));
        yield return null;
        var session = Find("AuthoredGameSession");
        var request = (MatchConfiguration)session.GetType().GetProperty("ActiveRequest").GetValue(session);
        Assert.That(request.Theme, Is.EqualTo(ExtraTheme));
        Assert.That(GuestProfileSession.Current.PendingMatch.MatchId, Is.EqualTo(expectedId));
        Object.Destroy(catalog);
    }

    private static IEnumerator Capture(string state)
    {
        string output = System.Environment.GetEnvironmentVariable("MINESWEEPER_THEME_CAPTURE");
        if (!string.IsNullOrEmpty(output))
        {
            float deadline = Time.realtimeSinceStartup + 0.2f;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            RenderScene(Path.Combine(output, state + ".png"), 390, 844);
        }
    }

    private static void Configure(SerializedProperty entries, int index, int id, string label, string scene, bool enabled)
    {
        var entry = entries.GetArrayElementAtIndex(index);
        entry.FindPropertyRelative("_id").intValue = id;
        entry.FindPropertyRelative("_label").stringValue = label;
        entry.FindPropertyRelative("_enabled").boolValue = enabled;
        string path = scene == null ? string.Empty : $"Assets/GeneratedThemes/Scenes/{scene}.unity";
        entry.FindPropertyRelative("_scene").objectReferenceValue = scene == null
            ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
        entry.FindPropertyRelative("_scenePath").stringValue = path;
    }

    private static void SetCatalog(Object view, ScriptableObject catalog)
    {
        using var bindings = new SerializedObject(view);
        bindings.FindProperty("_themeCatalog").objectReferenceValue = catalog;
        bindings.ApplyModifiedPropertiesWithoutUndo();
    }

    private static MonoBehaviour Find(string name) => Object.FindObjectsByType<MonoBehaviour>(
        FindObjectsInactive.Include, FindObjectsSortMode.None).Single(item => item.GetType().Name == name);

    private static T Reference<T>(Object view, string field) where T : Object
    {
        using var bindings = new SerializedObject(view);
        return (T)bindings.FindProperty(field).objectReferenceValue;
    }

    private static T Item<T>(Object view, string field, int index) where T : Object
    {
        using var bindings = new SerializedObject(view);
        return (T)bindings.FindProperty(field).GetArrayElementAtIndex(index).objectReferenceValue;
    }

    private static Button SlotAt(Object menu, int index) => Item<Button>(menu, "_themeButtons", index);
    private static TMP_Text LabelAt(Object menu, int index) => Item<TMP_Text>(menu, "_themeLabels", index);
    private static void Click(Object view, string field) => Reference<Button>(view, field).onClick.Invoke();

    private static void BackFromSetup(Object menu)
    {
        using var bindings = new SerializedObject(menu);
        var buttons = bindings.FindProperty("_backButtons");
        var back = Enumerable.Range(0, buttons.arraySize)
            .Select(index => (Button)buttons.GetArrayElementAtIndex(index).objectReferenceValue)
            .Single(button => button.gameObject.activeInHierarchy);
        back.onClick.Invoke();
    }
}
