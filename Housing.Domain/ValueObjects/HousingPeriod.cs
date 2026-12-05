using Housing.Functional;

namespace Housing.Domain.ValueObjects;

/// <summary>A housing term with an inclusive start and exclusive end.</summary>
public sealed record HousingPeriod
{
    private HousingPeriod(DateOnly startsOn, DateOnly endsBefore) =>
        (StartsOn, EndsBefore) = (startsOn, endsBefore);

    /// <summary>The first date covered by the allocation.</summary>
    public DateOnly StartsOn { get; }

    /// <summary>The first date not covered by the allocation.</summary>
    public DateOnly EndsBefore { get; }

    /// <summary>Validates that the term spans between 1 and 366 days.</summary>
    public static Result<HousingPeriod, HousingPeriodError> Create(DateOnly startsOn, DateOnly endsBefore) =>
        endsBefore.DayNumber - startsOn.DayNumber is > 0 and <= 366
            ? new Result<HousingPeriod, HousingPeriodError>.Ok(new(startsOn, endsBefore))
            : new Result<HousingPeriod, HousingPeriodError>.Error(new());

    /// <inheritdoc />
    public override string ToString() => FormattableString.Invariant($"{StartsOn:yyyy-MM-dd}/{EndsBefore:yyyy-MM-dd}");
}

/// <summary>The supplied dates did not define a supported housing term.</summary>
public sealed record HousingPeriodError;
