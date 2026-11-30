using System;
using System.Globalization;
using Minesweeper.Persistence;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Owns the front-end screens and emits validated match selections.</summary>
public class MainMenuView : MonoBehaviour
{
    [SerializeField] private NewMatchDefaults _newMatchDefaults;
    [SerializeField] private RectTransform _safeArea;
    [SerializeField] private GameObject _mainPage;
    [SerializeField] private GameObject _setupPage;
    [SerializeField] private GameObject _settingsPage;
    [SerializeField] private GameObject _accountPage;
    [SerializeField] private Button _accountButton;
    [SerializeField] private GameObject _creditsPage;
    [SerializeField] private StatisticsView _statisticsPage;
    [SerializeField] private Button _statisticsButton;
    [SerializeField] private Button _playButton;
    [SerializeField] private Button _continueButton;
    [SerializeField] private TMP_Text _pendingDetails;
    [SerializeField] private TMP_Text _profileStatus;
    [SerializeField] private Button _recoverButton;
    [SerializeField] private TMP_Text _recoverLabel;
    [SerializeField] private GameObject _replacePage;
    [SerializeField] private Button _cancelReplacementButton;
    [SerializeField] private Button _confirmReplacementButton;
    [SerializeField] private Button _settingsButton;
    [SerializeField] private Button _creditsButton;
    [SerializeField] private Button[] _backButtons;
    [SerializeField] private Button[] _difficultyButtons;
    [SerializeField] private TMP_Text[] _presetLabels;
    [SerializeField] private Button[] _themeButtons;
    [SerializeField] private GameObject _customFields;
    [SerializeField] private TMP_Text _dimensionHint;
    [SerializeField] private TMP_InputField _rows;
    [SerializeField] private TMP_InputField _columns;
    [SerializeField] private TMP_InputField _mines;
    [SerializeField] private TMP_Text _mineRange;
    [SerializeField] private TMP_Text _density;
    [SerializeField] private TMP_Text _feedback;
    [SerializeField] private Button _startButton;

    private MatchDifficulty _difficulty;
    private MatchTheme _theme;
    private MatchConfiguration _selection;
    private Button _selectedDifficulty;
    private Button _selectedTheme;
    private Rect _lastSafeArea;
    private Vector2Int _lastScreenSize;
    private ProfileStatisticsCoordinator _profileStatistics;
    private SavedMatchState _replacementTarget;

    public event Action<MatchConfiguration> MatchRequested;
    public event Action<SavedMatchState> ResumeRequested;

    private void Awake()
    {
        _profileStatistics = new ProfileStatisticsCoordinator(GuestProfileSession.Current);
        _statisticsPage.RecoveryRequested += RecoverProfile;
        _statisticsButton.onClick.AddListener(() => ShowPage(_statisticsPage.gameObject));
        _playButton.onClick.AddListener(Play);
        _continueButton.onClick.AddListener(ContinueMatch);
        _recoverButton.onClick.AddListener(RecoverProfile);
        _cancelReplacementButton.onClick.AddListener(CancelReplacement);
        _confirmReplacementButton.onClick.AddListener(ConfirmReplacement);
        _settingsButton.onClick.AddListener(() => ShowPage(_settingsPage));
        _accountButton.onClick.AddListener(() => ShowPage(_accountPage));
        _creditsButton.onClick.AddListener(() => ShowPage(_creditsPage));
        foreach (Button backButton in _backButtons)
        {
            backButton.onClick.AddListener(() => ShowPage(_mainPage));
        }

        for (int index = 0; index < _difficultyButtons.Length; index++)
        {
            MatchDifficulty difficulty = (MatchDifficulty)index;
            Button button = _difficultyButtons[index];
            button.onClick.AddListener(() => SelectDifficulty(difficulty, button));
        }

        for (int index = 0; index < _presetLabels.Length; index++)
        {
            MatchDifficulty difficulty = (MatchDifficulty)index;
            MatchConfiguration preset = MatchConfiguration.ForPreset(difficulty, MatchTheme.Beach);
            _presetLabels[index].text = $"{difficulty}\n{preset.Rows} × {preset.Columns} · {preset.MineCount} mines";
        }

        for (int index = 0; index < _themeButtons.Length; index++)
        {
            MatchTheme theme = (MatchTheme)index;
            Button button = _themeButtons[index];
            button.onClick.AddListener(() => SelectTheme(theme, button));
        }

        _rows.onValueChanged.AddListener(OnInputChanged);
        _columns.onValueChanged.AddListener(OnInputChanged);
        _mines.onValueChanged.AddListener(OnInputChanged);
        _startButton.onClick.AddListener(Submit);

        _dimensionHint.text = $"Rows and columns: {MatchConfiguration.MinimumCustomDimension}–{MatchConfiguration.MaximumCustomDimension}";
        SelectTheme(MatchTheme.Beach, _themeButtons[0]);
        SelectDifficulty(MatchDifficulty.Easy, _difficultyButtons[0]);
    }

