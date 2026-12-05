using Housing.Functional;

namespace Housing.Domain.ValueObjects;

/// <summary>The canonical inventory code of a bed.</summary>
public sealed record BedId
{
    private BedId(string value) => Value = value;

    /// <summary>The uppercase bed code.</summary>
    public string Value { get; private init => field = value.Trim().ToUpperInvariant(); }

    /// <summary>Parses a bed code from inventory or command input.</summary>
    public static Result<BedId, BedIdError> Parse(string? raw) =>
        HousingCode.IsValid(raw)
            ? new Result<BedId, BedIdError>.Ok(new(raw))
            : new Result<BedId, BedIdError>.Error(new());

    /// <inheritdoc />
    public override string ToString() => Value;
}

/// <summary>The supplied bed code has an invalid format.</summary>
public sealed record BedIdError;
