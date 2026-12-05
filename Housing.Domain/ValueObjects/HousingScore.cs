using System.Globalization;
using Housing.Functional;

namespace Housing.Domain.ValueObjects;

/// <summary>A housing score rounded to two decimal places.</summary>
public sealed record HousingScore
{
    private HousingScore(decimal value) => Value = value;

    /// <summary>The maximum configured total of the scoring components.</summary>
    public const decimal Maximum = 100_000m;

    /// <summary>The normalized score.</summary>
    public decimal Value { get; private init => field = decimal.Round(value, 2, MidpointRounding.AwayFromZero); }

    /// <summary>Rejects scores outside the supported range.</summary>
    public static Result<HousingScore, HousingScoreError> Create(decimal value) => value is >= 0 and <= Maximum
        ? new Result<HousingScore, HousingScoreError>.Ok(new(value))
        : new Result<HousingScore, HousingScoreError>.Error(new(value));

    /// <inheritdoc />
    public override string ToString() => Value.ToString("0.##", CultureInfo.InvariantCulture);
}

/// <summary>The attempted score was outside the supported range.</summary>
public sealed record HousingScoreError(decimal Value);
