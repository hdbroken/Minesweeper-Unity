using System;
using Minesweeper.Persistence;
using UnityEngine;

/// <summary>Coordinates the live settings session, durable Back, and confirmed reset.</summary>
public sealed class SettingsController : MonoBehaviour
{
    [SerializeField] private SettingsView _view;
    [SerializeField] private SceneFeedback _feedback;
    [SerializeField] private MainMenuView _menu;

    private PlayerPreferencesSession _preferences;
    private bool _allowUnsavedExit;
    private Action _returnToPause;

    internal void BindPause(SceneFeedback feedback, Action returnToPause)
    {
        _feedback = feedback;
        _returnToPause = returnToPause;
    }

    private void OnEnable()
    {
        _preferences = _feedback.Preferences;
        _allowUnsavedExit = false;
        _view.HideConfirmation();
        _view.ShowStatus(string.Empty);
        _view.Display(_preferences.Current);
        _preferences.Changed += _view.Display;
        _view.Edited += Apply;
        _view.ToggleClicked += _feedback.PlayButton;
        _view.ResetConfirmed += RestoreDefaults;
        _view.BackRequested += GoBack;
    }

    private void OnDisable()
    {
        _preferences.Changed -= _view.Display;
        _view.Edited -= Apply;
        _view.ToggleClicked -= _feedback.PlayButton;
        _view.ResetConfirmed -= RestoreDefaults;
        _view.BackRequested -= GoBack;
    }

    private void Apply()
    {
        _preferences.Apply(_view.Read(_preferences.Current.LastCustom));
        _allowUnsavedExit = false;
        _view.ShowStatus(string.Empty);
    }

    private void RestoreDefaults()
    {
        bool saved = _preferences.TryReset();
        _allowUnsavedExit = false;
        _view.ShowStatus(saved ? "Settings restored." : "Reset could not be saved. Defaults are active for this session.");
    }

    private void GoBack()
    {
        if (_allowUnsavedExit || _preferences.TryCommit())
        {
            if (_returnToPause != null)
            {
                _returnToPause();
            }
            else
            {
                _menu.CloseSettings();
            }
            return;
        }

        _allowUnsavedExit = true;
        _view.ShowStatus("Settings could not be saved. Press Back again to keep them for this session.");
    }
}
