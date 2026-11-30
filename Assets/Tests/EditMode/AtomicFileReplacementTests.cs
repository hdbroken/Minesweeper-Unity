using System.IO;
using Minesweeper.Persistence;
using NUnit.Framework;

public sealed class AtomicFileReplacementTests
{
    [TestCase(unchecked((int)0x80070497))]
    [TestCase(unchecked((int)0x80070020))]
    public void PublicationCanContinueOnceAfterAnUnchangedStageAndBase(int error)
    {
        int attempts = 0;
        int observations = 0;

        AtomicFileReplacement.Publish(() =>
        {
            attempts++;
            if (attempts == 1)
            {
                throw new IOException("Synthetic Windows replacement collision.", error);
            }
        }, () =>
        {
            observations++;
            return true;
        });

        Assert.That(attempts, Is.EqualTo(2));
        Assert.That(observations, Is.EqualTo(1));
    }

    [TestCase(unchecked((int)0x80070497), false, 1, 1)]
    [TestCase(unchecked((int)0x80070020), true, 2, 1)]
    [TestCase(unchecked((int)0x80070005), true, 1, 0)]
    public void PublicationStopsAtChangedStateOrTheAttemptLimit(
        int error, bool unchanged, int expectedAttempts, int expectedObservations)
    {
        int attempts = 0;
        int observations = 0;
        IOException failure = Assert.Throws<IOException>(() => AtomicFileReplacement.Publish(() =>
        {
            attempts++;
            throw new IOException("Synthetic Windows replacement failure.", error);
        }, () =>
        {
            observations++;
            return unchanged;
        }));

        Assert.That(failure.HResult, Is.EqualTo(error));
        Assert.That(attempts, Is.EqualTo(expectedAttempts));
        Assert.That(observations, Is.EqualTo(expectedObservations));
    }
}
