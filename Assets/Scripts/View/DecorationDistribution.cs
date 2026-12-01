using System;

/// <summary>Derives reproducible visual choices from the saved match identity and grid coordinates.</summary>
public static class DecorationDistribution
{
    public static uint MatchSeed(Guid matchId)
    {
        uint hash = 2166136261u;
        foreach (byte value in matchId.ToByteArray())
        {
            hash = unchecked((hash ^ value) * 16777619u);
        }

        return hash;
    }

    // Explicit unsigned arithmetic keeps the result stable across runtimes and processes.
    public static uint Sample(uint matchSeed, int column, int row, uint salt)
    {
        unchecked
        {
            uint value = matchSeed ^ (uint)column * 0x9E3779B9u ^ (uint)row * 0x85EBCA6Bu ^ salt;
            value = (value ^ (value >> 16)) * 0x7FEB352Du;
            value = (value ^ (value >> 15)) * 0x846CA68Bu;
            return value ^ (value >> 16);
        }
    }

    /// <summary>Ranks coordinates to fill an exact quota, with row-major order breaking ties.</summary>
    public static bool[] CreateMask(int columns, int rows, float percentage, uint matchSeed, int salt)
    {
        int count = checked(columns * rows);
        var mask = new bool[count];
        int quota = (int)Math.Round(count * Math.Max(0, Math.Min(100, percentage)) / 100.0,
            MidpointRounding.AwayFromZero);
        if (quota == 0)
        {
            return mask;
        }

        var ranks = new ulong[count];
        for (int index = 0; index < count; index++)
        {
            uint rank = Sample(matchSeed, index % columns, index / columns, unchecked((uint)salt ^ 0xD10C8A43u));
            ranks[index] = ((ulong)rank << 32) | (uint)index;
        }

        Array.Sort(ranks);
        for (int index = 0; index < quota; index++)
        {
            mask[(uint)ranks[index]] = true;
        }

        return mask;
    }
}
