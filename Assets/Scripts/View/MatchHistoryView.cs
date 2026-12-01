using System;
using System.Collections.Generic;
using System.Globalization;
using Minesweeper.Persistence;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Shows paged history and personal records using slots authored in the Statistics screen.</summary>
public sealed class MatchHistoryView : MonoBehaviour
{
    private enum Page
    {
        Summary,
        History,
        Records
    }

    [SerializeField] private GameObject[] _summaryObjects;
    [SerializeField] private GameObject _detail;
    [SerializeField] private GameObject _filters;
    [SerializeField] private GameObject _configuration;
    [SerializeField] private Button _summaryTab;
    [SerializeField] private Button _historyTab;
    [SerializeField] private Button _recordsTab;
    [SerializeField] private Button _difficulty;
    [SerializeField] private TMP_Text _difficultyLabel;
    [SerializeField] private Button _outcome;
    [SerializeField] private TMP_Text _outcomeLabel;
    [SerializeField] private Button _previousConfiguration;
    [SerializeField] private Button _nextConfiguration;
    [SerializeField] private TMP_Text _configurationLabel;
    [SerializeField] private TMP_Text[] _rows;
    [SerializeField] private TMP_Text _empty;
    [SerializeField] private TMP_Text _pageLabel;
    [SerializeField] private Button _previousPage;
    [SerializeField] private Button _nextPage;

    private GuestSnapshot _snapshot;
    private Page _page;
    private MatchDifficulty? _selectedDifficulty;
    private MatchOutcome? _selectedOutcome;
    private int _configurationIndex;
    private int _pageIndex;
    private IReadOnlyList<(int Rows, int Columns, int MineCount)> _configurations = Array.Empty<(int, int, int)>();
    private IReadOnlyList<MatchHistoryResult> _results = Array.Empty<MatchHistoryResult>();

    private void Awake()
    {
        _summaryTab.onClick.AddListener(() => SelectPage(Page.Summary));
        _historyTab.onClick.AddListener(() => SelectPage(Page.History));
        _recordsTab.onClick.AddListener(() => SelectPage(Page.Records));
        _difficulty.onClick.AddListener(NextDifficulty);
        _outcome.onClick.AddListener(NextOutcome);
        _previousConfiguration.onClick.AddListener(() => ChangeConfiguration(-1));
        _nextConfiguration.onClick.AddListener(() => ChangeConfiguration(1));
        _previousPage.onClick.AddListener(() => ChangePage(-1));
        _nextPage.onClick.AddListener(() => ChangePage(1));
    }

    internal void Display(GuestSnapshot snapshot, bool reset)
    {
        if (reset)
        {
            _selectedDifficulty = null;
            _selectedOutcome = null;
            _configurationIndex = 0;
            SelectPage(Page.Summary);
        }

        if (!ReferenceEquals(_snapshot, snapshot))
        {
            _snapshot = snapshot;
            _configurationIndex = 0;
            ReloadRows();
        }
    }

    private void SelectPage(Page page)
    {
        _page = page;
        bool summary = page == Page.Summary;
        foreach (GameObject item in _summaryObjects)
        {
            item.SetActive(summary);
        }

        _detail.SetActive(!summary);
        _filters.SetActive(page == Page.History);
        _configuration.SetActive(page == Page.Records);
        _summaryTab.interactable = !summary;
        _historyTab.interactable = page != Page.History;
        _recordsTab.interactable = page != Page.Records;
        ReloadRows();
    }

    private void NextDifficulty()
    {
        _selectedDifficulty = _selectedDifficulty switch
        {
            null => MatchDifficulty.Easy,
            MatchDifficulty.Custom => null,
            _ => _selectedDifficulty.Value + 1
        };
        ReloadRows();
    }

    private void NextOutcome()
    {
        _selectedOutcome = _selectedOutcome switch
        {
            null => MatchOutcome.Win,
            MatchOutcome.Abandoned => null,
            _ => _selectedOutcome.Value + 1
        };
        ReloadRows();
    }

    private void ChangeConfiguration(int offset)
    {
        _configurationIndex = Mathf.Clamp(_configurationIndex + offset, 0, _configurations.Count - 1);
        ReloadRows();
    }

