using DG.Tweening;
using TMPro;
using UnityEngine;

namespace GeneratedThemes
{
    /// <summary>Applies the authored cell style and clears transient presentation before a cell is reused.</summary>
    public sealed class LayeredCellPresentation : CellPresentation
    {
        [SerializeField] private CellStyle _style;
        [SerializeField] private SpriteRenderer _surface;
        [SerializeField] private SpriteRenderer _symbol;
        [SerializeField] private SpriteRenderer _decoration;
        [SerializeField] private TextMeshPro _number;
        [SerializeField] private float _decorationSize = 0.6f;
        [SerializeField] private RevealedCellDepth _depth;
        [SerializeField] private bool _useBoardGround;

        private int _variant;
        private int _bottomVariant;
        private bool _isBottomRow;
        private bool _showDecoration;
        private bool _hasState;
        private bool _wasRevealed;
        private CellMarkState _lastMark;
        private Vector3 _symbolScale;
        private Vector3 _numberScale;
        private Vector3 _decorationPosition;
        private Vector3 _decorationScale;
        private Color _symbolColor;
        private Color _numberColor;
        private bool _initialized;

        private void Awake()
        {
            RememberAuthoredState();
        }

        private void RememberAuthoredState()
        {
            if (_initialized)
            {
                return;
            }

            _symbolScale = _symbol.transform.localScale;
            _numberScale = _number.transform.localScale;
            _symbolColor = _symbol.color;
            _numberColor = _number.color;
            if (_decoration)
            {
                _decorationPosition = _decoration.transform.localPosition;
                _decorationScale = _decoration.transform.localScale;
            }

            _initialized = true;
        }

        public override void ResetVisual()
        {
            RememberAuthoredState();
            StopTweens();
            ApplySharedResources();
            ApplySurface(ChooseCovered());
            ClearForeground();
            if (_decoration)
            {
                _decoration.enabled = false;
                _decoration.sprite = null;
                _decoration.transform.localPosition = _decorationPosition;
                _decoration.transform.localScale = _decorationScale;
            }

            _showDecoration = false;
            _hasState = false;
            _wasRevealed = false;
            _lastMark = CellMarkState.Empty;
            _surface.enabled = true;
            if (_depth)
            {
                _depth.ResetVisual();
            }
        }

        public override void SetRevealedNeighbors(bool left, bool right, bool top, bool bottom)
        {
            if (_depth)
            {
                _depth.SetNeighbors(left, right, top, bottom);
            }
        }

        public override bool IsSurfaceExposed(Cell cell) => cell.IsRevealed;

        public override void ConfigureCoordinates(int column, int row, bool isBottomRow = false)
        {
            _isBottomRow = isBottomRow;
            uint hash = unchecked((uint)((column + 1) * 73856093 ^ (row + 1) * 19349663 ^ _style.VariationSeed));
            hash ^= hash >> 13;
            _variant = (int)(hash & 0x7fffffff);
            int bottomCount = _style.BottomCoveredVariants?.Length ?? 0;
            if (bottomCount > 0)
            {
                // Shuffle each group so every soil variant appears without a fixed grid size.
                uint groupHash = unchecked((uint)((column / bottomCount + 1) * 73856093 ^
                    (row + 1) * 19349663 ^ _style.VariationSeed));
                int start = (int)(groupHash % (uint)bottomCount);
                int direction = (groupHash & 1) == 0 ? 1 : bottomCount - 1;
                _bottomVariant = (start + column % bottomCount * direction) % bottomCount;
            }

            ResetVisual();
            if (_decoration)
            {
                Sprite[] decorations = _style.DecorationSprites;
                _decoration.sprite = decorations != null && decorations.Length > 0
                    ? decorations[(int)((hash >> 8) % (uint)decorations.Length)] : null;
                FitDecorationInsideCell();
            }
        }

        public override void ConfigureDecoration(bool visible, float size)
        {
            _decorationSize = size;
            _showDecoration = visible && _decoration && _decoration.sprite;
            if (_decoration)
            {
                RememberAuthoredState();
                FitDecorationInsideCell();
                _decoration.enabled = _showDecoration &&
                    (!_hasState || (!_wasRevealed && _lastMark == CellMarkState.Empty));
            }
        }

        private void FitDecorationInsideCell()
        {
            if (!_decoration.sprite)
            {
                return;
            }

            Bounds bounds = _decoration.sprite.bounds;
            float scale = Mathf.Min(_decorationSize, 0.9f) / Mathf.Max(bounds.size.x, bounds.size.y);
            _decoration.transform.localScale = new Vector3(scale, scale, 1);
            Vector3 position = _decorationPosition;
            // Retain the authored offset where possible with a 4% inset from the cell edge.
            const float limit = 0.46f;
            position.x = Mathf.Clamp(position.x, -limit - bounds.min.x * scale, limit - bounds.max.x * scale);
            position.y = Mathf.Clamp(position.y, -limit - bounds.min.y * scale, limit - bounds.max.y * scale);
            _decoration.transform.localPosition = position;
        }

