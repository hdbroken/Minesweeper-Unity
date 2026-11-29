using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HamburgerMenuView : MonoBehaviour
{
    public event Action OnRestartSelected;
    public event Action OnMainMenuSelected;
    public event Action OnSettingsSelected;

    [SerializeField] private GameObject _panel;
    [SerializeField] private Button _restartButton;
    [SerializeField] private Button _mainMenuButton;
    [SerializeField] private Button _settingsButton;

    private string _optionsTitle;
    private string _restartLabel;
    private string _mainMenuLabel;
    private bool _showingResult;

    /// <summary>Uses the authored options panel to present the result and its two actions.</summary>
    public void ShowResult(string outcome)
    {
        TMP_Text title = _panel.GetComponentInChildren<TMP_Text>(true);
        TMP_Text restart = _restartButton.GetComponentInChildren<TMP_Text>(true);
        TMP_Text mainMenu = _mainMenuButton.GetComponentInChildren<TMP_Text>(true);
        if (!_showingResult)
        {
            _optionsTitle = title.text;
            _restartLabel = restart.text;
            _mainMenuLabel = mainMenu.text;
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
        _settingsButton.gameObject.SetActive(true);
        _showingResult = false;
        Hide();
    }

    private void OnEnable()
    {
        if (_restartButton != null) _restartButton.onClick.AddListener(HandleRestart);
        if (_mainMenuButton != null) _mainMenuButton.onClick.AddListener(HandleMainMenu);
        if (_settingsButton != null) _settingsButton.onClick.AddListener(HandleSettings);
    }

    private void OnDisable()
    {
        if (_restartButton != null) _restartButton.onClick.RemoveListener(HandleRestart);
        if (_mainMenuButton != null) _mainMenuButton.onClick.RemoveListener(HandleMainMenu);
        if (_settingsButton != null) _settingsButton.onClick.RemoveListener(HandleSettings);
    }

    public void Show() => _panel.SetActive(true);
    public void Hide() => _panel.SetActive(false);

    private void HandleRestart() => OnRestartSelected?.Invoke();
    private void HandleMainMenu() => OnMainMenuSelected?.Invoke();
    private void HandleSettings() => OnSettingsSelected?.Invoke();
}
