using System;

/// <summary>Chooses an exact, deterministic quota without depending on the mine layout.</summary>
public static class DecorationDistribution
{
    public static bool[] CreateMask(int count, float percentage, int seed)
    {
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
        var mask = new bool[count];
        var indices = new int[count];
        for (int i = 0; i < count; i++) indices[i] = i;
        var random = new Random(seed);
        for (int i = count - 1; i > 0; i--)
        {
            int other = random.Next(i + 1);
            int value = indices[i]; indices[i] = indices[other]; indices[other] = value;
        }
        int decorated = (int)Math.Round(count * Math.Max(0, Math.Min(100, percentage)) / 100.0,
            MidpointRounding.AwayFromZero);
        for (int i = 0; i < decorated; i++) mask[indices[i]] = true;
        return mask;
    }
}
