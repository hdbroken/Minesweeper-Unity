using System;
using GeneratedThemes;
using Minesweeper.Persistence;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Transfers the menu selection to the themed session before its first match starts.</summary>
internal static class MatchNavigation
{
    private const string MenuScene = "Assets/Scenes/MainScene.unity";
    private static MatchConfiguration _pendingRequest;
    private static SavedMatchState _resumeRequest;
    private static bool _isLoading;

    internal static bool IsLoading => _isLoading;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        _pendingRequest = null;
        _resumeRequest = null;
        _isLoading = false;
        SceneManager.sceneLoaded -= ConnectScene;
        SceneManager.sceneLoaded += ConnectScene;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ConnectInitialMenu()
    {
        // The editor can enter Play Mode with MainScene already open.
        MainMenuView menu = UnityEngine.Object.FindFirstObjectByType<MainMenuView>();
        if (menu != null)
        {
            ConnectMenu(menu);
        }
    }

    private static string SceneForTheme(MatchTheme theme)
    {
        return theme switch
        {
            MatchTheme.Beach => "Assets/GeneratedThemes/Scenes/Beach.unity",
            MatchTheme.Forest => "Assets/GeneratedThemes/Scenes/Forest.unity",
            MatchTheme.Space => "Assets/GeneratedThemes/Scenes/Space.unity",
            _ => throw new ArgumentOutOfRangeException(nameof(theme))
        };
    }

    private static void ConnectScene(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single)
        {
            return;
        }

        MatchConfiguration request = _pendingRequest;
        SavedMatchState snapshot = _resumeRequest;
        _pendingRequest = null;
        _resumeRequest = null;
        _isLoading = false;
        if (scene.path == MenuScene)
        {
            ConnectMenu(UnityEngine.Object.FindFirstObjectByType<MainMenuView>());
        }
        else if (request != null && scene.path == SceneForTheme(request.Theme))
        {
            // Unity fires sceneLoaded before Start, so the default board never starts first.
            AuthoredGameSession session = UnityEngine.Object.FindFirstObjectByType<AuthoredGameSession>();
            if (snapshot == null)
            {
                session.ConfigureMatch(request);
            }
            else
            {
                session.ConfigureResume(snapshot);
            }

            session.ReturnToMainMenuRequested += ReturnToMenu;
        }
    }

    private static void ConnectMenu(MainMenuView menu)
    {
        menu.MatchRequested -= StartMatch;
        menu.MatchRequested += StartMatch;
        menu.ResumeRequested -= ResumeMatch;
        menu.ResumeRequested += ResumeMatch;
    }

    internal static string ReplaceMatch(SavedMatchState expected, MatchConfiguration configuration)
    {
        int buildIndex = SceneUtility.GetBuildIndexByScenePath(SceneForTheme(configuration.Theme));
        if (buildIndex < 0)
        {
            return "The selected theme is unavailable.";
        }

        SavedMatchState replacement = SavedMatchState.CreateUnstarted(configuration);
        if (GuestProfileSession.Current?.TryReplacePendingMatch(expected, replacement) != true)
        {
            return "Replacement could not be saved. The previous match remains available.";
        }

        return TryLoadScene(buildIndex, configuration, replacement)
            ? null : "The replacement is saved. Use Continue to retry opening it.";
    }

    private static void StartMatch(MatchConfiguration request)
    {
        if (LoadMatch(request, null))
        {
            UnityEngine.Object.FindFirstObjectByType<MainMenuView>()?.RememberCustom(request);
        }
    }

    private static void ResumeMatch(SavedMatchState snapshot) => LoadMatch(snapshot.Configuration, snapshot);

    private static bool LoadMatch(MatchConfiguration request, SavedMatchState snapshot)
    {
        if (_isLoading)
        {
            return false;
        }

        int buildIndex = SceneUtility.GetBuildIndexByScenePath(SceneForTheme(request.Theme));
        if (TryLoadScene(buildIndex, request, snapshot))
        {
            return true;
        }

        UnityEngine.Object.FindFirstObjectByType<MainMenuView>()?.ReportNavigationFailure(
            "The selected theme could not be opened.");
        return false;
    }

    private static void ReturnToMenu()
    {
        if (!_isLoading && !TryLoadScene(SceneUtility.GetBuildIndexByScenePath(MenuScene), null, null))
        {
            Debug.LogError("The main menu could not be opened.");
        }
    }

    private static bool TryLoadScene(int buildIndex, MatchConfiguration request, SavedMatchState snapshot)
    {
        if (buildIndex < 0)
        {
            return false;
        }

        _pendingRequest = request;
        _resumeRequest = snapshot;
        _isLoading = true;
        try
        {
            if (SceneManager.LoadSceneAsync(buildIndex, LoadSceneMode.Single) != null)
            {
                return true;
            }
        }
        catch (InvalidOperationException exception)
        {
            Debug.LogWarning(exception.Message);
        }

        _pendingRequest = null;
        _resumeRequest = null;
        _isLoading = false;
        return false;
    }
}
