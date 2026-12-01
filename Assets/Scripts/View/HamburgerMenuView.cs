using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HamburgerMenuView : MonoBehaviour
{
    public event Action OnRestartSelected;
    public event Action OnMainMenuSelected;
    public event Action OnSettingsSelected;
    public event Action OnResumeSelected;

    [SerializeField] private GameObject _panel;
    [SerializeField] private Button _restartButton;
    [SerializeField] private Button _mainMenuButton;
    [SerializeField] private Button _settingsButton;
    [SerializeField] private GameObject _pauseBlocker;
    [SerializeField] private Button _resumeButton;
    [SerializeField] private GameObject _restartConfirmation;
    [SerializeField] private Button _cancelRestartButton;
    [SerializeField] private Button _confirmRestartButton;
    [SerializeField] private SettingsController _pauseSettings;
    [SerializeField] private Image _panelCrest;
    [SerializeField] private Sprite _resultCrest;

    private string _optionsTitle;
    private string _restartLabel;
    private string _mainMenuLabel;
    private Sprite _pauseCrest;
    private bool _showingResult;

    internal bool IsShowingResult => _showingResult;

    internal void BindPauseSettings(SceneFeedback feedback)
    {
        if (_pauseSettings)
        {
            _pauseSettings.BindPause(feedback, ReturnFromSettings);
        }
    }

    internal bool OpenPause()
    {
        if (_pauseBlocker)
        {
            _pauseBlocker.SetActive(true);
            _resumeButton.gameObject.SetActive(true);
        }

        Show();
        return _pauseBlocker != null;
    }

    internal void ResetPause()
    {
        if (_pauseBlocker)
        {
            _pauseSettings.gameObject.SetActive(false);
            _pauseBlocker.SetActive(false);
            ShowRestartConfirmation(false);
            _resumeButton.gameObject.SetActive(false);
        }

        Hide();
    }

    internal bool OpenPauseSettings()
    {
        if (!_pauseSettings)
        {
            return false;
        }

        Hide();
        _pauseSettings.gameObject.SetActive(true);
        return true;
    }

    private void ReturnFromSettings()
    {
        _pauseSettings.gameObject.SetActive(false);
        Show();
    }

    /// <summary>Uses the authored options panel to present the result and its two actions.</summary>
    public void ShowResult(string outcome)
    {
        ResetPause();
        TMP_Text title = _panel.GetComponentInChildren<TMP_Text>(true);
        TMP_Text restart = _restartButton.GetComponentInChildren<TMP_Text>(true);
        TMP_Text mainMenu = _mainMenuButton.GetComponentInChildren<TMP_Text>(true);
        if (!_showingResult)
        {
            _optionsTitle = title.text;
            _restartLabel = restart.text;
            _mainMenuLabel = mainMenu.text;
            if (_panelCrest && _resultCrest)
            {
                _pauseCrest = _panelCrest.sprite;
                _panelCrest.sprite = _resultCrest;
            }

            _showingResult = true;
        }

        title.text = outcome;
        restart.text = "Jugar de nuevo";
        mainMenu.text = "Menú principal";
        _settingsButton.gameObject.SetActive(false);
        Show();
    }

    public void ClearResult()
    {
        if (!_showingResult)
        {
            return;
        }

        _panel.GetComponentInChildren<TMP_Text>(true).text = _optionsTitle;
        _restartButton.GetComponentInChildren<TMP_Text>(true).text = _restartLabel;
        _mainMenuButton.GetComponentInChildren<TMP_Text>(true).text = _mainMenuLabel;
        if (_panelCrest && _resultCrest)
        {
            _panelCrest.sprite = _pauseCrest;
        }

        _settingsButton.gameObject.SetActive(true);
        _showingResult = false;
        Hide();
    }

    private void OnEnable()
    {
        if (_restartButton != null) _restartButton.onClick.AddListener(HandleRestart);
        if (_mainMenuButton != null) _mainMenuButton.onClick.AddListener(HandleMainMenu);
        if (_settingsButton != null) _settingsButton.onClick.AddListener(HandleSettings);
        if (_resumeButton != null) _resumeButton.onClick.AddListener(HandleResume);
        if (_cancelRestartButton != null) _cancelRestartButton.onClick.AddListener(CancelRestart);
        if (_confirmRestartButton != null) _confirmRestartButton.onClick.AddListener(ConfirmRestart);
    }

    private void OnDisable()
    {
        if (_restartButton != null) _restartButton.onClick.RemoveListener(HandleRestart);
        if (_mainMenuButton != null) _mainMenuButton.onClick.RemoveListener(HandleMainMenu);
        if (_settingsButton != null) _settingsButton.onClick.RemoveListener(HandleSettings);
        if (_resumeButton != null) _resumeButton.onClick.RemoveListener(HandleResume);
        if (_cancelRestartButton != null) _cancelRestartButton.onClick.RemoveListener(CancelRestart);
        if (_confirmRestartButton != null) _confirmRestartButton.onClick.RemoveListener(ConfirmRestart);
    }

    public void Show() => _panel.SetActive(true);
    public void Hide() => _panel.SetActive(false);

    private void HandleRestart()
    {
        if (_showingResult || !_restartConfirmation)
        {
            ConfirmRestart();
            return;
        }

        ShowRestartConfirmation(true);
    }

    private void ShowRestartConfirmation(bool visible)
    {
        _restartConfirmation.SetActive(visible);
        _resumeButton.gameObject.SetActive(!visible);
        _restartButton.gameObject.SetActive(!visible);
        _mainMenuButton.gameObject.SetActive(!visible);
        _settingsButton.gameObject.SetActive(!visible);
    }

    private void HandleResume() => OnResumeSelected?.Invoke();
    private void CancelRestart() => ShowRestartConfirmation(false);
    private void ConfirmRestart() => OnRestartSelected?.Invoke();
    private void HandleMainMenu() => OnMainMenuSelected?.Invoke();
    private void HandleSettings() => OnSettingsSelected?.Invoke();
}
