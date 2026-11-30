using UnityEngine;

namespace GeneratedThemes
{
    /// <summary>Renders only the walls next to covered neighbors; shared open floors stay continuous.</summary>
    public sealed class RevealedCellDepth : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer _overlay;
        private static readonly int EdgesId = Shader.PropertyToID("_Edges");
        private MaterialPropertyBlock _properties;
        private Vector4 _edges = Vector4.one;
        public Vector4 ShadowEdges => _edges;

        /// <summary>Clears both visibility and the previous cell's neighbor mask.</summary>
        public void ResetVisual()
        {
            _edges = Vector4.one;
            SetRevealed(false);
        }

        public void SetNeighbors(bool leftOpen, bool rightOpen, bool topOpen, bool bottomOpen)
        {
            _edges = new Vector4(leftOpen ? 0 : 1, rightOpen ? 0 : 1, topOpen ? 0 : 1, bottomOpen ? 0 : 1);
            Apply();
        }
        public void SetRevealed(bool revealed)
        {
            _overlay.enabled = revealed;
            Apply();
        }
        private void Apply()
        {
            if (_properties == null) _properties = new MaterialPropertyBlock();
            _overlay.GetPropertyBlock(_properties);
            _properties.SetVector(EdgesId, _edges);
            _overlay.SetPropertyBlock(_properties);
        }
    }
}
