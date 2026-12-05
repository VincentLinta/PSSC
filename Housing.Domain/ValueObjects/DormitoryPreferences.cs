using System.Collections.Immutable;
using Housing.Functional;

namespace Housing.Domain.ValueObjects;

/// <summary>A nonempty, ordered set of canonical, distinct pool codes.</summary>
public sealed record DormitoryPreferences
{
    private DormitoryPreferences(IReadOnlyList<DormitoryPoolId> pools) => Pools = pools;

    /// <summary>The pools in the student's order of preference.</summary>
    public IReadOnlyList<DormitoryPoolId> Pools { get; }

    /// <summary>Parses and validates the whole preference list.</summary>
    public static Result<DormitoryPreferences, DormitoryPreferencesError> Create(
        IReadOnlyList<string?>? codes)
    {
        if (codes is not { Count: > 0 and <= 20 })
        {
            return new Result<DormitoryPreferences, DormitoryPreferencesError>.Error(
                new("Provide between 1 and 20 pool codes."));
        }

        var pools = ImmutableArray.CreateBuilder<DormitoryPoolId>();
        var distinct = new HashSet<DormitoryPoolId>();
        foreach (string? code in codes)
        {
            if (DormitoryPoolId.Parse(code) is not Result<DormitoryPoolId, DormitoryPoolIdError>.Ok parsed
                || !distinct.Add(parsed.Value))
            {
                return new Result<DormitoryPreferences, DormitoryPreferencesError>.Error(
                    new("Pool codes must be valid and distinct."));
            }

            pools.Add(parsed.Value);
        }

        return new Result<DormitoryPreferences, DormitoryPreferencesError>.Ok(new(pools.ToImmutable()));
    }

    /// <inheritdoc />
    public override string ToString() => string.Join(", ", Pools);
}

/// <summary>Explains why the preference list was invalid.</summary>
public sealed record DormitoryPreferencesError(string Message);
