using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Minesweeper.Persistence;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class SessionLifecycleTests : ProfilePlayModeTests
{
    [UnityTest]
    public IEnumerator GameplayPauseComposesWithSuspensionAndReturnsFromSettingsInEveryTheme()
    {
        PrepareProfileRoot();
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync(0);
        foreach (var (theme, scene) in new[]
        {
            (LegacyThemeIds.Beach, "Beach"),
            (LegacyThemeIds.Forest, "Forest"),
            (LegacyThemeIds.Space, "Space")
        })
        {
            StartFromSetup(MatchDifficulty.Easy, theme);
            yield return WaitForScene(scene);

            MonoBehaviour session = FindComponent("AuthoredGameSession");
            var initializer = SerializedReference<MonoBehaviour>(session, "_initializer");
            var hud = SerializedReference<MonoBehaviour>(session, "_hud");
            var menu = SerializedReference<MonoBehaviour>(hud, "_hamburgerMenu");
            var blocker = SerializedReference<GameObject>(menu, "_pauseBlocker");
            var confirmation = SerializedReference<GameObject>(menu, "_restartConfirmation");
            var settings = SerializedReference<MonoBehaviour>(menu, "_pauseSettings");
            var controller = Read(initializer, "GameController");
            StartWithoutWinning(controller);
            Call(controller, "SetMarkMode", true);
            var marked = (Cell)Call(controller, "GetCell", 1, 0);
            var initialMark = marked.MarkState;
            Assert.That(blocker.activeSelf, Is.False);

            ClickButton(hud, "_hamburgerButton");
            Assert.That(blocker.activeInHierarchy, Is.True, scene);
            var image = blocker.GetComponent<Image>();
            Assert.That(image.color.a, Is.EqualTo(1f), scene);
            Assert.That(image.raycastTarget, Is.True, scene);
            Assert.That(image.rectTransform.anchorMin, Is.EqualTo(Vector2.zero), scene);
            Assert.That(image.rectTransform.anchorMax, Is.EqualTo(Vector2.one), scene);
            Assert.That(image.rectTransform.offsetMin, Is.EqualTo(Vector2.zero), scene);
            Assert.That(image.rectTransform.offsetMax, Is.EqualTo(Vector2.zero), scene);
            var pausedTime = (TimeSpan)Call(controller, "GetTime");
            Call(controller, "HandleCellClick", 1, 0);
            Assert.That(marked.MarkState, Is.EqualTo(initialMark));

            ClickButton(menu, "_settingsButton");
            Assert.That(settings.gameObject.activeInHierarchy, Is.True, scene);
            Assert.That(menu.gameObject.activeSelf, Is.False, scene);
            var settingsView = SerializedReference<MonoBehaviour>(settings, "_view");
            var vibration = SerializedReference<Toggle>(settingsView, "_vibration");
            bool expectedVibration = !vibration.isOn;
            vibration.isOn = expectedVibration;
            ClickButton(settingsView, "_back");
            Assert.That(settings.gameObject.activeSelf, Is.False, scene);
            Assert.That(menu.gameObject.activeInHierarchy, Is.True, scene);
            Assert.That(blocker.activeInHierarchy, Is.True, scene);
            ClickButton(menu, "_settingsButton");
            Assert.That(vibration.isOn, Is.EqualTo(expectedVibration), scene);
            ClickButton(settingsView, "_back");

            ClickButton(menu, "_restartButton");
            Assert.That(confirmation.activeInHierarchy, Is.True, scene);
            Assert.That(Read(initializer, "GameController"), Is.SameAs(controller));
            ClickButton(menu, "_cancelRestartButton");
            Assert.That(confirmation.activeSelf, Is.False, scene);
            Assert.That(Read(initializer, "GameController"), Is.SameAs(controller));
            Assert.That(marked.MarkState, Is.EqualTo(initialMark));

            session.SendMessage("OnApplicationPause", true);
            session.SendMessage("OnApplicationPause", false);
            yield return null;
            Assert.That(Call(controller, "GetTime"), Is.EqualTo(pausedTime), scene);
            Call(controller, "HandleCellClick", 1, 0);
            Assert.That(marked.MarkState, Is.EqualTo(initialMark));

            session.SendMessage("OnApplicationPause", true);
            ClickButton(menu, "_resumeButton");
            Assert.That(blocker.activeSelf, Is.False, scene);
            yield return null;
            Assert.That(Call(controller, "GetTime"), Is.EqualTo(pausedTime), scene);
            Call(controller, "HandleCellClick", 1, 0);
            Assert.That(marked.MarkState, Is.EqualTo(initialMark));

            session.SendMessage("OnApplicationPause", false);
            yield return null;
            yield return null;
            Assert.That((TimeSpan)Call(controller, "GetTime"), Is.GreaterThan(pausedTime), scene);
            Call(controller, "HandleCellClick", 1, 0);
            Assert.That(marked.MarkState, Is.Not.EqualTo(initialMark));

            ClickButton(hud, "_hamburgerButton");
            ClickButton(menu, "_mainMenuButton");
            yield return WaitForScene("MainScene");
            SavedMatchState saved = GuestProfileSession.Open(ProfileRoot).PendingMatch;
            Assert.That(saved.MatchId, Is.EqualTo(Read(controller, "MatchId")), scene);

            // Clear the current checkpoint through the normal replacement flow on the next loop.
            if (scene != "Space")
            {
                ClickButton(FindComponent("MainMenuView"), "_continueButton");
                yield return WaitForScene(scene);
                session = FindComponent("AuthoredGameSession");
                initializer = SerializedReference<MonoBehaviour>(session, "_initializer");
                PlayToResult(Read(initializer, "GameController"), saved.Configuration.Columns,
                    saved.Configuration.Rows, win: false);
                hud = SerializedReference<MonoBehaviour>(session, "_hud");
                ClickButton(SerializedReference<MonoBehaviour>(hud, "_hamburgerMenu"), "_mainMenuButton");
                yield return WaitForScene("MainScene");
            }
        }

        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator ReplacementRequiresConfirmationAndPreservesTheCheckpointOnSaveFailure()
    {
        PrepareProfileRoot();
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync(0);
        MonoBehaviour menu = FindComponent("MainMenuView");
        Assert.That(SerializedReference<Button>(menu, "_continueButton").interactable, Is.False);
        StartFromSetup(MatchDifficulty.Easy, LegacyThemeIds.Forest);
        yield return WaitForScene("Forest");

        GuestProfileSession profile = GuestProfileSession.Current;
        MonoBehaviour session = FindComponent("AuthoredGameSession");
        var initializer = SerializedReference<MonoBehaviour>(session, "_initializer");
        object controller = Read(initializer, "GameController");
        StartWithoutWinning(controller);
        var hud = SerializedReference<MonoBehaviour>(session, "_hud");
        ClickButton(hud, "_hamburgerButton");
        ClickButton(SerializedReference<MonoBehaviour>(hud, "_hamburgerMenu"), "_mainMenuButton");
        yield return WaitForScene("MainScene");

        string primary = Path.Combine(ProfileRoot, "guest.json");
        string savedContent = File.ReadAllText(primary);
        SavedMatchState saved = profile.PendingMatch;
        menu = FindComponent("MainMenuView");
        Assert.That(SerializedReference<TMP_Text>(menu, "_pendingDetails").text, Does.Contain("Easy / Forest"));
        StartFromSetup(MatchDifficulty.Medium, LegacyThemeIds.Space);
        Assert.That(SerializedReference<GameObject>(menu, "_replacePage").activeInHierarchy, Is.True);
        ClickButton(menu, "_cancelReplacementButton");
        Assert.That(SerializedReference<GameObject>(menu, "_setupPage").activeInHierarchy, Is.True);
        Assert.That(profile.PendingMatch, Is.SameAs(saved));
        Assert.That(File.ReadAllText(primary), Is.EqualTo(savedContent));

        string interrupted = Path.Combine(ProfileRoot, "guest.json.pending");
        File.WriteAllText(interrupted, "{");
        ClickButton(menu, "_startButton");
        ClickButton(menu, "_confirmReplacementButton");
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("MainScene"));
        Assert.That(SerializedReference<TMP_Text>(menu, "_profileStatus").text, Does.Contain("could not be saved"));
        Assert.That(SerializedReference<Button>(menu, "_continueButton").interactable, Is.True);
        Assert.That(profile.PendingMatch, Is.SameAs(saved));
        Assert.That(File.ReadAllText(primary), Is.EqualTo(savedContent));
        Assert.That(File.ReadAllText(interrupted), Is.EqualTo("{"));

        ClickButton(menu, "_recoverButton");
        StartFromSetup(MatchDifficulty.Medium, LegacyThemeIds.Space);
        ClickButton(menu, "_confirmReplacementButton");
        yield return WaitForScene("Space");
        GuestSnapshot replacement = GuestProfileSession.Open(ProfileRoot).Snapshot;
        Assert.That(replacement.PendingMatch.MatchId, Is.Not.EqualTo(saved.MatchId));
        Assert.That(replacement.PendingMatch.Configuration.Difficulty, Is.EqualTo(MatchDifficulty.Medium));
        Assert.That(replacement.PendingMatch.Configuration.Theme, Is.EqualTo(LegacyThemeIds.Space));
        Assert.That(replacement.Overall.Abandonments, Is.EqualTo(1));
        Assert.That(replacement.Overall.Starts, Is.EqualTo(1));
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator ThemedMenuFlowResumesTheSameMatchAndAbandonsOnlyOnRestart()
    {
        PrepareProfileRoot();
        yield return new EnterPlayMode();
        GuestProfileSession profile = GuestProfileSession.Current;
        Assert.That(profile.Status, Is.EqualTo(GuestProfileStatus.Created));
        Assert.That(GuestProfileSession.Open(ProfileRoot).Snapshot.GuestId, Is.EqualTo(profile.Snapshot.GuestId));
        yield return SceneManager.LoadSceneAsync(0);
        StartFromSetup(MatchDifficulty.Easy, LegacyThemeIds.Beach);
        yield return WaitForScene("Beach");

        MonoBehaviour session = FindComponent("AuthoredGameSession");
        var initializer = SerializedReference<MonoBehaviour>(session, "_initializer");
        var hud = SerializedReference<MonoBehaviour>(session, "_hud");
        var hamburger = SerializedReference<MonoBehaviour>(hud, "_hamburgerMenu");
        object controller = Read(initializer, "GameController");
        Call(controller, "SetMarkMode", true);
        Call(controller, "HandleCellClick", 1, 0);
        ClickButton(hud, "_hamburgerButton");
        ClickButton(hamburger, "_restartButton");
        ClickButton(hamburger, "_confirmRestartButton");
        Assert.That(profile.Snapshot.Overall.Starts, Is.Zero);

        controller = Read(initializer, "GameController");
        StartWithoutWinning(controller);
        Assert.That(profile.Snapshot.Overall.Starts, Is.EqualTo(1));
        yield return null;
        session.SendMessage("OnApplicationPause", true);
        var beforePause = (TimeSpan)Call(controller, "GetTime");
        string checkpoint = profile.Snapshot.ActiveMatchCheckpointJson;
        Assert.That(checkpoint, Does.Contain(Read(controller, "MatchId").ToString()));
        Assert.That(checkpoint, Does.Contain($"\"elapsedTicks\":{beforePause.Ticks}"));
        yield return null;
        yield return null;
        Assert.That(Call(controller, "GetTime"), Is.EqualTo(beforePause));
        Assert.That(Read(initializer, "GameController"), Is.SameAs(controller));
        session.SendMessage("OnApplicationPause", false);
        yield return null;
        yield return null;
        Assert.That((TimeSpan)Call(controller, "GetTime"), Is.GreaterThan(beforePause));
        Assert.That(profile.Snapshot.ActiveMatchCheckpointJson, Is.EqualTo(checkpoint));

        ClickButton(hud, "_hamburgerButton");
        ClickButton(hamburger, "_restartButton");
        ClickButton(hamburger, "_confirmRestartButton");
        object replay = Read(initializer, "GameController");
        AssertFreshMatch(controller, replay);
        Assert.That(profile.Snapshot.Overall.Abandonments, Is.EqualTo(1));
        Assert.That(profile.Snapshot.ActiveMatchCheckpointJson, Is.Null);

        StartWithoutWinning(replay);
        ClickButton(hud, "_hamburgerButton");
        ClickButton(hamburger, "_mainMenuButton");
        yield return WaitForScene("MainScene");
        MatchStatistics overall = profile.Snapshot.Overall;
        Assert.That((overall.Starts, overall.Wins, overall.Losses, overall.Abandonments), Is.EqualTo((2L, 0L, 0L, 1L)));
        SavedMatchState saved = GuestProfileSession.Open(ProfileRoot).PendingMatch;
        Assert.That(saved.MatchId, Is.EqualTo(Read(replay, "MatchId")));
        Assert.That(saved.Elapsed, Is.EqualTo(Call(replay, "GetTime")));

        MonoBehaviour menu = FindComponent("MainMenuView");
        ClickButton(menu, "_statisticsButton");
        var statistics = SerializedReference<MonoBehaviour>(menu, "_statisticsPage");
        Assert.That(SerializedReference<TMP_Text>(statistics, "_profileStatus").text,
            Is.EqualTo("Profile saved. Match checkpoint saved."));
        Assert.That(SerializedReference<TMP_Text>(statistics, "_overall._abandonments").text, Is.EqualTo("1"));
        ClickActiveBackButton(menu);

        for (int attempt = 0; attempt < 2; attempt++)
        {
            ClickButton(FindComponent("MainMenuView"), "_continueButton");
            yield return WaitForScene("Beach");
            session = FindComponent("AuthoredGameSession");
            initializer = SerializedReference<MonoBehaviour>(session, "_initializer");
            hud = SerializedReference<MonoBehaviour>(session, "_hud");
            controller = Read(initializer, "GameController");
            Assert.That(Read(controller, "MatchId"), Is.EqualTo(saved.MatchId));
            Assert.That(Read(controller, "Seed"), Is.EqualTo(saved.Seed));
            Assert.That(Read(controller, "FlagCount"), Is.EqualTo(saved.FlagIndices.Count));
            Assert.That(Read(controller, "IsTimerRunning"), Is.True);
            Assert.That(Call(controller, "GetTime"), Is.GreaterThanOrEqualTo(saved.Elapsed));
            Assert.That(((Cell)Call(controller, "GetCell", 0, 0)).IsRevealed, Is.True);
            Assert.That(profile.Snapshot.Overall.Starts, Is.EqualTo(2));
            Assert.That(profile.Snapshot.Overall.Abandonments, Is.EqualTo(1));
            ClickButton(hud, "_hamburgerButton");
            ClickButton(SerializedReference<MonoBehaviour>(hud, "_hamburgerMenu"), "_mainMenuButton");
            yield return WaitForScene("MainScene");
        }

        ClickButton(FindComponent("MainMenuView"), "_continueButton");
        yield return WaitForScene("Beach");
        session = FindComponent("AuthoredGameSession");
        initializer = SerializedReference<MonoBehaviour>(session, "_initializer");
        hud = SerializedReference<MonoBehaviour>(session, "_hud");
        controller = Read(initializer, "GameController");
        PlayToResult(controller, saved.Configuration.Columns, saved.Configuration.Rows, win: false);
        GuestProfileSession resolved = GuestProfileSession.Open(ProfileRoot);
        Assert.That(resolved.PendingMatch, Is.Null);
        Assert.That(resolved.Snapshot.Overall.Starts, Is.EqualTo(2));
        Assert.That(resolved.Snapshot.Overall.Losses, Is.EqualTo(1));
        Assert.That(resolved.Snapshot.Overall.Abandonments, Is.EqualTo(1));
        MatchHistoryEntry[] history = resolved.Snapshot.ReadConfirmedHistory().ToArray();
        Assert.That(history.Select(row => row.Outcome), Is.EqualTo(new[] { MatchOutcome.Abandoned, MatchOutcome.Loss }));
        MatchHistoryEntry loss = history[1];
        Assert.That((loss.MatchId, loss.Seed, loss.OpeningColumn, loss.OpeningRow),
            Is.EqualTo((saved.MatchId, saved.Seed, saved.Opening.Value.Column, saved.Opening.Value.Row)));
        Assert.That(loss.Elapsed, Is.GreaterThanOrEqualTo(saved.Elapsed));

        ClickButton(SerializedReference<MonoBehaviour>(hud, "_hamburgerMenu"), "_restartButton");
        AssertFreshMatch(controller, Read(initializer, "GameController"));
        Assert.That(profile.Snapshot.PendingMatch.HasStarted, Is.False);
        Assert.That(profile.Snapshot.Overall.Losses, Is.EqualTo(1));
        Assert.That(profile.Snapshot.Overall.Abandonments, Is.EqualTo(1));
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator PreRevealCheckpointRestoresModeAndMarksWithoutStartingClock()
    {
        PrepareProfileRoot();
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync(0);
        StartFromSetup(MatchDifficulty.Easy, LegacyThemeIds.Forest);
        yield return WaitForScene("Forest");

        GuestProfileSession profile = GuestProfileSession.Current;
        MonoBehaviour session = FindComponent("AuthoredGameSession");
        var initializer = SerializedReference<MonoBehaviour>(session, "_initializer");
        object controller = Read(initializer, "GameController");
        SavedMatchState initial = profile.Snapshot.PendingMatch;
        Call(controller, "SetInteractionMode", CellInteractionMode.Question);
        Call(controller, "HandleCellClick", 0, 0);
        Assert.That(profile.Snapshot.PendingMatch, Is.SameAs(initial));

        yield return new WaitForSecondsRealtime(5.4f);
        SavedMatchState saved = GuestProfileSession.Open(ProfileRoot).PendingMatch;
        Assert.That(saved.QuestionIndices, Is.EqualTo(new[] { 0 }));
        Assert.That(saved.HasStarted, Is.False);
        var hud = SerializedReference<MonoBehaviour>(session, "_hud");
        ClickButton(hud, "_hamburgerButton");
        ClickButton(SerializedReference<MonoBehaviour>(hud, "_hamburgerMenu"), "_mainMenuButton");
        yield return WaitForScene("MainScene");

        ClickButton(FindComponent("MainMenuView"), "_continueButton");
        yield return WaitForScene("Forest");
        session = FindComponent("AuthoredGameSession");
        initializer = SerializedReference<MonoBehaviour>(session, "_initializer");
        controller = Read(initializer, "GameController");
        Assert.That(Read(controller, "MatchId"), Is.EqualTo(saved.MatchId));
        Assert.That(Read(controller, "InteractionMode"), Is.EqualTo(CellInteractionMode.Question));
        Assert.That(((Cell)Call(controller, "GetCell", 0, 0)).MarkState, Is.EqualTo(CellMarkState.Question));
        Assert.That(Read(controller, "IsTimerRunning"), Is.False);
        Assert.That(Call(controller, "GetTime"), Is.EqualTo(TimeSpan.Zero));
        AssertVisualFeedbackIdle();
        Assert.That(SerializedReference<AudioSource>(FindComponent("SceneFeedback"), "_effects").isPlaying, Is.False);
        Call(controller, "SetInteractionMode", CellInteractionMode.Reveal);
        Call(controller, "HandleCellClick", 0, 0);
        Assert.That(profile.Snapshot.Overall.Starts, Is.Zero);
        Assert.That(Read(controller, "IsTimerRunning"), Is.False);

        Call(controller, "SetInteractionMode", CellInteractionMode.Question);
        Call(controller, "HandleCellClick", 0, 0);
        StartWithoutWinning(controller);
        Call(controller, "SetInteractionMode", CellInteractionMode.Question);
        Assert.That(profile.Snapshot.PendingMatch.HasStarted, Is.True);
        Assert.That(profile.Snapshot.Overall.Starts, Is.EqualTo(1));
        Assert.That(Read(controller, "IsTimerRunning"), Is.True);
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator InterruptedWriteKeepsLastSavedBoardAndResumesMemoryOnlyProgress()
    {
        PrepareProfileRoot();
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync(0);
        StartFromSetup(MatchDifficulty.Easy, LegacyThemeIds.Space);
        yield return WaitForScene("Space");

        MonoBehaviour session = FindComponent("AuthoredGameSession");
        var initializer = SerializedReference<MonoBehaviour>(session, "_initializer");
        object controller = Read(initializer, "GameController");
        var hud = SerializedReference<MonoBehaviour>(session, "_hud");
        File.WriteAllText(Path.Combine(ProfileRoot, "guest.json.pending"), "{");
        Call(controller, "SetMarkMode", true);
        Call(controller, "HandleCellClick", 1, 0);
        ClickButton(hud, "_hamburgerButton");
        ClickButton(SerializedReference<MonoBehaviour>(hud, "_hamburgerMenu"), "_mainMenuButton");
        yield return WaitForScene("MainScene");

        GuestProfileSession profile = GuestProfileSession.Current;
        Assert.That(profile.HasTemporaryProgress, Is.True);
        Assert.That(profile.PendingMatch.FlagIndices, Is.EqualTo(new[] { 1 }));
        Assert.That(GuestProfileSession.Open(ProfileRoot).PendingMatch.FlagIndices, Is.Empty);
        MonoBehaviour menu = FindComponent("MainMenuView");
        ClickButton(menu, "_statisticsButton");
        var statistics = SerializedReference<MonoBehaviour>(menu, "_statisticsPage");
        Assert.That(SerializedReference<TMP_Text>(statistics, "_profileStatus").text,
            Does.Contain("in memory").And.Contain("last saved checkpoint"));
        ClickActiveBackButton(menu);

        ClickButton(menu, "_continueButton");
        yield return WaitForScene("Space");
        session = FindComponent("AuthoredGameSession");
        initializer = SerializedReference<MonoBehaviour>(session, "_initializer");
        controller = Read(initializer, "GameController");
        Assert.That(Read(controller, "MatchId"), Is.EqualTo(profile.PendingMatch.MatchId));
        Assert.That(Read(controller, "FlagCount"), Is.EqualTo(1));
        Assert.That(profile.Snapshot.Overall.Starts, Is.Zero);
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator StartupReconcilesTheFixtureCheckpointOnce()
    {
        PrepareProfileRoot();
        GuestProfileSession fixture = GuestProfileSession.Open(ProfileRoot);
        File.WriteAllText(Path.Combine(ProfileRoot, "expected-guest-id"), fixture.Snapshot.GuestId.ToString());
        Guid matchId = Guid.NewGuid();
        fixture.RecordMatchStart(matchId, MatchDifficulty.Easy);
        fixture.CheckpointMatch(matchId, TimeSpan.FromSeconds(8));
        Assert.That(fixture.Snapshot.ActiveMatchCheckpointJson, Is.Not.Null);

        yield return new EnterPlayMode();

        Guid guestId = Guid.Parse(File.ReadAllText(Path.Combine(ProfileRoot, "expected-guest-id")));
        GuestProfileSession current = GuestProfileSession.Current;
        Assert.That(current.Status, Is.EqualTo(GuestProfileStatus.Loaded));
        Assert.That(current.Snapshot.GuestId, Is.EqualTo(guestId));
        Assert.That(current.Snapshot.Overall.Abandonments, Is.EqualTo(1));
        Assert.That(current.Snapshot.ActiveMatchCheckpointJson, Is.Null);

        GuestProfileSession reopened = GuestProfileSession.Open(ProfileRoot);
        Assert.That(reopened.Snapshot.GuestId, Is.EqualTo(guestId));
        Assert.That(reopened.Snapshot.Overall.Abandonments, Is.EqualTo(1));
        Assert.That(reopened.Snapshot.ActiveMatchCheckpointJson, Is.Null);
        yield return new ExitPlayMode();
    }

    private static void StartWithoutWinning(object controller)
    {
        // The opening protects this flagged neighbor, so the match must remain unresolved.
        Call(controller, "SetMarkMode", true);
        Call(controller, "HandleCellClick", 1, 0);
        Call(controller, "SetMarkMode", false);
        Call(controller, "HandleCellClick", 0, 0);
    }

    [UnityTest]
    public IEnumerator BuildMenuRoutesPresetAndCustomGamesWithoutStaleState()
    {
        PrepareProfileRoot();
        yield return new EnterPlayMode();
        yield return SceneManager.LoadSceneAsync(0);
        const string menuPath = "Assets/Scenes/MainScene.unity";
        Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(menuPath));

        StartFromSetup(MatchDifficulty.Easy, LegacyThemeIds.Beach);
        yield return WaitForScene("Beach");
        MonoBehaviour beach = FindComponent("AuthoredGameSession");
        var initializer = SerializedReference<MonoBehaviour>(beach, "_initializer");
        object preset = Read(initializer, "GameController");
        var request = (MatchConfiguration)Read(beach, "ActiveRequest");
        Assert.That(request.Difficulty, Is.EqualTo(MatchDifficulty.Easy));
        Assert.That(request.Theme, Is.EqualTo(LegacyThemeIds.Beach));
        AssertConfiguredMatch(beach, SerializedReference<MonoBehaviour>(beach, "_board"), preset, request);
        Call(preset, "SetMarkMode", true);
        Call(preset, "HandleCellClick", 0, 0);
        Assert.That(Read(preset, "FlagCount"), Is.EqualTo(1));
        MonoBehaviour beachHud = SerializedReference<MonoBehaviour>(beach, "_hud");
        ClickButton(beachHud, "_hamburgerButton");
        ClickButton(SerializedReference<MonoBehaviour>(beachHud, "_hamburgerMenu"), "_mainMenuButton");
        Assert.That(Read(preset, "IsTimerRunning"), Is.False);
        yield return WaitForScene("MainScene");
        Assert.That(FindComponents("AuthoredGameSession"), Is.Empty);

        // Clear the slot explicitly to exercise the independent setup selections.
        Assert.That(GuestProfileSession.Current.TryDiscardPendingMatch(
            GuestProfileSession.Current.PendingMatch.MatchId), Is.True);
        StartFromSetup(MatchDifficulty.Medium, LegacyThemeIds.Beach);
        yield return WaitForScene("Beach");
        beach = FindComponent("AuthoredGameSession");
        initializer = SerializedReference<MonoBehaviour>(beach, "_initializer");
        object medium = Read(initializer, "GameController");
        Assert.That(Read(medium, "MatchId"), Is.Not.EqualTo(Read(preset, "MatchId")));
        AssertConfiguredMatch(beach, SerializedReference<MonoBehaviour>(beach, "_board"), medium,
            MatchConfiguration.ForPreset(MatchDifficulty.Medium, LegacyThemeIds.Beach));
        beachHud = SerializedReference<MonoBehaviour>(beach, "_hud");
        ClickButton(beachHud, "_hamburgerButton");
        ClickButton(SerializedReference<MonoBehaviour>(beachHud, "_hamburgerMenu"), "_mainMenuButton");
        yield return WaitForScene("MainScene");

        // Clear the slot explicitly to exercise the independent setup selections.
        Assert.That(GuestProfileSession.Current.TryDiscardPendingMatch(
            GuestProfileSession.Current.PendingMatch.MatchId), Is.True);
        StartFromSetup(MatchDifficulty.Custom, LegacyThemeIds.Forest, 6, 16, 18);
        yield return WaitForScene("Forest");
        MonoBehaviour forest = FindComponent("AuthoredGameSession");
        request = (MatchConfiguration)Read(forest, "ActiveRequest");
        Assert.That((request.Difficulty, request.Theme, request.Rows, request.Columns, request.MineCount),
            Is.EqualTo((MatchDifficulty.Custom, LegacyThemeIds.Forest, 6, 16, 18)));
        yield return VerifyConfiguredTheme(request, returnsToMainMenu: true);
        yield return WaitForScene("MainScene");

        Assert.That(GuestProfileSession.Current.PendingMatch, Is.Null);
        StartFromSetup(MatchDifficulty.Hard, LegacyThemeIds.Space);
        yield return WaitForScene("Space");
        MonoBehaviour space = FindComponent("AuthoredGameSession");
        request = (MatchConfiguration)Read(space, "ActiveRequest");
        Assert.That((request.Difficulty, request.Theme, request.Rows, request.Columns, request.MineCount),
            Is.EqualTo((MatchDifficulty.Hard, LegacyThemeIds.Space, 16, 16, 55)));
        AssertConfiguredMatch(space, SerializedReference<MonoBehaviour>(space, "_board"),
            Read(SerializedReference<MonoBehaviour>(space, "_initializer"), "GameController"), request);
        yield return new ExitPlayMode();
    }

    private static void StartFromSetup(
        MatchDifficulty difficulty, int theme, int rows = 0, int columns = 0, int mines = 0)
    {
        MonoBehaviour menu = FindComponent("MainMenuView");
        using var bindings = new SerializedObject(menu);
        Assert.That(((GameObject)bindings.FindProperty("_mainPage").objectReferenceValue).activeInHierarchy, Is.True);
        Assert.That(((GameObject)bindings.FindProperty("_setupPage").objectReferenceValue).activeInHierarchy, Is.False);
        Press((Button)bindings.FindProperty("_playButton").objectReferenceValue);
        if (difficulty != MatchDifficulty.Easy)
        {
            Press((Button)bindings.FindProperty("_difficultyButtons")
                .GetArrayElementAtIndex((int)difficulty).objectReferenceValue);
        }

        if (theme != LegacyThemeIds.Beach)
        {
            Press((Button)bindings.FindProperty("_themeButtons").GetArrayElementAtIndex((int)theme).objectReferenceValue);
        }

        if (difficulty == MatchDifficulty.Custom)
        {
            ((TMP_InputField)bindings.FindProperty("_rows").objectReferenceValue).text = rows.ToString();
            ((TMP_InputField)bindings.FindProperty("_columns").objectReferenceValue).text = columns.ToString();
            ((TMP_InputField)bindings.FindProperty("_mines").objectReferenceValue).text = mines.ToString();
        }

        Press((Button)bindings.FindProperty("_startButton").objectReferenceValue);
    }

    private static void ClickActiveBackButton(MonoBehaviour menu)
    {
        using var bindings = new SerializedObject(menu);
        SerializedProperty buttons = bindings.FindProperty("_backButtons");
        Button back = Enumerable.Range(0, buttons.arraySize)
            .Select(index => (Button)buttons.GetArrayElementAtIndex(index).objectReferenceValue)
            .Single(button => button.isActiveAndEnabled);
        Press(back);
    }

    private static void Press(Button button)
    {
        Assert.That(button.isActiveAndEnabled && button.interactable, Is.True, button.name);
        button.onClick.Invoke();
    }

    private static IEnumerator WaitForScene(string expected)
    {
        float deadline = Time.realtimeSinceStartup + 10f;
        while (SceneManager.GetActiveScene().name != expected && Time.realtimeSinceStartup < deadline)
        {
            yield return null;
        }

        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(expected));
        yield return null;
    }

    [UnityTest]
    public IEnumerator MainSceneProcessesRepeatedNavigationAndKeepsTheFinishedBoard()
    {
        PrepareProfileRoot();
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
        Call(initializer, "ConfigureBoard", 4, 1, 1);
        Assert.That(hud.gameObject.activeInHierarchy, Is.False);
        Assert.That(FindComponents("CellView"), Is.Empty);

        for (int cycle = 0; cycle < 3; cycle++)
        {
            Call(manager, "StartGame");
            object session = Read(initializer, "GameController");
            AssertCleanSession(session, board, result);
            Assert.That(Read(timer, "text"), Is.EqualTo("00:00.000"));
            Assert.That(menu.gameObject.activeInHierarchy, Is.False);
            Assert.That(ListenerCount(hud, "OnRestartRequested"), Is.EqualTo(1));
            Assert.That(ListenerCount(hud, "OnReturnToMainMenuRequested"), Is.EqualTo(1));
            Assert.That(ListenerCount(hamburger, "OnRestartSelected"), Is.EqualTo(1));
            Assert.That(ListenerCount(hamburger, "OnMainMenuSelected"), Is.EqualTo(1));

            if (cycle < 2)
            {
                yield return null;
                bool won = cycle == 0;
                PlayToResult(session, columns: 4, rows: 1, win: won);

                Assert.That(Read(session, "State").ToString(), Is.EqualTo(won ? "Won" : "Lost"));
                Assert.That(Read(initializer, "GameController"), Is.SameAs(session));
                Assert.That(board.gameObject.activeInHierarchy, Is.True);
                Assert.That(FindComponents("CellView"), Has.Length.EqualTo(4));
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
                for (int column = 0; column < 4; column++)
                {
                    Assert.That(((Cell)Call(session, "GetCell", column, 0)).IsRevealed, Is.True);
                }
            }

            if (cycle != 1)
            {
                InvokeButton(hamburger, "_restartButton");
                object replacement = Read(initializer, "GameController");
                AssertFreshMatch(session, replacement);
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
        PrepareProfileRoot();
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
            Assert.That(Read(session, "IsTimerRunning"), Is.False);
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
                PlayToResult(session, columns, rows, won);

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
                ClickButton(hamburger, "_confirmRestartButton");
            }

            Assert.That(Read(session, "IsTimerRunning"), Is.False);
            AssertFreshMatch(session, Read(initializer, "GameController"));
            Assert.That(hamburger.gameObject.activeSelf, Is.False);
            AssertVisualFeedbackIdle();
        }

        Assert.That(Read(board, "CellCount"), Is.EqualTo(72));
        Assert.That(Read(initializer, "GameController"), Is.Not.Null);
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator ConfiguredThemeReplaysTheExactRequestAndReleasesItOnExit(
        [Values("Beach", "Forest", "Space")] string themeName)
    {
        PrepareProfileRoot();
        yield return new EnterPlayMode();
        var theme = themeName switch
        {
            "Beach" => LegacyThemeIds.Beach,
            "Forest" => LegacyThemeIds.Forest,
            _ => LegacyThemeIds.Space
        };
        MatchConfiguration request = theme == LegacyThemeIds.Forest
            ? new MatchConfiguration(MatchDifficulty.Custom, theme, 6, 11, 9)
            : MatchConfiguration.ForPreset(MatchDifficulty.Easy, theme);
        string scenePath = $"Assets/GeneratedThemes/Scenes/{themeName}.unity";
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

    private static IEnumerator VerifyConfiguredTheme(MatchConfiguration request, bool returnsToMainMenu = false)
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
            PlayToResult(controller, request.Columns, request.Rows, won);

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
                AssertFreshMatch(controller, replay);
                AssertConfiguredMatch(root, board, replay, request);
                Assert.That(Read(SerializedReference<Component>(root, "_status"), "text"), Is.Empty);
                Assert.That(Read(SerializedReference<Component>(hud, "_timerText"), "text"), Is.EqualTo("00:00"));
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

        if (!returnsToMainMenu)
        {
            returnEvent.RemoveEventHandler(root, onExit);
        }
    }

    private static void AssertConfiguredMatch(
        MonoBehaviour root, MonoBehaviour board, object controller, MatchConfiguration request)
    {
        var activeRequest = (MatchConfiguration)Read(root, "ActiveRequest");
        Assert.That((activeRequest.Difficulty, activeRequest.Theme, activeRequest.Rows,
            activeRequest.Columns, activeRequest.MineCount),
            Is.EqualTo((request.Difficulty, request.Theme, request.Rows, request.Columns, request.MineCount)));
        Assert.That(Read(board, "Rows"), Is.EqualTo(request.Rows));
        Assert.That(Read(board, "Columns"), Is.EqualTo(request.Columns));
        Assert.That(Read(board, "CellCount"), Is.EqualTo(request.Rows * request.Columns));
        Assert.That(Read(controller, "MineCount"), Is.EqualTo(request.MineCount));
        Assert.That(Read(controller, "IsTimerRunning"), Is.False);
        Assert.That(Call(controller, "GetTime"), Is.EqualTo(TimeSpan.Zero));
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

    private static void AssertFreshMatch(object previous, object current)
    {
        Assert.That(current, Is.Not.SameAs(previous));
        Assert.That(Read(current, "MatchId"), Is.Not.EqualTo(Guid.Empty));
        Assert.That(Read(current, "MatchId"), Is.Not.EqualTo(Read(previous, "MatchId")));
        Assert.That(Read(current, "Seed"), Is.Not.EqualTo(Read(previous, "Seed")));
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

    private static void PlayToResult(object controller, int columns, int rows, bool win)
    {
        if (!win)
        {
            // Protect a safe neighbor from expansion so the opening cannot finish the game.
            Call(controller, "SetInteractionMode", CellInteractionMode.Question);
            Call(controller, "HandleCellClick", 1, 0);
            Call(controller, "SetInteractionMode", CellInteractionMode.Reveal);
        }

        Call(controller, "HandleCellClick", 0, 0);

        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                var cell = (Cell)Call(controller, "GetCell", column, row);
                if (cell.IsMine != win && !cell.IsRevealed)
                {
                    Call(controller, "HandleCellClick", column, row);
                }
            }
        }
    }

    private static void AssertCleanSession(object session, MonoBehaviour board, Component result)
    {
        Assert.That(Read(session, "State").ToString(), Is.EqualTo("Playing"));
        Assert.That(Call(session, "GetTime"), Is.EqualTo(TimeSpan.Zero));
        Assert.That(Read(session, "IsTimerRunning"), Is.False);
        Assert.That(Read(session, "InteractionMode").ToString(), Is.EqualTo("Reveal"));
        Assert.That(Read(board, "CellCount"), Is.EqualTo(4));
        Assert.That(result.gameObject.activeSelf, Is.False);
        for (int column = 0; column < 4; column++)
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

    private static void AssertVisualFeedbackIdle()
    {
        var visual = SerializedReference<MonoBehaviour>(FindComponent("SceneFeedback"), "_visual");
        Assert.That(visual, Is.Not.Null);
        var pulse = visual.GetType().GetField("_pulse", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.That(pulse.GetValue(visual), Is.Null);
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
        PrepareProfileRoot();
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
        PlayToResult(themedController, (int)Read(board, "Columns"), (int)Read(board, "Rows"), win: false);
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
        Call(hud, "SelectRevealMode");
        Call(oldController, "HandleCellClick", 0, 0);
        Call(oldController, "HandleCellClick", 1, 0);
        yield return null;
        Assert.That(Call(oldController, "GetTime"), Is.EqualTo(TimeSpan.Zero));
        Assert.That(Read(timerLabel, "text"), Is.EqualTo("00:00"));
        Call(oldController, "HandleCellClick", 2, 0);
        Assert.That(Read(oldController, "IsTimerRunning"), Is.True);
        float clockDeadline = Time.realtimeSinceStartup + 10f;
        while ((string)Read(timerLabel, "text") == "00:00" && Time.realtimeSinceStartup < clockDeadline)
        {
            yield return null;
        }

        Assert.That((TimeSpan)Call(oldController, "GetTime"), Is.GreaterThanOrEqualTo(TimeSpan.FromSeconds(1)));
        Assert.That(Read(timerLabel, "text"), Is.Not.EqualTo("00:00"));

        Call(initializer, "InitializeGame", board, hud);
        object currentController = Read(initializer, "GameController");
        Assert.That(currentController, Is.Not.SameAs(oldController));
        Assert.That(Read(oldController, "IsTimerRunning"), Is.False);
        Assert.That(Read(currentController, "FlagCount"), Is.Zero);
        Assert.That(Read(currentController, "IsTimerRunning"), Is.False);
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

        Call(initializer, "ConfigureBoard", 3, 2, 0);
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

    [UnityTest]
    public IEnumerator ExplicitSeedRepeatsTheLayoutWithASeparateMatchId()
    {
        PrepareProfileRoot();
        yield return new EnterPlayMode();
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
            "Assets/GeneratedThemes/Scenes/Beach.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;

        MonoBehaviour initializer = FindComponent("GameInitializer");
        MonoBehaviour board = FindComponent("BoardView");
        MonoBehaviour hud = FindComponent("HudView");
        const uint Seed = 42;
        const int Columns = 8;
        const int Rows = 9;
        Call(initializer, "ConfigureBoard", Columns, Rows, 10);
        Call(initializer, "InitializeSeededGame", board, hud, Seed);
        object first = Read(initializer, "GameController");
        Call(first, "HandleCellClick", 0, 0);
        bool[] layout = ReadMineLayout(first, Columns, Rows);
        Assert.That(layout.Count(isMine => isMine), Is.EqualTo(10));

        Call(initializer, "InitializeSeededGame", board, hud, Seed);
        object second = Read(initializer, "GameController");
        Assert.That(Read(second, "MatchId"), Is.Not.EqualTo(Read(first, "MatchId")));
        Assert.That(Read(first, "Seed"), Is.EqualTo(Seed));
        Assert.That(Read(second, "Seed"), Is.EqualTo(Seed));
        Call(second, "HandleCellClick", 0, 0);
        Assert.That(ReadMineLayout(second, Columns, Rows), Is.EqualTo(layout));
        yield return new ExitPlayMode();
    }

    private static bool[] ReadMineLayout(object controller, int columns, int rows)
    {
        return Enumerable.Range(0, columns * rows)
            .Select(index => ((Cell)Call(controller, "GetCell", index % columns, index / columns)).IsMine)
            .ToArray();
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

    private static T SerializedReference<T>(MonoBehaviour component, string field) where T : UnityEngine.Object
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
