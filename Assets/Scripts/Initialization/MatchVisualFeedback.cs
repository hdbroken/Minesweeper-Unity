using DG.Tweening;
using UnityEngine;

/// <summary>Plays one optional, interruptible accent on an authored scene decoration.</summary>
public sealed class MatchVisualFeedback : MonoBehaviour
{
    [SerializeField] private Transform _target;
    [SerializeField, Range(0, 0.25f)] private float _actionAmplitude = 0.035f;
    [SerializeField, Range(0, 0.25f)] private float _victoryAmplitude = 0.10f;
    [SerializeField, Range(0, 0.25f)] private float _defeatAmplitude = 0.07f;
    [SerializeField, Min(0)] private float _duration = 0.22f;

    private Sequence _pulse;
    private Vector3 _restScale;

    /// <summary>Replaces an in-flight pulse and gives the completed result priority over its triggering action.</summary>
    internal void Play(GameState state)
    {
        Cancel();
        if (!isActiveAndEnabled || !_target || !_target.gameObject.activeInHierarchy || _duration <= 0)
        {
            return;
        }

        float amplitude = state switch
        {
            GameState.Won => _victoryAmplitude,
            GameState.Lost => -_defeatAmplitude,
            _ => _actionAmplitude
        };
        if (amplitude == 0)
        {
            return;
        }

        _restScale = _target.localScale;
        Vector3 accentScale = _restScale * (1 + amplitude);
        _pulse = DOTween.Sequence()
            .Append(_target.DOScale(accentScale, _duration * 0.4f).SetEase(Ease.OutCubic))
            .Append(_target.DOScale(_restScale, _duration * 0.6f).SetEase(Ease.OutCubic))
            .SetLink(gameObject, LinkBehaviour.KillOnDisable)
            .OnComplete(() => _pulse = null);
    }

    internal void Cancel()
    {
        if (_pulse == null)
        {
            return;
        }

        _pulse.Kill();
        _pulse = null;
        if (_target)
        {
            _target.localScale = _restScale;
        }
    }

    private void OnDisable() => Cancel();
}
