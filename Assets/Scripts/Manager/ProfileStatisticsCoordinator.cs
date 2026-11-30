using Minesweeper.Persistence;

internal readonly struct ProfileStatisticsPresentation
{
    public GuestSnapshot Current { get; }
    public GuestSnapshot Confirmed { get; }
    public string Status { get; }
    public string ConfirmedSource { get; }
    public string RecoveryAction { get; }
    public bool HasTemporaryProgress { get; }

    public ProfileStatisticsPresentation(GuestSnapshot current, GuestSnapshot confirmed,
        string status, string confirmedSource, string recoveryAction, bool hasTemporaryProgress)
    {
        Current = current;
        Confirmed = confirmed;
        Status = status;
        ConfirmedSource = confirmedSource;
        RecoveryAction = recoveryAction;
        HasTemporaryProgress = hasTemporaryProgress;
    }
}

/// <summary>Supplies read-only profile totals and coordinates an explicit attempt to restore saving.</summary>
internal sealed class ProfileStatisticsCoordinator
{
    private readonly GuestProfileSession _profile;
    private bool _reloadedAfterConflict;

    public ProfileStatisticsCoordinator(GuestProfileSession profile)
    {
        _profile = profile;
    }

    public ProfileStatisticsPresentation GetPresentation()
    {
        if (_profile == null)
        {
            return new ProfileStatisticsPresentation(null, null, "Profile unavailable.", null, null, false);
        }

        (string status, string action) = _profile.Status switch
        {
            GuestProfileStatus.Created or GuestProfileStatus.Loaded => (_reloadedAfterConflict
                ? "Saved profile reloaded. Temporary progress was discarded." : "Profile saved.", null),
            GuestProfileStatus.RecoveredBackup => ("Recovered backup. Saving is blocked.", null),
            GuestProfileStatus.InterruptedWrite => ("Interrupted profile write. Saving is blocked.", "Recover saving"),
            GuestProfileStatus.PreservedHistory => ("Profile files need recovery. Saving is blocked.", "Recover saving"),
            GuestProfileStatus.WriteConflict => (_profile.HasTemporaryProgress
                ? "Profile changed elsewhere. Reloading discards temporary progress."
                : "Profile changed elsewhere. Saving is blocked.", "Reload saved profile"),
            GuestProfileStatus.StorageUnavailable => ("Profile storage unavailable. Saving is blocked.", "Retry saving"),
            GuestProfileStatus.WriteFailed => ("Profile could not be saved.", "Retry saving"),
            _ when _profile.HasInterruptedWrite && _profile.PrimaryStatus == GuestFileStatus.Missing
                && _profile.BackupStatus == GuestFileStatus.Missing
                => ("Interrupted first save. Profile is temporary.", "Recover saving"),
            _ => ("Profile could not be read. Profile is temporary.", null)
        };

        if (_profile.PendingMatch != null)
        {
            bool hasSavedBoard = _profile.Snapshot.PendingMatch?.MatchId == _profile.PendingMatch.MatchId;
            if (ReferenceEquals(_profile.Snapshot.PendingMatch, _profile.PendingMatch))
            {
                status += " Match checkpoint saved.";
            }
            else
            {
                status += hasSavedBoard
                    ? " New match progress is only in memory. The last saved checkpoint remains available."
                    : " The pending match is only in memory.";
            }
        }
        else if (_profile.Snapshot.PendingMatch != null && _profile.HasTemporaryProgress)
        {
            status += " The last saved checkpoint remains on disk.";
        }

        GuestSnapshot confirmed = _profile.HasConfirmedSnapshot ? _profile.Snapshot : null;
        string source = _profile.PrimaryStatus != GuestFileStatus.Valid && _profile.BackupStatus == GuestFileStatus.Valid
            ? "backup" : "saved";
        return new ProfileStatisticsPresentation(_profile.MatchStatisticsSnapshot, confirmed, status, source, action,
            _profile.HasTemporaryProgress);
    }

    public void RequestRecovery()
    {
        GuestSnapshot temporary = _profile.HasTemporaryProgress ? _profile.MatchStatisticsSnapshot : null;
        _reloadedAfterConflict = false;
        if (!_profile.TryRecover() || temporary == null)
        {
            return;
        }

        if (_profile.HasTemporaryProgress)
        {
            _profile.TrySave(_profile.MatchStatisticsSnapshot);
        }
        else
        {
            _reloadedAfterConflict = !ReferenceEquals(_profile.Snapshot, temporary);
        }
    }
}
