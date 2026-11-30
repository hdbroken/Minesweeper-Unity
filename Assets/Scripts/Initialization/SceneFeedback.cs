using Minesweeper.Persistence;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Owns the two authored audio channels and optional device feedback for one scene.</summary>
public sealed class SceneFeedback : MonoBehaviour
{
    [SerializeField] private AudioSource _music;
    [SerializeField] private AudioSource _effects;
    [SerializeField] private AudioClip _reveal;
    [SerializeField] private AudioClip _flag;
    [SerializeField] private AudioClip _question;
    [SerializeField] private AudioClip _clearMark;
    [SerializeField] private AudioClip _button;
    [SerializeField] private AudioClip _victory;
    [SerializeField] private AudioClip _defeat;

    private GameController _match;
    private bool _suspended;
    private bool _musicStarted;

    public PlayerPreferencesSession Preferences { get; private set; }

    private void Awake()
    {
        Preferences = PlayerPreferencesSession.OpenLocal();
    }

    private void OnEnable()
    {
        Preferences.Changed += Apply;
        SceneManager.activeSceneChanged += HandleActiveSceneChanged;
        Apply(Preferences.Current);
        UpdateMusic();
    }

    private void OnDisable()
    {
        Preferences.Changed -= Apply;
        SceneManager.activeSceneChanged -= HandleActiveSceneChanged;
        BindMatch(null);
        _music.Stop();
        _effects.Stop();
        _musicStarted = false;
    }

    public void BindMatch(GameController match)
    {
        if (_match != null)
        {
            _match.CellActionAccepted -= HandleCellAction;
        }

        _match = match;
        if (_match != null)
        {
            _match.CellActionAccepted += HandleCellAction;
        }
    }

    public void PlayButton() => PlayEffect(_button);

    private void Apply(PlayerPreferences settings)
    {
        _music.volume = settings.MusicVolume;
        _music.mute = !settings.MusicEnabled;
        _effects.volume = settings.SfxVolume;
        _effects.mute = !settings.SfxEnabled;
        if (!settings.SfxEnabled)
        {
            _effects.Stop();
        }
    }

    private void HandleCellAction(AcceptedCellAction action)
    {
        if (!CanPlay())
        {
            return;
        }

        PlayEffect(action switch
        {
            AcceptedCellAction.Reveal => _reveal,
            AcceptedCellAction.Flag => _flag,
            AcceptedCellAction.Question => _question,
            _ => _clearMark
        });
        if (_match.State == GameState.Won)
        {
            PlayEffect(_victory);
        }
        else if (_match.State == GameState.Lost)
        {
            PlayEffect(_defeat);
        }

        if (Preferences.Current.VibrationEnabled)
        {
#if UNITY_ANDROID || UNITY_IOS
            if (SystemInfo.supportsVibration)
            {
                Handheld.Vibrate();
            }
#endif
        }
    }

    private void PlayEffect(AudioClip clip)
    {
        if (clip && CanPlay() && Preferences.Current.SfxEnabled)
        {
            _effects.PlayOneShot(clip);
        }
    }

    private bool CanPlay()
    {
        return isActiveAndEnabled && !_suspended && gameObject.scene == SceneManager.GetActiveScene();
    }

    private void HandleActiveSceneChanged(Scene previous, Scene current) => UpdateMusic();

    private void OnApplicationPause(bool suspended)
    {
        _suspended = suspended;
        UpdateMusic();
    }

    private void UpdateMusic()
    {
        if (!CanPlay())
        {
            _music.Pause();
            _effects.Stop();
            return;
        }

        if (!_music.clip)
        {
            return;
        }

        if (_musicStarted)
        {
            _music.UnPause();
        }
        else
        {
            _music.Play();
            _musicStarted = true;
        }
    }
}
