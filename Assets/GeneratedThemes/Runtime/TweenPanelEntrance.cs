using DG.Tweening;
using UnityEngine;

namespace GeneratedThemes
{
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class TweenPanelEntrance : MonoBehaviour
    {
        private CanvasGroup _group;
        private Tween _fade;
        private void Awake() => _group = GetComponent<CanvasGroup>();
        private void OnEnable()
        {
            _fade?.Kill();
            _group.alpha = 0;
            _fade = DOTween.To(() => _group.alpha, value => _group.alpha = value, 1, .18f)
                .SetUpdate(true).SetLink(gameObject, LinkBehaviour.KillOnDisable);
        }
        private void OnDisable() { _fade?.Kill(); if (_group) _group.alpha = 1; }
    }
}
