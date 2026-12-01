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

public sealed class NewMatchDefaultsTests : ProfilePlayModeTests
{
    [UnityTest]
    [Platform("Win")]
    public IEnumerator RepeatedCustomRequestRemainsUnconfirmedUntilItCanBeSaved()
    {
        PrepareProfileRoot();
        var preferences = PlayerPreferencesSession.Open(PreferencesRoot);
        preferences.Apply(new PlayerPreferences(false, 0.3f, true, 0.7f, false,
            LegacyThemeIds.Space, MatchDifficulty.Custom, 6, 7, 12));
        Assert.That(preferences.TryCommit(), Is.True);
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync(0);
        var defaults = Find("NewMatchDefaults");
        var remember = defaults.GetType().GetMethod("TryRemember");
        var request = new MatchConfiguration(MatchDifficulty.Custom, LegacyThemeIds.Forest, 6, 8, 12);
        string path = Path.Combine(PreferencesRoot, "preferences.json");
        byte[] confirmed = File.ReadAllBytes(path);

        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.That(remember.Invoke(defaults, new object[] { request }), Is.False);
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(confirmed));
            Assert.That(remember.Invoke(defaults, new object[] { request }), Is.False);
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(confirmed));
            Assert.That(Directory.GetFiles(PreferencesRoot, "*.tmp"), Is.Empty);
        }

        Assert.That(remember.Invoke(defaults, new object[] { request }), Is.True);
        var restored = PlayerPreferencesSession.Open(PreferencesRoot).Current;
        Assert.That(restored.LastCustom.Columns, Is.EqualTo(8));
        Assert.That(restored.DefaultTheme, Is.EqualTo(LegacyThemeIds.Space));
    }

    [UnityTest]
    public IEnumerator NewMatchUsesDefaultsAndContinuedMatchKeepsItsOriginalConfiguration()
    {
        PrepareProfileRoot();
        var preferences = PlayerPreferencesSession.Open(PreferencesRoot);
        preferences.Apply(new PlayerPreferences(false, 0.3f, true, 0.7f, false,
            LegacyThemeIds.Space, MatchDifficulty.Custom, 6, 7, 12));
        Assert.That(preferences.TryCommit(), Is.True);
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync(0);
        var menu = Find("MainMenuView");
        Click(menu, "_playButton");
        Assert.That(ButtonAt(menu, "_difficultyButtons", (int)MatchDifficulty.Custom).interactable, Is.False);
        Assert.That(ButtonAt(menu, "_themeButtons", LegacyThemeIds.Space).interactable, Is.False);
        Assert.That(Reference<TMP_InputField>(menu, "_rows").text, Is.EqualTo("6"));
        Assert.That(Reference<TMP_InputField>(menu, "_columns").text, Is.EqualTo("7"));
        Assert.That(Reference<TMP_InputField>(menu, "_mines").text, Is.EqualTo("12"));
        foreach (MatchDifficulty difficulty in new[] { MatchDifficulty.Easy, MatchDifficulty.Medium, MatchDifficulty.Hard })
        {
            var button = ButtonAt(menu, "_difficultyButtons", (int)difficulty);
            button.onClick.Invoke();
            Assert.That(button.interactable, Is.False);
        }

        ButtonAt(menu, "_difficultyButtons", (int)MatchDifficulty.Custom).onClick.Invoke();
        ButtonAt(menu, "_themeButtons", LegacyThemeIds.Forest).onClick.Invoke();
        Reference<TMP_InputField>(menu, "_columns").text = "8";
        Click(menu, "_startButton");
        yield return WaitForScene("Forest");
        Assert.That(PlayerPreferencesSession.Open(PreferencesRoot).Current.LastCustom.Columns, Is.EqualTo(8));
        Assert.That(PlayerPreferencesSession.Open(PreferencesRoot).Current.DefaultTheme, Is.EqualTo(LegacyThemeIds.Space));
        AssertRequest(Find("AuthoredGameSession"), LegacyThemeIds.Forest, 6, 8, 12);
        var session = Find("AuthoredGameSession");
        var hud = Reference<MonoBehaviour>(session, "_hud");
        Click(hud, "_hamburgerButton");
        Click(Reference<MonoBehaviour>(hud, "_hamburgerMenu"), "_mainMenuButton");
        yield return WaitForScene("MainScene");

        menu = Find("MainMenuView");
        Click(menu, "_settingsButton");
        var settings = Find("SettingsView");
        var themeLabel = Reference<TMP_Text>(settings, "_themeLabel");
        Assert.That(themeLabel.text, Is.EqualTo("Space"));
        foreach (string theme in new[] { "Frozen", "Volcano", "Underwater", "Desert", "Crystal Cave", "Ancient Ruins", "Random" })
        {
            Click(settings, "_theme");
            Assert.That(themeLabel.text, Is.EqualTo(theme));
        }

        Click(settings, "_difficulty");
        Click(settings, "_back");
        Assert.That(PlayerPreferencesSession.Open(PreferencesRoot).Current.DefaultTheme, Is.EqualTo(PlayerPreferences.RandomTheme));
        Assert.That(PlayerPreferencesSession.Open(PreferencesRoot).Current.DefaultDifficulty, Is.EqualTo(MatchDifficulty.Easy));

        Click(menu, "_continueButton");
        yield return WaitForScene("Forest");
        session = Find("AuthoredGameSession");
        AssertRequest(session, LegacyThemeIds.Forest, 6, 8, 12);
        Assert.That(Reference<AudioSource>(Find("SceneFeedback"), "_effects").isPlaying, Is.False);
        session.GetType().GetMethod("RestartGame").Invoke(session, null);
        AssertRequest(session, LegacyThemeIds.Forest, 6, 8, 12);
    }

    private static IEnumerator WaitForScene(string expected)
    {
        float deadline = Time.realtimeSinceStartup + 10;
        while (SceneManager.GetActiveScene().name != expected && Time.realtimeSinceStartup < deadline)
        {
            yield return null;
        }

        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(expected));
        yield return null;
    }

    private static void AssertRequest(MonoBehaviour session, int theme, int rows, int columns, int mines)
    {
        var request = (MatchConfiguration)session.GetType().GetProperty("ActiveRequest").GetValue(session);
        Assert.That((request.Theme, request.Difficulty, request.Rows, request.Columns, request.MineCount),
            Is.EqualTo((theme, MatchDifficulty.Custom, rows, columns, mines)));
    }

    private static MonoBehaviour Find(string name) =>
        Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Single(item => item.GetType().Name == name);

    private static T Reference<T>(Object owner, string field) where T : Object =>
        (T)new SerializedObject(owner).FindProperty(field).objectReferenceValue;

    private static Button ButtonAt(Object owner, string field, int index) =>
        (Button)new SerializedObject(owner).FindProperty(field).GetArrayElementAtIndex(index).objectReferenceValue;

    private static void Click(Object owner, string field) => Reference<Button>(owner, field).onClick.Invoke();
}
