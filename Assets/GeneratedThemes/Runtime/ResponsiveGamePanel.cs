using UnityEngine;

namespace GeneratedThemes
{
    /// <summary>Fits the authored 512x1024 composition into the safe area without generating UI.</summary>
    [ExecuteAlways]
    public sealed class ResponsiveGamePanel : MonoBehaviour
    {
        [SerializeField] private Camera _camera;
        [SerializeField] private RectTransform _safeArea;
        [SerializeField] private RectTransform _designPanel;
        [SerializeField] private SpriteRenderer _background;
        private int _width, _height;
        private Rect _safe;
        private Rect _reportedSafe;
        private bool _applying;
        public Rect EffectiveSafeArea => _safe;
        private void OnEnable() => RefreshLayout();
        private void LateUpdate()
        {
            if (_width != Screen.width || _height != Screen.height || _reportedSafe != Screen.safeArea) RefreshLayout();
        }
        private void OnRectTransformDimensionsChange() { if (!_applying) RefreshLayout(); }
        public void RefreshLayout()
        {
            if (!_camera || !_safeArea || !_designPanel || _applying) return;
            _applying = true;
            _width = Mathf.Max(1, Screen.width);
            _height = Mathf.Max(1, Screen.height);
            _reportedSafe = Screen.safeArea;
            Resolution native = Screen.currentResolution;
            _safe = FitSafeArea(_width, _height, _reportedSafe, new Vector2(native.width, native.height));
            _safeArea.anchorMin = new Vector2(_safe.xMin / _width, _safe.yMin / _height);
            _safeArea.anchorMax = new Vector2(_safe.xMax / _width, _safe.yMax / _height);
            _safeArea.offsetMin = _safeArea.offsetMax = Vector2.zero;
            Canvas.ForceUpdateCanvases();
            float uiScale = Mathf.Min(_safeArea.rect.width / 512f, _safeArea.rect.height / 1024f);
            _designPanel.sizeDelta = new Vector2(512, 1024);
            _designPanel.localScale = Vector3.one * uiScale;
            float pixelsPerUnit = Mathf.Min(_safe.width / 9f, _safe.height / 18f);
            _camera.orthographicSize = _height / (2 * pixelsPerUnit);
            _camera.transform.position = new Vector3(-(_safe.center.x - _width * .5f) / pixelsPerUnit,
                -(_safe.center.y - _height * .5f) / pixelsPerUnit, -10);
            if (_background && _background.sprite)
            {
                float h = _camera.orthographicSize * 2;
                float w = h * _width / _height;
                Vector2 bounds = _background.sprite.bounds.size;
                float scale = Mathf.Max(w / bounds.x, h / bounds.y);
                _background.transform.localScale = new Vector3(scale, scale, 1);
                _background.transform.position = new Vector3(_camera.transform.position.x, _camera.transform.position.y, 0);
            }
            _applying = false;
        }

        // Device Simulator can report a native-resolution safe area alongside a smaller Game View.
        public static Rect FitSafeArea(int width, int height, Rect reported, Vector2 native)
        {
            if (reported.width < 1 || reported.height < 1) return new Rect(0, 0, width, height);
            if (reported.xMax > width + .5f || reported.yMax > height + .5f)
            {
                if (native.x < reported.xMax || native.y < reported.yMax) return new Rect(0, 0, width, height);
                reported = new Rect(reported.x * width / native.x, reported.y * height / native.y,
                    reported.width * width / native.x, reported.height * height / native.y);
            }
            return Rect.MinMaxRect(Mathf.Clamp(reported.xMin, 0, width), Mathf.Clamp(reported.yMin, 0, height),
                Mathf.Clamp(reported.xMax, 0, width), Mathf.Clamp(reported.yMax, 0, height));
        }
    }
}
