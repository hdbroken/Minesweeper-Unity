using System;
using System.Collections.Generic;
using Minesweeper.Persistence;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Binds authored settings controls to snapshots and reports user intent.</summary>
public sealed class SettingsView : MonoBehaviour
{
    [SerializeField] private Toggle _music;
    [SerializeField] private Slider _musicVolume;
    [SerializeField] private TMP_Text _musicPercent;
    [SerializeField] private Toggle _sfx;
    [SerializeField] private Slider _sfxVolume;
    [SerializeField] private TMP_Text _sfxPercent;
    [SerializeField] private Toggle _vibration;
    [SerializeField] private ThemeCatalog _themeCatalog;
    [SerializeField] private Button _theme;
    [SerializeField] private TMP_Text _themeLabel;
    [SerializeField] private Button _difficulty;
    [SerializeField] private TMP_Text _difficultyLabel;
    [SerializeField] private Button _reset;
    [SerializeField] private GameObject _confirmation;
    [SerializeField] private GameObject _content;
    [SerializeField] private Button _cancel;
    [SerializeField] private Button _confirm;
    [SerializeField] private Button _back;
    [SerializeField] private TMP_Text _status;

    private int _selectedTheme;
    private List<ThemeCatalog.Entry> _availableThemes;
    private MatchDifficulty _selectedDifficulty;

    public event Action Edited;
    public event Action ToggleClicked;
    public event Action ResetConfirmed;
    public event Action BackRequested;

    private void OnEnable()
    {
        _music.onValueChanged.AddListener(HandleToggle);
        _musicVolume.onValueChanged.AddListener(HandleVolume);
        _sfx.onValueChanged.AddListener(HandleToggle);
        _sfxVolume.onValueChanged.AddListener(HandleVolume);
        _vibration.onValueChanged.AddListener(HandleToggle);
        _theme.onClick.AddListener(NextTheme);
        _difficulty.onClick.AddListener(NextDifficulty);
        _reset.onClick.AddListener(AskReset);
        _cancel.onClick.AddListener(HideConfirmation);
        _confirm.onClick.AddListener(ConfirmReset);
        _back.onClick.AddListener(GoBack);
    }

    private void OnDisable()
    {
        _music.onValueChanged.RemoveListener(HandleToggle);
        _musicVolume.onValueChanged.RemoveListener(HandleVolume);
        _sfx.onValueChanged.RemoveListener(HandleToggle);
        _sfxVolume.onValueChanged.RemoveListener(HandleVolume);
        _vibration.onValueChanged.RemoveListener(HandleToggle);
        _theme.onClick.RemoveListener(NextTheme);
        _difficulty.onClick.RemoveListener(NextDifficulty);
        _reset.onClick.RemoveListener(AskReset);
        _cancel.onClick.RemoveListener(HideConfirmation);
        _confirm.onClick.RemoveListener(ConfirmReset);
        _back.onClick.RemoveListener(GoBack);
    }

    public void Display(PlayerPreferences preferences)
    {
        _music.SetIsOnWithoutNotify(preferences.MusicEnabled);
        _musicVolume.SetValueWithoutNotify(preferences.MusicVolume);
        _sfx.SetIsOnWithoutNotify(preferences.SfxEnabled);
        _sfxVolume.SetValueWithoutNotify(preferences.SfxVolume);
        _vibration.SetIsOnWithoutNotify(preferences.VibrationEnabled);
        _selectedTheme = preferences.DefaultTheme;
        _selectedDifficulty = preferences.DefaultDifficulty;
        _musicPercent.text = $"{Mathf.RoundToInt(preferences.MusicVolume * 100)}%";
        _sfxPercent.text = $"{Mathf.RoundToInt(preferences.SfxVolume * 100)}%";
        _availableThemes = _themeCatalog?.GetAvailable() ?? new List<ThemeCatalog.Entry>();
        ThemeCatalog.Entry theme = _availableThemes.Find(entry => entry.Id == _selectedTheme);
        _themeLabel.text = _selectedTheme == PlayerPreferences.RandomTheme
            ? "Random" : theme?.Label ?? "Unavailable";
        _theme.interactable = _availableThemes.Count > 0 || _selectedTheme != PlayerPreferences.RandomTheme;
        _difficultyLabel.text = preferences.DefaultDifficulty.ToString();
    }

    public PlayerPreferences Read(MatchConfiguration lastCustom) =>
        new PlayerPreferences(_music.isOn, _musicVolume.value, _sfx.isOn, _sfxVolume.value, _vibration.isOn,
            _selectedTheme, _selectedDifficulty, lastCustom.Rows, lastCustom.Columns, lastCustom.MineCount);

    public void ShowStatus(string message) => _status.text = message;
    public void HideConfirmation()
    {
        _confirmation.SetActive(false);
        _content.SetActive(true);
    }

    private void HandleToggle(bool value)
    {
        ToggleClicked?.Invoke();
        Edited?.Invoke();
    }

    private void HandleVolume(float value) => Edited?.Invoke();

    private void NextTheme()
    {
        if (_availableThemes == null || !_theme.interactable)
        {
            return;
        }

        int current = _availableThemes.FindIndex(entry => entry.Id == _selectedTheme);
        int next = current + 1;
        _selectedTheme = next < _availableThemes.Count
            ? _availableThemes[next].Id : PlayerPreferences.RandomTheme;
        Edited?.Invoke();
    }

    private void NextDifficulty()
    {
        _selectedDifficulty = _selectedDifficulty switch
        {
            MatchDifficulty.Easy => MatchDifficulty.Medium,
            MatchDifficulty.Medium => MatchDifficulty.Hard,
            MatchDifficulty.Hard => MatchDifficulty.Custom,
            _ => MatchDifficulty.Easy
        };
        Edited?.Invoke();
    }

    private void AskReset()
    {
        _content.SetActive(false);
        _confirmation.SetActive(true);
    }

    private void ConfirmReset()
    {
        HideConfirmation();
        ResetConfirmed?.Invoke();
    }

    private void GoBack() => BackRequested?.Invoke();
}
