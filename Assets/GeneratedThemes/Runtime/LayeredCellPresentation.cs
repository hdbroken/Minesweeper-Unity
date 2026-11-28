using TMPro;
using UnityEngine;
using DG.Tweening;

namespace GeneratedThemes
{
    public sealed class LayeredCellPresentation : CellPresentation
    {
        [SerializeField] private SpriteRenderer _surface;
        [SerializeField] private SpriteRenderer _symbol;
        [SerializeField] private SpriteRenderer _decoration;
        [SerializeField] private TextMeshPro _number;
        [SerializeField] private Sprite _covered;
        [SerializeField] private Sprite _open;
        [SerializeField] private Sprite _flag;
        [SerializeField] private Sprite _mine;
        [SerializeField] private Sprite _question;
        [Tooltip("Grass-only variants used above the bottom board row.")]
        [SerializeField] private Sprite[] _coveredVariants;
        [Tooltip("Soil variants used only on the last row of the current board dimensions.")]
        [SerializeField] private Sprite[] _bottomCoveredVariants;
        [SerializeField] private Sprite[] _openVariants;
        [SerializeField] private Sprite[] _decorationSprites;
        [SerializeField] private float _surfaceSize = 1f;
        [SerializeField] private float _openSurfaceSize = 1.05f;
        [SerializeField] private Color[] _floorNormalization;
        [SerializeField] private float _decorationSize = .6f;
        [SerializeField] private Color _openTint = Color.white;
        [SerializeField] private RevealedCellDepth _depth;
        [SerializeField] private bool _useBoardGround;
        [SerializeField] private int _variationSeed = 37;
        private int _variant;
        private int _bottomVariant;
        private bool _isBottomRow;
        private bool _showDecoration;
        private bool _hasState, _wasRevealed;
        private CellMarkState _lastMark;
        private Vector3 _symbolScale;
        [SerializeField] private Color[] _numberColors = { Color.blue, Color.green, Color.red, Color.magenta, Color.red, Color.cyan, Color.black, Color.gray };
        public override void ResetVisual()
        {
            StopTweens();
            ApplySurface(ChooseCovered());
            _symbol.enabled = false;
            _number.text = string.Empty;
            if (_decoration) _decoration.enabled = _showDecoration;
            _hasState = false;
            _surface.enabled = true;
            if (_depth) _depth.SetRevealed(false);
        }

        public override void SetRevealedNeighbors(bool left, bool right, bool top, bool bottom)
        {
            if (_depth) _depth.SetNeighbors(left, right, top, bottom);
        }

        public override bool IsSurfaceExposed(Cell cell)
        {
            return cell.IsRevealed;
        }

        public override void ConfigureCoordinates(int column, int row, bool isBottomRow = false)
        {
            _isBottomRow = isBottomRow;
            uint hash = unchecked((uint)((column + 1) * 73856093 ^ (row + 1) * 19349663 ^ _variationSeed));
            hash ^= hash >> 13;
            _variant = (int)(hash & 0x7fffffff);
            if (_bottomCoveredVariants != null && _bottomCoveredVariants.Length > 0)
            {
                // Shuffle each group of columns so every soil variant appears without a fixed grid size.
                int count = _bottomCoveredVariants.Length;
                uint groupHash = unchecked((uint)((column / count + 1) * 73856093 ^ (row + 1) * 19349663 ^ _variationSeed));
                int start = (int)(groupHash % (uint)count);
                int direction = (groupHash & 1) == 0 ? 1 : count - 1;
                _bottomVariant = (start + column % count * direction) % count;
            }
            _showDecoration = false;
            if (_decoration && _decorationSprites != null && _decorationSprites.Length > 0)
            {
                _decoration.sprite = _decorationSprites[(int)((hash >> 8) % (uint)_decorationSprites.Length)];
                FitDecorationInsideCell();
            }
            _hasState = false;
            ResetVisual();
        }

        public override void ConfigureDecoration(bool visible, float size)
        {
            _decorationSize = size;
            _showDecoration = visible && _decoration && _decoration.sprite;
            FitDecorationInsideCell();
            if (_decoration) _decoration.enabled = _showDecoration &&
                (!_hasState || (!_wasRevealed && _lastMark == CellMarkState.Empty));
        }

        private void FitDecorationInsideCell()
        {
            if (!_decoration || !_decoration.sprite) return;
            Bounds bounds = _decoration.sprite.bounds;
            float scale = Mathf.Min(_decorationSize, .9f) / Mathf.Max(bounds.size.x, bounds.size.y);
            _decoration.transform.localScale = new Vector3(scale, scale, 1);
            Vector3 position = _decoration.transform.localPosition;
            // Retain the offset where possible, allowing a 4% inset from the cell's edge.
            const float limit = .46f;
            position.x = Mathf.Clamp(position.x, -limit - bounds.min.x * scale, limit - bounds.max.x * scale);
            position.y = Mathf.Clamp(position.y, -limit - bounds.min.y * scale, limit - bounds.max.y * scale);
            _decoration.transform.localPosition = position;
        }