        private void ApplySharedResources()
        {
            _surface.sharedMaterial = _style.SurfaceMaterial;
            _symbol.sharedMaterial = _style.SymbolMaterial;
            if (_decoration)
            {
                _decoration.sharedMaterial = _style.DecorationMaterial;
            }

            if (_number.font != _style.NumberFont)
            {
                _number.font = _style.NumberFont;
            }

            if (_number.fontSharedMaterial != _style.NumberMaterial)
            {
                _number.fontSharedMaterial = _style.NumberMaterial;
            }
        }

        private Sprite Choose(Sprite[] choices, Sprite fallback)
        {
            return choices != null && choices.Length > 0 ? choices[_variant % choices.Length] : fallback;
        }

        private Sprite ChooseCovered()
        {
            Sprite[] bottom = _style.BottomCoveredVariants;
            return _isBottomRow && bottom != null && bottom.Length > 0
                ? bottom[_bottomVariant] : Choose(_style.CoveredVariants, _style.Covered);
        }

        private void ApplySurface(Sprite sprite, bool open = false)
        {
            _surface.sprite = sprite;
            _surface.sortingOrder = open ? 10 : 14;
            Color[] colors = _style.FloorNormalization;
            Color normalization = colors != null && colors.Length > 0 ? colors[_variant % colors.Length] : Color.white;
            _surface.color = open ? _style.OpenTint * normalization : Color.white;
            float size = open ? _style.OpenSurfaceSize : _style.SurfaceSize;
            if (sprite)
            {
                _surface.transform.localScale = new Vector3(size / sprite.bounds.size.x, size / sprite.bounds.size.y, 1);
            }
        }

        private void ClearForeground()
        {
            _symbol.enabled = false;
            _symbol.sprite = null;
            _symbol.color = _symbolColor;
            _number.text = string.Empty;
            _number.color = _numberColor;
        }

        public override void Render(Cell cell)
        {
            bool animateReveal = _hasState && !_wasRevealed && cell.IsRevealed;
            bool animateMark = _hasState && _lastMark != cell.MarkState && cell.MarkState != CellMarkState.Empty;
            StopTweens();
            ClearForeground();
            bool revealed = cell.IsRevealed;
            ApplySurface(revealed ? Choose(_style.OpenVariants, _style.Open) : ChooseCovered(), revealed);
            if (_decoration)
            {
                _decoration.enabled = _showDecoration && !revealed && cell.MarkState == CellMarkState.Empty;
            }

            if (revealed)
            {
                if (cell.IsMine)
                {
                    ShowSymbol(_style.Mine);
                }
                else if (cell.ProximityCount > 0)
                {
                    _number.text = cell.ProximityCount.ToString();
                    _number.color = _style.NumberColor(cell.ProximityCount);
                }
            }
            else if (cell.MarkState == CellMarkState.Flag)
            {
                ShowSymbol(_style.Flag);
            }
            else if (cell.MarkState == CellMarkState.Question)
            {
                if (_style.Question)
                {
                    ShowSymbol(_style.Question);
                }
                else
                {
                    _number.text = "?";
                    _number.color = Color.white;
                }
            }

            _surface.enabled = !_useBoardGround || !revealed;
            if (_depth)
            {
                _depth.SetRevealed(revealed);
            }

            if (Application.isPlaying)
            {
                Animate(animateReveal, animateMark);
            }

            _hasState = true;
            _wasRevealed = revealed;
            _lastMark = cell.MarkState;
        }

        private void Animate(bool reveal, bool mark)
        {
            if (reveal)
            {
                // Keep the floor flush while the lighting settles into the recess.
                if (_surface.enabled)
                {
                    Color settled = _surface.color;
                    _surface.color = new Color(settled.r * 0.86f, settled.g * 0.86f, settled.b * 0.86f, settled.a);
                    DOTween.To(() => _surface.color, value => _surface.color = value, settled, 0.18f)
                        .SetTarget(_surface.transform).SetEase(Ease.OutCubic).SetLink(gameObject, LinkBehaviour.KillOnDisable);
                }

                if (_number.text.Length > 0)
                {
                    _number.transform.DOScale(_numberScale, 0.2f).From(_numberScale * 0.7f)
                        .SetEase(Ease.OutBack).SetLink(gameObject, LinkBehaviour.KillOnDisable);
                }
            }

            if (mark && _symbol.enabled)
            {
                _symbol.transform.DOScale(_symbolScale, 0.22f).From(_symbolScale * 0.55f)
                    .SetEase(Ease.OutBack).SetLink(gameObject, LinkBehaviour.KillOnDisable);
            }
        }

        private void ShowSymbol(Sprite sprite)
        {
            _symbol.sprite = sprite;
            _symbol.enabled = sprite != null;
        }

        private void StopTweens()
        {
            if (!Application.isPlaying || !_initialized)
            {
                return;
            }

            _surface.transform.DOKill();
            _symbol.transform.DOKill();
            _number.transform.DOKill();
            _symbol.transform.localScale = _symbolScale;
            _number.transform.localScale = _numberScale;
        }

        private void OnDisable() => StopTweens();
    }
}
