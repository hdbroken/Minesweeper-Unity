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
        private DecorationState _decorationStates;
        private DecorationState _displayState;
        private bool _isBottomRow;
        private bool _showDecoration;
        private bool _hasState;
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
            _variant = 0;
            _bottomVariant = 0;
            _isBottomRow = false;
            _decorationStates = 0;
            _displayState = DecorationState.Covered;
            ApplySurface(_style.Covered);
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

        public override void ConfigureCoordinates(int column, int row, bool isBottomRow = false, uint matchSeed = 0)
        {
            ResetVisual();
            _isBottomRow = isBottomRow;
            uint styleSalt = unchecked((uint)_style.VariationSeed);
            _variant = (int)(DecorationDistribution.Sample(matchSeed, column, row, styleSalt) & 0x7fffffff);
            int bottomCount = _style.BottomCoveredVariants?.Length ?? 0;
            if (bottomCount > 0)
            {
                // Rotate each group so every soil variant appears without a fixed grid size.
                uint groupHash = DecorationDistribution.Sample(matchSeed, column / bottomCount, row,
                    styleSalt ^ 0x534F494Cu);
                int start = (int)(groupHash % (uint)bottomCount);
                int direction = (groupHash & 1) == 0 ? 1 : bottomCount - 1;
                _bottomVariant = (start + column % bottomCount * direction) % bottomCount;
            }

            ApplySurface(ChooseCovered());
            if (_decoration)
            {
                uint sample = DecorationDistribution.Sample(matchSeed, column, row, styleSalt ^ 0xA7742EDBu);
                _decoration.sprite = _style.ChooseDecoration(sample, out _decorationStates);
                FitDecorationInsideCell();
            }
        }

        public override float GetDecorationPercentage(float fallback) => _style.GetDecorationPercentage(fallback);

        public override void ConfigureDecoration(bool visible, float size)
        {
            if (_decoration)
            {
                _decorationSize = size;
                _showDecoration = visible && _decoration.sprite;
                RememberAuthoredState();
                FitDecorationInsideCell();
                RefreshDecorationVisibility();
            }
        }

        private void RefreshDecorationVisibility()
        {
            if (_decoration)
            {
                _decoration.enabled = _showDecoration && (_decorationStates & _displayState) != 0;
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
            bool animateMark = _hasState && _lastMark != cell.MarkState && cell.MarkState != CellMarkState.Empty;
            StopTweens();
            ClearForeground();
            bool revealed = cell.IsRevealed;
            ApplySurface(revealed ? Choose(_style.OpenVariants, _style.Open) : ChooseCovered(), revealed);
            if (revealed)
            {
                _displayState = !cell.IsMine && cell.ProximityCount == 0 ? DecorationState.RevealedEmpty : 0;
            }
            else
            {
                _displayState = cell.MarkState == CellMarkState.Empty ? DecorationState.Covered : DecorationState.Marked;
            }

            RefreshDecorationVisibility();

            if (revealed)
            {
                if (cell.IsMine)
                {
                    ShowSymbol(_style.Mine);
                    if (cell.IsDetonated)
                    {
                        _surface.color *= _style.DetonationTint;
                    }
                }
                else if (cell.MarkState == CellMarkState.Flag)
                {
                    _number.text = "X";
                    _number.color = _style.NumberColor(3);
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

            _surface.enabled = !_useBoardGround || !revealed || cell.IsDetonated;
            if (_depth)
            {
                _depth.SetRevealed(revealed);
            }

            if (Application.isPlaying && animateMark && _symbol.enabled)
            {
                _symbol.transform.DOScale(_symbolScale, 0.22f).From(_symbolScale * 0.55f)
                    .SetEase(Ease.OutBack).SetLink(gameObject, LinkBehaviour.KillOnDisable);
            }

            _hasState = true;
            _lastMark = cell.MarkState;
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

            _symbol.transform.DOKill();
            _symbol.transform.localScale = _symbolScale;
            _number.transform.localScale = _numberScale;
        }

        private void OnDisable() => StopTweens();
    }
}
