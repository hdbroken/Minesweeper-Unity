using System;
using System.Globalization;
using Minesweeper.Persistence;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Displays the current read-only match statistics whenever the screen opens.</summary>
public sealed class StatisticsView : MonoBehaviour
{
    private const string Unavailable = "—";

    [Serializable]
    private sealed class StatisticsColumn
    {
        [SerializeField] private TMP_Text _starts;
        [SerializeField] private TMP_Text _wins;
        [SerializeField] private TMP_Text _losses;
        [SerializeField] private TMP_Text _abandonments;
        [SerializeField] private TMP_Text _winRate;
        [SerializeField] private TMP_Text _activePlayTime;
        [SerializeField] private TMP_Text _currentWinStreak;
        [SerializeField] private TMP_Text _longestWinStreak;
        [SerializeField] private TMP_Text _bestTime;

        public void Display(MatchStatistics totals)
        {
            CultureInfo culture = CultureInfo.InvariantCulture;
            _starts.text = totals.Starts.ToString(culture);
            _wins.text = totals.Wins.ToString(culture);
            _losses.text = totals.Losses.ToString(culture);
            _abandonments.text = totals.Abandonments.ToString(culture);
            _winRate.text = totals.WinRate?.ToString("P1", culture) ?? Unavailable;
            _activePlayTime.text = FormatDuration(totals.ActivePlayTime);
            _currentWinStreak.text = totals.CurrentWinStreak.ToString(culture);
            _longestWinStreak.text = totals.LongestWinStreak.ToString(culture);
            if (_bestTime != null)
            {
                _bestTime.text = totals.BestTime is TimeSpan bestTime
                    ? FormatDuration(bestTime, showTenths: true)
                    : Unavailable;
            }
        }
    }

    [SerializeField] private StatisticsColumn _overall;
    [SerializeField] private StatisticsColumn _easy;
    [SerializeField] private StatisticsColumn _medium;
    [SerializeField] private StatisticsColumn _hard;
    [SerializeField] private StatisticsColumn _custom;
    [SerializeField] private TMP_Text _profileStatus;
    [SerializeField] private Button _totalsButton;
    [SerializeField] private TMP_Text _totalsButtonLabel;
    [SerializeField] private Button _recoveryButton;
    [SerializeField] private TMP_Text _recoveryButtonLabel;

    [SerializeField] private MatchHistoryView _matchHistory;

    private ProfileStatisticsPresentation _presentation;
    private bool _showConfirmed;

    public event Action RecoveryRequested;

    private void Awake()
    {
        _totalsButton.onClick.AddListener(ToggleTotals);
        _recoveryButton.onClick.AddListener(() => RecoveryRequested?.Invoke());
    }

    internal void Display(ProfileStatisticsPresentation presentation, bool resetTotals = false)
    {
        _presentation = presentation;
        if (resetTotals)
        {
            _showConfirmed = false;
        }

        Refresh(resetTotals);
    }

    private void ToggleTotals()
    {
        _showConfirmed = !_showConfirmed;
        Refresh();
    }

    private void Refresh(bool resetHistory = false)
    {
        bool canCompare = _presentation.Confirmed != null && _presentation.HasTemporaryProgress;
        _showConfirmed &= canCompare;
        _totalsButton.gameObject.SetActive(canCompare);
        if (canCompare)
        {
            _totalsButtonLabel.text = _showConfirmed
                ? "View current totals" : $"View {_presentation.ConfirmedSource} totals";
        }

        bool canRecover = _presentation.RecoveryAction != null;
        _recoveryButton.gameObject.SetActive(canRecover);
        _recoveryButtonLabel.text = _presentation.RecoveryAction ?? string.Empty;
        string detail = _showConfirmed
            ? $"Showing {_presentation.ConfirmedSource} totals."
            : _presentation.HasTemporaryProgress ? "Current totals include memory-only progress." : string.Empty;
        _profileStatus.text = detail.Length == 0 ? _presentation.Status : $"{_presentation.Status}\n{detail}";

        GuestSnapshot snapshot = _showConfirmed ? _presentation.Confirmed : _presentation.Current;
        _matchHistory.Display(snapshot, resetHistory);
        _overall.Display(snapshot?.Overall ?? default);
        _easy.Display(snapshot?.GetStatistics(MatchDifficulty.Easy) ?? default);
        _medium.Display(snapshot?.GetStatistics(MatchDifficulty.Medium) ?? default);
        _hard.Display(snapshot?.GetStatistics(MatchDifficulty.Hard) ?? default);
        _custom.Display(snapshot?.GetStatistics(MatchDifficulty.Custom) ?? default);
    }

    private static string FormatDuration(TimeSpan duration, bool showTenths = false)
    {
        long hours = duration.Ticks / TimeSpan.TicksPerHour;
        string clock = hours > 0
            ? FormattableString.Invariant($"{hours}:{duration.Minutes:00}:{duration.Seconds:00}")
            : FormattableString.Invariant($"{duration.Minutes}:{duration.Seconds:00}");
        return showTenths
            ? FormattableString.Invariant($"{clock}.{duration.Milliseconds / 100}")
            : clock;
    }
}
