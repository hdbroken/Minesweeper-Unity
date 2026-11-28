using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class ModeButtonState : MonoBehaviour
{
    [SerializeField] private CellInteractionMode _mode;
    [SerializeField] private Outline _outline;
    [SerializeField] private GameObject _selectionMarker;
    [SerializeField] private Graphic _icon;
    [SerializeField] private TMP_Text _caption;
    [SerializeField] private Color _selectedColor = new Color(1f, .86f, .35f);

    public bool IsSelected { get; private set; }

    public void SetMode(CellInteractionMode mode)
    {
        IsSelected = mode == _mode;
        _outline.enabled = IsSelected;
        _selectionMarker.SetActive(IsSelected);
        _outline.effectColor = _selectedColor;
        if (_icon != null)
        {
            _icon.color = IsSelected ? _selectedColor : Color.white;
        }
        if (_caption != null)
        {
            _caption.color = IsSelected ? _selectedColor : Color.white;
            _caption.fontStyle = IsSelected ? FontStyles.Bold : FontStyles.Normal;
        }
    }
}
