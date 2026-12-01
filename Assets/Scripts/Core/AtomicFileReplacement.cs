using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;

[assembly: InternalsVisibleTo("Minesweeper.EditModeTests")]

namespace Minesweeper.Persistence
{
    /// <summary>Retries transient Windows publication errors while the staged and committed files remain unchanged.</summary>
    internal static class AtomicFileReplacement
    {
        private const int SharingViolation = unchecked((int)0x80070020);
        private const int UnableToRemoveReplaced = unchecked((int)0x80070497);
        private const int MaximumAttempts = 4;
        private const int RetryDelayMilliseconds = 20;

        internal static void Publish(Action replace, Func<bool> isUnchanged)
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    replace();
                    return;
                }
                catch (IOException exception) when (attempt < MaximumAttempts
                    && (exception.HResult is SharingViolation or UnableToRemoveReplaced))
                {
                    // A short delay lets a transient handle close before checking the publication inputs again.
                    Thread.Sleep(RetryDelayMilliseconds);
                    if (!isUnchanged())
                    {
                        throw;
                    }
                }
            }
        }
    }
}