        private Sprite Choose(Sprite[] choices, Sprite fallback) => choices != null && choices.Length > 0 ? choices[_variant % choices.Length] : fallback;
        private Sprite ChooseCovered()
        {
            return _isBottomRow && _bottomCoveredVariants != null && _bottomCoveredVariants.Length > 0
                ? _bottomCoveredVariants[_bottomVariant]
                : Choose(_coveredVariants, _covered);
        }
        private void ApplySurface(Sprite sprite, bool open = false)
        {
            _surface.sprite = sprite;
            _surface.color = Color.white;
            _surface.sortingOrder = 14;
            float size = open ? _openSurfaceSize : _surfaceSize;
            _surface.transform.localScale = new Vector3(size / sprite.bounds.size.x, size / sprite.bounds.size.y, 1);
        }
        public override void Render(Cell cell)
        {
            bool animateReveal = _hasState && !_wasRevealed && cell.IsRevealed;
            bool animateMark = _hasState && _lastMark != cell.MarkState && cell.MarkState != CellMarkState.Empty;
            StopTweens();
            ApplySurface(ChooseCovered());
            _symbol.enabled = false;
            _number.text = string.Empty;
            if (_decoration) _decoration.enabled = _showDecoration;
            if (cell.IsRevealed)
            {
                ApplySurface(Choose(_openVariants, _open), true);
                Color normalization = _floorNormalization != null && _floorNormalization.Length > 0
                    ? _floorNormalization[_variant % _floorNormalization.Length] : Color.white;
                _surface.color = _openTint * normalization;
                _surface.sortingOrder = 10;
                if (_decoration) _decoration.enabled = false;
                if (cell.IsMine) ShowSymbol(_mine);
                else if (cell.ProximityCount > 0)
                {
                    _number.text = cell.ProximityCount.ToString();
                    _number.color = _numberColors[Mathf.Clamp(cell.ProximityCount - 1, 0, _numberColors.Length - 1)];
                }
            }
            else if (cell.MarkState == CellMarkState.Flag) ShowSymbol(_flag);
            else if (cell.MarkState == CellMarkState.Question)
            {
                if (_question) ShowSymbol(_question);
                else { _number.text = "?"; _number.color = Color.white; }
            }
            _surface.enabled = !_useBoardGround || !IsSurfaceExposed(cell);
            if (_depth) _depth.SetRevealed(IsSurfaceExposed(cell));
            if (Application.isPlaying)
            {
                if (animateReveal)
                {
                    // Keep the floor flush with its neighbors while the lighting settles into the recess.
                    if (_surface.enabled)
                    {
                        Color settled = _surface.color;
                        _surface.color = new Color(settled.r * .86f, settled.g * .86f, settled.b * .86f, settled.a);
                        DOTween.To(() => _surface.color, value => _surface.color = value, settled, .18f)
                            .SetTarget(_surface.transform).SetEase(Ease.OutCubic).SetLink(gameObject, LinkBehaviour.KillOnDisable);
                    }
                    if (_number.text.Length > 0) _number.transform.DOScale(Vector3.one, .2f).From(Vector3.one * .7f).SetEase(Ease.OutBack).SetLink(gameObject, LinkBehaviour.KillOnDisable);
                }
                if (animateMark && _symbol.enabled)
                    _symbol.transform.DOScale(_symbolScale, .22f).From(_symbolScale * .55f).SetEase(Ease.OutBack).SetLink(gameObject, LinkBehaviour.KillOnDisable);
            }
            _hasState = true;
            _wasRevealed = cell.IsRevealed;
            _lastMark = cell.MarkState;
        }
        private void ShowSymbol(Sprite sprite)
        {
            _symbol.sprite = sprite;
            _symbol.enabled = sprite != null;
            if (_decoration) _decoration.enabled = false;
        }
        private void Awake() => _symbolScale = _symbol.transform.localScale;
        private void StopTweens()
        {
            if (!Application.isPlaying) return;
            _surface.transform.DOKill();
            _symbol.transform.DOKill();
            _number.transform.DOKill();
            if (_symbolScale != Vector3.zero) _symbol.transform.localScale = _symbolScale;
            _number.transform.localScale = Vector3.one;
        }
        private void OnDisable() => StopTweens();
    }
}
