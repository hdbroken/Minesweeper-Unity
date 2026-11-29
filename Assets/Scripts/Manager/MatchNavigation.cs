using System;
using GeneratedThemes;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Transfers the menu selection to the themed session before its first match starts.</summary>
internal static class MatchNavigation
{
    private const string MenuScene = "Assets/Scenes/MainScene.unity";
    private static MatchConfiguration _pendingRequest;
    private static bool _isLoading;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        _pendingRequest = null;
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
        _pendingRequest = null;
        _isLoading = false;
        if (scene.path == MenuScene)
        {
            ConnectMenu(UnityEngine.Object.FindFirstObjectByType<MainMenuView>());
        }
        else if (request != null && scene.path == SceneForTheme(request.Theme))
        {
            // Unity fires sceneLoaded before Start, so the default board never starts first.
            AuthoredGameSession session = UnityEngine.Object.FindFirstObjectByType<AuthoredGameSession>();
            session.ConfigureMatch(request);
            session.ReturnToMainMenuRequested += ReturnToMenu;
        }
    }

    private static void ConnectMenu(MainMenuView menu)
    {
        menu.MatchRequested -= StartMatch;
        menu.MatchRequested += StartMatch;
    }

    private static void StartMatch(MatchConfiguration request)
    {
        if (_isLoading)
        {
            return;
        }

        LoadScene(SceneForTheme(request.Theme), request);
    }

    private static void ReturnToMenu()
    {
        if (!_isLoading)
        {
            LoadScene(MenuScene, null);
        }
    }

    private static void LoadScene(string scenePath, MatchConfiguration request)
    {
        int buildIndex = SceneUtility.GetBuildIndexByScenePath(scenePath);
        if (buildIndex < 0)
        {
            throw new InvalidOperationException($"Scene is missing from the build: {scenePath}");
        }

        _pendingRequest = request;
        _isLoading = true;
        SceneManager.LoadSceneAsync(buildIndex, LoadSceneMode.Single);
    }
}
