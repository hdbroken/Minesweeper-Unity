using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GeneratedThemes
{
    public sealed class TweenButtonFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField] private RectTransform _target;
        private Vector3 _rest;
        private void Awake() => _rest = _target.localScale;
        public void OnPointerDown(PointerEventData eventData) => Animate(.92f);
        public void OnPointerUp(PointerEventData eventData) => Animate(1f);
        public void OnPointerExit(PointerEventData eventData) => Animate(1f);
        private void Animate(float scale)
        {
            _target.DOKill();
            _target.DOScale(_rest * scale, .14f).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject, LinkBehaviour.KillOnDisable);
        }
        private void OnDisable()
        {
            if (_target) { _target.DOKill(); if (_rest != Vector3.zero) _target.localScale = _rest; }
        }
    }
}
