using System;
using System.Globalization;
using Minesweeper.Persistence;
using TMPro;
using UnityEngine;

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

    private void OnEnable()
    {
        GuestSnapshot snapshot = GuestProfileSession.Current.MatchStatisticsSnapshot;
        _overall.Display(snapshot.Overall);
        _easy.Display(snapshot.GetStatistics(MatchDifficulty.Easy));
        _medium.Display(snapshot.GetStatistics(MatchDifficulty.Medium));
        _hard.Display(snapshot.GetStatistics(MatchDifficulty.Hard));
        _custom.Display(snapshot.GetStatistics(MatchDifficulty.Custom));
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
