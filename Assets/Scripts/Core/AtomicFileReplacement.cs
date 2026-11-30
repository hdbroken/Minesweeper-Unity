using System;
using System.IO;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Minesweeper.EditModeTests")]

namespace Minesweeper.Persistence
{
    /// <summary>Allows one guarded replacement after a transient Windows publication error.</summary>
    internal static class AtomicFileReplacement
    {
        private const int SharingViolation = unchecked((int)0x80070020);
        private const int UnableToRemoveReplaced = unchecked((int)0x80070497);

        internal static void Publish(Action replace, Func<bool> isUnchanged)
        {
            try
            {
                replace();
            }
            catch (IOException exception) when (exception.HResult is SharingViolation or UnableToRemoveReplaced)
            {
                if (!isUnchanged())
                {
                    throw;
                }

                replace();
            }
        }
    }
}
