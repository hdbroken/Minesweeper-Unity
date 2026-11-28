using UnityEngine;

namespace GeneratedThemes
{
    public sealed class GroundBoardSurface : BoardSurface
    {
        [SerializeField] private SpriteRenderer _ground;
        private MaterialPropertyBlock _properties;
        private static readonly int GridCountId = Shader.PropertyToID("_GridCount");

        public override void FitGrid(int columns, int rows, float step)
        {
            _ground.transform.localScale = new Vector3(columns * step, rows * step, 1f);
            if (_properties == null)
            {
                _properties = new MaterialPropertyBlock();
            }
            _ground.GetPropertyBlock(_properties);
            _properties.SetVector(GridCountId, new Vector4(columns, rows, 0f, 0f));
            _ground.SetPropertyBlock(_properties);
        }
    }
}