    private void OnEnable()
    {
        // Unity enables the new menu before sceneLoaded clears the transition flag.
        ShowPage(_mainPage, enteringScene: true);
        UpdateSafeArea();
    }

    private void Update()
    {
        UpdateSafeArea();
    }

    private void UpdateSafeArea()
    {
        Vector2Int screenSize = new(Screen.width, Screen.height);
        Rect safeArea = Screen.safeArea;
        if (screenSize == _lastScreenSize && safeArea == _lastSafeArea)
        {
            return;
        }

        _lastScreenSize = screenSize;
        _lastSafeArea = safeArea;
        Resolution native = Screen.currentResolution;
        Rect scaledSafeArea = GeneratedThemes.ResponsiveGamePanel.FitSafeArea(
            screenSize.x, screenSize.y, safeArea, new Vector2(native.width, native.height));
        ApplySafeArea(scaledSafeArea, screenSize);
    }

    private void ApplySafeArea(Rect safeArea, Vector2Int screenSize)
    {
        Vector2 size = screenSize;
        _safeArea.anchorMin = safeArea.min / size;
        _safeArea.anchorMax = safeArea.max / size;
    }

    internal void CloseSettings() => ShowPage(_mainPage);

    internal void CloseAccount() => ShowPage(_mainPage);

    private void Play()
    {
        if (MatchNavigation.IsLoading)
        {
            return;
        }

        PlayerPreferences defaults = _newMatchDefaults.Current;
        _rows.SetTextWithoutNotify(defaults.LastCustom.Rows.ToString(CultureInfo.InvariantCulture));
        _columns.SetTextWithoutNotify(defaults.LastCustom.Columns.ToString(CultureInfo.InvariantCulture));
        _mines.SetTextWithoutNotify(defaults.LastCustom.MineCount.ToString(CultureInfo.InvariantCulture));
        SelectTheme(defaults.DefaultTheme, _themeButtons[(int)defaults.DefaultTheme]);
        SelectDifficulty(defaults.DefaultDifficulty, _difficultyButtons[(int)defaults.DefaultDifficulty]);
        ShowPage(_setupPage);
    }

    internal void RememberCustom(MatchConfiguration configuration)
    {
        if (!_newMatchDefaults.TryRemember(configuration))
        {
            Debug.LogWarning("Custom settings could not be saved.");
        }
    }

    private void ContinueMatch()
    {
        SavedMatchState snapshot = GuestProfileSession.Current?.PendingMatch;
        if (_mainPage.activeInHierarchy && snapshot != null && !MatchNavigation.IsLoading)
        {
            ResumeRequested?.Invoke(snapshot);
        }
    }

    private void RefreshPendingMatch()
    {
        SavedMatchState snapshot = GuestProfileSession.Current?.PendingMatch;
        _continueButton.interactable = snapshot != null;
        if (snapshot == null)
        {
            _pendingDetails.text = "No unfinished match";
        }
        else
        {
            MatchConfiguration configuration = snapshot.Configuration;
            TimeSpan elapsed = snapshot.Elapsed;
            long hours = elapsed.Ticks / TimeSpan.TicksPerHour;
            _pendingDetails.text = FormattableString.Invariant(
                $"{configuration.Difficulty} / {configuration.Theme}\n{configuration.Rows} x {configuration.Columns} / {hours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}");
        }

        ProfileStatisticsPresentation presentation = _profileStatistics.GetPresentation();
        _profileStatus.text = presentation.Status;
        _recoverButton.gameObject.SetActive(presentation.RecoveryAction != null);
        _recoverLabel.text = presentation.RecoveryAction ?? string.Empty;
    }

    private void CancelReplacement()
    {
        _replacementTarget = null;
        ShowPage(_setupPage);
    }

