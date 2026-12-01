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
        var scroll = Reference<ScrollRect>(menu, "_themeScroll");
        Assert.That(scroll.horizontal, Is.True);
        Assert.That(scroll.viewport.GetComponent<RectMask2D>(), Is.Not.Null);
        Assert.That(scroll.horizontalScrollbar, Is.Not.Null);

        var catalog = Object.Instantiate(authoredCatalog);
        SetCatalog(menu, catalog);
        SetCatalog(settings, catalog);
        using var asset = new SerializedObject(catalog);
        var entries = asset.FindProperty("_entries");
        string[] expectedLabels =
        {
            "Beach", "Forest", "Space", "Frozen", "Volcano", "Underwater", "Desert", "Crystal Cave", "Ancient Ruins"
        };
        Assert.That(entries.arraySize, Is.EqualTo(expectedLabels.Length));
        for (int index = 0; index < expectedLabels.Length; index++)
        {
            var label = entries.GetArrayElementAtIndex(index).FindPropertyRelative("_label");
            Assert.That(label.stringValue, Is.EqualTo(expectedLabels[index]), $"Theme at index {index}");
        }

        entries.arraySize = 3;
        asset.ApplyModifiedPropertiesWithoutUndo();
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
        Assert.That(Item<Image>(menu, "_themeArt", 0).sprite, Is.Not.Null);
        Assert.That(Item<Image>(menu, "_themeArt", 1).sprite,
            Is.Not.SameAs(Item<Image>(menu, "_themeArt", 0).sprite));
        yield return Capture("01-original-three");
        Assert.That(PlayerPreferencesSession.Open(PreferencesRoot).Current.DefaultTheme, Is.EqualTo(ExtraTheme));

        entries.arraySize = 6;
        Configure(entries, 3, ExtraTheme, "Ancient ruins beyond the northern mountains", "Forest", true);
        Configure(entries, 4, 418, "Missing", null, true);
        Configure(entries, 5, 419, "Disabled", "Space", false);
        asset.ApplyModifiedPropertiesWithoutUndo();

        BackFromSetup(menu);
        Assert.That(Reference<Button>(menu, "_continueButton").interactable, Is.True);
        Click(menu, "_playButton");
        AssertSelectedTheme(menu, "Ancient ruins beyond the northern mountains");
        yield return Capture("02-scrolled-long-label", 320, 568);
        ScrollTo(scroll, 0f);
        Assert.That(LabelAt(menu, 2).text, Is.EqualTo("Space"));
        yield return Capture("03-start-of-carousel");
        Item<Button>(menu, "_difficultyButtons", (int)MatchDifficulty.Custom).onClick.Invoke();
        Reference<TMP_InputField>(menu, "_rows").text = "6";
        Reference<TMP_InputField>(menu, "_columns").text = "12";
        Reference<TMP_InputField>(menu, "_mines").text = "22";
        Assert.That(Reference<Button>(menu, "_startButton").interactable, Is.False);
        yield return Capture("06-custom-density", 320, 568);
        Item<Button>(menu, "_difficultyButtons", (int)MatchDifficulty.Easy).onClick.Invoke();
        ScrollTo(scroll, 1f);
        AssertSelectedTheme(menu, "Ancient ruins beyond the northern mountains");

        BackFromSetup(menu);
        entries.MoveArrayElement(3, 0);
        asset.ApplyModifiedPropertiesWithoutUndo();
        Click(menu, "_playButton");
        Assert.That(LabelAt(menu, 0).text, Is.EqualTo("Ancient ruins beyond the northern mountains"));
        Assert.That(SlotAt(menu, 0).interactable, Is.False);
        BackFromSetup(menu);

        Click(menu, "_settingsButton");
        Assert.That(Reference<TMP_Text>(settings, "_themeLabel").text, Is.EqualTo("Ancient ruins beyond the northern mountains"));
        Click(settings, "_theme");
        Assert.That(Reference<TMP_Text>(settings, "_themeLabel").text, Is.EqualTo("Beach"));
        for (int index = 0; index < 4; index++)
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
        Assert.That(Reference<TMP_Text>(menu, "_feedback").text, Is.EqualTo("No playable themes are available."));
        Assert.That(SlotAt(menu, 0).gameObject.activeSelf, Is.False);
        Click(menu, "_startButton");
        Assert.That(File.ReadAllText(savedFile), Is.EqualTo(originalSave));
        yield return Capture("04-empty", 320, 568);
        BackFromSetup(menu);
        Assert.That(Reference<Button>(menu, "_continueButton").interactable, Is.False);
        Click(menu, "_settingsButton");
        Click(settings, "_theme");
        Assert.That(Reference<TMP_Text>(settings, "_themeLabel").text, Is.EqualTo("Random"));
        Assert.That(Reference<Button>(settings, "_theme").interactable, Is.False);
        Click(settings, "_back");
        Assert.That(PlayerPreferencesSession.Open(PreferencesRoot).Current.DefaultTheme,
            Is.EqualTo(PlayerPreferences.RandomTheme));

        Configure(entries, 5, 419, "Disabled", "Space", false);
        asset.ApplyModifiedPropertiesWithoutUndo();
        Click(menu, "_playButton");
        AssertSelectedTheme(menu, "Random");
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

    [UnityTest]
    public IEnumerator RandomStartsWithARealIdAndContinueAndReplayKeepIt()
    {
        PrepareProfileRoot();
        var preferences = PlayerPreferencesSession.Open(PreferencesRoot);
        preferences.Apply(new PlayerPreferences(true, 1f, true, 1f, true,
            LegacyThemeIds.Beach, MatchDifficulty.Medium, 9, 9, 10));
        Assert.That(preferences.TryCommit(), Is.True);

        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync(0);
        var menu = Find("MainMenuView");
        var catalog = Object.Instantiate(Reference<ScriptableObject>(menu, "_themeCatalog"));
        using var serialized = new SerializedObject(catalog);
        var entries = serialized.FindProperty("_entries");
        entries.arraySize = 3;
        Configure(entries, 0, LegacyThemeIds.Beach, "Beach", "Beach", false);
        Configure(entries, 1, LegacyThemeIds.Forest, "Forest", "Forest", true);
        Configure(entries, 2, LegacyThemeIds.Space, "Space", "Space", false);
        serialized.ApplyModifiedPropertiesWithoutUndo();
        SetCatalog(menu, catalog);

        Click(menu, "_playButton");
        Assert.That(LabelAt(menu, 1).text, Is.EqualTo("Random"));
        SlotAt(menu, 1).onClick.Invoke();
        Assert.That(SlotAt(menu, 1).interactable, Is.False);
        yield return Capture("05-random-selected");
        Click(menu, "_startButton");

        float deadline = Time.realtimeSinceStartup + 10;
        while (SceneManager.GetActiveScene().name != "Forest" && Time.realtimeSinceStartup < deadline)
        {
            yield return null;
        }

        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Forest"));
        yield return null;
        SavedMatchState initial = GuestProfileSession.Current.PendingMatch;
        Assert.That(initial.Configuration.Theme, Is.EqualTo(LegacyThemeIds.Forest));
        Assert.That(initial.Configuration.Rows, Is.EqualTo(12));
        Assert.That(initial.Configuration.Columns, Is.EqualTo(12));
        Assert.That(initial.Configuration.MineCount, Is.EqualTo(25));
        Assert.That(PlayerPreferencesSession.Open(PreferencesRoot).Current.DefaultTheme, Is.EqualTo(LegacyThemeIds.Beach));
        Assert.That(GuestProfileSession.Open(ProfileRoot).PendingMatch.Configuration.Theme, Is.EqualTo(LegacyThemeIds.Forest));

        yield return SceneManager.LoadSceneAsync(0);
        Click(Find("MainMenuView"), "_continueButton");
        deadline = Time.realtimeSinceStartup + 10;
        while (SceneManager.GetActiveScene().name != "Forest" && Time.realtimeSinceStartup < deadline)
        {
            yield return null;
        }

        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Forest"));
        yield return null;
        Assert.That(GuestProfileSession.Current.PendingMatch.MatchId, Is.EqualTo(initial.MatchId));
        Assert.That(GuestProfileSession.Current.PendingMatch.Seed, Is.EqualTo(initial.Seed));
        MonoBehaviour session = Find("AuthoredGameSession");
        session.GetType().GetMethod("RestartGame").Invoke(session, null);
        SavedMatchState replayed = GuestProfileSession.Current.PendingMatch;
        Assert.That(replayed.MatchId, Is.Not.EqualTo(initial.MatchId));
        Assert.That(replayed.Configuration.Theme, Is.EqualTo(initial.Configuration.Theme));
        Assert.That(replayed.Configuration.MineCount, Is.EqualTo(initial.Configuration.MineCount));
        Object.Destroy(catalog);
        yield return new ExitPlayMode();
    }

    private static void ScrollTo(ScrollRect scroll, float position)
    {
        scroll.horizontalNormalizedPosition = position;
        scroll.onValueChanged.Invoke(scroll.normalizedPosition);
    }

    private static void AssertSelectedTheme(Object menu, string name)
    {
        int index = Enumerable.Range(0, 4).Single(slot =>
            SlotAt(menu, slot).gameObject.activeSelf && LabelAt(menu, slot).text == name);
        Assert.That(SlotAt(menu, index).interactable, Is.False);
    }

    private static IEnumerator Capture(string state, int width = 390, int height = 844)
    {
        string output = System.Environment.GetEnvironmentVariable("MINESWEEPER_THEME_CAPTURE");
        if (!string.IsNullOrEmpty(output))
        {
            float deadline = Time.realtimeSinceStartup + 0.2f;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            MonoBehaviour menu = Find("MainMenuView");
            var scroll = Reference<ScrollRect>(menu, "_themeScroll");
            float position = scroll.horizontalNormalizedPosition;
            var layout = menu.GetType().GetMethod("LayoutThemeCards",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            void UpdateLayout()
            {
                layout.Invoke(menu, null);
                ScrollTo(scroll, position);
                Canvas.ForceUpdateCanvases();
            }

            RenderScene(Path.Combine(output, state + ".png"), width, height, UpdateLayout);
            UpdateLayout();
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
