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

public sealed class SettingsViewTests : ProfilePlayModeTests
{
    [UnityTest]
    public IEnumerator SavedControlsPreviewAndCommitAndResetOnlyAfterConfirmation()
    {
        PrepareProfileRoot();
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync(0);
        Button open = Reference<Button>(Find("MainMenuView"), "_settingsButton");
        open.onClick.Invoke();
        MonoBehaviour view = Find("SettingsView");
        Slider music = Reference<Slider>(view, "_musicVolume");
        Toggle toggle = Reference<Toggle>(view, "_music");
        Button back = Reference<Button>(view, "_back");
        string prefs = Path.Combine(PreferencesRoot, "preferences.json");
        string guest = Path.Combine(ProfileRoot, "guest.json");
        byte[] progress = File.ReadAllBytes(guest);
        music.value = 0.3f;
        Assert.That(Reference<TMP_Text>(view, "_musicPercent").text, Is.EqualTo("30%"));
        Assert.That(Reference<AudioSource>(Find("SceneFeedback"), "_music").volume, Is.EqualTo(0.3f));
        toggle.isOn = false;
        Assert.That(Reference<AudioSource>(Find("SceneFeedback"), "_music").mute, Is.True);
        Assert.That(music.value, Is.EqualTo(0.3f));
        Assert.That(File.Exists(prefs), Is.False);

        Button theme = Reference<Button>(view, "_theme");
        theme.onClick.Invoke();
        Assert.That(Reference<TMP_Text>(view, "_themeLabel").text, Is.EqualTo("Forest"));
        back.onClick.Invoke();
        Assert.That(view.gameObject.activeInHierarchy, Is.False);
        Assert.That(PlayerPreferencesSession.Open(PreferencesRoot).Current.MusicVolume, Is.EqualTo(0.3f));

        open.onClick.Invoke();
        Assert.That(toggle.isOn, Is.False);
        Assert.That(music.value, Is.EqualTo(0.3f));
        theme.onClick.Invoke();
        Assert.That(Reference<TMP_Text>(view, "_themeLabel").text, Is.EqualTo("Space"));
        toggle.isOn = true;
        Assert.That(Reference<AudioSource>(Find("SceneFeedback"), "_music").mute, Is.False);
        Assert.That(music.value, Is.EqualTo(0.3f));

        Button reset = Reference<Button>(view, "_reset");
        GameObject dialog = Reference<GameObject>(view, "_confirmation");
        reset.onClick.Invoke();
        Assert.That(dialog.activeInHierarchy, Is.True);
        Reference<Button>(view, "_cancel").onClick.Invoke();
        Assert.That(dialog.activeInHierarchy, Is.False);
        Assert.That(music.value, Is.EqualTo(0.3f));
        reset.onClick.Invoke();
        Reference<Button>(view, "_confirm").onClick.Invoke();
        Assert.That(dialog.activeInHierarchy, Is.False);
        Assert.That(music.value, Is.EqualTo(1f));
        Assert.That(PlayerPreferencesSession.Open(PreferencesRoot).Current.DefaultTheme, Is.EqualTo(LegacyThemeIds.Beach));
        Assert.That(File.ReadAllBytes(guest), Is.EqualTo(progress));
    }

    [UnityTest]
    public IEnumerator WriteFailureIsReadableAndBackCanStillLeave()
    {
        PrepareProfileRoot();
        Directory.CreateDirectory(Path.Combine(PreferencesRoot, "preferences.json"));
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync(0);
        Reference<Button>(Find("MainMenuView"), "_settingsButton").onClick.Invoke();
        MonoBehaviour settings = Find("SettingsView");
        Reference<Slider>(settings, "_sfxVolume").value = 0.4f;
        Button back = Reference<Button>(settings, "_back");
        back.onClick.Invoke();
        var status = Reference<TMP_Text>(settings, "_status");
        Assert.That(status.text, Does.Contain("could not be saved"));
        Canvas.ForceUpdateCanvases();
        Assert.That(status.GetPreferredValues(status.text, status.rectTransform.rect.width, 0).y,
            Is.LessThanOrEqualTo(status.rectTransform.rect.height));
        Assert.That(settings.gameObject.activeInHierarchy, Is.True);
        back.onClick.Invoke();
        Assert.That(settings.gameObject.activeInHierarchy, Is.False);
    }

    private static MonoBehaviour Find(string name) =>
        Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Single(item => item.GetType().Name == name);

    private static T Reference<T>(Object owner, string field) where T : Object =>
        (T)new SerializedObject(owner).FindProperty(field).objectReferenceValue;
}