    private void ConfirmReplacement()
    {
        if (!_replacePage.activeInHierarchy || _replacementTarget == null || MatchNavigation.IsLoading)
        {
            return;
        }

        string failure = MatchNavigation.ReplaceMatch(_replacementTarget, _selection);
        if (failure == null)
        {
            RememberCustom(_selection);
        }
        else
        {
            _replacementTarget = null;
            ReportNavigationFailure(failure);
        }
    }

    internal void ReportNavigationFailure(string message)
    {
        ShowPage(_mainPage);
        _profileStatus.text = $"{message} {_profileStatus.text}";
    }

    private void ShowPage(GameObject page, bool enteringScene = false)
    {
        if (!enteringScene && MatchNavigation.IsLoading)
        {
            return;
        }

        if (page == _mainPage)
        {
            RefreshPendingMatch();
        }

        _replacePage.SetActive(page == _replacePage);
        _mainPage.SetActive(page == _mainPage);
        _setupPage.SetActive(page == _setupPage);
        _settingsPage.SetActive(page == _settingsPage);
        _accountPage.SetActive(page == _accountPage);
        _creditsPage.SetActive(page == _creditsPage);
        bool showStatistics = page == _statisticsPage.gameObject;
        if (showStatistics)
        {
            _statisticsPage.Display(_profileStatistics.GetPresentation(), resetTotals: true);
        }

        _statisticsPage.gameObject.SetActive(showStatistics);
    }

    private void RecoverProfile()
    {
        if (MatchNavigation.IsLoading)
        {
            return;
        }

        _profileStatistics.RequestRecovery();
        RefreshPendingMatch();
        _statisticsPage.Display(_profileStatistics.GetPresentation());
    }

    private void SelectDifficulty(MatchDifficulty difficulty, Button button)
    {
        _difficulty = difficulty;
        SetSelectedButton(ref _selectedDifficulty, button);
        _customFields.SetActive(difficulty == MatchDifficulty.Custom);
        RefreshSelection();
    }

    private void SelectTheme(MatchTheme theme, Button button)
    {
        _theme = theme;
        SetSelectedButton(ref _selectedTheme, button);
        RefreshSelection();
    }

    private static void SetSelectedButton(ref Button selected, Button button)
    {
        if (selected)
        {
            selected.interactable = true;
        }

        selected = button;
        selected.interactable = false;
    }

    private void OnInputChanged(string value)
    {
        RefreshSelection();
    }

    private void RefreshSelection()
    {
        _selection = _difficulty == MatchDifficulty.Custom
            ? ReadCustomSelection()
            : MatchConfiguration.ForPreset(_difficulty, _theme);
        _startButton.interactable = _selection != null;
    }

    private MatchConfiguration ReadCustomSelection()
    {
        _mineRange.text = "Allowed mines: —";
        _density.text = "Density: —";
        if (!TryReadDimension(_rows.text, out int rows) || !TryReadDimension(_columns.text, out int columns))
        {
            _feedback.text = "Enter valid rows and columns.";
            return null;
        }

        int cap = MatchConfiguration.GetCustomMineCap(rows, columns);
        _mineRange.text = $"Allowed mines: {MatchConfiguration.MinimumCustomMineCount}–{cap}";
        if (!TryReadWholeNumber(_mines.text, out int mines))
        {
            _feedback.text = "Enter a whole number of mines.";
            return null;
        }

        double density = (double)mines / (rows * columns);
        _density.text = $"Density: {density.ToString("P1", CultureInfo.InvariantCulture)}";

        try
        {
            var selection = new MatchConfiguration(_difficulty, _theme, rows, columns, mines);
            _feedback.text = string.Empty;
            return selection;
        }
        catch (ArgumentOutOfRangeException exception) when (exception.ParamName == "mineCount")
        {
            _feedback.text = $"Enter {MatchConfiguration.MinimumCustomMineCount}–{cap} mines for this board.";
            return null;
        }
    }

    private static bool TryReadDimension(string text, out int dimension)
    {
        return TryReadWholeNumber(text, out dimension)
            && dimension >= MatchConfiguration.MinimumCustomDimension
            && dimension <= MatchConfiguration.MaximumCustomDimension;
    }

    private static bool TryReadWholeNumber(string text, out int value)
    {
        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }

    private void Submit()
    {
        if (!_setupPage.activeInHierarchy || _selection == null || MatchNavigation.IsLoading)
        {
            return;
        }

        _replacementTarget = GuestProfileSession.Current?.PendingMatch;
        if (_replacementTarget == null)
        {
            MatchRequested?.Invoke(_selection);
        }
        else
        {
            ShowPage(_replacePage);
        }
    }
}
