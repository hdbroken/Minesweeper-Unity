using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Defines the ordered themes that can be selected and opened from the menu.</summary>
[CreateAssetMenu(menuName = "Minesweeper/Theme Catalog")]
public sealed class ThemeCatalog : ScriptableObject
{
    [Serializable]
    public sealed class Entry
    {
        [SerializeField, Min(0)] private int _id;
        [SerializeField] private string _label;
        [SerializeField] private bool _enabled = true;
        [SerializeField] private Sprite _previewArt;
#if UNITY_EDITOR
        [SerializeField] private UnityEditor.SceneAsset _scene;
#endif
        [SerializeField, HideInInspector] private string _scenePath;

        public int Id => _id;
        public string Label => _label;
        public Sprite PreviewArt => _previewArt;
        internal int BuildIndex => string.IsNullOrEmpty(_scenePath)
            ? -1 : SceneUtility.GetBuildIndexByScenePath(_scenePath);

        internal bool CanOpen => _enabled && _id >= 0 && !string.IsNullOrWhiteSpace(_label) && BuildIndex >= 0;

#if UNITY_EDITOR
        internal void UpdateScenePath()
        {
            _scenePath = _scene ? UnityEditor.AssetDatabase.GetAssetPath(_scene) : string.Empty;
        }
#endif
    }

    private readonly System.Random _themeRandom = new System.Random();

    [SerializeField] private Entry[] _entries = Array.Empty<Entry>();

    /// <summary>Returns eligible entries in Inspector order, excluding every occurrence of a duplicate ID.</summary>
    public List<Entry> GetAvailable()
    {
        var seen = new HashSet<int>();
        var duplicates = new HashSet<int>();
        foreach (Entry entry in _entries)
        {
            if (entry != null && !seen.Add(entry.Id))
            {
                duplicates.Add(entry.Id);
            }
        }

        var available = new List<Entry>();
        foreach (Entry entry in _entries)
        {
            if (entry != null && entry.CanOpen && !duplicates.Contains(entry.Id))
            {
                available.Add(entry);
            }
        }

        return available;
    }

    internal Entry PickRandomAvailable()
    {
        List<Entry> available = GetAvailable();
        return available.Count == 0 ? null : available[_themeRandom.Next(available.Count)];
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        foreach (Entry entry in _entries)
        {
            entry?.UpdateScenePath();
        }
    }
#endif
}
