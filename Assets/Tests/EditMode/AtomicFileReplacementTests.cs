using System.IO;
using Minesweeper.Persistence;
using NUnit.Framework;

public sealed class AtomicFileReplacementTests
{
    [TestCase(unchecked((int)0x80070497))]
    [TestCase(unchecked((int)0x80070020))]
    public void PublicationCanContinueAfterRepeatedCollisionsWithAnUnchangedStageAndBase(int error)
    {
        int attempts = 0;
        int observations = 0;

        AtomicFileReplacement.Publish(() =>
        {
            attempts++;
            if (attempts < 6)
            {
                throw new IOException("Synthetic Windows replacement collision.", error);
            }
        }, () =>
        {
            observations++;
            return true;
        });

        Assert.That(attempts, Is.EqualTo(6));
        Assert.That(observations, Is.EqualTo(5));
    }

    [TestCase(unchecked((int)0x80070497), 1, 1, 1)]
    [TestCase(unchecked((int)0x80070497), 2, 2, 2)]
    [TestCase(unchecked((int)0x80070497), 0, 6, 5)]
    [TestCase(unchecked((int)0x80070020), 0, 6, 5)]
    [TestCase(unchecked((int)0x80070005), 0, 1, 0)]
    public void PublicationStopsAtChangedStateOrTheAttemptLimit(
        int error, int changeOnObservation, int expectedAttempts, int expectedObservations)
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
            return observations != changeOnObservation;
        }));

        Assert.That(failure.HResult, Is.EqualTo(error));
        Assert.That(attempts, Is.EqualTo(expectedAttempts));
        Assert.That(observations, Is.EqualTo(expectedObservations));
    }
}
