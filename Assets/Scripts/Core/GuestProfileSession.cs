using System;
using UnityEngine;

namespace Minesweeper.Persistence
{
    public enum GuestProfileStatus
    {
        Created,
        Loaded,
        RecoveredBackup,
        InterruptedWrite,
        Temporary,
        WriteFailed
    }

    /// <summary>Owns the current guest and disables commits when disk state needs to be preserved.</summary>
    public sealed class GuestProfileSession
    {
        private readonly GuestSnapshotStore _store;
        private readonly object _sync = new object();
        private string _committedContent;

        public static GuestProfileSession Current { get; private set; }

        public GuestSnapshot Snapshot { get; private set; }
        public GuestProfileStatus Status { get; private set; }
        public GuestFileStatus PrimaryStatus { get; private set; }
        public GuestFileStatus? BackupStatus { get; private set; }
        public bool HasInterruptedWrite { get; private set; }
        public bool CanSave => Status == GuestProfileStatus.Created || Status == GuestProfileStatus.Loaded;

        private GuestProfileSession(GuestSnapshotStore store)
        {
            _store = store;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            Current = Open(Application.persistentDataPath);
            if (!Current.CanSave)
            {
                Debug.LogWarning($"Guest profile: {Current.Status}. Primary: {Current.PrimaryStatus}. "
                    + $"Backup: {Current.BackupStatus}. Pending write: {Current.HasInterruptedWrite}. Saving is disabled.");
            }
        }

        /// <summary>Loads the committed guest or creates a new one only when storage is empty.</summary>
        public static GuestProfileSession Open(string directory)
        {
            GuestSnapshotStore store = new GuestSnapshotStore(directory);
            var primary = store.ReadPrimary();
            GuestProfileSession session = new GuestProfileSession(store)
            {
                PrimaryStatus = primary.Status,
                HasInterruptedWrite = store.HasStagingFile()
            };

            if (primary.Status == GuestFileStatus.Valid)
            {
                session.Snapshot = primary.Snapshot;
                session._committedContent = primary.Content;
                session.Status = session.HasInterruptedWrite ? GuestProfileStatus.InterruptedWrite : GuestProfileStatus.Loaded;
                return session;
            }

            var backup = store.ReadBackup();
            session.BackupStatus = backup.Status;
            if (backup.Status == GuestFileStatus.Valid)
            {
                session.Snapshot = backup.Snapshot;
                session.Status = GuestProfileStatus.RecoveredBackup;
                return session;
            }

            session.Snapshot = GuestSnapshotRules.CreateGuest();
            session.Status = GuestProfileStatus.Temporary;
            if (primary.Status == GuestFileStatus.Missing && backup.Status == GuestFileStatus.Missing
                && !session.HasInterruptedWrite)
            {
                session.Status = GuestProfileStatus.Created;
                session.TrySave(session.Snapshot);
            }

            return session;
        }

        /// <summary>Commits the full snapshot for this guest and keeps the last committed snapshot on failure.</summary>
        public bool TrySave(GuestSnapshot snapshot)
        {
            lock (_sync)
            {
                if (!CanSave || snapshot == null || snapshot.GuestId != Snapshot.GuestId
                    || snapshot.CreatedUtc != Snapshot.CreatedUtc)
                {
                    return false;
                }

                if (!_store.TryCommit(snapshot, _committedContent, out string content))
                {
                    Status = GuestProfileStatus.WriteFailed;
                    return false;
                }

                _committedContent = content;
                Snapshot = snapshot;
                return true;
            }
        }
    }
}
