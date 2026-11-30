using System;
using System.Collections.Generic;

/// <summary>Contains the validated, immutable state of one unfinished match.</summary>
public sealed class SavedMatchState
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion => CurrentSchemaVersion;
    public Guid MatchId { get; }
    public MatchConfiguration Configuration { get; }
    public uint Seed { get; }
    public int GenerationVersion => Board.GenerationVersion;
    public (int Column, int Row)? Opening { get; }
    public bool HasStarted => Opening.HasValue;
    public bool StatisticsStarted { get; }
    public TimeSpan Elapsed { get; }
    public CellInteractionMode InteractionMode { get; }
    public IReadOnlyList<int> RevealedIndices { get; }
    public IReadOnlyList<int> FlagIndices { get; }
    public IReadOnlyList<int> QuestionIndices { get; }

    /// <summary>Creates a fresh checkpoint that can be committed before entering the themed scene.</summary>
    public static SavedMatchState CreateUnstarted(MatchConfiguration configuration)
    {
        return new SavedMatchState(CurrentSchemaVersion, Guid.NewGuid(), configuration, Board.CreateSeed(),
            Board.GenerationVersion, null, 0, CellInteractionMode.Reveal, false,
            Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>());
    }

    /// <summary>Validates the version, lifecycle and cell indices before a board can be hydrated.</summary>
    public SavedMatchState(int schemaVersion, Guid matchId, MatchConfiguration configuration, uint seed,
        int generationVersion, (int Column, int Row)? opening, long elapsedTicks, CellInteractionMode interactionMode,
        bool statisticsStarted, IReadOnlyList<int> revealedIndices, IReadOnlyList<int> flagIndices,
        IReadOnlyList<int> questionIndices)
    {
        if (schemaVersion != CurrentSchemaVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(schemaVersion));
        }

        if (generationVersion != Board.GenerationVersion)
        {
            throw new ArgumentOutOfRangeException(nameof(generationVersion));
        }

        if (matchId == Guid.Empty)
        {
            throw new ArgumentException("A match identity is required.", nameof(matchId));
        }

        Configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        if (elapsedTicks < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(elapsedTicks));
        }

        if (interactionMode < CellInteractionMode.Reveal || interactionMode > CellInteractionMode.Question)
        {
            throw new ArgumentOutOfRangeException(nameof(interactionMode));
        }

        int totalCells = configuration.Rows * configuration.Columns;
        ValidateCount(revealedIndices, totalCells, nameof(revealedIndices));
        ValidateCount(flagIndices, totalCells - revealedIndices.Count, nameof(flagIndices));
        ValidateCount(questionIndices, totalCells - revealedIndices.Count - flagIndices.Count, nameof(questionIndices));

        // The supported configuration fits in 256 cells. Check bounds and overlap before allocating a grid.
        Span<bool> occupied = stackalloc bool[totalCells];
        occupied.Clear();
        ValidateIndices(revealedIndices, occupied, nameof(revealedIndices));
        ValidateIndices(flagIndices, occupied, nameof(flagIndices));
        ValidateIndices(questionIndices, occupied, nameof(questionIndices));

        if (opening is (int column, int row))
        {
            if (column < 0 || column >= configuration.Columns || row < 0 || row >= configuration.Rows)
            {
                throw new ArgumentOutOfRangeException(nameof(opening));
            }

            occupied.Clear();
            ValidateIndices(revealedIndices, occupied, nameof(revealedIndices));
            if (!occupied[row * configuration.Columns + column]
                || revealedIndices.Count >= totalCells - configuration.MineCount)
            {
                throw new ArgumentException("The opening must be revealed in an unfinished match.", nameof(revealedIndices));
            }

            foreach (int mine in Board.SelectMineIndices(configuration.Columns, configuration.Rows,
                configuration.MineCount, seed, column, row))
            {
                if (occupied[mine])
                {
                    throw new ArgumentException("An unfinished match cannot contain a revealed mine.", nameof(revealedIndices));
                }
            }
        }
        else if (revealedIndices.Count != 0 || elapsedTicks != 0 || statisticsStarted)
        {
            throw new ArgumentException("Reveals, elapsed time and recorded starts require an opening.", nameof(opening));
        }

        MatchId = matchId;
        Seed = seed;
        Opening = opening;
        Elapsed = TimeSpan.FromTicks(elapsedTicks);
        InteractionMode = interactionMode;
        StatisticsStarted = statisticsStarted;
        RevealedIndices = CopyIndices(revealedIndices);
        FlagIndices = CopyIndices(flagIndices);
        QuestionIndices = CopyIndices(questionIndices);
    }

    internal static bool CanAdvance(SavedMatchState previous, SavedMatchState next)
    {
        MatchConfiguration before = previous.Configuration;
        MatchConfiguration after = next.Configuration;
        return previous.MatchId == next.MatchId && previous.Seed == next.Seed
            && before.Difficulty == after.Difficulty && before.Theme == after.Theme
            && before.Rows == after.Rows && before.Columns == after.Columns && before.MineCount == after.MineCount
            && (!previous.HasStarted || (previous.Opening == next.Opening
                && previous.StatisticsStarted == next.StatisticsStarted))
            && previous.Elapsed <= next.Elapsed && RetainsReveals(previous, next);
    }

    private static bool RetainsReveals(SavedMatchState previous, SavedMatchState next)
    {
        int retained = 0;
        foreach (int index in next.RevealedIndices)
        {
            if (retained == previous.RevealedIndices.Count)
            {
                break;
            }

            if (index == previous.RevealedIndices[retained])
            {
                retained++;
            }
        }

        return retained == previous.RevealedIndices.Count;
    }

    private static void ValidateCount(IReadOnlyList<int> indices, int maximum, string parameterName)
    {
        if (indices == null)
        {
            throw new ArgumentNullException(parameterName);
        }

        if (indices.Count > maximum)
        {
            throw new ArgumentException("Too many cell indices for this grid.", parameterName);
        }
    }

    private static void ValidateIndices(IReadOnlyList<int> indices, Span<bool> occupied, string parameterName)
    {
        int previous = -1;
        foreach (int index in indices)
        {
            if (index <= previous || index >= occupied.Length || occupied[index])
            {
                throw new ArgumentException("Cell indices must be ascending, in bounds and disjoint.", parameterName);
            }

            occupied[index] = true;
            previous = index;
        }
    }

    private static IReadOnlyList<int> CopyIndices(IReadOnlyList<int> indices)
    {
        int[] copy = new int[indices.Count];
        for (int index = 0; index < copy.Length; index++)
        {
            copy[index] = indices[index];
        }

        return Array.AsReadOnly(copy);
    }
}