    private void ReloadRows()
    {
        if (_page == Page.Summary)
        {
            _configurations = Array.Empty<(int, int, int)>();
            _results = Array.Empty<MatchHistoryResult>();
            return;
        }

        _pageIndex = 0;
        if (_page == Page.History)
        {
            _difficultyLabel.text = _selectedDifficulty?.ToString() ?? "Any difficulty";
            _outcomeLabel.text = _selectedOutcome.HasValue ? OutcomeLabel(_selectedOutcome.Value) : "Any result";
            _results = _snapshot == null ? Array.Empty<MatchHistoryResult>()
                : MatchHistoryQueries.GetHistory(_snapshot, _selectedDifficulty, _selectedOutcome);
        }
        else
        {
            _configurations = _snapshot == null ? Array.Empty<(int, int, int)>()
                : MatchHistoryQueries.GetConfigurations(_snapshot);
            _previousConfiguration.interactable = _configurationIndex > 0 && _configurations.Count > 0;
            _nextConfiguration.interactable = _configurationIndex + 1 < _configurations.Count;
            if (_configurations.Count > 0)
            {
                var configuration = _configurations[_configurationIndex];
                _configurationLabel.text = $"{FormatConfiguration(configuration)}\n{_configurationIndex + 1} of {_configurations.Count}";
                _results = MatchHistoryQueries.GetPersonalRecords(_snapshot, configuration);
            }
            else
            {
                _configurationLabel.text = "No configurations";
                _results = Array.Empty<MatchHistoryResult>();
            }
        }

        DrawRows();
    }

    private void ChangePage(int offset)
    {
        _pageIndex = Mathf.Clamp(_pageIndex + offset, 0, PageCount - 1);
        DrawRows();
    }

    private int PageCount => (int)Math.Max(1, (_results.Count + (long)_rows.Length - 1) / _rows.Length);

    private void DrawRows()
    {
        int start = _pageIndex * _rows.Length;
        for (int slot = 0; slot < _rows.Length; slot++)
        {
            int index = start + slot;
            TMP_Text row = _rows[slot];
            bool visible = index < _results.Count;
            row.transform.parent.gameObject.SetActive(visible);
            row.text = visible ? FormatRow(_results[index], index + 1) : string.Empty;
        }

        bool hasResults = _results.Count > 0;
        _empty.gameObject.SetActive(!hasResults);
        _empty.text = _page == Page.History
            ? (_selectedDifficulty.HasValue || _selectedOutcome.HasValue ? "No results match these filters." : "No match history yet.")
            : (_configurations.Count == 0 ? "No personal records yet." : "No victories for this configuration.");
        _pageLabel.gameObject.SetActive(hasResults);
        _previousPage.gameObject.SetActive(hasResults);
        _nextPage.gameObject.SetActive(hasResults);
        _pageLabel.text = $"{_pageIndex + 1} / {PageCount}";
        _previousPage.interactable = _pageIndex > 0;
        _nextPage.interactable = _pageIndex + 1 < PageCount;
    }

    private string FormatRow(MatchHistoryResult result, int rank)
    {
        MatchHistoryEntry entry = result.Entry;
        MatchConfiguration setup = entry.Configuration;
        string config = FormatConfiguration((setup.Rows, setup.Columns, setup.MineCount));
        string time = FormatElapsed(entry.Elapsed);
        string date = entry.CompletedUtc.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture);
        string status = result.IsConfirmed ? string.Empty : "  |  Temporary";
        return _page == Page.History
            ? $"{OutcomeLabel(entry.Outcome)}  |  {setup.Difficulty}  |  {time}{status}\n{config}  |  {date}"
            : $"#{rank}  |  {time}  |  {config}\n{date}{status}";
    }

    private static string OutcomeLabel(MatchOutcome outcome)
    {
        return outcome switch
        {
            MatchOutcome.Win => "Victory",
            MatchOutcome.Loss => "Defeat",
            _ => "Abandoned"
        };
    }

    private static string FormatConfiguration((int Rows, int Columns, int MineCount) setup) =>
        FormattableString.Invariant($"{setup.Rows} x {setup.Columns}  |  {setup.MineCount} mines");

    private static string FormatElapsed(TimeSpan elapsed)
    {
        long hours = elapsed.Ticks / TimeSpan.TicksPerHour;
        return hours == 0
            ? FormattableString.Invariant($"{elapsed.Minutes:00}:{elapsed.Seconds:00}.{elapsed.Milliseconds:000}")
            : FormattableString.Invariant($"{hours}:{elapsed.Minutes:00}:{elapsed.Seconds:00}.{elapsed.Milliseconds:000}");
    }
}
