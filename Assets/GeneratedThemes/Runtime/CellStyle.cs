using TMPro;
using UnityEngine;

namespace GeneratedThemes
{
    [System.Flags]
    internal enum DecorationState
    {
        Covered = 1,
        Marked = 2,
        RevealedEmpty = 4
    }

    /// <summary>Authored visual resources shared by the saved grid and pooled cells of one composition.</summary>
    [CreateAssetMenu(menuName = "Minesweeper/Cell Style")]
    public sealed class CellStyle : ScriptableObject
    {
        [SerializeField] private Sprite _covered;
        [SerializeField] private Sprite _open;
        [SerializeField] private Sprite _flag;
        [SerializeField] private Sprite _mine;
        [SerializeField] private Sprite _question;
        [SerializeField] private Sprite[] _coveredVariants;
        [SerializeField] private Sprite[] _bottomCoveredVariants;
        [SerializeField] private Sprite[] _openVariants;
        [System.Serializable]
        private sealed class Decoration
        {
            [SerializeField] internal Sprite Sprite;
            [SerializeField, Min(0)] internal int Weight = 1;
            [SerializeField] internal DecorationState States = DecorationState.Covered;
        }

        [SerializeField, Tooltip("Legacy sprites used with equal weights when weighted decorations are empty.")]
        private Sprite[] _decorationSprites;
        [SerializeField] private Decoration[] _decorations;
        [SerializeField, Range(-1, 100), Tooltip("Percentage of the board assigned a decoration. -1 uses the board default.")]
        private float _decorationPercentage = -1;
        [SerializeField] private float _surfaceSize = 1f;
        [SerializeField] private float _openSurfaceSize = 1.05f;
        [SerializeField] private Color[] _floorNormalization;
        [SerializeField] private Color _openTint = Color.white;
        [SerializeField] private Color _detonationTint = new Color(1f, .55f, .45f);
        [SerializeField] private int _variationSeed = 37;
        [SerializeField] private Color[] _numberColors =
        {
            Color.blue, Color.green, Color.red, Color.magenta, Color.red, Color.cyan, Color.black, Color.gray
        };
        [SerializeField] private Material _surfaceMaterial;
        [SerializeField] private Material _symbolMaterial;
        [SerializeField] private Material _decorationMaterial;
        [SerializeField] private TMP_FontAsset _numberFont;
        [SerializeField] private Material _numberMaterial;

        internal Sprite Covered => _covered;
        internal Sprite Open => _open;
        internal Sprite Flag => _flag;
        internal Sprite Mine => _mine;
        internal Sprite Question => _question;
        internal Sprite[] CoveredVariants => _coveredVariants;
        internal Sprite[] BottomCoveredVariants => _bottomCoveredVariants;
        internal Sprite[] OpenVariants => _openVariants;
        internal float GetDecorationPercentage(float fallback) =>
            _decorationPercentage < 0 ? fallback : Mathf.Clamp(_decorationPercentage, 0, 100);

        internal Sprite ChooseDecoration(uint sample, out DecorationState states)
        {
            states = DecorationState.Covered;
            if (_decorations == null || _decorations.Length == 0)
            {
                return _decorationSprites != null && _decorationSprites.Length > 0
                    ? _decorationSprites[sample % (uint)_decorationSprites.Length] : null;
            }

            long total = 0;
            foreach (Decoration entry in _decorations)
            {
                if (entry != null && entry.Sprite && entry.Weight > 0)
                {
                    total += entry.Weight;
                }
            }

            if (total == 0)
            {
                return null;
            }

            double ticket = sample / 4294967296.0 * total;
            foreach (Decoration entry in _decorations)
            {
                if (entry != null && entry.Sprite && entry.Weight > 0)
                {
                    ticket -= entry.Weight;
                    if (ticket < 0)
                    {
                        states = entry.States;
                        return entry.Sprite;
                    }
                }
            }

            return null;
        }

        internal float SurfaceSize => _surfaceSize;
        internal float OpenSurfaceSize => _openSurfaceSize;
        internal Color[] FloorNormalization => _floorNormalization;
        internal Color OpenTint => _openTint;
        internal Color DetonationTint => _detonationTint;
        internal int VariationSeed => _variationSeed;
        internal Material SurfaceMaterial => _surfaceMaterial;
        internal Material SymbolMaterial => _symbolMaterial;
        internal Material DecorationMaterial => _decorationMaterial;
        internal TMP_FontAsset NumberFont => _numberFont;
        internal Material NumberMaterial => _numberMaterial;

        internal Color NumberColor(int count)
        {
            int index = count - 1;
            return _numberColors != null && index >= 0 && index < _numberColors.Length
                ? _numberColors[index] : Color.white;
        }
    }
}
